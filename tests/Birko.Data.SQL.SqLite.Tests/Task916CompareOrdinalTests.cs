using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-916 (the user's decision, 2026-12-27): <c>string.CompareOrdinal(column, value) &lt;op&gt; 0</c> is translated as a
/// string ordering in Ordinal order (how a rule's string ordering compiles); it was refused by name. A NULL column answers as
/// C# does (<c>CompareOrdinal(null, "B")</c> is negative), either argument order and either side of the operator.
/// </summary>
public sealed class Task916CompareOrdinalTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t916-{Guid.NewGuid():N}");

    public Task916CompareOrdinalTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("T916Rows")]
    public class Row : AbstractDatabaseLogModel
    {
        public string? Name { get; set; }
        public string? Other { get; set; }
    }

    private static readonly string?[] Names = { "B", "Banana", "apple", "A", "b", null, "B ", "ı" };

    private async Task<(AsyncSQLiteStore<Row> Store, List<Row> Rows)> Seed()
    {
        var store = new AsyncSQLiteStore<Row>();
        store.SetSettings(new SqLiteSettings(_root, "t916.db"));
        var rows = Names.Select(n => new Row { Name = n, Other = "B" }).ToList();
        foreach (var row in rows) await store.CreateAsync(row);
        return (store, rows);
    }

    public static TheoryData<string> Shapes() => new() { "> 0", "< 0", ">= 0", "<= 0", "0 > (reversed)", "reversed args < 0", "!(> 0)" };

    private static Expression<Func<Row, bool>> Lambda(string shape) => shape switch
    {
        "> 0" => x => string.CompareOrdinal(x.Name, "B") > 0,
        "< 0" => x => string.CompareOrdinal(x.Name, "B") < 0,
        ">= 0" => x => string.CompareOrdinal(x.Name, "B") >= 0,
        "<= 0" => x => string.CompareOrdinal(x.Name, "B") <= 0,
        "0 > (reversed)" => x => 0 > string.CompareOrdinal(x.Name, "B"),
        "reversed args < 0" => x => string.CompareOrdinal("B", x.Name) < 0,
        _ => x => !(string.CompareOrdinal(x.Name, "B") > 0),
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public async Task A_CompareOrdinal_ordering_reads_what_CSharp_selects(string shape)
    {
        var (store, rows) = await Seed();
        var lambda = Lambda(shape);

        var read = (await store.ReadAsync(lambda)).Select(r => r.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();

        read.Should().Equal(rows.Where(lambda.Compile()).Select(r => r.Name).OrderBy(n => n, StringComparer.Ordinal), shape);
    }

    [Fact]
    public async Task The_shapes_without_an_exact_form_stay_refused()
    {
        var (store, _) = await Seed();
        string? none = null;

        await store.Invoking(s => s.CountAsync(x => string.CompareOrdinal(x.Name, x.Other) > 0)).Should().ThrowAsync<NotSupportedException>("two columns");
        await store.Invoking(s => s.CountAsync(x => string.CompareOrdinal(x.Name, none) > 0)).Should().ThrowAsync<NotSupportedException>("a null value");
        await store.Invoking(s => s.CountAsync(x => string.CompareOrdinal(x.Name, "B") > 1)).Should().ThrowAsync<NotSupportedException>("not 0");
        await store.Invoking(s => s.CountAsync(x => string.CompareOrdinal(x.Name, "B") == 0)).Should().ThrowAsync<NotSupportedException>("equality");
        await store.Invoking(s => s.CountAsync(x => string.CompareOrdinal(x.Name!.ToLower(), "b") > 0)).Should().ThrowAsync<NotSupportedException>("a column under a function");
    }
}
