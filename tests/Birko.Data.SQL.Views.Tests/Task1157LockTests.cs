using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Configuration;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.Views.Tests;

[Table("T1157Jobs")]
public class T1157Job : AbstractModel
{
    [UniqueField]
    public int Seq { get; set; }
}

/// <summary>
/// TASK-1157 (asked by FinStat, a table used as a work queue; the user's decision: both building blocks, SQL only): a
/// read that locks the rows it returns until the transaction ends, and a lock on a name. Each worker runs in a flow of its
/// own (<see cref="Isolated"/>), so a second worker never joins the first one's transaction.
/// </summary>
public abstract class Task1157LockTestsBase : IDisposable
{
    protected readonly ITestOutputHelper Output;
    protected Task1157LockTestsBase(ITestOutputHelper output) => Output = output;

    protected abstract string? HostVariable { get; }
    protected abstract PasswordSettings Settings();
    protected abstract (IAsyncBulkStore<T1157Job> Store, ISqlLockingReadStore<T1157Job> Locking, AbstractConnector Connector) Store(PasswordSettings settings);
    protected virtual bool HasRowLocks => true;
    protected virtual bool HasTransactionLocks => true;
    protected virtual bool HasSessionLocks => true;
    protected virtual bool HasSharedLocks => true;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private AbstractConnector? _connector;

