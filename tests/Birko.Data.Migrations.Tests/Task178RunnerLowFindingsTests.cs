using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using Birko.Data.Migrations; using Birko.Data.Migrations.Context;
namespace Birko.Data.Migrations.Tests;
/// <summary>TASK-178: SH-L178, L179 on the shared runner.</summary>
public class Task178RunnerLowFindingsTests
{
    private sealed class SlowStore : IMigrationStore
    {
        public int Inits;
        public void Initialize() { Interlocked.Increment(ref Inits); Thread.Sleep(50); }
        public async Task InitializeAsync(CancellationToken cancellationToken = default) { Interlocked.Increment(ref Inits); await Task.Delay(50, cancellationToken); }
        public ISet<long> GetAppliedVersions() => new HashSet<long>();
        public Task<ISet<long>> GetAppliedVersionsAsync(CancellationToken cancellationToken = default) => Task.FromResult<ISet<long>>(new HashSet<long>());
        public void RecordMigration(IMigration migration) { }
        public Task RecordMigrationAsync(IMigration migration, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void RemoveMigration(IMigration migration) { }
        public Task RemoveMigrationAsync(IMigration migration, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public long GetCurrentVersion() => 0;
        public Task<long> GetCurrentVersionAsync(CancellationToken cancellationToken = default) => Task.FromResult(0L);
    }
    private sealed class Mig : IMigration
    {
        public long Version { get; init; }
        public string Name => $"M{Version}"; public string Description => Name; public DateTime CreatedAt => new(2026, 1, 1);
        public void Up(IMigrationContext context) { } public void Down(IMigrationContext context) { }
    }
    private sealed class Runner : AbstractMigrationRunner
    {
        public Runner(IMigrationStore store) : base(store) { }
        protected override MigrationResult ExecuteMigrations(long from, long to, MigrationDirection direction)
            => MigrationResult.Successful(from, to, direction, Array.Empty<ExecutedMigration>());
    }

    [Fact] // SH-L178
    public async Task Concurrent_initializations_initialize_the_store_once()
    {
        var store = new SlowStore();
        var runner = new Runner(store);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => runner.InitializeAsync())));
        runner.Initialize();
        store.Inits.Should().Be(1);
    }

    [Fact] // SH-L179
    public void A_refused_batch_leaves_the_registrations_as_they_were()
    {
        var runner = new Runner(new SlowStore());
        runner.RegisterMigrations(new Mig { Version = 5 });
        ((Action)(() => runner.RegisterMigrations(new Mig { Version = 7 }, new Mig { Version = 3 }, new Mig { Version = 5 })))
            .Should().Throw<InvalidOperationException>().WithMessage("*version 5*");
        ((Action)(() => runner.RegisterMigrations(new Mig { Version = 8 }, new Mig { Version = 8 }))).Should().Throw<InvalidOperationException>();
        runner.Migrations.Select(m => m.Version).Should().Equal(5L);
    }
}
