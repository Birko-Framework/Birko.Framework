using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.Views;
using Birko.Data.Views;
using Birko.Models.SQL.Mapping;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Views.Tests;

/// <summary>
/// TASK-1144 (the user's decision), on SQLite: the one row an ungrouped aggregate view answers over no rows gives Avg,
/// Min and Max null in a nullable view property and the type's default in a non-nullable one, as every backend does.
/// </summary>
public class Task1144SqlEmptyRowDefaultsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t1144-{Guid.NewGuid():N}");

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_root);
    }

    public class T1144Row : AbstractModel { public int Score { get; set; } }

    public class Totals
    {
        public long Cnt { get; set; }
        public int MinScore { get; set; }
        public int MaxScore { get; set; }
        public double AvgScore { get; set; }
        public int? MinScoreN { get; set; }
        public double? AvgScoreN { get; set; }
    }

    private sealed class RowMapping : IModelMapping<T1144Row>
    {
        public void Configure(ModelMap<T1144Row> map)
        {
            map.ToTable("T1144Rows").HasPrimary(x => x.Guid).HasUnique(x => x.Guid);
            map.Property(x => x.Score);
        }
    }

    [Fact]
    public async Task The_empty_row_is_null_where_nullable_and_the_default_elsewhere()
    {
        var registry = new ModelMapRegistry();
        registry.Register(new RowMapping());
        registry.ApplyToDatabase();
        var connector = (SqLiteConnector)new SqLiteSqlStoreFactory(new SqLiteSettings(_root, "t1144.db")).GetConnector();
        connector.CreateTable(new[] { typeof(T1144Row) });

        var definition = new ViewDefinitionBuilder<Totals>()
            .From<T1144Row>()
            .Count<T1144Row>(v => v.Cnt)
            .Min<T1144Row, int>(r => r.Score, v => v.MinScore)
            .Max<T1144Row, int>(r => r.Score, v => v.MaxScore)
            .Avg<T1144Row, double>(r => r.Score, v => v.AvgScore)
            .Min<T1144Row, int?>(r => r.Score, v => v.MinScoreN)
            .Avg<T1144Row, double?>(r => r.Score, v => v.AvgScoreN)
            .Build();
        var view = new SqlViewStore<Totals>(connector, definition);

        (await view.QueryAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new Totals());
    }
}
