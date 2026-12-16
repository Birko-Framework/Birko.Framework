namespace Birko.Workflow.Execution;

public sealed class TransitionResult
{
    public bool IsSuccess { get; }
    public bool IsDenied { get; }
    public bool IsNotFound { get; }

    /// <summary>
    /// A follow-up trigger (queued with <see cref="Core.IWorkflowEngine.Raise{TData}"/>) whose transition did not complete;
    /// the exception is <see cref="Error"/>: an action's failure (the instance is Faulted), a guard's exception (the
    /// instance is left as it was: guards run before any action, and never fault it), an
    /// <see cref="OperationCanceledException"/> (the follow-up was rolled back, or never started, and the status left as it
    /// was), or a <see cref="WorkflowCompletedException"/> / <see cref="WorkflowFaultedException"/> when an earlier
    /// transition already completed or faulted the instance. Read the instance's status rather than assume a fault. <see cref="Core.IWorkflowEngine.FireAsync{TData}"/> itself throws on a failure of
    /// the caller's own trigger, so this outcome appears only in <see cref="FollowUps"/> (TASK-172).
    /// </summary>
    public bool IsFailed { get; }

    public string? FromState { get; }
    public string? ToState { get; }
    public string? Trigger { get; }
    public IReadOnlyList<string> DenialReasons { get; }

    /// <summary>The failure of a follow-up transition, when <see cref="IsFailed"/>.</summary>
    public Exception? Error { get; }

    /// <summary>
    /// The results of the triggers raised during this fire, in the order they ran (TASK-172, the user's decision: the
    /// caller's own transition is reported as it happened, and what followed it is reported here). Empty when none.
    /// </summary>
    public IReadOnlyList<TransitionResult> FollowUps { get; }

    private TransitionResult(
        bool isSuccess,
        bool isDenied,
        bool isNotFound,
        bool isFailed,
        string? fromState,
        string? toState,
        string? trigger,
        IReadOnlyList<string>? denialReasons,
        Exception? error,
        IReadOnlyList<TransitionResult>? followUps)
    {
        IsSuccess = isSuccess;
        IsDenied = isDenied;
        IsNotFound = isNotFound;
        IsFailed = isFailed;
        FromState = fromState;
        ToState = toState;
        Trigger = trigger;
        DenialReasons = denialReasons ?? Array.Empty<string>();
        Error = error;
        FollowUps = followUps ?? Array.Empty<TransitionResult>();
    }

    public static TransitionResult Success(string fromState, string toState, string trigger) =>
        new(true, false, false, false, fromState, toState, trigger, null, null, null);

    public static TransitionResult Denied(string fromState, string trigger, IReadOnlyList<string> reasons) =>
        new(false, true, false, false, fromState, null, trigger, reasons, null, null);

    public static TransitionResult NotFound(string fromState, string trigger) =>
        new(false, false, true, false, fromState, null, trigger, null, null, null);

    /// <summary>A follow-up trigger whose transition failed (see <see cref="IsFailed"/>).</summary>
    public static TransitionResult Failed(string fromState, string trigger, Exception error) =>
        new(false, false, false, true, fromState, null, trigger, null, error, null);

    internal TransitionResult WithFollowUps(IReadOnlyList<TransitionResult> followUps) =>
        followUps.Count == 0
            ? this
            : new(IsSuccess, IsDenied, IsNotFound, IsFailed, FromState, ToState, Trigger, DenialReasons, Error, followUps);
}
