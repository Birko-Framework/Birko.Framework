using System;
using System.IO;
using System.Linq;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-304 (the user's decision): an entity deriving from the framework's <c>AbstractDatabaseModel</c> can add a second
/// key column. Its <c>[UniqueField] [PrimaryField] Guid</c> rendered a standalone <c>UNIQUE</c> beside the table-level
/// <c>PRIMARY KEY (Ts, Guid)</c> on SQLite, so the second row sharing a Guid failed ("UNIQUE constraint failed:
/// Readings.Guid", measured); the other providers never put <c>UNIQUE</c> on a primary field. A single-key entity keeps
/// its key, which is unique as a primary key.
/// </summary>
public sealed class Task304BaseModelCompositeKeyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t304-{Guid.NewGuid():N}");

    public Task304BaseModelCompositeKeyTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("T304Readings")]
    public class Reading : Birko.Data.Models.AbstractDatabaseModel
    {
        [PrimaryField] public DateTime Ts { get; set; }
        public int Value { get; set; }
    }

    [Table("T304Singles")]
    public class Single : Birko.Data.Models.AbstractDatabaseModel
    {
        public string Name { get; set; } = "";
    }

    private SqLiteConnector Connector() => new(new SqLiteSettings(_root, "t304.db"));

    [Fact]
    public void Two_readings_may_share_a_Guid_under_a_composite_key()
    {
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Reading) });
        var guid = Guid.NewGuid();
        var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        connector.Insert(typeof(Reading), new Reading { Guid = guid, Ts = t0, Value = 1 });
        connector.Invoking(c => c.Insert(typeof(Reading), new Reading { Guid = guid, Ts = t0.AddMinutes(1), Value = 2 }))
            .Should().NotThrow();
        connector.Invoking(c => c.Insert(typeof(Reading), new Reading { Guid = guid, Ts = t0, Value = 3 }))
            .Should().Throw<Exception>("the composite key (Ts, Guid) is still unique");
    }

    [Fact]
    public void A_single_key_entity_still_refuses_a_duplicate_Guid()
    {
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Single) });
        var guid = Guid.NewGuid();
        connector.Insert(typeof(Single), new Single { Guid = guid, Name = "a" });
        connector.Invoking(c => c.Insert(typeof(Single), new Single { Guid = guid, Name = "b" }))
            .Should().Throw<Exception>("the primary key is unique");
    }
}
