using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;

namespace Birko.EventBus.Live
{
    /// <summary>One event as a live subscriber receives it: its per-key sequence number and the event.</summary>
    /// <remarks>
    /// Sequences of a key start at 1 and rise by one per published event, so a subscriber that sees 7 after 4 missed
    /// 5 and 6. The first event a subscriber reads may have any number: it attached mid-stream.
    /// </remarks>
    public readonly record struct LiveEvent<TEvent>(long Sequence, TEvent Event);

    /// <summary>
    /// Fans the events of each key out to that key's live subscribers (TASK-533): a run's progress to the SSE and
    /// WebSocket clients watching that run. <see cref="Publish(TKey, TEvent)"/> is synchronous and never blocks or throws; each
    /// subscriber has its own bounded buffer that drops its OLDEST event when full, so a slow subscriber loses events,
    /// visibly, instead of stalling the publisher or the other subscribers.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is not <see cref="IEventBus"/>: the bus routes by event type and awaits each handler, which suits domain
    /// events and would stall a stream. Backported from DraCode's <c>KoboldRunEventSource</c>, with its two gaps closed:
    /// the sequence was stamped under the lock but written outside it, so two concurrent publishers could deliver
    /// sequence 6 before 5; and a drop was visible only as a gap, now also counted on the subscription
    /// (<see cref="LiveEventSubscription{TEvent}.Dropped"/>).
    /// </para>
    /// <para>
    /// A subscriber may attach before the key's first event. A key exists while it has subscribers: an event for a key
    /// nobody watches is discarded (and numbers nothing), and when the last subscriber leaves the key is forgotten, so
    /// a later subscriber starts again from sequence 1. <see cref="Complete"/> ends every current subscriber's stream.
    /// Events are not stored: there is no replay.
    /// </para>
    /// </remarks>
    public sealed class KeyedEventBroadcaster<TKey, TEvent> where TKey : notnull
    {
        /// <summary>The default per-subscriber buffer.</summary>
        public const int DefaultCapacity = 256;

        private readonly object _gate = new();
        private readonly Dictionary<TKey, KeyState> _keys;
        private readonly int _capacity;

