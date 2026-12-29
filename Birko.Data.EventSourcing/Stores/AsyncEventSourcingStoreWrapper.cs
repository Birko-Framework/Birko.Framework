using Birko.Data.EventSourcing.Events;
using Birko.Data.EventSourcing.Models;
using Birko.Data.Filters;
using Birko.Data.Stores;
using Birko.Serialization;
using Birko.Serialization.Json;
using Birko.Time;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.EventSourcing.Stores
{
    /// <summary>
    /// An async store wrapper that adds event sourcing capabilities to any async store.
    /// All changes are recorded as events in the event store.
    /// </summary>
    /// <typeparam name="TStore">The type of inner async store.</typeparam>
    /// <typeparam name="T">The type of entity.</typeparam>
    public class AsyncEventSourcingStoreWrapper<TStore, T> : IAsyncStore<T>, IStoreWrapper<T>
        where TStore : IAsyncStore<T>
        where T : Data.Models.AbstractModel, IEventSourced
    {
        protected readonly TStore _innerStore;
        protected readonly IAsyncEventStore _eventStore;
        protected readonly ISerializer _serializer;
        protected readonly IDateTimeProvider _clock;

        /// <summary>The caller's current user, read at each write and stamped on its events; null for none.</summary>
        protected readonly Func<Guid?>? _currentUser;

        /// <summary>
        /// Creates a new async event sourcing store wrapper.
        /// </summary>
        /// <param name="innerStore">The inner async store to wrap.</param>
        /// <param name="eventStore">The async event store for recording events.</param>
        /// <param name="serializer">The serializer for event data. Defaults to SystemJsonSerializer.</param>
        /// <param name="clock">Optional clock provider. Defaults to SystemDateTimeProvider.</param>
        /// <param name="currentUser">Reads the current user for each event (e.g. <c>() =&gt; auditContext.CurrentUserGuid</c>).</param>
        public AsyncEventSourcingStoreWrapper(TStore innerStore, IAsyncEventStore eventStore, ISerializer? serializer = null, IDateTimeProvider? clock = null, Func<Guid?>? currentUser = null, EventSourcingOptions? options = null)
        {
            _currentUser = currentUser;
            _innerStore = innerStore ?? throw new ArgumentNullException(nameof(innerStore));
            _eventStore = eventStore ?? throw new ArgumentNullException(nameof(eventStore));
            _serializer = serializer ?? new SystemJsonSerializer();
            _clock = clock ?? new SystemDateTimeProvider();
            // TASK-1083: resolved here, so a listed path that names no property is refused where the store is wrapped.
            _fields = Diffs.EventFieldPolicy.For(typeof(T), options?.Ignore, options?.Mask);
            _updates = options?.Updates ?? UpdatePayload.Full;
            _snapshotEvery = options?.SnapshotEvery ?? 100;
            if (_snapshotEvery < 1)
                throw new ArgumentOutOfRangeException(nameof(options), _snapshotEvery, "SnapshotEvery must be at least 1. (TASK-1085)");
            _differ = new Diffs.EntityDiffer(_serializer);
        }

        /// <summary>TASK-1084 (D1): what this store's update events hold.</summary>
        protected readonly UpdatePayload _updates;

        /// <summary>TASK-1085 (D2): every this many versions an update is written as a full snapshot in change mode.</summary>
        protected readonly int _snapshotEvery;

        /// <summary>TASK-1084: the diff engine of change mode, over this wrapper's serializer.</summary>
        protected readonly Diffs.EntityDiffer _differ;

        /// <summary>TASK-1084 (D3): a copy of an entity, for the "before" of a change made to a row in place.</summary>
        protected T Copy(T item) => (T)_serializer.Deserialize(_serializer.Serialize(item), typeof(T))!;

        /// <summary>
        /// TASK-1084 (D1, D3, D10): the one producer of an update event. Full mode: <see cref="NewEvent"/>, byte for byte as
        /// before. Change mode: the diff of <paramref name="before"/> (the stored entity) and <paramref name="after"/> under
        /// the field policy, with diff metadata; null when nothing changed, so no event is appended and the version does not
        /// move. A missing <paramref name="before"/> is refused: a diff against nothing would record a change that is not one.
        /// </summary>
        protected DomainEvent? UpdateEvent(T? before, T after, long version)
        {
            if (_updates == UpdatePayload.Full) return NewEvent(after, "Updated", version);
            if (before == null) throw new Data.Exceptions.EntityNotFoundException(typeof(T), after.Guid);
            var diff = _differ.Compute(before, after, _fields);
            if (diff.IsEmpty) return null;
            after.Version = version;
            if (version % _snapshotEvery == 0)
            {
                // TASK-1085 (D2): a full copy, so a rebuild starts here and applies fewer than _snapshotEvery diffs.
                return EventCauseScope.Stamp(new DomainEvent(after.Guid!.Value, version, "Updated", _serializer.Serialize(_fields.Redact(after, _serializer)), _currentUser?.Invoke(), _clock)
                {
                    Metadata = EventMetadata.Write(new EventMetadata { Payload = EventPayloadKind.Snapshot, Operation = EventOperation.Updated }),
                }, EventPayloadKind.Snapshot, EventOperation.Updated, typeof(T));
            }
            return EventCauseScope.Stamp(new DomainEvent(after.Guid!.Value, version, "Updated", _serializer.Serialize(diff), _currentUser?.Invoke(), _clock)
            {
                Metadata = EventMetadata.Write(new EventMetadata { Payload = EventPayloadKind.Diff, Operation = EventOperation.Updated }),
            }, EventPayloadKind.Diff, EventOperation.Updated, typeof(T));
        }


        /// <summary>TASK-1083 (D9): the fields left out of this store's events, and those recorded only as changed.</summary>
        protected readonly Diffs.EventFieldPolicy _fields;

        /// <summary>
        /// The one producer of this wrapper's events (TASK-713). The entity's <c>Version</c> is set before it is
        /// serialized, so <c>EventData</c> carries the version it is the event of (it carried the previous one), and the
        /// user is read from the caller's <c>currentUser</c> at each write (it was a settable property on a wrapper the
        /// builder shares, and nothing set it).
        /// </summary>
        protected DomainEvent NewEvent(T item, string eventType, long version)
        {
            item.Version = version;
            // TASK-1083: written from a copy with the ignored and masked fields at their default.
            var @event = new DomainEvent(item.Guid!.Value, version, eventType, _serializer.Serialize(_fields.Redact(item, _serializer)), _currentUser?.Invoke(), _clock);
            // TASK-1086 (D11): inside a cause the event is named after it; outside, unchanged.
            return EventMetadata.OperationOf(eventType) is EventOperation operation ? EventCauseScope.Stamp(@event, EventPayloadKind.Full, operation, typeof(T)) : @event;
        }

        /// <summary>
        /// Creates a new item and records a Created event.
        /// </summary>
        public virtual async Task<Guid> CreateAsync(T item, StoreDataDelegate<T>? processDelegate = null, CancellationToken cancellationToken = default)
        {
            item = StoreDelegates.Apply(processDelegate, item);

            // Assign the Guid up front so the event AggregateId, version lookup, and inner-store
            // row all key off the SAME id (CR-C06); the throwaway Guid.NewGuid() was never written
            // back, orphaning the Created event from the persisted row.
            item.EnsureGuid();

            // Generate new version
            var currentVersion = await _eventStore.GetVersionAsync(item.Guid.Value, cancellationToken);
            var newVersion = currentVersion + 1;

            // Create the event
            var @event = NewEvent(item, "Created", newVersion);

            // Append event first
            await _eventStore.AppendAsync(@event, cancellationToken);

            // Then persist to the inner store
            return await _innerStore.CreateAsync(item, null, cancellationToken);
        }

        /// <summary>
        /// Reads an item by GUID.
        /// </summary>
        public virtual async Task<T?> ReadAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return await ReadAsync((new ModelByGuid<T>(id)).Filter(), cancellationToken);
        }

        /// <summary>
        /// Reads a single item.
        /// </summary>
        public virtual async Task<T?> ReadAsync(Expression<Func<T, bool>>? filter = null, CancellationToken cancellationToken = default)
        {
            return await _innerStore.ReadAsync(filter, cancellationToken);
        }

        /// <summary>
        /// Counts items.
        /// </summary>
        public virtual async Task<long> CountAsync(Expression<Func<T, bool>>? filter = null, CancellationToken cancellationToken = default)
        {
            return await _innerStore.CountAsync(filter, cancellationToken);
        }

        /// <summary>
        /// Updates an item and records an Updated event.
        /// </summary>
        public virtual async Task UpdateAsync(T data, StoreDataDelegate<T>? processDelegate = null, CancellationToken cancellationToken = default)
        {
            if (data == null || data.Guid == null)
            {
                return;
            }

            data = StoreDelegates.Apply(processDelegate, data);

            // TASK-1084 (D3): change mode reads the stored entity first, the only reliable source of the old values.
            var before = _updates == UpdatePayload.Diff ? await _innerStore.ReadAsync(data.Guid.Value, cancellationToken) : null;

            // Get current version
            var currentVersion = await _eventStore.GetVersionAsync(data.Guid.Value, cancellationToken);

            // Generate new version
            var newVersion = currentVersion + 1;

            // Create the event: none when change mode finds nothing changed (D10); the entity is still saved
            var @event = UpdateEvent(before, data, newVersion);

            // Append event first
            if (@event != null) await _eventStore.AppendAsync(@event, cancellationToken);

            // Then persist to the inner store
            await _innerStore.UpdateAsync(data, null, cancellationToken);
        }

        /// <summary>
        /// Deletes an item and records a Deleted event.
        /// </summary>
        public virtual async Task DeleteAsync(T item, CancellationToken cancellationToken = default)
        {
            if (item == null || item.Guid == null)
            {
                return;
            }

            // Get current version
            var currentVersion = await _eventStore.GetVersionAsync(item.Guid.Value, cancellationToken);

            // Generate new version
            var newVersion = currentVersion + 1;

            // Create the event
            var @event = NewEvent(item, "Deleted", newVersion);

            // Append event first
            await _eventStore.AppendAsync(@event, cancellationToken);

            // Then delete from the inner store
            await _innerStore.DeleteAsync(item, cancellationToken);
        }

        /// <summary>
        /// Saves an item (create or update).
        /// </summary>
        public virtual async Task<Guid> SaveAsync(T data, StoreDataDelegate<T>? processDelegate = null, CancellationToken cancellationToken = default)
        {
            // TASK-555: the create-or-update decision has one producer; an unstored Guid is created, not lost.
            return await StoreSave.SaveAsync(data, processDelegate, CreateAsync, UpdateAsync, cancellationToken);
        }

        /// <summary>
        /// Initializes the store.
        /// </summary>
        public virtual async Task InitAsync(CancellationToken cancellationToken = default)
        {
            await _innerStore.InitAsync(cancellationToken);
        }

        /// <summary>
        /// Destroys the store.
        /// </summary>
        public virtual async Task DestroyAsync(CancellationToken cancellationToken = default)
        {
            await _innerStore.DestroyAsync(cancellationToken);
        }

        /// <summary>
        /// Creates a new instance of T.
        /// </summary>
        public virtual T CreateInstance()
        {
            return _innerStore.CreateInstance();
        }

        /// <summary>
        /// Gets the inner wrapped store.
        /// </summary>
        object? IStoreWrapper.GetInnerStore()
        {
            return _innerStore;
        }

        /// <summary>
        /// Gets the inner wrapped store as the specified type.
        /// </summary>
        public TInner? GetInnerStoreAs<TInner>() where TInner : class
        {
            return _innerStore as TInner;
        }

        /// <summary>
        /// Gets the event store being used.
        /// </summary>
        public IAsyncEventStore EventStore => _eventStore;

        /// <summary>
        /// Replays events to rebuild an aggregate's state.
        /// </summary>
        /// <param name="aggregateId">The aggregate ID.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The rebuilt aggregate.</returns>
        public virtual async Task<T> ReplayAsync(Guid aggregateId, CancellationToken cancellationToken = default)
        {
            var events = await _eventStore.ReadAsync(aggregateId, cancellationToken);
            var instance = CreateInstance();

            if (instance is IEventSourced eventSourced)
            {
                eventSourced.LoadFromEvents(events);
            }

            return instance;
        }

        /// <summary>
        /// TASK-1085 (D2): the entity rebuilt from the events this wrapper wrote, full, change-mode or mixed
        /// (<see cref="Diffs.EntityRebuilder"/>), as of <paramref name="toVersion"/> (the latest when null); null when it did
        /// not exist then. Ignored and masked fields come back at their default. <see cref="ReplayAsync"/> stays the
        /// aggregate's own <c>LoadFromEvents</c>.
        /// </summary>
        public virtual async Task<T?> RebuildAsync(Guid aggregateId, long? toVersion = null, CancellationToken cancellationToken = default)
        {
            var events = toVersion is long version
                ? await _eventStore.ReadUpToVersionAsync(aggregateId, version, cancellationToken)
                : await _eventStore.ReadAsync(aggregateId, cancellationToken);
            return new Diffs.EntityRebuilder(_serializer).Rebuild<T>(events, toVersion);
        }

        /// <summary>
        /// TASK-1163 (FEATURE-025 D13): restores record <paramref name="aggregateId"/> to its state at <paramref name="toVersion"/>
        /// by writing that state as a new update, inside a cause named "restore" whose parameters name the version: the history
        /// gains a change and loses nothing. Nothing is written when the record already has that state. Fields left out of
        /// events or masked were never recorded: they keep their current value (inside a list: their default), and the result
        /// lists them. A deleted record, or a version at which it did not exist, is refused.
        /// </summary>
        public virtual async Task<RestoreResult> RestoreAsync(Guid aggregateId, long toVersion, CancellationToken cancellationToken = default)
        {
            var current = await _innerStore.ReadAsync(aggregateId, cancellationToken)
                ?? throw new Data.Exceptions.EntityNotFoundException(typeof(T), aggregateId);
            var target = await RebuildAsync(aggregateId, toVersion, cancellationToken)
                ?? throw new InvalidOperationException($"{typeof(T).Name} {aggregateId} did not exist at version {toVersion}: there is nothing to restore. (TASK-1163)");
            _fields.CopyFields(current, target);
            var notRestored = _fields.Ignored.Concat(_fields.Masked).OrderBy(p => p, StringComparer.Ordinal).ToList();
            if (_differ.Compute(current, target, _fields).IsEmpty)
                return new RestoreResult { Changed = false, FromVersion = toVersion, NotRestored = notRestored };
            using (EventCauseScope.Begin("restore", new Dictionary<string, string?> { ["version"] = toVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) }))
            {
                await UpdateAsync(target, null, cancellationToken);
            }
            return new RestoreResult { Changed = true, FromVersion = toVersion, NotRestored = notRestored };
        }

        /// <summary>
        /// TASK-1165, TASK-1166 (FEATURE-025 D13): undoes what <paramref name="cause"/> did to this store's records, each record
        /// newest change first. An update's changes are put back unless the record changed at or around the same place since
        /// (then left as they are and listed in <see cref="UndoResult.Conflicts"/>); a record it deleted is recreated from its
        /// state before the delete; a record it created is deleted, unless it changed since (a conflict, and it stays). The
        /// writes go under a cause named <c>undo {name}</c> whose parameters carry the undone cause's id, so the undo can itself
        /// be undone. Fields left out of events or masked were never recorded: they keep their current values, or their
        /// default on a recreated record, and are listed in <see cref="UndoResult.NotRestorable"/>. Records the cause wrote that
        /// this store does not hold (another entity type, or deleted since) are listed in <see cref="UndoResult.Skipped"/>.
        /// </summary>
        public virtual async Task<UndoResult> UndoCauseAsync(EventCause cause, CancellationToken cancellationToken = default)
        {
            if (cause == null) throw new ArgumentNullException(nameof(cause));
            var records = RecordsOf(await _eventStore.ReadCauseAsync(cause, cancellationToken));
            var changed = new List<Guid>();
            var deleted = new List<Guid>();
            var recreated = new List<Guid>();
            var conflicts = new List<Diffs.UndoConflict>();
            var skipped = new List<Guid>();
            var undone = 0;
            EventCause undoCause;
            using (EventCauseScope.Begin("undo " + cause.Name, new Dictionary<string, string?> { ["undoes"] = cause.Id!.Value.ToString(), ["cause"] = cause.Name }))
            {
                undoCause = EventCauseScope.Current!;
                foreach (var group in records)
                {
                    var id = group.Key;
                    if (group.Any(e => !IsOurs(e))) { skipped.Add(id); continue; }
                    var current = await _innerStore.ReadAsync(id, cancellationToken);
                    T? working = current;
                    bool recreate = false, delete = false;
                    foreach (var e in group.OrderByDescending(e => e.Version))
                    {
                        var operation = EventMetadata.Read(e).Operation;
                        if (operation == EventOperation.Deleted)
                        {
                            if (working != null) { conflicts.Add(RecordConflict(id, "deleted by the cause, and present again since")); break; }
                            working = await RebuildAsync(id, e.Version - 1, cancellationToken) ?? throw Unrebuildable(id, e.Version - 1);
                            recreate = true;
                        }
                        else if (working == null)
                        {
                            skipped.Add(id); // deleted since the cause: nothing to put back
                            break;
                        }
                        else if (operation == EventOperation.Created)
                        {
                            var created = await RebuildAsync(id, e.Version, cancellationToken) ?? throw Unrebuildable(id, e.Version);
                            if (_differ.Compute(created, working, _fields).IsEmpty) delete = true;
                            else conflicts.Add(RecordConflict(id, "created by the cause, and changed since"));
                        }
                        else if (operation == EventOperation.Updated)
                        {
                            var before = await RebuildAsync(id, e.Version - 1, cancellationToken) ?? throw Unrebuildable(id, e.Version - 1);
                            var after = await RebuildAsync(id, e.Version, cancellationToken) ?? throw Unrebuildable(id, e.Version);
                            var plan = Diffs.CauseUndoPlanner.Plan(_differ, _fields, id, before, after, working);
                            working = plan.State;
                            conflicts.AddRange(plan.Conflicts);
                            undone += plan.Undone;
                        }
                    }
                    if (delete)
                    {
                        if (current != null) { await DeleteAsync(Copy(current), cancellationToken); deleted.Add(id); }
                    }
                    else if (recreate && working != null)
                    {
                        await CreateAsync(working, null, cancellationToken);
                        recreated.Add(id);
                    }
                    else if (current != null && working != null && !ReferenceEquals(working, current) && !_differ.Compute(current, working, _fields).IsEmpty)
                    {
                        await UpdateAsync(working, null, cancellationToken);
                        changed.Add(id);
                    }
                }
            }
            return new UndoResult
            {
                Changed = changed, Deleted = deleted, Recreated = recreated, Undone = undone, Conflicts = conflicts, Skipped = skipped,
                UndoCause = undoCause, NotRestorable = _fields.Ignored.Concat(_fields.Masked).OrderBy(p => p, StringComparer.Ordinal).ToList(),
            };
        }

        private static InvalidOperationException Unrebuildable(Guid id, long version)
            => new($"{typeof(T).Name} {id} cannot be rebuilt at version {version}, so the cause's change after it cannot be undone. (TASK-1165)");

        private static Diffs.UndoConflict RecordConflict(Guid id, string reason) => new() { AggregateGuid = id, Path = string.Empty, Reason = reason };

        /// <summary>
        /// TASK-1166: whether an event of the cause belongs to this store: its metadata names this entity type. Events written
        /// before TASK-1166 name none; they count as ours, and a record this store does not hold is then skipped.
        /// </summary>
        private static bool IsOurs(IEvent e) => EventMetadata.Read(e).Entity is not { } entity || entity == typeof(T).FullName;

        /// <summary>The cause's create, update and delete events, grouped by record, the record with the newest change first.</summary>
        private static List<IGrouping<Guid, IEvent>> RecordsOf(IEnumerable<IEvent> events)
            => events.Where(e => EventMetadata.Read(e).Operation is EventOperation.Created or EventOperation.Updated or EventOperation.Deleted)
                .GroupBy(e => e.AggregateGuid)
                .OrderByDescending(g => g.Max(e => e.OccurredAt))
                .ToList();

        /// <summary>
        /// Gets the event history for an aggregate.
        /// </summary>
        /// <param name="aggregateId">The aggregate ID.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>All events for the aggregate.</returns>
        public virtual async Task<IEnumerable<IEvent>> GetHistoryAsync(Guid aggregateId, CancellationToken cancellationToken = default)
        {
            return await _eventStore.ReadAsync(aggregateId, cancellationToken);
        }
    }
}