    private bool Live()
    {
        if (HostVariable == null || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HostVariable))) return true;
        var message = $"SKIPPED: set {HostVariable} to run these live tests; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        Output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
        return false;
    }

    private async Task<(IAsyncBulkStore<T1157Job> Store, ISqlLockingReadStore<T1157Job> Locking, AbstractConnector Connector)> Seeded()
    {
        var s = Store(Settings());
        _connector = s.Connector;
        try { s.Connector.DropTable(new[] { typeof(T1157Job) }); } catch { }
        await s.Store.CreateAsync(Enumerable.Range(1, 10).Select(i => new T1157Job { Seq = i }).ToList());
        return s;
    }

    /// <summary>Runs <paramref name="work"/> in a flow that inherits no ambient transaction.</summary>
    private static Task<T> Isolated<T>(Func<Task<T>> work)
    {
        using (ExecutionContext.SuppressFlow()) return Task.Run(work);
    }

    private static readonly OrderBy<T1157Job> BySeq = OrderBy<T1157Job>.By(x => x.Seq);

    [Fact]
    public async Task A_locking_read_takes_the_first_rows_after_a_key_in_key_order()
    {
        if (!Live()) return;
        var s = await Seeded();
        var read = () => s.Connector.RunInTransactionAsync(async _ => await s.Locking.ReadLockedAsync(x => x.Seq > 3, BySeq, 4));
        if (!HasRowLocks)
        {
            (await read.Should().ThrowAsync<NotSupportedException>()).WithMessage("*no row-locking read*TASK-1157*");
            return;
        }
        (await read()).Select(j => j.Seq).Should().Equal(4, 5, 6, 7);
    }

    [Fact]
    public async Task A_locking_read_outside_a_transaction_is_refused()
    {
        if (!Live()) return;
        var s = await Seeded();
        var read = () => s.Locking.ReadLockedAsync(null, BySeq, 3);
        (await read.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*runs only inside*TASK-1157*");
    }

    [Fact]
    public async Task A_second_worker_skipping_locked_rows_takes_the_next_ones()
    {
        if (!Live() || !HasRowLocks) return;
        var s = await Seeded();
        var locked = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var first = Isolated(() => s.Connector.RunInTransactionAsync(async _ =>
        {
            var rows = await s.Locking.ReadLockedAsync(null, BySeq, 3, RowLockWait.SkipLocked);
            locked.SetResult();
            await release.Task;
            return rows;
        }));
        IReadOnlyList<T1157Job> second;
        try
        {
            await locked.Task.WaitAsync(Patience);
            second = await Isolated(() => s.Connector.RunInTransactionAsync(async _ =>
                await s.Locking.ReadLockedAsync(null, BySeq, 3, RowLockWait.SkipLocked))).WaitAsync(Patience);
        }
        finally { release.TrySetResult(); } // never leave the first worker's transaction open for the next test

        (await first.WaitAsync(Patience)).Select(j => j.Seq).Should().Equal(1, 2, 3);
        second.Select(j => j.Seq).Should().Equal(new[] { 4, 5, 6 }, "the first worker's rows are locked, so the second skips them");
    }

    [Fact]
    public async Task A_second_worker_that_waits_reads_only_after_the_first_commits()
    {
        if (!Live() || !HasRowLocks) return;
        var s = await Seeded();
        var locked = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var first = Isolated(() => s.Connector.RunInTransactionAsync(async _ =>
        {
            var rows = await s.Locking.ReadLockedAsync(null, BySeq, 3);
            locked.SetResult();
            await release.Task;
            return rows;
        }));
        Task<IReadOnlyList<T1157Job>> second;
        Task early;
        try
        {
            await locked.Task.WaitAsync(Patience);
            second = Isolated(() => s.Connector.RunInTransactionAsync(async _ => await s.Locking.ReadLockedAsync(null, BySeq, 3)));
            early = await Task.WhenAny(second, Task.Delay(1500));
        }
        finally { release.TrySetResult(); }
        early.Should().NotBeSameAs(second, "the second worker waits on the first one's row locks");
        await first.WaitAsync(Patience);
        (await second.WaitAsync(Patience)).Select(j => j.Seq).Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task A_transaction_lock_on_a_name_is_held_until_its_transaction_ends()
    {
        if (!Live()) return;
        var s = await Seeded();
        var name = "t1157-" + Guid.NewGuid().ToString("N");
        if (!HasTransactionLocks)
        {
            var refused = () => s.Connector.RunInTransactionAsync(async _ => await s.Connector.AcquireTransactionLockAsync(name));
            (await refused.Should().ThrowAsync<NotSupportedException>()).WithMessage("*no transaction-scoped named lock*TASK-1157*");
            return;
        }
        var held = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var holder = Isolated(() => s.Connector.RunInTransactionAsync(async _ =>
        {
            await s.Connector.AcquireTransactionLockAsync(name);
            held.SetResult();
            await release.Task;
            return true;
        }));
        bool whileHeld;
        try
        {
            await held.Task.WaitAsync(Patience);
            whileHeld = await Isolated(() => s.Connector.RunInTransactionAsync(_ => s.Connector.TryAcquireTransactionLockAsync(name))).WaitAsync(Patience);
        }
        finally { release.TrySetResult(); }
        await holder.WaitAsync(Patience);
        var afterwards = await Isolated(() => s.Connector.RunInTransactionAsync(_ => s.Connector.TryAcquireTransactionLockAsync(name))).WaitAsync(Patience);

        whileHeld.Should().BeFalse("another transaction holds the name");
        afterwards.Should().BeTrue("the holder's commit released it");

        var outside = () => s.Connector.AcquireTransactionLockAsync(name);
        (await outside.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*runs only inside*");
    }

    [Fact]
    public async Task Shared_transaction_locks_admit_each_other_and_exclude_an_exclusive_one()
    {
        if (!Live() || !HasTransactionLocks || !HasSharedLocks) return;
        var s = await Seeded();
        var name = "t1157-" + Guid.NewGuid().ToString("N");
        var held = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var holder = Isolated(() => s.Connector.RunInTransactionAsync(async _ =>
        {
            await s.Connector.AcquireTransactionLockAsync(name, NamedLockMode.Shared);
            held.SetResult();
            await release.Task;
            return true;
        }));
        bool shared, exclusive;
        try
        {
            await held.Task.WaitAsync(Patience);
            shared = await Isolated(() => s.Connector.RunInTransactionAsync(_ => s.Connector.TryAcquireTransactionLockAsync(name, NamedLockMode.Shared))).WaitAsync(Patience);
            exclusive = await Isolated(() => s.Connector.RunInTransactionAsync(_ => s.Connector.TryAcquireTransactionLockAsync(name))).WaitAsync(Patience);
        }
        finally { release.TrySetResult(); }
        await holder.WaitAsync(Patience);

        shared.Should().BeTrue();
        exclusive.Should().BeFalse();
    }

    [Fact]
    public async Task A_session_lock_is_held_until_its_handle_is_disposed()
    {
        if (!Live()) return;
        var s = await Seeded();
        var name = "t1157-" + Guid.NewGuid().ToString("N");
        if (!HasSessionLocks)
        {
            var refused = () => s.Connector.AcquireSessionLockAsync(name);
            (await refused.Should().ThrowAsync<NotSupportedException>()).WithMessage("*no named lock*TASK-1157*");
            return;
        }

        var handle = await s.Connector.AcquireSessionLockAsync(name);
        IAsyncDisposable? whileHeld;
        try { whileHeld = await Isolated(() => s.Connector.TryAcquireSessionLockAsync(name)).WaitAsync(Patience); }
        finally { await handle.DisposeAsync(); }
        if (whileHeld != null) await whileHeld.DisposeAsync();
        var afterwards = await Isolated(() => s.Connector.TryAcquireSessionLockAsync(name)).WaitAsync(Patience);

        whileHeld.Should().BeNull("the first handle holds the name");
        afterwards.Should().NotBeNull("disposing the handle released it");
        await afterwards!.DisposeAsync();
    }

    public virtual void Dispose()
    {
        try { _connector?.DropTable(new[] { typeof(T1157Job) }); } catch { }
    }
}

public sealed class SqliteTask1157LockTests : Task1157LockTestsBase
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-t1157-" + Guid.NewGuid().ToString("N"));
    private SqLiteSettings? _settings;
    public SqliteTask1157LockTests(ITestOutputHelper output) : base(output) => Directory.CreateDirectory(_root);
    protected override string? HostVariable => null;
    protected override bool HasRowLocks => false;
    protected override bool HasTransactionLocks => false;
    protected override bool HasSessionLocks => false;
    protected override PasswordSettings Settings() => _settings ??= new SqLiteSettings(_root, "t1157.db");
    protected override (IAsyncBulkStore<T1157Job>, ISqlLockingReadStore<T1157Job>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncSQLiteStore<T1157Job>(); s.SetSettings(settings);
        return (s, s, s.Connector!);
    }
    public override void Dispose()
    {
        base.Dispose();
        if (_settings != null) Microsoft.Data.Sqlite.SqliteConnection.ClearPool(new Microsoft.Data.Sqlite.SqliteConnection(_settings.GetConnectionString()));
        try { Directory.Delete(_root, true); } catch { }
    }
}

public sealed class PostgreSqlTask1157LockTests : Task1157LockTestsBase
{
    public PostgreSqlTask1157LockTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_PG_HOST";
    protected override PasswordSettings Settings() => new PostgreSqlSettings(Environment.GetEnvironmentVariable("BIRKO_PG_HOST")!,
        LiveDatabase.Name("PG"),
        Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres",
        Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432 };
    protected override (IAsyncBulkStore<T1157Job>, ISqlLockingReadStore<T1157Job>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncPostgreSQLStore<T1157Job>(); s.SetSettings(settings);
        return (s, s, s.Connector!);
    }
}

public sealed class MySqlTask1157LockTests : Task1157LockTestsBase
{
    public MySqlTask1157LockTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_MYSQL_HOST";
    protected override bool HasTransactionLocks => false;
    protected override bool HasSharedLocks => false;
    protected override PasswordSettings Settings() => new MySqlSettings(Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST")!,
        LiveDatabase.Name("MYSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root",
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306 };
    protected override (IAsyncBulkStore<T1157Job>, ISqlLockingReadStore<T1157Job>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncMySQLStore<T1157Job>(); s.SetSettings(settings);
        return (s, s, s.Connector!);
    }
}

public sealed class MSSqlTask1157LockTests : Task1157LockTestsBase
{
    public MSSqlTask1157LockTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_MSSQL_HOST";
    protected override PasswordSettings Settings() => new MSSqlSettings(Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST")!,
        LiveDatabase.Name("MSSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd",
        int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433)
    { TrustServerCertificate = true };
    protected override (IAsyncBulkStore<T1157Job>, ISqlLockingReadStore<T1157Job>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncMSSqlStore<T1157Job>(); s.SetSettings(settings);
        return (s, s, s.Connector!);
    }
}