        /// <param name="capacity">Each subscriber's buffer, in events.</param>
        /// <param name="comparer">How keys are compared.</param>
        /// <param name="keyOf">
        /// The key an event belongs to, for <see cref="Publish(TEvent)"/> (TASK-1033): <c>keyOf: e =&gt; e.RunId</c>. Without
        /// it only <see cref="Publish(TKey, TEvent)"/> can be used.
        /// </param>
        public KeyedEventBroadcaster(int capacity = DefaultCapacity, IEqualityComparer<TKey>? comparer = null, Func<TEvent, TKey>? keyOf = null)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "A subscriber buffer holds at least one event.");
            _capacity = capacity;
            _keys = new Dictionary<TKey, KeyState>(comparer);
            _comparer = comparer ?? EqualityComparer<TKey>.Default;
            _keyOf = keyOf;
        }

        private readonly IEqualityComparer<TKey> _comparer;
        private readonly Func<TEvent, TKey>? _keyOf;

        /// <summary>The (broadcaster, key) pairs whose <see cref="Unwatched"/> hook is running on this thread.</summary>
        [ThreadStatic] private static List<(KeyedEventBroadcaster<TKey, TEvent> Owner, TKey Key)>? _inHook;

        /// <summary>
        /// Called when <see cref="Publish(TKey, TEvent)"/> finds no subscriber for the key (TASK-1033): the chance to adopt a
        /// key nobody watches, at the event that announced it. If the hook subscribes to the key, the same event is then
        /// delivered to that subscriber and <c>Publish</c> returns <c>true</c>; if it does not, the event is discarded as
        /// without a hook and <c>Publish</c> returns <c>false</c>. With one publisher per key the announcing event is
        /// sequence 1; see the concurrency note for several.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The hook runs synchronously on the publishing thread, <b>outside</b> the broadcaster's locks, so it may call
        /// <see cref="Subscribe"/>, <see cref="Publish(TKey, TEvent)"/> or <see cref="Complete"/>. It must subscribe
        /// before it returns: an <c>async</c> lambda returns at its first <c>await</c>, so a subscription made after it
        /// misses the event, and an exception after it escapes the swallow below.
        /// </para>
        /// <para>
        /// An exception the hook throws is swallowed, so <c>Publish</c> never throws for it, and counted in
        /// <see cref="UnwatchedFailures"/>, so a failing adopter is visible rather than only a stream of <c>false</c>
        /// returns. A subscription it made before throwing still gets the event.
        /// </para>
        /// <para>
        /// <b>A completed key is not remembered.</b> <see cref="Complete"/> forgets the key, so an event published for it
        /// afterwards (a trailing log line from another thread) calls the hook as for any unwatched key. A hook that
        /// adopts must decide from the event whether it starts something (DraCode adopts only at a run's start event),
        /// or it will adopt a finished run whose subscriber nothing completes.
        /// </para>
        /// <para>
        /// <b>Re-entrancy:</b> a <c>Publish</c> made from inside the hook, on the same thread and for the same key, does not
        /// call the hook again: if the key still has no subscriber, that event is discarded and the nested <c>Publish</c>
        /// returns <c>false</c>. A nested publish for <i>another</i> key calls the hook for that key as usual.
        /// </para>
        /// <para>
        /// <b>Concurrency:</b> <c>Publish</c> still never waits for another thread, so two first publishes on one key, on
        /// two threads, may both call the hook. The hook must therefore subscribe at most once per key. Note that
        /// <c>ConcurrentDictionary.GetOrAdd(key, factory)</c> alone does not: its factory may run on every racing thread,
        /// and each run would subscribe. Wrap the subscription in a <see cref="Lazy{T}"/>
        /// (<c>GetOrAdd(key, k =&gt; new Lazy&lt;…&gt;(() =&gt; broadcaster.Subscribe(k))).Value</c>) or take a lock. Each
        /// event is delivered at most once to each subscriber, and sequences follow delivery order, so with racing
        /// publishers the announcing event may be delivered after another publisher's event and carry sequence 2 or later.
        /// </para>
        /// <para>
        /// Set it before publishing starts; it is read once per <c>Publish</c>.
        /// </para>
        /// </remarks>
        public Action<TKey, TEvent>? Unwatched { get; set; }

        private long _unwatchedFailures;

        /// <summary>How many times the <see cref="Unwatched"/> hook has thrown (each was swallowed).</summary>
        public long UnwatchedFailures => Interlocked.Read(ref _unwatchedFailures);

        /// <summary>
        /// Publishes <paramref name="event"/> under the key the constructor's <c>keyOf</c> selector gives it, as
        /// <see cref="Publish(TKey, TEvent)"/> does.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The broadcaster was built without a <c>keyOf</c> selector, or the selector returned <c>null</c> for this event.
        /// </exception>
        /// <remarks>
        /// Both are programming errors in the caller's selector, so they throw rather than return <c>false</c>; an
        /// exception thrown by the selector itself is not caught either.
        /// </remarks>
        public bool Publish(TEvent @event)
        {
            if (_keyOf == null)
                throw new InvalidOperationException(
                    "Publish(event) needs a key selector: construct the broadcaster with keyOf (e.g. keyOf: e => e.RunId), or call Publish(key, event).");
            var key = _keyOf(@event);
            if (key is null)
                throw new InvalidOperationException("The broadcaster's keyOf selector returned null for this event; a key is never null.");
            return Publish(key, @event);
        }

        /// <summary>
        /// Delivers <paramref name="event"/> to every current subscriber of <paramref name="key"/>, stamped with the
        /// key's next sequence. When the key has none, <see cref="Unwatched"/> (if set) is asked first. Never blocks,
        /// never throws.
        /// </summary>
        /// <returns><c>false</c> when the key has no subscriber (or is <c>null</c>), so the event went nowhere.</returns>
        public bool Publish(TKey key, TEvent @event)
        {
            if (key is null) return false;
            if (TryDeliver(key, @event)) return true;

            var hook = Unwatched;
            if (hook == null || InHook(key)) return false;

            var inHook = _inHook ??= new List<(KeyedEventBroadcaster<TKey, TEvent>, TKey)>();
            inHook.Add((this, key));
            try
            {
                hook(key, @event);
            }
            catch (Exception)
            {
                // Publish never throws; counted so a failing adopter is visible, and a subscription the hook made before
                // failing still counts below.
                Interlocked.Increment(ref _unwatchedFailures);
            }
            finally
            {
                inHook.RemoveAt(inHook.Count - 1);
            }

            return TryDeliver(key, @event);
        }

        private bool InHook(TKey key)
        {
            var inHook = _inHook;
            if (inHook == null) return false;
            foreach (var (owner, k) in inHook)
                if (ReferenceEquals(owner, this) && _comparer.Equals(k, key)) return true;
            return false;
        }

        private bool TryDeliver(TKey key, TEvent @event)
        {
            KeyState? state;
            lock (_gate)
            {
                if (!_keys.TryGetValue(key, out state)) return false;
            }

            // Stamp and write under the key's lock: a bounded DropOldest TryWrite never waits, and writing inside the
            // lock is what keeps every subscriber's sequence in publication order.
            lock (state)
            {
                if (state.Subscribers.Count == 0) return false;
                var live = new LiveEvent<TEvent>(++state.Sequence, @event);
                foreach (var subscriber in state.Subscribers)
                    subscriber.Channel.Writer.TryWrite(live);
                return true;
            }
        }

        /// <summary>Attaches a subscriber to <paramref name="key"/>; it receives the events published from now on.</summary>
        public LiveEventSubscription<TEvent> Subscribe(TKey key)
        {
            lock (_gate)
            {
                if (!_keys.TryGetValue(key, out var state))
                {
                    state = new KeyState();
                    _keys[key] = state;
                }
                var subscription = new LiveEventSubscription<TEvent>(_capacity, s => Detach(key, state, s));
                lock (state) state.Subscribers.Add(subscription);
                return subscription;
            }
        }

        /// <summary>The number of current subscribers of <paramref name="key"/>.</summary>
        public int SubscriberCount(TKey key)
        {
            lock (_gate)
            {
                if (!_keys.TryGetValue(key, out var state)) return 0;
                lock (state) return state.Subscribers.Count;
            }
        }

        /// <summary>
        /// Ends the stream of every current subscriber of <paramref name="key"/> (with <paramref name="error"/>, if given,
        /// thrown to readers after the buffered events) and forgets the key. Call it when the run behind the key ends,
        /// including when it fails.
        /// </summary>
        public void Complete(TKey key, Exception? error = null)
        {
            KeyState? state;
            lock (_gate)
            {
                if (!_keys.Remove(key, out state)) return;
            }
            lock (state)
            {
                foreach (var subscriber in state.Subscribers)
                    subscriber.Channel.Writer.TryComplete(error);
                state.Subscribers.Clear();
            }
        }

        private void Detach(TKey key, KeyState state, LiveEventSubscription<TEvent> subscription)
        {
            lock (_gate)
            {
                lock (state)
                {
                    state.Subscribers.Remove(subscription);
                    if (state.Subscribers.Count == 0 && _keys.TryGetValue(key, out var current) && ReferenceEquals(current, state))
                        _keys.Remove(key);
                }
            }
        }

        private sealed class KeyState
        {
            public readonly List<LiveEventSubscription<TEvent>> Subscribers = new();
            public long Sequence;
        }
    }

    /// <summary>
    /// A live subscription of <see cref="KeyedEventBroadcaster{TKey, TEvent}"/>. Read it with <see cref="ReadAllAsync"/>
    /// or <see cref="Reader"/>; dispose it to detach. The stream ends when the key is completed.
    /// </summary>
    public sealed class LiveEventSubscription<TEvent> : IDisposable
    {
        private readonly Action<LiveEventSubscription<TEvent>> _detach;
        private long _dropped;
        private int _disposed;

        internal LiveEventSubscription(int capacity, Action<LiveEventSubscription<TEvent>> detach)
        {
            _detach = detach;
            Channel = System.Threading.Channels.Channel.CreateBounded<LiveEvent<TEvent>>(
                new BoundedChannelOptions(capacity)
                {
                    FullMode = BoundedChannelFullMode.DropOldest,
                    SingleReader = false,
                    SingleWriter = false,
                },
                _ => Interlocked.Increment(ref _dropped));
        }

        internal Channel<LiveEvent<TEvent>> Channel { get; }

        /// <summary>The subscriber's buffer.</summary>
        public ChannelReader<LiveEvent<TEvent>> Reader => Channel.Reader;

        /// <summary>
        /// How many events this subscriber's full buffer discarded, oldest first. Each also shows as a gap in the
        /// sequence numbers it reads.
        /// </summary>
        public long Dropped => Interlocked.Read(ref _dropped);

        /// <summary>Reads until the key is completed or the subscription disposed.</summary>
        public IAsyncEnumerable<LiveEvent<TEvent>> ReadAllAsync(CancellationToken cancellationToken = default)
            => Channel.Reader.ReadAllAsync(cancellationToken);

        /// <summary>Detaches from the key and ends this subscriber's stream. Idempotent.</summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
            _detach(this);
            Channel.Writer.TryComplete();
        }
    }
}
