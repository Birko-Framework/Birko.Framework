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
/// TASK-1123: <c>Update(Table, values, conditions)</c> and its async twin bind each value in its column's stored form, through
/// <see cref="Fields.AbstractField.ToStoredValue"/>, the producer an entity write and the PropertyUpdate Set path use. They
/// bound the caller's value raw, so a column whose stored form differs from the C# value (a TimeSpan stored as ticks, a
/// [UtcField] instant stored as UTC, a [JsonField] object stored as JSON text) was written differently from an entity save.
/// Each case writes the same value both ways and compares what reads back.
/// </summary>
public class Task1123TableValuesUpdateStoredFormTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-1123-{Guid.NewGuid():N}");

    public Task1123TableValuesUpdateStoredFormTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TestTempDirectory.Delete(_root);

    public class Payload
    {
        public string? Name { get; set; }
        public int Count { get; set; }
    }

    [Table("SfRows")]
    public class SfRow : AbstractDatabaseModel
    {
        public string? Key { get; set; }
        public TimeSpan Duration { get; set; }
        [UtcField] public DateTime At { get; set; }
        [JsonField] public Payload? Data { get; set; }
    }

    private SqLiteConnector Seed()
    {
        var connector = new SqLiteConnector(new SqLiteSettings(_root, $"t1123-{Guid.NewGuid():N}.db"));
        connector.CreateTable(new[] { typeof(SfRow) });
        foreach (var key in new[] { "entity", "values" })
            connector.Insert(typeof(SfRow), new SfRow { Guid = Guid.NewGuid(), Key = key, At = DateTime.UtcNow, Data = new Payload { Name = "seed" } });
        return connector;
    }

    private static IEnumerable<Conditions.Condition> KeyIs(string key)
    {
        Expression<Func<SfRow, bool>> filter = r => r.Key == key;
        return DataBase.ParseConditionExpression(filter);
    }

    private static SfRow Read(SqLiteConnector connector, string key)
        => connector.Select(typeof(SfRow), KeyIs(key)).Cast<SfRow>().Single();

    /// <summary>Writes <paramref name="value"/> to <paramref name="property"/> on row "entity" by an entity update, and on row "values" through Update(Table, values).</summary>
    private static async Task<(SfRow Entity, SfRow Values)> WriteBothWays(SqLiteConnector connector, bool async, string property, object value)
    {
        var entity = Read(connector, "entity");
        typeof(SfRow).GetProperty(property)!.SetValue(entity, value);
        connector.Update(typeof(SfRow), entity, KeyIs("entity"));

        var table = DataBase.LoadTable(typeof(SfRow));
        var values = new Dictionary<string, object> { { property, value } };
        if (async) await connector.UpdateAsync(table, values, KeyIs("values"));
        else connector.Update(table, values, KeyIs("values"));

        return (Read(connector, "entity"), Read(connector, "values"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_TimeSpan_is_stored_as_an_entity_write_stores_it(bool async)
    {
        var connector = Seed();
        var (entity, values) = await WriteBothWays(connector, async, nameof(SfRow.Duration), TimeSpan.FromMinutes(90));
        entity.Duration.Should().Be(TimeSpan.FromMinutes(90));
        values.Duration.Should().Be(entity.Duration);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_UtcField_instant_is_stored_as_an_entity_write_stores_it(bool async)
    {
        var connector = Seed();
        var local = new DateTime(2026, 12, 23, 18, 30, 0, DateTimeKind.Local);
        var (entity, values) = await WriteBothWays(connector, async, nameof(SfRow.At), local);
        values.At.Should().Be(entity.At);
        values.At.Kind.Should().Be(entity.At.Kind);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_JsonField_object_is_stored_as_an_entity_write_stores_it(bool async)
    {
        var connector = Seed();
        var (entity, values) = await WriteBothWays(connector, async, nameof(SfRow.Data), new Payload { Name = "x", Count = 3 });
        entity.Data.Should().BeEquivalentTo(new Payload { Name = "x", Count = 3 });
        values.Data.Should().BeEquivalentTo(entity.Data);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_null_is_written_as_null(bool async)
    {
        var connector = Seed();
        var (entity, values) = await WriteBothWays(connector, async, nameof(SfRow.Data), null!);
        entity.Data.Should().BeNull();
        values.Data.Should().BeNull();
    }
}
