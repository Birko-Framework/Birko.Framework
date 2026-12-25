using System;
using System.IO;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-1019: the filter's <c>.Date</c> wrapper (<c>DATE(column)</c>, no T-SQL function) was unreachable, so it was removed.
/// The shapes that could have reached it are refused by name before the parser gets there, and a <c>.Date</c> compared with
/// a value is a range; these pins keep it that way.
/// </summary>
public sealed class Task1019DateColumnVersusColumnTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t1019-{Guid.NewGuid():N}");

    public Task1019DateColumnVersusColumnTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("T1019Rows")]
    public class Row : AbstractDatabaseLogModel
    {
        public DateTime Opened { get; set; }
        public DateTime Closed { get; set; }
    }

    [Fact]
    public async Task The_shapes_that_could_reach_a_DATE_wrapper_are_refused_and_a_value_comparison_answers()
    {
        var store = new AsyncSQLiteStore<Row>();
        store.SetSettings(new SqLiteSettings(_root, "t1019.db"));
        var day = new DateTime(2026, 3, 1, 8, 0, 0);
        await store.CreateAsync(new Row { Opened = day, Closed = day.AddHours(9) });
        await store.CreateAsync(new Row { Opened = day, Closed = day.AddDays(1) });
        var days = new[] { new DateTime(2026, 3, 1) };

        await store.Invoking(s => s.CountAsync(x => x.Opened.Date == x.Closed.Date)).Should().ThrowAsync<NotSupportedException>();
        await store.Invoking(s => s.CountAsync(x => days.Contains(x.Closed.Date))).Should().ThrowAsync<NotSupportedException>();
        (await store.CountAsync(x => x.Closed.Date == new DateTime(2026, 3, 1))).Should().Be(1, "a .Date compared with a value is a range");
    }
}
