using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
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

[Table("T1153Rows")]
public class T1153Row : AbstractModel
{
    public int N { get; set; }
    public string? Note { get; set; }
}

/// <summary>
/// TASK-1153 (asked by FinStat, an import of up to 100,000 records): a SQL store creates the entities of an
/// <see cref="IAsyncEnumerable{T}"/> without buffering them, through the provider's native bulk path in chunks of 5000,
/// in one transaction. Before, the bulk insert took only an <see cref="IEnumerable{T}"/>, so a stream had to be held whole.
/// </summary>
public abstract class Task1153StreamedBulkInsertTestsBase : IDisposable
{
    protected readonly ITestOutputHelper Output;
    protected Task1153StreamedBulkInsertTestsBase(ITestOutputHelper output) => Output = output;

    protected abstract string? HostVariable { get; }
    protected abstract PasswordSettings Settings();
    /// <summary>Streams through the store's <c>CreateAsync(IAsyncEnumerable)</c>; reports the store's connector.</summary>
    protected abstract (Func<IAsyncEnumerable<T1153Row>, StoreDataDelegate<T1153Row>?, Task> Create, Func<Task<List<T1153Row>>> ReadAll, AbstractConnector Connector) Store(PasswordSettings settings);

    private AbstractConnector? _connector;

    private bool Live()
    {
        if (HostVariable == null || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HostVariable))) return true;
        var message = $"SKIPPED: set {HostVariable} to run these live tests; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        Output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
        return false;
    }

    private (Func<IAsyncEnumerable<T1153Row>, StoreDataDelegate<T1153Row>?, Task> Create, Func<Task<List<T1153Row>>> ReadAll, AbstractConnector Connector) Fresh()
    {
        var store = Store(Settings());
        _connector = store.Connector;
        try { store.Connector.DropTable(new[] { typeof(T1153Row) }); } catch { }
        return store;
    }

    private static async IAsyncEnumerable<T1153Row?> Rows(int count, Action<int>? beforeEach = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        for (var i = 0; i < count; i++)
        {
            beforeEach?.Invoke(i);
            await Task.Yield();
            if (i == 17) yield return null; // a null element is skipped, as in the collection overload
            yield return new T1153Row { N = i, Guid = i % 1000 == 0 ? new Guid(i + 1, 0, 0, new byte[8]) : null };
        }
    }

    [Fact]
    public async Task A_stream_is_written_in_chunks_as_it_arrives_and_every_row_is_stored()
    {
        if (!Live()) return;
        var store = Fresh();
        var writes = 0;
        var writesBeforeRow6000 = -1;
        // Only the row writes: INSERT (SQLite, MySQL), INSERT BULK (SQL Server), COPY (PostgreSQL); not the schema statements.
        store.Connector.OnExecute += text =>
        {
            var head = text.TrimStart();
            if (text.Contains("T1153Rows") && (head.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase) || head.StartsWith("COPY", StringComparison.OrdinalIgnoreCase)))
                Interlocked.Increment(ref writes);
        };

        await store.Create(Rows(12_345, i => { if (i == 6000) writesBeforeRow6000 = Volatile.Read(ref writes); })!,
            (StoreDataDelegate<T1153Row>)(row => { row.Note = "delegate"; return row; }));

        var stored = await store.ReadAll();
        Output.WriteLine($"MEASURE stored {stored.Count}; write statements before row 6000 was produced: {writesBeforeRow6000}");
        stored.Should().HaveCount(12_345);
        stored.Select(r => r.N).OrderBy(n => n).Should().Equal(Enumerable.Range(0, 12_345));
        stored.Should().OnlyContain(r => r.Note == "delegate" && r.Guid != null && r.Guid != Guid.Empty);
        stored.Single(r => r.N == 3000).Guid.Should().Be(new Guid(3001, 0, 0, new byte[8]), "a caller-supplied Guid is kept");
        writesBeforeRow6000.Should().BeGreaterThan(0, "the first chunk of 5000 is written before the stream has produced row 6000");
    }

    [Fact]
    public async Task A_stream_that_fails_part_way_leaves_nothing_written()
    {
        if (!Live()) return;
        var store = Fresh();

        var act = () => store.Create(Rows(9000, i => { if (i == 7000) throw new InvalidOperationException("source failed at 7000"); })!, null);

        await act.Should().ThrowAsync<Exception>();
        (await store.ReadAll()).Should().BeEmpty("the chunk already written is rolled back with the rest: one transaction");
    }

    [Fact]
    public async Task An_empty_stream_writes_nothing()
    {
        if (!Live()) return;
        var store = Fresh();
        await store.Create(Rows(0)!, null);
        (await store.ReadAll()).Should().BeEmpty();
    }

    public virtual void Dispose()
    {
        try { _connector?.DropTable(new[] { typeof(T1153Row) }); } catch { }
    }
}

