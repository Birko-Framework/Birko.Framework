using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-190: the low spec-harvest findings in <c>bulk-filter-operations</c> fixed on the SQL stores. SH-L025 / SH-L026: a
/// subclass of a SQL store can override aggregation and the collection writes, and a call through the store interfaces
/// reaches the override. SH-L029: a null update is refused at the entry. Verdicts: SPEC-HARVEST-FINDINGS-2026-07-30.md.
/// </summary>
public class Task190BulkFilterLowFindingsTests : IDisposable
{
    private readonly string _root;

    public Task190BulkFilterLowFindingsTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"birko-t190-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        SqlitePool.ClearForDirectory(_root);
        TestTempDirectory.Delete(_root);
    }

    [Table("T190Rows")]
    public class Row : AbstractModel
    {
        public string? Name { get; set; }
        public int Amount { get; set; }
    }

    private sealed class CountingStore : SQLiteStore<Row>
    {
        public int Aggregates;
        public int BulkCreates;
        public override IReadOnlyList<AggregateResult> Aggregate(AggregateQuery<Row> query) { Aggregates++; return base.Aggregate(query); }
        public override void Create(IEnumerable<Row> data, StoreDataDelegate<Row>? storeDelegate = null) { BulkCreates++; base.Create(data, storeDelegate); }
    }

    private sealed class AsyncCountingStore : AsyncSQLiteStore<Row>
    {
        public int Aggregates;
        public override Task<IReadOnlyList<AggregateResult>> AggregateAsync(AggregateQuery<Row> query, CancellationToken ct = default)
        {
            Aggregates++;
            return base.AggregateAsync(query, ct);
        }
    }

    private T Configure<T>(T store) where T : class
    {
        ((dynamic)store).SetSettings(new SqLiteSettings(_root, "t190.db"));
        return store;
    }

    [Fact]
    public void A_subclass_overrides_aggregation_and_the_collection_create_and_the_interfaces_reach_it()
    {
        var store = Configure(new CountingStore());

        ((IBulkStore<Row>)store).Create(new[] { new Row { Name = "a", Amount = 1 }, new Row { Name = "b", Amount = 2 } });
        var rows = ((IAggregatableStore<Row>)store).Aggregate(new AggregateQuery<Row> { Aggregates = new[] { new AggregateField(AggregateFunction.Sum, "Amount", "total") } });

        (store.BulkCreates, store.Aggregates).Should().Be((1, 1));
        rows.Should().ContainSingle();
    }

    [Fact]
    public async Task The_async_store_overrides_aggregation_too()
    {
        var store = Configure(new AsyncCountingStore());
        await store.CreateAsync(new[] { new Row { Name = "a", Amount = 1 } });

        await ((IAsyncAggregatableStore<Row>)store).AggregateAsync(new AggregateQuery<Row> { Aggregates = new[] { new AggregateField(AggregateFunction.Sum, "Amount", "total") } });

        store.Aggregates.Should().Be(1);
    }

    [Fact]
    public async Task A_null_update_is_refused_at_the_entry_on_both_sql_stores()
    {
        var sync = Configure(new SQLiteStore<Row>());
        ((Action)(() => sync.Update(x => x.Amount > 0, (PropertyUpdate<Row>)null!))).Should().Throw<ArgumentNullException>().WithParameterName("updates");
        ((Action)(() => sync.UpdateAll((PropertyUpdate<Row>)null!))).Should().Throw<ArgumentNullException>();

        var async = Configure(new AsyncSQLiteStore<Row>());
        await ((Func<Task>)(() => async.UpdateAsync(x => x.Amount > 0, (PropertyUpdate<Row>)null!))).Should().ThrowAsync<ArgumentNullException>();
        await ((Func<Task>)(() => async.UpdateAllAsync((PropertyUpdate<Row>)null!))).Should().ThrowAsync<ArgumentNullException>();
    }
}
