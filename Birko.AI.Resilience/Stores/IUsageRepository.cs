namespace Birko.AI.Resilience.Stores
{
    /// <summary>
    /// Abstraction for persisting LLM usage records. <c>Birko.AI.Resilience.Data</c> implements it over any
    /// <c>IAsyncBulkStore</c> that aggregates (TASK-530).
    /// </summary>
    /// <remarks>Time windows are half-open: <c>from</c> is included, <c>to</c> is not.</remarks>
    public interface IUsageRepository
    {
        Task RecordUsageAsync(UsageRecordEntity entity, CancellationToken ct = default);

        /// <summary>Total estimated cost in the window; for one provider only when <paramref name="provider"/> is given.</summary>
        Task<double> GetTotalSpendAsync(DateTime from, DateTime to, string? provider = null, CancellationToken ct = default);
        Task<double> GetProjectSpendAsync(string projectId, CancellationToken ct = default);
        Task<List<ProviderUsageSummary>> GetUsageByProviderAsync(DateTime from, DateTime to, CancellationToken ct = default);
        Task<ProjectUsageSummary?> GetUsageByProjectAsync(string projectId, DateTime from, DateTime to, CancellationToken ct = default);

        // TASK-1047, for DraCode (its TASK-128). The default bodies refuse, so an existing implementation keeps compiling and
        // says it cannot answer rather than answering empty.

        /// <summary>Each project's total estimated cost over all time; usage with no project is left out.</summary>
        Task<Dictionary<string, double>> GetSpendByProjectAsync(CancellationToken ct = default)
            => Task.FromException<Dictionary<string, double>>(NotImplemented(nameof(GetSpendByProjectAsync)));

        /// <summary>The usage in the window, totalled per provider and project (<c>ProjectId</c> null for usage with no project).</summary>
        Task<List<ProviderProjectUsageSummary>> GetUsageByProviderAndProjectAsync(DateTime from, DateTime to, CancellationToken ct = default)
            => Task.FromException<List<ProviderProjectUsageSummary>>(NotImplemented(nameof(GetUsageByProviderAndProjectAsync)));

        /// <summary>
        /// The total estimated cost of one task of one project over all time (TASK-1078, for DraCode's TASK-027): usage
        /// recorded with that <c>ProjectId</c> and <c>TaskId</c>, as a database aggregate like <see cref="GetProjectSpendAsync"/>.
        /// </summary>
        Task<double> GetTaskSpendAsync(string projectId, string taskId, CancellationToken ct = default)
            => Task.FromException<double>(NotImplemented(nameof(GetTaskSpendAsync)));

        /// <summary>One project's usage records over all time, oldest first.</summary>
        Task<List<UsageRecordEntity>> GetProjectRecordsAsync(string projectId, CancellationToken ct = default)
            => Task.FromException<List<UsageRecordEntity>>(NotImplemented(nameof(GetProjectRecordsAsync)));

        private NotSupportedException NotImplemented(string method)
            => new($"{GetType().Name} does not implement IUsageRepository.{method}.");
    }

    public class UsageRecordEntity
    {
        public string Provider { get; set; } = "";
        public string Model { get; set; } = "";
        public int PromptTokens { get; set; }
        public int CompletionTokens { get; set; }
        public int TotalTokens { get; set; }
        public double EstimatedCostUsd { get; set; }
        public string? ProjectId { get; set; }
        public string? TaskId { get; set; }
        public string? AgentType { get; set; }
        public string? CallerContext { get; set; }
        public DateTime RecordedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class ProviderUsageSummary
    {
        public string Provider { get; set; } = "";
        public int TotalRequests { get; set; }
        public long TotalTokens { get; set; } // TASK-1186: a total may pass int.MaxValue
        public double TotalCostUsd { get; set; }
    }

    /// <summary>One provider's usage for one project in a window (TASK-1047); <see cref="ProjectId"/> is null for usage with no project.</summary>
    public class ProviderProjectUsageSummary
    {
        public string Provider { get; set; } = "";
        public string? ProjectId { get; set; }
        public int TotalRequests { get; set; }
        public long TotalTokens { get; set; } // TASK-1186: a total may pass int.MaxValue
        public double TotalCostUsd { get; set; }
    }

    public class ProjectUsageSummary
    {
        public string ProjectId { get; set; } = "";
        public int TotalRequests { get; set; }
        public long TotalTokens { get; set; } // TASK-1186: a total may pass int.MaxValue
        public double TotalCostUsd { get; set; }
    }
}
