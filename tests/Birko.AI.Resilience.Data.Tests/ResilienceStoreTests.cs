using Birko.AI.Resilience.Data.Models;
using Birko.AI.Resilience.Data.Stores;
using Birko.AI.Resilience.Services;
using Birko.AI.Resilience.Stores;
using Birko.Data.InMemory.Stores;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Birko.AI.Resilience.Data.Tests;

/// <summary>
/// TASK-530 — the store-backed <see cref="ICircuitBreakerStore"/> and <see cref="IUsageRepository"/>, run against the
/// real <see cref="ProviderCircuitBreaker"/> and against each backend below. Both used to say "implement per platform",
/// and nothing did: DraCode's breaker ran with no store, so an open circuit closed on every restart.
/// </summary>
public abstract class ResilienceStoreTests
{
    protected abstract IAsyncBulkStore<CircuitBreakerStateModel> BreakerStore();
    protected abstract IAsyncBulkStore<UsageRecordModel> UsageStore();

    private static readonly DateTime Day = new(2026, 10, 17, 0, 0, 0, DateTimeKind.Utc);

    // ── circuit breaker ──

    [Fact]
    public async Task An_open_circuit_is_still_open_in_a_new_breaker_over_the_same_store()
    {
        var store = new StoreCircuitBreakerStore(BreakerStore());
        var first = new ProviderCircuitBreaker(failureThreshold: 2, store: store);
        first.RecordFailure("OpenAI");
        first.RecordFailure("OpenAI");
        first.RecordFailure("claude");
        await first.FlushPersistenceAsync();

        var second = new ProviderCircuitBreaker(failureThreshold: 2, store: store);
        await second.LoadPersistedStateAsync();

        second.GetState("openai").Should().Be(ProviderCircuitBreaker.CircuitState.Open);
        second.CanRetry("openai").Should().BeFalse();
        second.GetAllStates()["claude"].Failures.Should().Be(1);
        second.GetState("claude").Should().Be(ProviderCircuitBreaker.CircuitState.Closed);
    }

    [Fact]
    public async Task Saving_a_provider_again_replaces_its_state_instead_of_adding_a_row()
    {
        var raw = BreakerStore();
        var store = new StoreCircuitBreakerStore(raw);
        var breaker = new ProviderCircuitBreaker(failureThreshold: 5, store: store);
        for (var i = 0; i < 4; i++) breaker.RecordFailure("openai");
        breaker.RecordSuccess("openai");
        await breaker.FlushPersistenceAsync();

        var all = await store.LoadAllAsync();
        all.Should().ContainSingle();
        all[0].Provider.Should().Be("openai");
        all[0].ConsecutiveFailures.Should().Be(0);
        all[0].State.Should().Be((int)ProviderCircuitBreaker.CircuitState.Closed);
    }

    [Fact]
    public async Task A_reset_is_persisted_so_a_reloaded_breaker_does_not_reopen_it()
    {
        var store = new StoreCircuitBreakerStore(BreakerStore());
        var first = new ProviderCircuitBreaker(failureThreshold: 1, store: store);
        first.RecordFailure("openai");
        first.RecordFailure("gemini");
        first.Reset("openai");
        first.ResetAll();
        await first.FlushPersistenceAsync();

        var second = new ProviderCircuitBreaker(failureThreshold: 1, store: store);
        await second.LoadPersistedStateAsync();

        second.GetState("openai").Should().Be(ProviderCircuitBreaker.CircuitState.Closed);
        second.GetState("gemini").Should().Be(ProviderCircuitBreaker.CircuitState.Closed);
        second.CanRetry("gemini").Should().BeTrue();
    }

