using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Tests.Shared.StoreContract;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-1037 — TASK-1027's checks, for a plain <c>AbstractLogModel</c> marked <c>[UtcTimestamps]</c> (how the Users, Tagging,
/// Customers, Inventory, Pricing and Product models declare their audit times now) instead of the SQL log base. The
/// text below is TASK-1027's and holds for both: the marker maps the three columns exactly as <c>[UtcField]</c> does.
/// <para></para>
/// TASK-1027 — the log model's <c>CreatedAt</c> / <c>UpdatedAt</c> / <c>PrevUpdatedAt</c> are <c>[UtcField]</c>, on
/// SQLite. DraCode's report: written as UTC they read back <c>Unspecified</c>, and its stats' <c>ToUniversalTime()</c>
/// shifted them by the machine's offset. A database written before the change reads its old rows as the same UTC
/// instants (measured): SQLite declares the same column either way.
/// </summary>
public sealed class Task1037LogModelTests : IDisposable
{
    private const string TableName = "T1037Log";
    private static readonly DateTime At = new(2026, 10, 31, 0, 30, 0, DateTimeKind.Utc);

    [Table(TableName)]
    [UtcTimestamps] public class LogRow : AbstractLogModel { public string Label { get; set; } = ""; }

    [Table(TableName)]
    public class WallLogRow : AbstractModel
    {
        public string Label { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? PrevUpdatedAt { get; set; }
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-sqlite-1027-" + Guid.NewGuid().ToString("N"));
    private readonly string _file = $"t1037-{Guid.NewGuid():N}.db";

    public Task1037LogModelTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TestTempDirectory.Delete(_root);

    private AsyncSQLiteStore<T> Store<T>() where T : AbstractModel
    {
        var store = new AsyncSQLiteStore<T>();
        store.SetSettings(new SqLiteSettings(_root, _file));
        return store;
    }

    [Fact]
    public async Task Log_model_timestamps_read_back_as_utc_so_ToUniversalTime_is_a_no_op()
    {
        var store = Store<LogRow>();
        await store.CreateAsync(new LogRow { Guid = Guid.NewGuid(), Label = "new", CreatedAt = At, UpdatedAt = At, PrevUpdatedAt = At.AddHours(-1) },
            null, CancellationToken.None);

        var read = (await store.ReadAsync()).Single();
        read.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        read.CreatedAt.ToUniversalTime().Should().Be(At, "DraCode's stats call ToUniversalTime(); on an Unspecified value it shifted by the offset");
        read.UpdatedAt.Kind.Should().Be(DateTimeKind.Utc);
        read.PrevUpdatedAt.Should().Be(At.AddHours(-1));
        read.PrevUpdatedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task A_row_written_before_the_change_reads_back_as_the_same_utc_instant()
    {
        await Store<WallLogRow>().CreateAsync(new WallLogRow { Guid = Guid.NewGuid(), Label = "old", CreatedAt = At, UpdatedAt = At },
            null, CancellationToken.None);

        var read = (await Store<LogRow>().ReadAsync()).Single();
        read.CreatedAt.Should().Be(At);
        read.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        read.PrevUpdatedAt.Should().BeNull();
    }
}
