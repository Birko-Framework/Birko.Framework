using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
using Birko.Data.Views;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;
using PortableMode = Birko.Data.Views.ViewQueryMode;

namespace Birko.Data.SQL.Views.Tests;

/// <summary>
/// TASK-912 (measured): the rows of an aggregating view ordered by a key that can be NULL and is not a string (an int group
/// key, an int MIN) put NULL where C# does, first ascending and last descending, as TASK-909 made a string key do.
/// PostgreSQL puts NULL last ascending.
/// </summary>
[Collection("T907")]
public abstract class Task912ViewNullKeyOrderTestsBase : IAsyncLifetime
{
    protected readonly ITestOutputHelper Output;
    protected Task912ViewNullKeyOrderTestsBase(ITestOutputHelper output) => Output = output;

    protected abstract string Provider { get; }
    protected abstract string? HostVariable { get; }
    protected abstract PasswordSettings Settings();
    protected abstract IAsyncBulkStore<T912Row> AsyncStore(PasswordSettings settings);

    [Table("T912VRows")]
    public class T912Row : AbstractModel
    {
        public int? Kind { get; set; }
        public int? Name { get; set; }
    }

    public class T912View
    {
        public int? Kind { get; set; }
        public int? Low { get; set; }
    }

    /// <summary>Groups keyed 1..4 and null, each holding values; group 3 and the null group hold only NULLs.</summary>
    private static IEnumerable<(int? Kind, int? Name)> Seed()
    {
        yield return (1, 5); yield return (1, 2);
        yield return (2, 7);
        yield return (3, null);
        yield return (4, 1); yield return (4, null);
        yield return (null, 9); yield return (null, 3);
        yield return (5, null);
    }

    private PasswordSettings? _settings;
    private AbstractConnector? _connector;
    private readonly List<string> _views = new();

    private bool Live()
    {
        if (HostVariable == null || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HostVariable))) return true;
        var message = $"SKIPPED: set {HostVariable} to run these live tests; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        Output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    public async Task InitializeAsync()
    {
        if (!Live()) return;
        _settings = Settings();
        var store = AsyncStore(_settings);
        _connector = ((ISqlConnectedStore)store).Connector!;
        Clean();
        foreach (var (kind, name) in Seed()) await store.CreateAsync(new T912Row { Kind = kind, Name = name });
    }

    public async Task DisposeAsync()
    {
        if (_settings == null) return;
        foreach (var view in _views)
        {
            try { await new SqlViewManager(_connector!).DropAsync(view); } catch { }
        }
        Clean();
    }

    private void Clean()
    {
        try { _connector!.DropTable(new[] { typeof(T912Row) }); } catch { }
    }

    private static string Show(int? value) => value?.ToString() ?? "null";

    private static int Compare(int? x, int? y) => x == null ? (y == null ? 0 : -1) : y == null ? 1 : x.Value.CompareTo(y.Value);

    public static IEnumerable<object[]> Cases
        => from mode in new[] { PortableMode.OnTheFly, PortableMode.Persistent }
           from key in new[] { "Kind", "Low" }
           from desc in new[] { false, true }
           from paged in new[] { false, true }
           select new object[] { mode, key, desc, paged };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task An_aggregating_view_ordered_by_a_nullable_key_puts_NULL_where_CSharp_does(PortableMode mode, string key, bool desc, bool paged)
    {
        if (_settings == null) return;
        var viewName = $"T912V{(int)mode}";
        var definition = new ViewDefinitionBuilder<T912View>().HasName(viewName).HasQueryMode(mode).From<T912Row>()
            .Select<T912Row, int?>(r => r.Kind, v => v.Kind)
            .GroupBy<T912Row, int?>(r => r.Kind)
            .Min<T912Row, int?>(r => r.Name, v => v.Low)
            .Build();

        // By Low, then by Kind ascending: groups tie on Low (g00 and "apple" both hold "apple").
        var groups = Seed().GroupBy(s => s.Kind).Select(g => (Kind: g.Key, Low: g.Select(s => s.Name).Min())).ToList();
        groups.Sort((a, b) =>
        {
            var first = key == "Kind" ? Compare(a.Kind, b.Kind) : Compare(a.Low, b.Low);
            first *= desc ? -1 : 1;
            return first != 0 || key == "Kind" ? first : Compare(a.Kind, b.Kind);
        });
        int? limit = paged ? 3 : null;
        int? offset = paged ? 1 : null;
        var expected = string.Join(" ", groups.Skip(offset ?? 0).Take(limit ?? int.MaxValue).Select(g => $"{Show(g.Kind)}={Show(g.Low)}"));

        var orderBy = key == "Kind"
            ? (desc ? OrderBy<T912View>.ByDescending(v => v.Kind) : OrderBy<T912View>.By(v => v.Kind))
            : (desc ? OrderBy<T912View>.ByDescending(v => v.Low) : OrderBy<T912View>.By(v => v.Low)).ThenBy(v => v.Kind);

        string actual;
        try
        {
            if (mode == PortableMode.Persistent && !_views.Contains(viewName))
            {
                _views.Add(viewName);
                await new SqlViewManager(_connector!).EnsureAsync(definition);
            }
            var rows = (await new SqlViewStore<T912View>(_connector!, definition).QueryAsync(null, orderBy, limit, offset)).ToList();
            actual = string.Join(" ", rows.Select(r => $"{Show(r.Kind)}={Show(r.Low)}"));
        }
        catch (Exception ex)
        {
            actual = $"{ex.GetType().Name}: {ex.Message}";
        }

        Output.WriteLine($"MEASURE | {Provider} | {mode} | by {key} {(desc ? "desc" : "asc")} {(paged ? "paged" : "all")} | {actual} | expected {expected}");
        actual.Should().Be(expected);
    }
}