    [Fact]
    public async Task A_state_without_a_provider_is_refused()
    {
        var store = new StoreCircuitBreakerStore(BreakerStore());
        var act = () => store.SaveAsync(new CircuitBreakerState { Provider = " " });
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ── usage ──

    [Fact]
    public async Task Task_spend_sums_one_task_of_one_project()
    {
        // TASK-1078 (DraCode TASK-027): records of two tasks of p1, the same task id in another project, and p1 usage
        // with no task.
        var repo = new StoreUsageRepository(UsageStore());
        async Task Record(string? project, string? task, double cost) => await repo.RecordUsageAsync(new UsageRecordEntity
        {
            Provider = "claude", Model = "m", ProjectId = project, TaskId = task, EstimatedCostUsd = cost, RecordedAt = Day,
        });
        await Record("p1", "t1", 1.25);
        await Record("p1", "t1", 0.50);
        await Record("p1", "t2", 2.00);
        await Record("p2", "t1", 4.00);
        await Record("p1", null, 8.00);

        (await repo.GetTaskSpendAsync("p1", "t1")).Should().Be(1.75);
        (await repo.GetTaskSpendAsync("p1", "t2")).Should().Be(2.00);
        (await repo.GetTaskSpendAsync("p2", "t1")).Should().Be(4.00, "the same task id in another project is another task");
        (await repo.GetTaskSpendAsync("p1", "t3")).Should().Be(0);
        (await repo.GetProjectSpendAsync("p1")).Should().Be(11.75, "project spend still counts every task and none");
    }

    private async Task<StoreUsageRepository> Seeded()
    {
        var repo = new StoreUsageRepository(UsageStore());
        await repo.RecordUsageAsync(Usage("openai", 0.25, 100, Day.AddHours(1), "p1"));
        await repo.RecordUsageAsync(Usage("openai", 0.50, 200, Day.AddHours(2), "p2"));
        await repo.RecordUsageAsync(Usage("claude", 1.00, 300, Day.AddHours(3), "p1"));
        await repo.RecordUsageAsync(Usage("claude", 8.00, 400, Day.AddDays(1), "p1"));   // the next day: outside
        await repo.RecordUsageAsync(Usage("openai", 16.00, 500, Day.AddTicks(-1), null)); // the day before: outside
        return repo;
    }

    private static UsageRecordEntity Usage(string provider, double cost, int tokens, DateTime at, string? project) => new()
    {
        Provider = provider,
        Model = "m",
        PromptTokens = tokens / 2,
        CompletionTokens = tokens - tokens / 2,
        TotalTokens = tokens,
        EstimatedCostUsd = cost,
        ProjectId = project,
        RecordedAt = at,
        CreatedAt = at,
        UpdatedAt = at,
    };

    [Fact]
    public async Task Total_spend_counts_the_half_open_window_only()
    {
        var repo = await Seeded();
        (await repo.GetTotalSpendAsync(Day, Day.AddDays(1))).Should().Be(1.75);
    }

    [Fact]
    public async Task Total_spend_for_one_provider_counts_that_provider_only()
    {
        var repo = await Seeded();
        (await repo.GetTotalSpendAsync(Day, Day.AddDays(1), "openai")).Should().Be(0.75);
        (await repo.GetTotalSpendAsync(Day, Day.AddDays(1), "claude")).Should().Be(1.00);
        (await repo.GetTotalSpendAsync(Day, Day.AddDays(1), "gemini")).Should().Be(0);
    }

    [Fact]
    public async Task An_empty_window_spends_nothing()
    {
        var repo = new StoreUsageRepository(UsageStore());
        (await repo.GetTotalSpendAsync(Day, Day.AddDays(1))).Should().Be(0);
        (await repo.GetProjectSpendAsync("p1")).Should().Be(0);
        (await repo.GetUsageByProviderAsync(Day, Day.AddDays(1))).Should().BeEmpty();
        (await repo.GetUsageByProjectAsync("p1", Day, Day.AddDays(1))).Should().BeNull();
    }

    [Fact]
    public async Task Usage_by_provider_groups_requests_tokens_and_cost()
    {
        var repo = await Seeded();
        var summary = await repo.GetUsageByProviderAsync(Day, Day.AddDays(1));

        summary.Should().BeEquivalentTo(new[]
        {
            new ProviderUsageSummary { Provider = "claude", TotalRequests = 1, TotalTokens = 300, TotalCostUsd = 1.00 },
            new ProviderUsageSummary { Provider = "openai", TotalRequests = 2, TotalTokens = 300, TotalCostUsd = 0.75 },
        }, o => o.WithStrictOrdering());
    }

    [Fact]
    public async Task Project_spend_is_all_time_and_project_usage_is_windowed()
    {
        var repo = await Seeded();
        (await repo.GetProjectSpendAsync("p1")).Should().Be(9.25);

        var p1 = await repo.GetUsageByProjectAsync("p1", Day, Day.AddDays(1));
        p1.Should().BeEquivalentTo(new ProjectUsageSummary { ProjectId = "p1", TotalRequests = 2, TotalTokens = 400, TotalCostUsd = 1.25 });
    }

    [Fact]
    public async Task The_cost_tracker_enforces_a_daily_budget_from_the_stored_spend()
    {
        var repo = new StoreUsageRepository(UsageStore());
        var config = new Birko.AI.Resilience.Configuration.CostTrackingConfiguration
        {
            Enabled = true,
            Budget = new() { DailyBudgetUsd = 1.0, WarningThresholdPercent = 80 },
        };
        var tracker = new CostTrackingService(config, Microsoft.Extensions.Logging.Abstractions.NullLogger<CostTrackingService>.Instance, repo);
        var now = DateTime.UtcNow;
        await repo.RecordUsageAsync(Usage("openai", 1.5, 10, now, null));

        var status = await tracker.CheckBudgetAsync();

        status.IsWithinBudget.Should().BeFalse();
        status.BudgetType.Should().Be("daily");
        status.CurrentSpend.Should().Be(1.5);
    }

    /// <summary>
    /// TASK-1186 (DraCode TASK-413): token totals past int.MaxValue. Two records of 1,500,000,000 tokens in one month with a
    /// monthly budget: CheckBudgetAsync threw OverflowException ("COALESCE(SUM(TotalTokens), 0) answered 3000000000, which is
    /// out of range") because every total, spend-only ones too, summed the int column, so every tracked model call threw.
    /// </summary>
    [Fact]
    public async Task Token_totals_past_int_max_are_counted_and_the_budget_check_answers()
    {
        var repo = new StoreUsageRepository(UsageStore());
        var now = DateTime.UtcNow;
        await repo.RecordUsageAsync(Usage("openai", 1.0, 1_500_000_000, now, "p1"));
        await repo.RecordUsageAsync(Usage("openai", 1.0, 1_500_000_000, now, "p1"));
        var config = new Birko.AI.Resilience.Configuration.CostTrackingConfiguration
        {
            Enabled = true,
            Budget = new() { MonthlyBudgetUsd = 100.0, WarningThresholdPercent = 80 },
        };
        var tracker = new CostTrackingService(config, Microsoft.Extensions.Logging.Abstractions.NullLogger<CostTrackingService>.Instance, repo);

        (await tracker.CheckBudgetAsync()).IsWithinBudget.Should().BeTrue();
        (await repo.GetTotalSpendAsync(now.AddDays(-1), now.AddDays(1))).Should().Be(2.0);
        var byProvider = await repo.GetUsageByProviderAsync(now.AddDays(-1), now.AddDays(1));
        byProvider.Should().ContainSingle().Which.TotalTokens.Should().Be(3_000_000_000L);
        (await repo.GetUsageByProjectAsync("p1", now.AddDays(-1), now.AddDays(1)))!.TotalTokens.Should().Be(3_000_000_000L);
    }

    /// <summary>
    /// TASK-1186: the column is a long while one record (UsageRecordEntity.TotalTokens) stays an int, so a stored row past
    /// int.MaxValue is refused when its project's records are read, never wrapped to a negative count.
    /// </summary>
    [Fact]
    public async Task A_stored_record_past_int_max_is_refused_when_read_not_wrapped()
    {
        var store = UsageStore();
        var now = DateTime.UtcNow;
        await store.CreateAsync(new UsageRecordModel { Provider = "openai", Model = "m", TotalTokens = 3_000_000_000L, ProjectId = "big", RecordedAt = now, CreatedAt = now, UpdatedAt = now });
        var repo = new StoreUsageRepository(store);

        var act = () => repo.GetProjectRecordsAsync("big");

        await act.Should().ThrowAsync<OverflowException>();
    }

    [Fact]
    public void A_store_that_cannot_aggregate_is_refused()
    {
        var act = () => new StoreUsageRepository(NonAggregating.Create());
        act.Should().Throw<ArgumentException>().WithMessage("*does not aggregate*");
    }

    // ── TASK-1047: DraCode's three queries, and instants that read back as UTC ──

    [Fact]
    public async Task Spend_by_project_is_all_time_and_leaves_out_usage_with_no_project()
    {
        var repo = await Seeded();

        var spend = await repo.GetSpendByProjectAsync();

        spend.Should().BeEquivalentTo(new Dictionary<string, double> { ["p1"] = 9.25, ["p2"] = 0.50 },
            "p1 counts its out-of-window day too, and the no-project 16.00 is left out");
    }

    [Fact]
    public async Task Usage_by_provider_and_project_groups_the_window_and_keeps_no_project_as_null()
    {
        var repo = await Seeded();
        await repo.RecordUsageAsync(Usage("claude", 2.00, 50, Day.AddHours(4), null));

        var rows = await repo.GetUsageByProviderAndProjectAsync(Day, Day.AddDays(1));

        rows.Select(r => (r.Provider, r.ProjectId, r.TotalRequests, r.TotalTokens, r.TotalCostUsd)).Should().Equal(
            ("claude", (string?)null, 1, 50, 2.00),
            ("claude", "p1", 1, 300, 1.00),
            ("openai", "p1", 1, 100, 0.25),
            ("openai", "p2", 1, 200, 0.50));
    }

    [Fact]
    public async Task A_projects_records_are_its_own_oldest_first_with_every_field()
    {
        var repo = await Seeded();

        var records = await repo.GetProjectRecordsAsync("p1");

        records.Select(r => r.EstimatedCostUsd).Should().Equal(0.25, 1.00, 8.00);
        records.Should().OnlyContain(r => r.ProjectId == "p1");
        records[0].Provider.Should().Be("openai");
        records[0].TotalTokens.Should().Be(100);
        records[0].RecordedAt.Should().Be(Day.AddHours(1));
        (await repo.GetProjectRecordsAsync("nobody")).Should().BeEmpty();
    }

    [Fact]
    public async Task Usage_times_read_back_as_utc_instants()
    {
        var repo = await Seeded();

        var records = await repo.GetProjectRecordsAsync("p2");

        records.Should().ContainSingle();
        records[0].RecordedAt.Kind.Should().Be(DateTimeKind.Utc, "RecordedAt is [UtcField]; on SQL it read back Unspecified before");
        records[0].CreatedAt.Kind.Should().Be(DateTimeKind.Utc, "the model is [UtcTimestamps]");
        records[0].UpdatedAt.Kind.Should().Be(DateTimeKind.Utc);
        records[0].RecordedAt.Should().Be(Day.AddHours(2));
    }

    [Fact]
    public async Task Circuit_breaker_times_read_back_as_utc_instants()
    {
        var store = new StoreCircuitBreakerStore(BreakerStore());
        var opened = new DateTime(2026, 10, 17, 9, 0, 0, DateTimeKind.Utc);
        await store.SaveAsync(new CircuitBreakerState
        {
            Provider = "claude", State = 1, ConsecutiveFailures = 3,
            OpenedAt = opened, LastFailureAt = opened.AddMinutes(1), UpdatedAt = opened.AddMinutes(2),
        });

        var state = (await new StoreCircuitBreakerStore(BreakerStore()).LoadAllAsync()).Single();

        state.OpenedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
        state.LastFailureAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
        state.UpdatedAt.Kind.Should().Be(DateTimeKind.Utc);
        state.OpenedAt.Should().Be(opened);
    }

    /// <summary>An implementation written before TASK-1047: the new queries refuse rather than answer empty.</summary>
    private sealed class OlderUsageRepository : IUsageRepository
    {
        public Task RecordUsageAsync(UsageRecordEntity entity, CancellationToken ct = default) => Task.CompletedTask;
        public Task<double> GetTotalSpendAsync(DateTime from, DateTime to, string? provider = null, CancellationToken ct = default) => Task.FromResult(0d);
        public Task<double> GetProjectSpendAsync(string projectId, CancellationToken ct = default) => Task.FromResult(0d);
        public Task<List<ProviderUsageSummary>> GetUsageByProviderAsync(DateTime from, DateTime to, CancellationToken ct = default) => Task.FromResult(new List<ProviderUsageSummary>());
        public Task<ProjectUsageSummary?> GetUsageByProjectAsync(string projectId, DateTime from, DateTime to, CancellationToken ct = default) => Task.FromResult<ProjectUsageSummary?>(null);
    }

    [Fact]
    public async Task An_older_implementation_refuses_the_new_queries()
    {
        IUsageRepository older = new OlderUsageRepository();

        await FluentActions.Awaiting(() => older.GetSpendByProjectAsync()).Should().ThrowAsync<NotSupportedException>()
            .WithMessage("*OlderUsageRepository does not implement IUsageRepository.GetSpendByProjectAsync*");
        await FluentActions.Awaiting(() => older.GetUsageByProviderAndProjectAsync(Day, Day)).Should().ThrowAsync<NotSupportedException>();
        await FluentActions.Awaiting(() => older.GetProjectRecordsAsync("p")).Should().ThrowAsync<NotSupportedException>();
    }

    [Fact]
    public void Null_arguments_are_refused()
    {
        ((Action)(() => new StoreUsageRepository(null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new StoreCircuitBreakerStore(null!))).Should().Throw<ArgumentNullException>();
    }

    /// <summary>A bulk store and nothing else: a proxy implementing only <see cref="IAsyncBulkStore{T}"/>.</summary>
    public class NonAggregating : System.Reflection.DispatchProxy
    {
        public static IAsyncBulkStore<UsageRecordModel> Create() => Create<IAsyncBulkStore<UsageRecordModel>, NonAggregating>();
        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException();
    }
}

public sealed class InMemoryResilienceStoreTests : ResilienceStoreTests
{
    protected override IAsyncBulkStore<CircuitBreakerStateModel> BreakerStore() => _breakers;
    protected override IAsyncBulkStore<UsageRecordModel> UsageStore() => _usage;

    private readonly AsyncInMemoryStore<CircuitBreakerStateModel> _breakers = new();
    private readonly AsyncInMemoryStore<UsageRecordModel> _usage = new();
}

public sealed class SqLiteResilienceStoreTests : ResilienceStoreTests, IDisposable
{
    private readonly string _dir;
    private readonly SqLiteSettings _settings;

    public SqLiteResilienceStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "birko_resilience_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _settings = new SqLiteSettings(_dir, "resilience.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }

    // A new store object each call over the same file: a second process, as far as the store can tell.
    protected override IAsyncBulkStore<CircuitBreakerStateModel> BreakerStore() => Sql<CircuitBreakerStateModel>();
    protected override IAsyncBulkStore<UsageRecordModel> UsageStore() => Sql<UsageRecordModel>();

    private AsyncSQLiteStore<T> Sql<T>() where T : Birko.Data.Models.AbstractModel
    {
        var store = new AsyncSQLiteStore<T>();
        store.SetSettings(_settings);
        return store;
    }

    /// <summary>The usage table as the model before TASK-1186 created it: TotalTokens an int.</summary>
    [System.ComponentModel.DataAnnotations.Schema.Table("AiUsageRecords")]
    public class LegacyUsageRecordModel : Birko.Data.Models.AbstractModel
    {
        public string Provider { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int PromptTokens { get; set; }
        public int CompletionTokens { get; set; }
        public int TotalTokens { get; set; }
        public double EstimatedCostUsd { get; set; }
        public string? ProjectId { get; set; }
        public string? TaskId { get; set; }
        public string? AgentType { get; set; }
        public string? CallerContext { get; set; }
        [Birko.Data.Models.UtcField] public DateTime RecordedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>
    /// TASK-1186: an AiUsageRecords table created by the old model (an int TotalTokens) keeps working under the new one with
    /// no migration on SQLite, DraCode's backend: rows written before are read, totals past int.MaxValue answer, and new rows
    /// are written. SQLite stores both as INTEGER, 64-bit. (Measured: PostgreSQL and MySQL widen SUM over an int column;
    /// SQL Server does not, so an existing SQL Server table needs ALTER COLUMN TotalTokens BIGINT.)
    /// </summary>
    [Fact]
    public async Task A_table_created_by_the_old_model_keeps_working_with_no_migration()
    {
        var now = DateTime.UtcNow;
        var legacy = Sql<LegacyUsageRecordModel>();
        await legacy.CreateAsync(new LegacyUsageRecordModel { Provider = "openai", Model = "m", TotalTokens = 1_500_000_000, EstimatedCostUsd = 1.0, ProjectId = "p1", RecordedAt = now, CreatedAt = now, UpdatedAt = now });

        var repo = new StoreUsageRepository(Sql<UsageRecordModel>());
        await repo.RecordUsageAsync(new UsageRecordEntity { Provider = "openai", Model = "m", TotalTokens = 1_500_000_000, EstimatedCostUsd = 1.0, ProjectId = "p1", RecordedAt = now, CreatedAt = now, UpdatedAt = now });

        (await repo.GetUsageByProjectAsync("p1", now.AddDays(-1), now.AddDays(1)))!.TotalTokens.Should().Be(3_000_000_000L);
        (await repo.GetTotalSpendAsync(now.AddDays(-1), now.AddDays(1))).Should().Be(2.0);
    }
}
