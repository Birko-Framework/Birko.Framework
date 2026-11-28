using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-217 — <c>Update(Table, values, conditions)</c> and its async twin set the columns <c>values</c> names, and only
/// those. Before, the SET list was every column of the table while only the caller's values were bound, so a partial
/// update threw on an unbound placeholder (measured: SQLite and PostgreSQL). The PostgreSQL twin is in
/// <c>PostgreSqlFilteredWriteTests</c>.
/// </summary>
public class TableValuesUpdateTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-217-{Guid.NewGuid():N}");

    public TableValuesUpdateTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("TvPeople")]
    public class TvPerson : AbstractDatabaseModel
    {
        public string? Name { get; set; }
        public int Score { get; set; }
        public string? Note { get; set; }
    }

    private SqLiteConnector Seed()
    {
        var connector = new SqLiteConnector(new SqLiteSettings(_root, $"t217-{Guid.NewGuid():N}.db"));
        connector.CreateTable(new[] { typeof(TvPerson) });
        foreach (var (name, score) in new[] { ("a", 1), ("b", 2), ("c", 3) })
            connector.Insert(typeof(TvPerson), new TvPerson { Guid = Guid.NewGuid(), Name = name, Score = score, Note = "n-" + name });
        return connector;
    }

    private static List<(string Name, int Score, string? Note)> Rows(SqLiteConnector connector)
        => connector.Select(typeof(TvPerson), (IEnumerable<Conditions.Condition>?)null)
            .Cast<TvPerson>().OrderBy(p => p.Name).Select(p => (p.Name!, p.Score, p.Note)).ToList();

    private static IEnumerable<Conditions.Condition> NameIs(string name)
    {
        Expression<Func<TvPerson, bool>> filter = p => p.Name == name;
        return DataBase.ParseConditionExpression(filter);
    }

    private static async Task Update(SqLiteConnector connector, bool async, IDictionary<string, object> values, IEnumerable<Conditions.Condition> where)
    {
        var table = DataBase.LoadTable(typeof(TvPerson));
        if (async) await connector.UpdateAsync(table, values, where);
        else connector.Update(table, values, where);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_partial_update_sets_only_its_columns(bool async)
    {
        var connector = Seed();

        await Update(connector, async, new Dictionary<string, object> { { "Score", 99 } }, NameIs("a"));

        Rows(connector).Should().Equal(("a", 99, "n-a"), ("b", 2, "n-b"), ("c", 3, "n-c"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_key_may_be_the_property_name_or_the_column_name(bool async)
    {
        var connector = Seed();

        await Update(connector, async, new Dictionary<string, object> { { "score", 7 }, { "Note", "changed" } }, NameIs("b"));

        Rows(connector).Should().Equal(("a", 1, "n-a"), ("b", 7, "changed"), ("c", 3, "n-c"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_unmapped_key_is_refused_by_name_and_nothing_is_written(bool async)
    {
        var connector = Seed();
        var before = Rows(connector);

        var act = () => Update(connector, async, new Dictionary<string, object> { { "Score", 99 }, { "Missing", 1 } }, NameIs("a"));

        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain("Missing").And.Contain("TvPeople");
        Rows(connector).Should().Equal(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Two_keys_naming_one_column_are_refused(bool async)
    {
        var connector = Seed();

        var act = () => Update(connector, async, new Dictionary<string, object> { { "Score", 1 }, { "score", 2 } }, NameIs("a"));

        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain("Score");
    }
}
