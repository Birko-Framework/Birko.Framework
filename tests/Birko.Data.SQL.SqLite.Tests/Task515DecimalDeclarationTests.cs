using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-515 (the user's decision, 2026-12-28): a decimal column declaring <c>[PrecisionField]</c> / <c>[ScaleField]</c> stores
/// a value on SQLite as the servers store it: rounded half away from zero to the scale, and refused when it does not fit the
/// precision, on every write path. Measured on PostgreSQL, MySQL and SQL Server: <c>1.2345665</c> → <c>1.234567</c>,
/// <c>-1.2345665</c> → <c>-1.234567</c>, <c>12345678901234567</c> in <c>DECIMAL(22,6)</c> refused. SQLite stored the full value.
/// An undeclared decimal stays lossless.
/// </summary>
public sealed class Task515DecimalDeclarationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t515-{Guid.NewGuid():N}");
    public Task515DecimalDeclarationTests() => Directory.CreateDirectory(_root);
    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("T515Rows")]
    public class Row : AbstractDatabaseLogModel
    {
        [PrecisionField(22)]
        [ScaleField(6)]
        public decimal Amount { get; set; }

        public decimal Free { get; set; }
    }

    private AsyncSQLiteStore<Row> Store()
    {
        var store = new AsyncSQLiteStore<Row>();
        store.SetSettings(new SqLiteSettings(_root, "t515.db"));
        return store;
    }

    private static async Task<decimal> AmountOf(AsyncSQLiteStore<Row> store, Guid guid) => (await store.ReadAsync(guid))!.Amount;

    [Theory]
    [InlineData("1.2345665", "1.234567")]
    [InlineData("-1.2345665", "-1.234567")]
    [InlineData("1.2345675", "1.234568")]
    [InlineData("1.2345664", "1.234566")]
    [InlineData("9999999999999999.9999994", "9999999999999999.999999")]
    public async Task A_create_rounds_to_the_declared_scale_half_away_from_zero(string written, string stored)
    {
        var store = Store();
        var value = decimal.Parse(written, System.Globalization.CultureInfo.InvariantCulture);
        var guid = await store.CreateAsync(new Row { Amount = value, Free = value });

        (await AmountOf(store, guid)).Should().Be(decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture));
        (await store.ReadAsync(guid))!.Free.Should().Be(value, "an undeclared decimal stays lossless");
    }

    [Fact]
    public async Task A_value_past_the_precision_is_refused_and_nothing_is_written()
    {
        var store = Store();
        await store.Invoking(s => s.CreateAsync(new Row { Amount = 12345678901234567m })).Should().ThrowAsync<OverflowException>("a single create").WithMessage("*DECIMAL(22,6)*");
        await store.Invoking(s => s.CreateAsync(new Row { Amount = 9999999999999999.9999995m })).Should().ThrowAsync<OverflowException>("it rounds to 10^16");
        await store.Invoking(s => s.CreateAsync(new[] { new Row { Amount = 1m }, new Row { Amount = -12345678901234567m } })).Should().ThrowAsync<OverflowException>("a bulk create");
        (await store.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Every_write_path_fits_the_declaration()
    {
        var store = Store();
        var guid = await store.CreateAsync(new Row { Amount = 1m, Free = 1m });
        var row = (await store.ReadAsync(guid))!;

        row.Amount = 2.0000005m;
        await store.UpdateAsync(row);
        (await AmountOf(store, guid)).Should().Be(2.000001m, "a model update");

        await store.UpdateAsync(x => x.Guid == guid, new PropertyUpdate<Row>().Set(x => x.Amount, 3.0000004m));
        (await AmountOf(store, guid)).Should().Be(3m, "a PropertyUpdate Set");

        await store.UpdateAsync(x => x.Guid == guid, new PropertyUpdate<Row>().Increment(x => x.Amount, 0.0000005m));
        (await AmountOf(store, guid)).Should().Be(3.000001m, "an Increment, computed in SQL");

        await store.UpdateAsync(x => x.Guid == guid, new PropertyUpdate<Row>().Compute(x => x.Amount, x => x.Free / 3m));
        (await AmountOf(store, guid)).Should().Be(0.333333m, "a Compute, in SQL (Free is 1)");

        await store.UpdateAsync(x => x.Guid == guid, (Action<Row>)(r => r.Amount = 4.12345650m));
        (await AmountOf(store, guid)).Should().Be(4.123457m, "an Action update");

        await store.UpdateAsync(x => x.Guid == guid, new PropertyUpdate<Row>().Increment(x => x.Amount, 0m));

        // The bulk paths bind each value themselves.
        var second = await store.CreateAsync(new Row { Amount = 1m, Free = 1m });
        var both = (await store.ReadAsync()).ToList();
        foreach (var r in both) r.Amount = 5.0000005m;
        await store.UpdateAsync(both);
        (await AmountOf(store, second)).Should().Be(5.000001m, "a bulk update");

        var tooMuch = async () => await store.UpdateAsync(x => x.Guid == guid, new PropertyUpdate<Row>().Increment(x => x.Amount, 9999999999999999m));
        await tooMuch.Should().ThrowAsync<Exception>("an Increment past the precision fails the statement");
        (await AmountOf(store, guid)).Should().Be(5.000001m, "nothing was written");
    }
}