public sealed class SqliteTask1153StreamedBulkInsertTests : Task1153StreamedBulkInsertTestsBase
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-t1153-" + Guid.NewGuid().ToString("N"));
    private SqLiteSettings? _settings;
    public SqliteTask1153StreamedBulkInsertTests(ITestOutputHelper output) : base(output) => Directory.CreateDirectory(_root);
    protected override string? HostVariable => null;
    protected override PasswordSettings Settings() => _settings ??= new SqLiteSettings(_root, "t1153.db");
    protected override (Func<IAsyncEnumerable<T1153Row>, StoreDataDelegate<T1153Row>?, Task>, Func<Task<List<T1153Row>>>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncSQLiteStore<T1153Row>(); s.SetSettings(settings);
        return ((d, del) => s.CreateAsync(d, del), async () => (await s.ReadAsync()).ToList(), s.Connector!);
    }
    public override void Dispose()
    {
        base.Dispose();
        if (_settings != null) Microsoft.Data.Sqlite.SqliteConnection.ClearPool(new Microsoft.Data.Sqlite.SqliteConnection(_settings.GetConnectionString()));
        try { Directory.Delete(_root, true); } catch { }
    }
}

public sealed class PostgreSqlTask1153StreamedBulkInsertTests : Task1153StreamedBulkInsertTestsBase
{
    public PostgreSqlTask1153StreamedBulkInsertTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_PG_HOST";
    protected override PasswordSettings Settings() => new PostgreSqlSettings(Environment.GetEnvironmentVariable("BIRKO_PG_HOST")!,
        LiveDatabase.Name("PG"),
        Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres",
        Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432 };
    protected override (Func<IAsyncEnumerable<T1153Row>, StoreDataDelegate<T1153Row>?, Task>, Func<Task<List<T1153Row>>>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncPostgreSQLStore<T1153Row>(); s.SetSettings(settings);
        return ((d, del) => s.CreateAsync(d, del), async () => (await s.ReadAsync()).ToList(), s.Connector!);
    }
}

public sealed class MySqlTask1153StreamedBulkInsertTests : Task1153StreamedBulkInsertTestsBase
{
    public MySqlTask1153StreamedBulkInsertTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_MYSQL_HOST";
    protected override PasswordSettings Settings() => new MySqlSettings(Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST")!,
        LiveDatabase.Name("MYSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root",
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306 };
    protected override (Func<IAsyncEnumerable<T1153Row>, StoreDataDelegate<T1153Row>?, Task>, Func<Task<List<T1153Row>>>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncMySQLStore<T1153Row>(); s.SetSettings(settings);
        return ((d, del) => s.CreateAsync(d, del), async () => (await s.ReadAsync()).ToList(), s.Connector!);
    }
}

public sealed class MSSqlTask1153StreamedBulkInsertTests : Task1153StreamedBulkInsertTestsBase
{
    public MSSqlTask1153StreamedBulkInsertTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_MSSQL_HOST";
    protected override PasswordSettings Settings() => new MSSqlSettings(Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST")!,
        LiveDatabase.Name("MSSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd",
        int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433)
    { TrustServerCertificate = true };
    protected override (Func<IAsyncEnumerable<T1153Row>, StoreDataDelegate<T1153Row>?, Task>, Func<Task<List<T1153Row>>>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncMSSqlStore<T1153Row>(); s.SetSettings(settings);
        return ((d, del) => s.CreateAsync(d, del), async () => (await s.ReadAsync()).ToList(), s.Connector!);
    }
}
