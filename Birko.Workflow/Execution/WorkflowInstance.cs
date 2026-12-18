using Birko.Workflow.Core;

namespace Birko.Workflow.Execution;

public sealed class WorkflowInstance<TData> : IWorkflowInstance<TData>
{
    public Guid InstanceGuid { get; }
    public string CurrentState { get; internal set; }
    public WorkflowStatus Status { get; internal set; }
    public TData Data { get; }
    /// <summary>A snapshot of the transitions so far, safe to enumerate while another thread fires (SH-M419).</summary>
    public IReadOnlyList<StateChangeRecord> History
    {
        get { lock (_history) return _history.ToArray(); }
    }

    private readonly List<StateChangeRecord> _history = new();

    /// <summary>
    /// The stored version this object was loaded or last saved with; 0 for an instance never saved (TASK-1093). A store
    /// saves it only while the stored instance still has this version, so a copy loaded before someone else's save is
    /// refused with <see cref="WorkflowConcurrencyException"/> instead of overwriting that save.
    /// </summary>
    public long Version { get; private set; }

    /// <summary>
    /// Records the version a store has just saved this object at. For <see cref="Core.IWorkflowInstanceStore{TData}"/>
    /// implementations; nothing else should call it.
    /// </summary>
    public void SetStoredVersion(long version)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(version);
        Version = version;
    }

    /// <summary>
    /// Serializes independent <see cref="WorkflowEngine.FireAsync{TData}"/> calls on this object (SH-M419, the user's
    /// decision): a second waits for the first and then evaluates against the state it left. Within one process, for this
    /// object; two requests that each load the instance hold two objects — that race is the store's (TASK-1093).
    /// </summary>
    internal SemaphoreSlim FireLock { get; } = new(1, 1);

    /// <summary>
    /// The running fire's token, and the token the current async flow carries. A flow carrying the running fire's token
    /// is inside it — an action or a subscriber — where <see cref="WorkflowEngine.Raise{TData}"/> queues a trigger and a
    /// direct fire is refused (run-to-completion, TASK-172).
    /// </summary>
    internal object? ActiveFire;

    /// <inheritdoc cref="ActiveFire"/>
    internal AsyncLocal<object?> FireToken { get; } = new();

    /// <summary>The triggers raised during the running fire, run in order after it (run-to-completion).</summary>
    internal Queue<(IWorkflowDefinition<TData> Definition, string Trigger, object? Origin)> Raised { get; } = new();

    /// <summary>The transition whose guards and actions the current async flow is running, so a raise records where it
    /// came from and a transition that does not happen drops only its own raises.</summary>
    internal AsyncLocal<object?> CurrentTransition { get; } = new();

    /// <summary>True while <see cref="WorkflowEngine.GetPermittedTriggers{TData}"/> evaluates guards: a query, so a guard's
    /// Raise there is ignored rather than refused or queued.</summary>
    internal AsyncLocal<bool> EvaluatingOnly { get; } = new();

    private WorkflowInstance(Guid instanceId, string currentState, WorkflowStatus status, TData data)
    {
        InstanceGuid = instanceId;
        CurrentState = currentState;
        Status = status;
        Data = data;
    }

    public static WorkflowInstance<TData> Create(IWorkflowDefinition<TData> definition, TData data)
    {
        return new WorkflowInstance<TData>(
            Guid.NewGuid(),
            definition.InitialState,
            WorkflowStatus.Active,
            data);
    }

    public static WorkflowInstance<TData> Restore(
        Guid instanceId,
        string currentState,
        WorkflowStatus status,
        TData data,
        IEnumerable<StateChangeRecord>? history = null,
        long version = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(version);
        var instance = new WorkflowInstance<TData>(instanceId, currentState, status, data) { Version = version };
        if (history != null)
        {
            instance._history.AddRange(history);
        }
        return instance;
    }

    internal void AddHistoryRecord(StateChangeRecord record)
    {
        lock (_history) _history.Add(record);
    }
}
