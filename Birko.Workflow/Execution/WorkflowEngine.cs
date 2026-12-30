using Birko.Workflow.Core;

namespace Birko.Workflow.Execution;

/// <summary>
/// Fires workflow transitions, run-to-completion (TASK-172, the user's decision): a transition runs to its end before
/// anything else happens on the instance. An action or subscriber that wants to advance the instance calls
/// <see cref="Raise{TData}"/>, which queues the trigger to run after the current transition; a direct
/// <see cref="FireAsync{TData}"/> on the same instance from inside its own transition is refused. Independent callers on
/// one instance object are serialized.
/// </summary>
public sealed class WorkflowEngine : IWorkflowEngine
{
    private readonly Func<IEnumerable<Action<StateChangeRecord, string, Guid>>> _subscribers;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Exception> _subscriberFailures = new();

    /// <summary>
    /// The state-changed subscribers' failures, by exception type, last one kept (SH-M413, rulebook #25). A subscriber
    /// that throws cannot fault a completed transition, so its exception is swallowed — and recorded here, because a
    /// broken subscriber and one that was never called look the same from outside. Not announced through an event.
    /// </summary>
    public IReadOnlyDictionary<string, Exception> StateChangedSubscriberFailures => _subscriberFailures;

    /// <summary>
    /// How long a fire waits for its instance's turn before failing with <see cref="WorkflowLockTimeoutException"/>; null,
    /// the default, waits as long as it takes. A safety net for deadlocks the per-instance lock makes possible — an action
    /// awaiting a fire of another instance whose action awaits a fire of this one, or a fire of the action's own instance
    /// arriving from another thread — turning a hang into an error, as actor runtimes' call timeouts do (TASK-172, the
    /// user's decision). The rule that avoids them: an action raises its own instance's next trigger (<see cref="Raise{TData}"/>)
    /// and starts another instance's fire without awaiting it, or after <see cref="FireAsync{TData}"/> returns.
    /// </summary>
    /// <summary>
    /// How many raised follow-up triggers one fire runs before it stops with a failed follow-up naming a probable cycle
    /// (a state whose entry raises a trigger that leads back to it), so such a cycle cannot hold the instance forever.
    /// </summary>
    public int MaxFollowUps
    {
        get => _maxFollowUps;
        init => _maxFollowUps = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(MaxFollowUps), value, "The follow-up cap must be positive.");
    }

    private readonly int _maxFollowUps = 1000;

    public TimeSpan? LockWaitTimeout
    {
        get => _lockWaitTimeout;
        init => _lockWaitTimeout = ValidLockWaitTimeout(value);
    }

    private readonly TimeSpan? _lockWaitTimeout;

    /// <summary>Refuses a timeout <see cref="SemaphoreSlim"/> would refuse on every fire: zero or negative (other than
    /// infinite) or past its limit — at configuration, not at the first transition.</summary>
    internal static TimeSpan? ValidLockWaitTimeout(TimeSpan? value)
    {
        if (value is not { } t || t == Timeout.InfiniteTimeSpan) return value;
        if (t <= TimeSpan.Zero || t.TotalMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(LockWaitTimeout), t, "A lock-wait timeout must be positive (or null to wait as long as it takes).");
        return t;
    }

    public WorkflowEngine(Action<StateChangeRecord, string, Guid>? onStateChanged = null)
    {
        var subscribers = onStateChanged?.GetInvocationList().Cast<Action<StateChangeRecord, string, Guid>>().ToArray()
            ?? Array.Empty<Action<StateChangeRecord, string, Guid>>();
        _subscribers = () => subscribers;
    }

    /// <summary>
    /// An engine whose state-changed subscribers are read from <paramref name="subscribers"/> at each notification, each
    /// called on its own. For a host whose subscribers come from a container (<c>AddWorkflowEngine</c>), so they are
    /// resolved when a transition happens — a subscriber that itself needs the engine is not circular.
    /// </summary>
    public WorkflowEngine(Func<IEnumerable<Action<StateChangeRecord, string, Guid>>> subscribers)
    {
        ArgumentNullException.ThrowIfNull(subscribers);
        _subscribers = subscribers;
    }

    public Task<TransitionResult> FireAsync<TData>(
        IWorkflowDefinition<TData> definition,
        IWorkflowInstance<TData> instance,
        string trigger,
        CancellationToken cancellationToken = default)
    {
        WorkflowInstance<TData> mutableInstance;
        try
        {
            // TASK-179, SH-L376: a null definition or trigger is refused by name (a NullReferenceException and a NotFound).
            ArgumentNullException.ThrowIfNull(definition);
            ArgumentNullException.ThrowIfNull(trigger);
            mutableInstance = Mutable(instance);
        }
        catch (ArgumentException e)
        {
            // Argument errors arrive in the returned Task, as they did when FireAsync was async; only the
            // run-to-completion refusal below is thrown at the call.
            return Task.FromException<TransitionResult>(e);
        }

        // Run-to-completion: from inside the instance's own transition (an action or a subscriber) a direct fire would
        // interrupt it, and waiting for it would deadlock. It is refused at once — thrown at the call, not into the
        // returned Task, so a fire nobody awaits (`_ = engine.FireAsync(...)`) is not refused silently. Raise queues the
        // trigger instead.
        if (IsInsideFire(mutableInstance))
        {
            throw new InvalidOperationException(
                $"FireAsync was called on workflow instance {instance.InstanceGuid} from inside one of its own transitions. "
                + "Use Raise to queue the trigger; it runs when the current transition completes.");
        }

        return FireCoreAsync(definition, mutableInstance, trigger, cancellationToken);
    }

    private async Task<TransitionResult> FireCoreAsync<TData>(
        IWorkflowDefinition<TData> definition,
        WorkflowInstance<TData> mutableInstance,
        string trigger,
        CancellationToken cancellationToken)
    {
        var instance = mutableInstance;

        // Observe an already-cancelled token before any work — a guard-only / pure
        // state-change transition has no actions to propagate the token, so without
        // this an OperationCanceledException would be silently swallowed (matches the
        // framework convention: throw at the top of every public async path).
        cancellationToken.ThrowIfCancellationRequested();

        // SH-M419 (the user's decision, after measuring): independent callers on one instance object are serialized — a
        // second waits, then evaluates against the state the first left. The lock guards one in-memory object: two
        // requests that each load the instance hold two objects, and their race is the store's (TASK-1093).
        if (LockWaitTimeout is { } timeout)
        {
            if (!await mutableInstance.FireLock.WaitAsync(timeout, cancellationToken).ConfigureAwait(false))
            {
                throw new WorkflowLockTimeoutException(definition.Name, instance.InstanceGuid, timeout);
            }
        }
        else
        {
            await mutableInstance.FireLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        var token = new object();
        Volatile.Write(ref mutableInstance.ActiveFire, token);
        mutableInstance.FireToken.Value = token;
        try
        {
            lock (mutableInstance.Raised) mutableInstance.Raised.Clear();

            // The caller's own trigger: a failure or cancellation propagates, and anything it raised is discarded (the
            // transition that raised it did not happen — the user's decision).
            var (result, committed) = await FireLockedAsync(definition, mutableInstance, trigger, cancellationToken).ConfigureAwait(false);
            if (committed == null)
            {
                // Denied or NotFound: no transition happened, so nothing it raised (a guard can call Raise) runs.
                CloseFire(mutableInstance);
                return result;
            }
            Notify(committed, definition.Name, instance.InstanceGuid);

            // Then the raised triggers, in order, each run to completion and announced once, right after it commits. The
            // caller's transition has committed, so their outcomes — a failure included — are reported as its follow-ups
            // rather than thrown (the user's decision); a failed one faults the instance, and the rest are discarded.
            var followUps = new List<TransitionResult>();
            while (true)
            {
                (IWorkflowDefinition<TData> Definition, string Trigger, object? Origin) next;
                lock (mutableInstance.Raised)
                {
                    if (mutableInstance.Raised.Count == 0)
                    {
                        // Closed in the same locked step that finds nothing left, so a Raise from work still carrying the
                        // token is refused from here on, not accepted and then dropped.
                        Volatile.Write(ref mutableInstance.ActiveFire, null);
                        break;
                    }
                    next = mutableInstance.Raised.Dequeue();
                }
                var fromState = mutableInstance.CurrentState;
                if (cancellationToken.IsCancellationRequested)
                {
                    // The caller cancelled after its own transition committed: no further follow-up starts.
                    followUps.Add(TransitionResult.Failed(fromState, next.Trigger, new OperationCanceledException(cancellationToken)));
                    CloseFire(mutableInstance);
                    break;
                }
                if (followUps.Count >= MaxFollowUps)
                {
                    // A raise cycle (a state whose entry raises a trigger leading back to it) would never end, and the
                    // instance's lock with it.
                    followUps.Add(TransitionResult.Failed(fromState, next.Trigger, new InvalidOperationException(
                        $"More than {MaxFollowUps} follow-up triggers in one fire of workflow instance {instance.InstanceGuid}: "
                        + "probably a cycle of raised triggers. The rest were discarded.")));
                    CloseFire(mutableInstance);
                    break;
                }
                try
                {
                    var (followUp, followUpCommitted) = await FireLockedAsync(next.Definition, mutableInstance, next.Trigger, cancellationToken).ConfigureAwait(false);
                    followUps.Add(followUp);
                    // A denied or not-found follow-up's guards' raises were already dropped, candidate by candidate.
                    if (followUpCommitted != null) Notify(followUpCommitted, next.Definition.Name, instance.InstanceGuid);
                }
                catch (Exception e)
                {
                    // A failure faulted the instance; a cancellation (Error is the OperationCanceledException) rolled the
                    // follow-up back and left the status as it was. Either way the rest of the queue is dropped.
                    followUps.Add(TransitionResult.Failed(fromState, next.Trigger, e));
                    CloseFire(mutableInstance);
                    break;
                }
            }

            return result.WithFollowUps(followUps);
        }
        finally
        {
            // Closed under the queue's lock, so a Raise that arrives now is refused, not accepted and then dropped.
            lock (mutableInstance.Raised)
            {
                Volatile.Write(ref mutableInstance.ActiveFire, null);
                mutableInstance.Raised.Clear();
            }
            mutableInstance.FireLock.Release();
        }
    }

    public void Raise<TData>(IWorkflowDefinition<TData> definition, IWorkflowInstance<TData> instance, string trigger)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(trigger);
        var mutableInstance = Mutable(instance);
        // A guard evaluated by GetPermittedTriggers is answering a question, not running a transition.
        if (mutableInstance.EvaluatingOnly.Value) return;
        // Checked and queued under the queue's lock — the one the fire closes it under — so two branches of one action may
        // raise at once, and a raise after the fire has drained is refused rather than lost.
        lock (mutableInstance.Raised)
        {
            if (!IsInsideFire(mutableInstance))
            {
                throw new InvalidOperationException(
                    $"Raise was called on workflow instance {instance.InstanceGuid} with no transition running on it in this flow. "
                    + "Raise queues a trigger from inside a transition (an action or a state-changed subscriber); outside one, call FireAsync.");
            }
            mutableInstance.Raised.Enqueue((definition, trigger, mutableInstance.CurrentTransition.Value));
        }
    }

    /// <summary>Ends the fire's acceptance of raises: from now a Raise is refused, and what was queued is discarded.</summary>
    private static void CloseFire<TData>(WorkflowInstance<TData> instance)
    {
        lock (instance.Raised)
        {
            Volatile.Write(ref instance.ActiveFire, null);
            instance.Raised.Clear();
        }
    }

    /// <summary>Removes the raises a transition candidate made (its guards ran, it was denied).</summary>
    private static void DropRaisedBy<TData>(WorkflowInstance<TData> instance, object origin)
    {
        lock (instance.Raised)
        {
            var keep = instance.Raised.Where(r => !ReferenceEquals(r.Origin, origin)).ToArray();
            instance.Raised.Clear();
            foreach (var item in keep) instance.Raised.Enqueue(item);
        }
    }

    private static WorkflowInstance<TData> Mutable<TData>(IWorkflowInstance<TData> instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return instance as WorkflowInstance<TData>
            ?? throw new ArgumentException("Instance must be created via WorkflowInstance<TData>.Create().", nameof(instance));
    }

    /// <summary>
    /// Whether this async flow is inside the transition running on the instance: it carries the running fire's token. A
    /// flow that kept the token of a fire that has ended (work an action started) is outside.
    /// </summary>
    private static bool IsInsideFire<TData>(WorkflowInstance<TData> instance)
    {
        var carried = instance.FireToken.Value;
        return carried != null && ReferenceEquals(carried, Volatile.Read(ref instance.ActiveFire));
    }

    /// <summary>
    /// Calls each subscriber on its own (rulebook #25), so one that throws neither faults the transition nor stops the
    /// others; its failure is recorded in <see cref="StateChangedSubscriberFailures"/>. Each committed transition is
    /// announced once, right after it commits, in the order of the history. A subscriber that wants to advance the
    /// instance calls <see cref="Raise{TData}"/>; it must not wait for a fire of the same instance.
    /// </summary>
    private void Notify(StateChangeRecord record, string workflowName, Guid instanceId)
    {
        Action<StateChangeRecord, string, Guid>[] subscribers;
        try
        {
            // Resolving them (a container's factories) can fail too; the transition has still happened.
            subscribers = _subscribers().ToArray();
        }
        catch (Exception e)
        {
            _subscriberFailures[e.GetType().FullName ?? e.GetType().Name] = e;
            return;
        }
        foreach (var subscriber in subscribers)
        {
            try
            {
                subscriber(record, workflowName, instanceId);
            }
            catch (Exception e)
            {
                _subscriberFailures[e.GetType().FullName ?? e.GetType().Name] = e;
            }
        }
    }

    private static async Task<(TransitionResult Result, StateChangeRecord? Committed)> FireLockedAsync<TData>(
        IWorkflowDefinition<TData> definition,
        WorkflowInstance<TData> instance,
        string trigger,
        CancellationToken cancellationToken)
    {
        // The flow's current transition (set per candidate below) tags its guards' and actions' raises; an AsyncLocal set
        // in an async method is restored when it returns.

        if (instance.Status == WorkflowStatus.Completed)
        {
            throw new WorkflowCompletedException(definition.Name, instance.InstanceGuid);
        }
        if (instance.Status == WorkflowStatus.Faulted)
        {
            throw new WorkflowFaultedException(definition.Name, instance.InstanceGuid);
        }

        // SH-M416 (the user's decision): the transitions for this state and trigger are tried in declaration order, and
        // the first whose guards all pass fires. It used to try only the first, so a guarded alternative declared before
        // an unguarded fallback made the fallback unreachable. Denied only when every candidate denies, with every reason.
        var candidates = definition.Transitions
            .Where(t => t.FromState == instance.CurrentState && t.Trigger == trigger)
            .ToList();
        if (candidates.Count == 0)
        {
            return (TransitionResult.NotFound(instance.CurrentState, trigger), null);
        }

        var denialReasons = new List<string>();
        var transition = candidates[0];
        var found = false;
        foreach (var candidate in candidates)
        {
            // Each candidate is its own origin, so a raise its guard made goes with it when it is denied, before the next
            // candidate is tried — a transition that did not happen leaves nothing queued.
            var candidateOrigin = new object();
            instance.CurrentTransition.Value = candidateOrigin;
            List<string> denied;
            try
            {
                denied = candidate.Guards.Where(g => !g.Predicate(instance)).Select(g => g.Reason).ToList();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // TASK-179, SH-L367: named, and the instance left as it was; nothing has run.
                DropRaisedBy(instance, candidateOrigin);
                throw new WorkflowGuardException(definition.Name, instance.InstanceGuid, instance.CurrentState, trigger, ex);
            }
            if (denied.Count == 0)
            {
                transition = candidate;
                found = true;
                break;
            }
            DropRaisedBy(instance, candidateOrigin);
            denialReasons.AddRange(denied);
        }

        if (!found)
        {
            return (TransitionResult.Denied(instance.CurrentState, trigger, denialReasons), null);
        }

        var fromState = instance.CurrentState;
        var fromStatus = instance.Status;
        var fromStateDef = definition.States.FirstOrDefault(s => s.Name == fromState);
        var toStateDef = definition.States.FirstOrDefault(s => s.Name == transition.ToState);

        // Tracks the state whose action is currently running, so a failure is reported
        // against the actual failing phase: fromState for exit/transition actions,
        // toState once the destination's OnEntry actions run (CR-L400).
        var actionState = fromState;

        try
        {
            if (fromStateDef != null)
            {
                foreach (var action in fromStateDef.OnExitActions)
                {
                    await action(instance, cancellationToken).ConfigureAwait(false);
                }
            }

            foreach (var action in transition.Actions)
            {
                await action(instance, cancellationToken).ConfigureAwait(false);
            }

            instance.CurrentState = transition.ToState;
            actionState = transition.ToState;

            if (toStateDef != null)
            {
                foreach (var action in toStateDef.OnEntryActions)
                {
                    await action(instance, cancellationToken).ConfigureAwait(false);
                }
            }

            // TASK-179, SH-L377: a transition makes a NotStarted instance (a restored row's default status) Active; nothing did.
            if (instance.Status == WorkflowStatus.NotStarted)
            {
                instance.Status = WorkflowStatus.Active;
            }
            if (toStateDef?.IsFinal == true)
            {
                instance.Status = WorkflowStatus.Completed;
            }

            var record = new StateChangeRecord(fromState, transition.ToState, trigger, DateTime.UtcNow);
            instance.AddHistoryRecord(record);

            return (TransitionResult.Success(fromState, transition.ToState, trigger), record);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // SH-M414 (the user's decision): a cancelled transition is undone and the instance stays as it was, so it can be
            // fired again; the cancellation propagates as itself. It used to fault the instance for good, wrapped. Side
            // effects of actions that already ran are not undone, so a retried path's actions must be idempotent.
            instance.CurrentState = fromState;
            instance.Status = fromStatus;
            throw;
        }
        catch (Exception ex)
        {
            // CR-M267: CurrentState was advanced to ToState before the OnEntry actions ran, but the
            // history record is only appended after they succeed. If an action faults, roll
            // CurrentState back to fromState so a faulted instance never reports a state its History
            // doesn't contain (an observable inconsistency once the faulted instance is persisted).
            // SH-M415: every exception an action raised, a WorkflowException included — the engine's own refusals are
            // thrown above, before any action runs, and run-to-completion leaves no nested fire to raise one.
            instance.CurrentState = fromState;
            instance.Status = WorkflowStatus.Faulted;
            throw new WorkflowActionException(
                definition.Name,
                instance.InstanceGuid,
                actionState,
                trigger,
                ex);
        }
    }

    public IReadOnlyList<string> GetPermittedTriggers<TData>(
        IWorkflowDefinition<TData> definition,
        IWorkflowInstance<TData> instance)
    {
        if (instance.Status is WorkflowStatus.Completed or WorkflowStatus.Faulted)
        {
            return Array.Empty<string>();
        }

        // Unlike the definition's state-only GetPermittedTriggers, the engine overload
        // has the instance, so it also evaluates guards — a trigger is permitted when any of
        // its transitions from this state passes all its guards, as FireAsync tries them in
        // order (SH-M416). This keeps the reported triggers in sync with what FireAsync
        // will actually accept (CR-L399).
        // A guard that raises is ignored here: the query must not throw outside a fire nor queue a follow-up inside one.
        var evaluating = (instance as WorkflowInstance<TData>)?.EvaluatingOnly;
        var before = evaluating?.Value ?? false;
        if (evaluating != null) evaluating.Value = true;
        try
        {
            return definition.Transitions
                .Where(t => t.FromState == instance.CurrentState)
                .GroupBy(t => t.Trigger)
                .Where(g => g.Any(t => t.Guards.All(guard => guard.Predicate(instance))))
                .Select(g => g.Key)
                .ToList();
        }
        finally
        {
            if (evaluating != null) evaluating.Value = before;
        }
    }
}
