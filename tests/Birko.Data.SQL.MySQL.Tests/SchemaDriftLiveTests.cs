using System;
using System.Linq;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SchemaDrift;
using Birko.Data.SQL.MySQL.Stores;
using FluentAssertions;
using MySqlConnector;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>
/// TASK-269 — the schema-drift check on MySQL, against a live server.
///
/// <para>
/// MySQL is the provider where the catalogue answer is closest to free: <c>COLUMN_TYPE</c> carries the
/// type verbatim with its parameters and modifiers, which is already <c>ConvertType</c>'s vocabulary.
/// What still needs a server is that this is true of the shapes this framework actually emits —
/// <c>int</c> vs <c>int unsigned</c>, <c>tinyint(1)</c> for a bool, <c>longtext</c> for an unlengthed
/// string, <c>char(36)</c> for a Guid.
/// </para>
///
/// <para>Gated on <c>BIRKO_MYSQL_HOST</c>; set <c>BIRKO_REQUIRE_LIVE</c> to make its absence a failure.</para>
/// </summary>
public class SchemaDriftLiveTests
{
    private const string CleanTable = "MyDriftClean";
    private const string DriftedTable = "MyDriftStale";

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST");
    private static int Port => uint.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? (int)p : 3306;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root";
    private static string Database => LiveDatabase.Dedicated("MYSQL", "schemadrift");
    private static bool RequireLive => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"));

    private readonly ITestOutputHelper _output;

