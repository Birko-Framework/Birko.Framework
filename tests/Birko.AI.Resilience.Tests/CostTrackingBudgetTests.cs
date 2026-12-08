using Birko.AI.Resilience.Configuration;
using Birko.AI.Resilience.Services;
using Birko.AI.Resilience.Stores;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Birko.AI.Resilience.Tests;

/// <summary>
/// Regression for CR-L012: RecordUsageAsync guards with "if (!_config.Enabled) return;" but
/// CheckBudgetAsync had no such guard, so budget enforcement kept running (and could report
/// "budget exceeded") even when cost tracking was disabled. CheckBudgetAsync must now short-circuit
/// to a within-budget status when Enabled is false, regardless of recorded spend.
/// </summary>
public class CostTrackingBudgetTests
{
    private sealed class OverBudgetRepository : IUsageRepository
    {
        public Task RecordUsageAsync(UsageRecordEntity entity, CancellationToken ct = default) => Task.CompletedTask;
        // Report spend far above any budget so the guard is the only thing that can keep us within budget.
        public Task<double> GetTotalSpendAsync(DateTime from, DateTime to, string? provider = null, CancellationToken ct = default) => Task.FromResult(1_000_000d);
        public Task<double> GetProjectSpendAsync(string projectId, CancellationToken ct = default) => Task.FromResult(1_000_000d);
        public Task<List<ProviderUsageSummary>> GetUsageByProviderAsync(DateTime from, DateTime to, CancellationToken ct = default) => Task.FromResult(new List<ProviderUsageSummary>());
        public Task<ProjectUsageSummary?> GetUsageByProjectAsync(string projectId, DateTime from, DateTime to, CancellationToken ct = default) => Task.FromResult<ProjectUsageSummary?>(null);
    }

    private static CostTrackingConfiguration Config(bool enabled) => new()
    {
        Enabled = enabled,
        Budget = new BudgetConfiguration { DailyBudgetUsd = 1 }
    };

    [Fact]
    public async Task CheckBudgetAsync_Disabled_ReturnsWithinBudget_EvenWhenSpendExceedsLimit()
    {
        var svc = new CostTrackingService(Config(enabled: false), NullLogger<CostTrackingService>.Instance, new OverBudgetRepository());

        var status = await svc.CheckBudgetAsync();

        status.IsWithinBudget.Should().BeTrue();
        status.IsWarning.Should().BeFalse();
        status.BudgetType.Should().Be("none");
    }

    [Fact]
    public async Task CheckBudgetAsync_Enabled_StillEnforcesBudget()
    {
        var svc = new CostTrackingService(Config(enabled: true), NullLogger<CostTrackingService>.Instance, new OverBudgetRepository());

        var status = await svc.CheckBudgetAsync();

        // With tracking enabled and spend over the daily limit, enforcement still fires.
        status.IsWithinBudget.Should().BeFalse();
        status.BudgetType.Should().Be("daily");
    }

    // TASK-1078: the per-task spend and the per-task budget.

    private sealed class TaskSpendRepository : IUsageRepository
    {
        public Task RecordUsageAsync(UsageRecordEntity entity, CancellationToken ct = default) => Task.CompletedTask;
        public Task<double> GetTotalSpendAsync(DateTime from, DateTime to, string? provider = null, CancellationToken ct = default) => Task.FromResult(0d);
        public Task<double> GetProjectSpendAsync(string projectId, CancellationToken ct = default) => Task.FromResult(0d);
        public Task<List<ProviderUsageSummary>> GetUsageByProviderAsync(DateTime from, DateTime to, CancellationToken ct = default) => Task.FromResult(new List<ProviderUsageSummary>());
        public Task<ProjectUsageSummary?> GetUsageByProjectAsync(string projectId, DateTime from, DateTime to, CancellationToken ct = default) => Task.FromResult<ProjectUsageSummary?>(null);
        public Task<double> GetTaskSpendAsync(string projectId, string taskId, CancellationToken ct = default)
            => Task.FromResult(projectId == "p1" && taskId == "t1" ? 3.5 : 0d);
    }

    [Fact]
    public async Task GetTaskSpendAsync_returns_the_repositorys_sum_when_tracking_is_on()
    {
        var svc = new CostTrackingService(Config(enabled: true), NullLogger<CostTrackingService>.Instance, new TaskSpendRepository());

        (await svc.GetTaskSpendAsync("p1", "t1")).Should().Be(3.5);
    }

    [Fact]
    public async Task GetTaskSpendAsync_is_zero_when_tracking_is_off_or_there_is_no_repository()
    {
        var off = new CostTrackingService(Config(enabled: false), NullLogger<CostTrackingService>.Instance, new TaskSpendRepository());
        var none = new CostTrackingService(Config(enabled: true), NullLogger<CostTrackingService>.Instance, null);

        (await off.GetTaskSpendAsync("p1", "t1")).Should().Be(0);
        (await none.GetTaskSpendAsync("p1", "t1")).Should().Be(0);
    }

    [Fact]
    public async Task CheckBudgetAsync_does_not_enforce_the_task_budget()
    {
        // TaskBudgetUsd is information for the host (the user's decision): with every other budget off and spend far above
        // the task budget, the check still reports nothing.
        var config = new CostTrackingConfiguration { Enabled = true, Budget = new BudgetConfiguration { TaskBudgetUsd = 1 } };
        var svc = new CostTrackingService(config, NullLogger<CostTrackingService>.Instance, new OverBudgetRepository());

        var status = await svc.CheckBudgetAsync("p1");

        status.IsWithinBudget.Should().BeTrue();
        status.IsWarning.Should().BeFalse();
        status.BudgetType.Should().Be("none");
    }
}
