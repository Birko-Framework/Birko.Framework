namespace Birko.Workflow.Execution;

public class WorkflowException : Exception
{
    public string WorkflowName { get; }
    public Guid InstanceGuid { get; }

    public WorkflowException(string workflowName, Guid instanceId, string message)
        : base(message)
    {
        WorkflowName = workflowName;
        InstanceGuid = instanceId;
    }

    public WorkflowException(string workflowName, Guid instanceId, string message, Exception innerException)
        : base(message, innerException)
    {
        WorkflowName = workflowName;
        InstanceGuid = instanceId;
    }
}

public sealed class WorkflowCompletedException : WorkflowException
{
    public WorkflowCompletedException(string workflowName, Guid instanceId)
        : base(workflowName, instanceId, $"Workflow '{workflowName}' instance '{instanceId}' is already completed and cannot accept new triggers.")
    {
    }
}

public sealed class WorkflowFaultedException : WorkflowException
{
    public WorkflowFaultedException(string workflowName, Guid instanceId)
        : base(workflowName, instanceId, $"Workflow '{workflowName}' instance '{instanceId}' is faulted and cannot accept new triggers.")
    {
    }
}

public sealed class WorkflowActionException : WorkflowException
{
    public string State { get; }
    public string Trigger { get; }

    public WorkflowActionException(string workflowName, Guid instanceId, string state, string trigger, Exception innerException)
        : base(workflowName, instanceId, $"Action failed during transition '{trigger}' in state '{state}' of workflow '{workflowName}'.", innerException)
    {
        State = state;
        Trigger = trigger;
    }
}

/// <summary>
/// SH-H057: a save was aimed at an instance row that belongs to a different workflow.
/// </summary>
/// <remarks>
/// Raised by <see cref="Birko.Workflow.Core.WorkflowInstanceOwnership.RequireSameWorkflow"/> before
/// the update branch of any backend's <c>SaveAsync</c> can relabel and overwrite the foreign row.
/// The message names both doors a caller actually has, because a guard that only says "no" gets
/// reached around: delete the instance and save it afresh under the new name, or relabel the row
/// directly through the backend store's own <c>Store</c> property, which every implementation exposes.
/// </remarks>
/// <summary>
/// TASK-179, SH-L367: a guard threw while a trigger was evaluated. Nothing ran and the instance is as it was (a guard is a
/// question, so its failure does not fault the instance); the guard's exception is the inner one. It escaped raw, with no
/// workflow, instance, state or trigger, while an action's failure one step later was named.
/// </summary>
public sealed class WorkflowGuardException : WorkflowException
{
    public string State { get; }
    public string Trigger { get; }

    public WorkflowGuardException(string workflowName, Guid instanceId, string state, string trigger, Exception innerException)
        : base(workflowName, instanceId, $"A guard failed while evaluating trigger '{trigger}' in state '{state}' of workflow '{workflowName}'.", innerException)
    {
        State = state;
        Trigger = trigger;
    }
}

public sealed class WorkflowInstanceOwnershipException : WorkflowException
{
    /// <summary>The <c>WorkflowName</c> found on the stored row.</summary>
    public string? PersistedWorkflowName { get; }

    public WorkflowInstanceOwnershipException(string workflowName, string? persistedWorkflowName, Guid instanceId)
        : base(workflowName, instanceId,
            $"Workflow instance '{instanceId}' belongs to workflow '{persistedWorkflowName}', not '{workflowName}', "
            + "so saving it here would overwrite another workflow's data. All backends share one "
            + "table/collection across workflows, so an instance id identifies a row, not a workflow. "
            + "To move an instance deliberately, delete it and save it afresh under the new name, or "
            + "relabel the stored row through the backend store's own Store property.")
    {
        PersistedWorkflowName = persistedWorkflowName;
    }
}

/// <summary>
/// A fire waited longer than <see cref="WorkflowEngine.LockWaitTimeout"/> for the instance's turn (TASK-172). The usual
/// cause is a deadlock the per-instance lock makes possible between flows the transition did not start: two independent
/// callers whose actions each await a fire of the other's instance, or an action awaiting a fire of its own instance from
/// a thread started before it (a bus consumer). A cycle through work the transition itself started (its actions'
/// fires) is refused at once instead, as a fire from inside the transition.
/// Nothing was changed on the instance.
/// </summary>
public sealed class WorkflowLockTimeoutException : WorkflowException
{
    public TimeSpan Timeout { get; }

    public WorkflowLockTimeoutException(string workflowName, Guid instanceId, TimeSpan timeout)
        : base(workflowName, instanceId,
            $"Waited {timeout} for workflow instance {instanceId} of '{workflowName}' to finish its running transition. "
            + "This is usually a deadlock: an action awaiting a fire that waits for that action's own transition. "
            + "Use Raise for the action's own instance, and start a fire of another instance without awaiting it, or fire it "
            + "after FireAsync returns.")
    {
        Timeout = timeout;
    }
}

/// <summary>
/// A save of a workflow instance was refused because the stored instance changed after this copy was loaded (TASK-1093):
/// another request loaded the same instance, fired and saved first. Nothing was written. The caller either reports it
/// (an HTTP 409: "changed by someone else, reload") or reloads the instance, fires the trigger again and saves — the
/// guards then run against the current state, so a trigger the other save made invalid fails as an invalid transition.
/// A rerun runs the trigger's actions again: keep side effects safe to repeat, or record them in an outbox.
/// </summary>
public sealed class WorkflowConcurrencyException : WorkflowException
{
    /// <summary>The version this copy was loaded or last saved with.</summary>
    public long ExpectedVersion { get; }

    /// <summary>
    /// The version stored now; <c>null</c> when the instance was deleted since this copy was loaded, or when a lost race to
    /// create it could not read the winner back (a PostgreSQL transaction the refusal aborted).
    /// </summary>
    public long? StoredVersion { get; }

    public WorkflowConcurrencyException(string workflowName, Guid instanceId, long expectedVersion, long? storedVersion,
        Exception? innerException = null)
        : base(workflowName, instanceId,
            $"Workflow instance {instanceId} of '{workflowName}' was "
            + (storedVersion == null ? (innerException == null ? "deleted" : "created by someone else")
                : $"saved by someone else (stored version {storedVersion})")
            + $" after this copy was loaded at version {expectedVersion}, so saving it would overwrite that change. "
            + "Nothing was written. Reload the instance and fire the trigger again, or report a conflict to the caller.",
            innerException!)
    {
        ExpectedVersion = expectedVersion;
        StoredVersion = storedVersion;
    }
}
