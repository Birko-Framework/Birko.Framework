using Birko.Workflow.Execution;

namespace Birko.Workflow.Core;

public interface IWorkflowEngine
{
    Task<TransitionResult> FireAsync<TData>(
        IWorkflowDefinition<TData> definition,
        IWorkflowInstance<TData> instance,
        string trigger,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Queues <paramref name="trigger"/> to fire on <paramref name="instance"/> after the transition now running on it
    /// completes — run-to-completion (TASK-172, the user's decision). For an action or a state-changed subscriber that
    /// wants to advance the instance: it returns at once, so nothing waits on a transition still in progress. The queued
    /// triggers run in order, inside the same <see cref="FireAsync{TData}"/> call, and their results are its
    /// <see cref="TransitionResult.FollowUps"/>; if the running transition fails or is cancelled they are discarded.
    /// Throws <see cref="InvalidOperationException"/> when no transition is running on the instance in this flow — outside
    /// one, call <see cref="FireAsync{TData}"/>.
    /// </summary>
    void Raise<TData>(IWorkflowDefinition<TData> definition, IWorkflowInstance<TData> instance, string trigger);
    // FireAsync's follow-ups (TASK-172, the user's decision): once the caller's own transition has committed, nothing after
    // it throws — a follow-up that fails, or a cancellation that stops the remaining ones, is reported in
    // TransitionResult.FollowUps, which a caller relying on its token should read. State-changed subscribers are
    // synchronous; one must not be an async lambda that fires the instance (an async-void callback whose refused fire
    // would throw unobserved) — it raises instead.

    /// <summary>
    /// The state-changed subscribers' failures, by exception type, last one kept: a subscriber that throws cannot fault a
    /// committed transition, so its exception is recorded here rather than thrown (rulebook #25) — on the interface, so a
    /// host that resolved the engine from a container can read it (rulebook #23).
    /// </summary>
    IReadOnlyDictionary<string, Exception> StateChangedSubscriberFailures { get; }

    IReadOnlyList<string> GetPermittedTriggers<TData>(
        IWorkflowDefinition<TData> definition,
        IWorkflowInstance<TData> instance);
}
