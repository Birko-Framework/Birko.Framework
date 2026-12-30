using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Birko.Data.Models;
using Birko.Serialization;
using Birko.Serialization.Json;
using Birko.Workflow.Core;
using Birko.Workflow.Execution;

namespace Birko.Workflow.Stores.Models;

/// <summary>
/// The stored form of a <see cref="WorkflowInstance{TData}"/>, the same on every backend (TASK-1032): the payload and the
/// history as JSON text, beside the fields the lookups filter on.
/// </summary>
/// <remarks>
/// The table and column names are those of the deleted <c>Birko.Workflow.SQL</c> model (<c>__WorkflowInstances</c>), so a
/// table that package wrote is read as is. The attributes are <c>System.ComponentModel.DataAnnotations</c> ones, which the
/// SQL mapper reads too and the document stores name their collection by (TASK-1024), so this project depends on no
/// backend. <c>CreatedAt</c> / <c>UpdatedAt</c> are instants (<see cref="UtcTimestampsAttribute"/>, TASK-1037).
/// </remarks>
[UtcTimestamps]
[Table("__WorkflowInstances")]
public class WorkflowInstanceModel : AbstractModel
{
    [Key]
    public override Guid? Guid { get; set; }

    public string WorkflowName { get; set; } = string.Empty;

    public string CurrentState { get; set; } = string.Empty;

    public int Status { get; set; }

    public string DataJson { get; set; } = string.Empty;

    public string HistoryJson { get; set; } = "[]";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Bumped by every save; a save is applied only while the row still has the version its instance was loaded with
    /// (TASK-1093). Null on a row written before the field existed, read as 0: a SQL column added later (schema-ensure
    /// never alters an existing table, so the host runs <c>EnsureColumns</c>), a MongoDB document without the field.
    /// </summary>
    public long? Version { get; set; }

    // camelCase, the wire format every deleted backend package shared (STORY-029).
    private static readonly ISerializer DefaultSerializer = new SystemJsonSerializer();

    /// <exception cref="InvalidOperationException">The row has no Guid, or an empty or null payload: it is corrupt.</exception>
    public WorkflowInstance<TData> ToInstance<TData>(ISerializer? serializer = null) where TData : class
    {
        var s = serializer ?? DefaultSerializer;

        // A row with no Guid cannot be restored: minting an id would diverge from the stored one and duplicate the row on
        // the next save (STORY-029, CR-L406).
        if (Guid == null)
        {
            throw new InvalidOperationException(
                $"Workflow instance row has no Guid and cannot be restored (workflow '{WorkflowName}').");
        }

        // An empty payload is invalid JSON, and one that deserializes to null would surface later as a
        // NullReferenceException on instance.Data; both are corrupt rows (CR-L405, CR-L415).
        if (string.IsNullOrWhiteSpace(DataJson))
        {
            throw new InvalidOperationException(
                $"Workflow instance '{Guid}' has empty DataJson and cannot be restored (workflow '{WorkflowName}').");
        }

        var data = s.Deserialize<TData>(DataJson)
                   ?? throw new InvalidOperationException(
                       $"Workflow instance '{Guid}' DataJson deserialized to null and cannot be restored (workflow '{WorkflowName}').");
        // TASK-179, SH-L370: an empty history column (a migration's insert, a NOT NULL DEFAULT '') is no history; it was a
        // JsonException naming nothing.
        var history = string.IsNullOrWhiteSpace(HistoryJson)
            ? new List<StateChangeRecord>()
            : s.Deserialize<List<StateChangeRecord>>(HistoryJson) ?? new List<StateChangeRecord>();
        // SH-L371: a state and a status the engine can act on, or the row is refused by name. A status of 99 restored as an
        // undefined value that accepted triggers, and an empty state matched no transition.
        if (string.IsNullOrWhiteSpace(CurrentState))
        {
            throw new InvalidOperationException(
                $"Workflow instance '{Guid}' has no CurrentState and cannot be restored (workflow '{WorkflowName}').");
        }
        if (!Enum.IsDefined(typeof(WorkflowStatus), Status))
        {
            throw new InvalidOperationException(
                $"Workflow instance '{Guid}' has status {Status}, which is not a WorkflowStatus, and cannot be restored (workflow '{WorkflowName}').");
        }

        return WorkflowInstance<TData>.Restore(Guid.Value, CurrentState, (WorkflowStatus)Status, data, history, Version ?? 0);
    }

    public static WorkflowInstanceModel FromInstance<TData>(string workflowName, WorkflowInstance<TData> instance, ISerializer? serializer = null)
        where TData : class
    {
        var s = serializer ?? DefaultSerializer;
        return new WorkflowInstanceModel
        {
            Guid = instance.InstanceGuid,
            WorkflowName = workflowName,
            CurrentState = instance.CurrentState,
            Status = (int)instance.Status,
            DataJson = s.Serialize(RequireData(workflowName, instance)),
            HistoryJson = s.Serialize(instance.History),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Version = 1,
        };
    }

    public void UpdateFromInstance<TData>(WorkflowInstance<TData> instance, ISerializer? serializer = null) where TData : class
    {
        var s = serializer ?? DefaultSerializer;
        CurrentState = instance.CurrentState;
        Status = (int)instance.Status;
        DataJson = s.Serialize(RequireData(WorkflowName, instance));
        HistoryJson = s.Serialize(instance.History);
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// TASK-179, SH-L385: an instance with no data cannot be saved, and the refusal names it. It surfaced as the
    /// serializer's ArgumentNullException("value"), naming neither the workflow nor the instance.
    /// </summary>
    private static TData RequireData<TData>(string workflowName, WorkflowInstance<TData> instance) where TData : class
        => instance.Data ?? throw new InvalidOperationException(
            $"Workflow instance '{instance.InstanceGuid}' of workflow '{workflowName}' has no Data, so it cannot be saved. Create it with a payload.");
}