    public SchemaDriftLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live MySQL. Set BIRKO_MYSQL_HOST to exercise this test; "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (RequireLive) throw new InvalidOperationException(message);
        return false;
    }

    private static MySqlSettings Settings() => new(Host!, Database, User, Password, Port);

    [Table(CleanTable)]
    public class CleanRow
    {
        [PrimaryField]
        public Guid? Guid { get; set; }
        public string? Name { get; set; }
        public int Amount { get; set; }
        public bool Flag { get; set; }
        public DateTime Seen { get; set; }
        [PrecisionField(18)]
        [ScaleField(2)]
        public decimal Money { get; set; }
    }

    [Table(DriftedTable)]
    public class DriftedRow
    {
        [PrimaryField]
        public Guid? Guid { get; set; }
        [PrecisionField(18)]
        [ScaleField(2)]
        public decimal Money { get; set; }
    }

    /// <summary>TASK-511: an unprecisioned decimal, which <c>ConvertType</c> emits as a bare <c>DECIMAL</c>.</summary>
    [Table(BareDecimalTable)]
    public class BareDecimalRow
    {
        [PrimaryField]
        public Guid? Guid { get; set; }
        public decimal Amount { get; set; }
    }

    private const string BareDecimalTable = "MyDriftBareDecimal";

    private static void Exec(string sql)
    {
        using var conn = new MySqlConnection(Settings().GetConnectionString());
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// The control that validates the whole vocabulary at once: if <c>COLUMN_TYPE</c> disagreed with
    /// <c>ConvertType</c> for any of bool, Guid, unlengthed string, int or decimal, this goes red on
    /// the untouched column — the false-positive direction, which is the one that matters.
    /// </summary>
    [Fact]
    public void A_table_the_framework_created_reports_clean()
    {
        if (!RequireServer()) return;

        Exec($"DROP TABLE IF EXISTS `{CleanTable}`");
        var connector = new MySQLConnector(Settings());
        connector.CreateTable(new[] { typeof(CleanRow) });

        var report = connector.DetectDrift(typeof(CleanRow));
        foreach (var d in report.Drifts) _output.WriteLine(d.ToString());

        report.Supported.Should().BeTrue();
        report.TableExists.Should().BeTrue();
        report.Drifts.Should().BeEmpty();
    }

    /// <summary>
    /// ⚠ TASK-264's case, on a server: <c>decimal(18,0)</c> and <c>decimal(18,2)</c> are the same
    /// <c>DATA_TYPE</c>. This is why the query reads <c>COLUMN_TYPE</c> — the bare keyword would report
    /// silent money truncation as healthy.
    /// </summary>
    [Fact]
    public void A_difference_only_in_SCALE_is_reported()
    {
        if (!RequireServer()) return;

        Exec($"DROP TABLE IF EXISTS `{DriftedTable}`");
        Exec($"CREATE TABLE `{DriftedTable}` (`Guid` char(36) PRIMARY KEY, `Money` decimal(18,0) NOT NULL)");

        var report = new MySQLConnector(Settings()).DetectDrift(typeof(DriftedRow));

        var drift = report.Drifts.Should().ContainSingle().Subject;
        drift.Column.Should().Be("Money");
        drift.Kind.Should().Be(ColumnDriftKind.TypeMismatch);
        drift.Stored.Should().Be("decimal(18,0)");
        drift.Declared.Should().Be("DECIMAL(18,2)");
    }

    private static decimal AmountOf(MySQLConnector connector, Guid guid)
        => connector.Select(typeof(BareDecimalRow), (System.Linq.Expressions.LambdaExpression?)null)
                    .Cast<BareDecimalRow>().Single(x => x.Guid == guid).Amount;

    /// <summary>
    /// TASK-512. MySQL stores a bare <c>DECIMAL</c> as <c>decimal(10,0)</c> — scale 0, so <c>7.5</c> was stored
    /// as <c>8</c> with no error. An unprecisioned decimal is now <c>DECIMAL(22,6)</c>.
    /// </summary>
    [Fact]
    public void An_unprecisioned_decimal_keeps_its_fraction()
    {
        if (!RequireServer()) return;

        Exec($"DROP TABLE IF EXISTS `{BareDecimalTable}`");
        var connector = new MySQLConnector(Settings());
        connector.CreateTable(new[] { typeof(BareDecimalRow) });
        var half = Guid.NewGuid();
        var six = Guid.NewGuid();
        connector.Insert(new BareDecimalRow { Guid = half, Amount = 7.5m });
        connector.Insert(new BareDecimalRow { Guid = six, Amount = 1234.567891m });

        AmountOf(connector, half).Should().Be(7.5m, "decimal(10,0) rounded this to 8");
        AmountOf(connector, six).Should().Be(1234.567891m, "six places is the canonical scale");
    }

    /// <summary>
    /// The column the framework now creates reports clean — TASK-511 made this pass by canonicalising the
    /// bare declaration in the comparison; TASK-512 removed that, because nothing declares a bare one any more.
    /// </summary>
    [Fact]
    public void An_unprecisioned_decimal_the_framework_created_reports_clean()
    {
        if (!RequireServer()) return;

        Exec($"DROP TABLE IF EXISTS `{BareDecimalTable}`");
        var connector = new MySQLConnector(Settings());
        connector.CreateTable(new[] { typeof(BareDecimalRow) });

        var report = connector.DetectDrift(typeof(BareDecimalRow));
        foreach (var d in report.Drifts) _output.WriteLine(d.ToString());

        report.IsClean.Should().BeTrue();
    }

    /// <summary>
    /// TASK-511's "a bare column reports clean", INVERTED (rule 56): a table created before TASK-512 holds an
    /// integer column, and that is exactly what an operator needs to be told — it is losing every fraction.
    /// </summary>
    [Fact]
    public void A_table_created_before_TASK512_reports_its_integer_decimal_as_drift()
    {
        if (!RequireServer()) return;

        Exec($"DROP TABLE IF EXISTS `{BareDecimalTable}`");
        Exec($"CREATE TABLE `{BareDecimalTable}` (`Guid` char(36) PRIMARY KEY, `Amount` DECIMAL NOT NULL)");

        var drift = new MySQLConnector(Settings()).DetectDrift(typeof(BareDecimalRow))
            .Drifts.Should().ContainSingle().Subject;
        drift.Column.Should().Be("Amount");
        drift.Kind.Should().Be(ColumnDriftKind.TypeMismatch);
        drift.Declared.Should().Be("DECIMAL(22,6)");
        drift.Stored.Should().Be("decimal(10,0)");
    }

    /// <summary>
    /// The migration CHANGELOG.md gives for such a table, proven: it clears the drift and the column keeps a
    /// fraction afterwards. Values written before it stay rounded — the fraction was never stored.
    /// </summary>
    [Fact]
    public void The_documented_migration_widens_an_old_column()
    {
        if (!RequireServer()) return;

        Exec($"DROP TABLE IF EXISTS `{BareDecimalTable}`");
        Exec($"CREATE TABLE `{BareDecimalTable}` (`Guid` char(36) PRIMARY KEY, `Amount` DECIMAL NOT NULL)");
        var connector = new MySQLConnector(Settings());
        var old = Guid.NewGuid();
        connector.Insert(new BareDecimalRow { Guid = old, Amount = 7.5m });

        Exec($"ALTER TABLE `{BareDecimalTable}` MODIFY `Amount` DECIMAL(22,6) NOT NULL");

        connector.DetectDrift(typeof(BareDecimalRow)).IsClean.Should().BeTrue();
        AmountOf(connector, old).Should().Be(8m, "the fraction was rounded away on write and cannot come back");
        var fresh = Guid.NewGuid();
        connector.Insert(new BareDecimalRow { Guid = fresh, Amount = 7.5m });
        AmountOf(connector, fresh).Should().Be(7.5m);
    }

    /// <summary>
    /// The query is scoped to <c>DATABASE()</c>. Without it a server hosting a same-named table in a
    /// second schema returns both, and the answer becomes whichever row arrived last.
    /// </summary>
    [Fact]
    public void A_same_named_table_in_another_schema_is_not_consulted()
    {
        if (!RequireServer()) return;

        Exec($"DROP TABLE IF EXISTS `{DriftedTable}`");
        Exec($"CREATE TABLE `{DriftedTable}` (`Guid` char(36) PRIMARY KEY, `Money` decimal(18,2) NOT NULL)");

        var other = LiveDatabase.RunName("MYSQL", "birkodrift_other");
        Exec($"CREATE DATABASE IF NOT EXISTS {other}");
        try
        {
            Exec($"DROP TABLE IF EXISTS {other}.`{DriftedTable}`");
            Exec($"CREATE TABLE {other}.`{DriftedTable}` (`Guid` char(36), `Money` decimal(18,0), `Extra` text)");

            var report = new MySQLConnector(Settings()).DetectDrift(typeof(DriftedRow));
            foreach (var d in report.Drifts) _output.WriteLine(d.ToString());

            report.Drifts.Should().BeEmpty(
                "the other schema's stale table and its extra column must not be consulted");
        }
        finally
        {
            Exec($"DROP DATABASE IF EXISTS {other}");
        }
    }

    [Table("MyDriftNull")]
    public class NullRow
    {
        [PrimaryField]
        public Guid? Guid { get; set; }
        public int Count { get; set; }
        public int? Note { get; set; }
    }

    /// <summary>
    /// TASK-620. Drift compared types only, so a column whose nullability disagrees with the model read clean: a
    /// declared NOT NULL stored as NULL lets in rows the model says cannot exist, and the reverse fails every write
    /// that leaves the value out. Both directions here.
    /// </summary>
    [Fact]
    public void A_column_whose_nullability_differs_from_the_model_is_reported()
    {
        if (!RequireServer()) return;

        Exec("DROP TABLE IF EXISTS `MyDriftNull`");
        new MySQLConnector(Settings()).CreateTable(new[] { typeof(NullRow) });
        Exec("ALTER TABLE `MyDriftNull` MODIFY COLUMN Count INT NULL, MODIFY COLUMN Note INT NOT NULL");

        var drifts = new MySQLConnector(Settings()).DetectDrift(typeof(NullRow)).Drifts;
        foreach (var d in drifts) _output.WriteLine(d.ToString());

        drifts.Select(d => (d.Column, Kind: d.Kind.ToString())).Should().BeEquivalentTo(new[]
        {
            ("Count", "NullabilityMismatch"),
            ("Note", "NullabilityMismatch"),
        });
    }

    [Table("MyKeyLess")]
    public class KeyLessRow : Birko.Data.Models.AbstractModel
    {
        public string? Name { get; set; }
    }

    /// <summary>
    /// TASK-567. A key-less model's Guid is its key now; a table created before that has no key and accepts a second
    /// row with the same Guid. Drift reports it, and nothing alters the table.
    /// </summary>
    [Fact]
    public void A_table_without_the_declared_key_is_reported()
    {
        if (!RequireServer()) return;

        Exec("DROP TABLE IF EXISTS `MyKeyLess`");
        new MySQLConnector(Settings()).CreateTable(new[] { typeof(KeyLessRow) });
        Exec("ALTER TABLE `MyKeyLess` DROP PRIMARY KEY");

        var drifts = new MySQLConnector(Settings()).DetectDrift(typeof(KeyLessRow)).Drifts;
        foreach (var d in drifts) _output.WriteLine(d.ToString());

        drifts.Select(d => (d.Column, d.Kind)).Should().BeEquivalentTo(new[] { ("Guid", ColumnDriftKind.KeyMismatch) });
    }

    [Fact]
    public void A_key_less_model_table_the_framework_creates_is_keyed_and_clean()
    {
        if (!RequireServer()) return;

        Exec("DROP TABLE IF EXISTS `MyKeyLess`");
        var connector = new MySQLConnector(Settings());
        connector.CreateTable(new[] { typeof(KeyLessRow) });

        connector.DetectDrift(typeof(KeyLessRow)).IsClean.Should().BeTrue();
    }

    [Table("MyIdx")]
    [CompositeIndex("IX_MyIdx_Code", nameof(Code))]
    [CompositeIndex("UX_MyIdx_Number", nameof(Number), IsUnique = true)]
    public class IndexedRow : Birko.Data.Models.AbstractModel
    {
        public int Code { get; set; }
        public int Number { get; set; }
    }

    /// <summary>
    /// TASK-622. Drift compared columns only, so a table missing a declared index, or holding it non-unique where the
    /// model says unique, read clean. Created by the framework, then one index dropped and the unique one recreated plain.
    /// </summary>
    [Fact]
    public void A_missing_or_weakened_declared_index_is_reported()
    {
        if (!RequireServer()) return;
        Exec("DROP TABLE IF EXISTS `MyIdx`");
        new MySQLConnector(Settings()).CreateTable(new[] { typeof(IndexedRow) });
        Exec("DROP INDEX `IX_MyIdx_Code` ON `MyIdx`");
        Exec("DROP INDEX `UX_MyIdx_Number` ON `MyIdx`");
        Exec("CREATE INDEX `UX_MyIdx_Number` ON `MyIdx` (Number)");

        var report = new MySQLConnector(Settings()).DetectDrift(typeof(IndexedRow));
        foreach (var d in report.IndexDrifts) _output.WriteLine(d.ToString());

        report.IsClean.Should().BeFalse();
        report.IndexDrifts.Select(d => (d.Index, d.Kind)).Should().BeEquivalentTo(new[]
        {
            ("IX_MyIdx_Code", IndexDriftKind.Missing),
            ("UX_MyIdx_Number", IndexDriftKind.UniquenessDiffers),
        });
    }

    [Fact]
    public void A_table_the_framework_created_with_its_indexes_reports_no_index_drift()
    {
        if (!RequireServer()) return;
        Exec("DROP TABLE IF EXISTS `MyIdx`");
        var connector = new MySQLConnector(Settings());
        connector.CreateTable(new[] { typeof(IndexedRow) });

        var report = connector.DetectDrift(typeof(IndexedRow));
        report.IndexDrifts.Should().BeEmpty();
        report.IsClean.Should().BeTrue();
    }
}
