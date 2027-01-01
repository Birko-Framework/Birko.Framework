using System;
using Birko.AI.Resilience.Stores;
using Birko.Data.Models;

namespace Birko.AI.Resilience.Data.Models
{
    /// <summary>One row per LLM call: the persisted <see cref="UsageRecordEntity"/> (TASK-530).</summary>
    [System.ComponentModel.DataAnnotations.Schema.Table("AiUsageRecords")]
    [UtcTimestamps]
    public class UsageRecordModel : AbstractModel
    {
        public string Provider { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int PromptTokens { get; set; }
        public int CompletionTokens { get; set; }
        /// <summary>
        /// A long (TASK-1186): the column every token total sums, and a sum answers in its column's type, so an int column made
        /// any total past int.MaxValue (a busy month, a project's lifetime) refuse, including the spend-only queries that sum it
        /// beside cost. One record still holds an int (<see cref="UsageRecordEntity.TotalTokens"/>).
        /// </summary>
        public long TotalTokens { get; set; }
        public double EstimatedCostUsd { get; set; }
        public string? ProjectId { get; set; }
        public string? TaskId { get; set; }
        public string? AgentType { get; set; }
        public string? CallerContext { get; set; }
        /// <summary>An instant (TASK-1047): stored timezone-aware on SQL and read back as UTC, as the audit times are.</summary>
        [UtcField]
        public DateTime RecordedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public static UsageRecordModel FromEntity(UsageRecordEntity entity) => new()
        {
            Provider = entity.Provider,
            Model = entity.Model,
            PromptTokens = entity.PromptTokens,
            CompletionTokens = entity.CompletionTokens,
            TotalTokens = entity.TotalTokens,
            EstimatedCostUsd = entity.EstimatedCostUsd,
            ProjectId = entity.ProjectId,
            TaskId = entity.TaskId,
            AgentType = entity.AgentType,
            CallerContext = entity.CallerContext,
            RecordedAt = entity.RecordedAt,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
        };

        public UsageRecordEntity ToEntity() => new()
        {
            Provider = Provider,
            Model = Model,
            PromptTokens = PromptTokens,
            CompletionTokens = CompletionTokens,
            TotalTokens = checked((int)TotalTokens), // one record's tokens; refused, never wrapped, if a stored row exceeds an int
            EstimatedCostUsd = EstimatedCostUsd,
            ProjectId = ProjectId,
            TaskId = TaskId,
            AgentType = AgentType,
            CallerContext = CallerContext,
            RecordedAt = RecordedAt,
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt,
        };
    }
}