public sealed class SqliteTask912ViewNullKeyOrderTests : Task912ViewNullKeyOrderTestsBase, IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-t912-" + Guid.NewGuid().ToString("N"));
    public SqliteTask912ViewNullKeyOrderTests(ITestOutputHelper output) : base(output) => Directory.CreateDirectory(_root);
    protected override string Provider => "SQLite";
    protected override string? HostVariable => null;
    private SqLiteSettings? _settings;
    protected override PasswordSettings Settings() => _settings ??= new SqLiteSettings(_root, "t912.db");
    protected override IAsyncBulkStore<T912Row> AsyncStore(PasswordSettings settings) { var s = new AsyncSQLiteStore<T912Row>(); s.SetSettings(settings); return s; }

    public void Dispose()
    {
        if (_settings != null) Microsoft.Data.Sqlite.SqliteConnection.ClearPool(new Microsoft.Data.Sqlite.SqliteConnection(_settings.GetConnectionString()));
        try { Directory.Delete(_root, true); } catch { }
    }
}

public sealed class PostgreSqlTask912ViewNullKeyOrderTests : Task912ViewNullKeyOrderTestsBase
{
    public PostgreSqlTask912ViewNullKeyOrderTests(ITestOutputHelper output) : base(output) { }
    protected override string Provider => "PostgreSQL";
    protected override string? HostVariable => "BIRKO_PG_HOST";
    protected override PasswordSettings Settings() => new PostgreSqlSettings(Environment.GetEnvironmentVariable("BIRKO_PG_HOST")!,
        LiveDatabase.Name("PG"),
        Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres",
        Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432 };
    protected override IAsyncBulkStore<T912Row> AsyncStore(PasswordSettings settings) { var s = new AsyncPostgreSQLStore<T912Row>(); s.SetSettings(settings); return s; }
}

public sealed class MySqlTask912ViewNullKeyOrderTests : Task912ViewNullKeyOrderTestsBase
{
    public MySqlTask912ViewNullKeyOrderTests(ITestOutputHelper output) : base(output) { }
    protected override string Provider => "MySQL";
    protected override string? HostVariable => "BIRKO_MYSQL_HOST";
    protected override PasswordSettings Settings() => new MySqlSettings(Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST")!,
        LiveDatabase.Name("MYSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root",
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306 };
    protected override IAsyncBulkStore<T912Row> AsyncStore(PasswordSettings settings) { var s = new AsyncMySQLStore<T912Row>(); s.SetSettings(settings); return s; }
}

public sealed class MSSqlTask912ViewNullKeyOrderTests : Task912ViewNullKeyOrderTestsBase
{
    public MSSqlTask912ViewNullKeyOrderTests(ITestOutputHelper output) : base(output) { }
    protected override string Provider => "SQL Server";
    protected override string? HostVariable => "BIRKO_MSSQL_HOST";
    protected override PasswordSettings Settings() => new MSSqlSettings(Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST")!,
        LiveDatabase.Name("MSSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd",
        int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433)
    { TrustServerCertificate = true };
    protected override IAsyncBulkStore<T912Row> AsyncStore(PasswordSettings settings) { var s = new AsyncMSSqlStore<T912Row>(); s.SetSettings(settings); return s; }
}
