using System;
using Birko.Data.Migrations.Context;
using Birko.Data.Migrations.TimescaleDB;
using Birko.Data.Migrations.TimescaleDB.Context;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.TimescaleDB.Stores;
using FluentAssertions;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Migrations.TimescaleDB.Tests;

/// <summary>
/// TASK-271, the measurement behind keeping the emitters off <c>DoDdlCommand</c>: they run on the migration's own connection
/// and transaction. Inside it, another connection sees neither the hypertable nor its retention job (uncommitted); after a
/// rollback neither exists. An emitter on a connection of its own fails both: its <c>create_hypertable</c> cannot even see
/// the migration's uncommitted table. Gated on BIRKO_TS_HOST.
/// </summary>
[Collection(TimescaleDbLiveCollection.Name)]
public sealed class Task271EmitterTransactionLiveTests
{
    private const string Table = "T271Metrics";
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_TS_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_TS_PORT"), out var p) ? p : 5432;
    private readonly ITestOutputHelper _output;

    public Task271EmitterTransactionLiveTests(ITestOutputHelper output) => _output = output;

    private static TimescaleDBSettings Settings()
        => new(Host!, LiveDatabase.Name("TS"),
            Environment.GetEnvironmentVariable("BIRKO_TS_USER") ?? "postgres",
            Environment.GetEnvironmentVariable("BIRKO_TS_PASSWORD") ?? "postgres", Port, "ts", "1 day");

    private sealed class Probe : TimescaleDBMigration
    {
        public override long Version => 1;
        public override string Name => nameof(Probe);
        public override string Description => "TASK-271 live probe";
        public override DateTime CreatedAt => new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);
        public override void Up(IMigrationContext context) { }
        public override void Down(IMigrationContext context) { }
        public void Convert(IMigrationContext c) { CreateHypertable(c, Table, "ts", "1 day"); AddRetentionPolicy(c, Table, "30 days"); }
    }

    private static long Count(string sql)
    {
        using var other = new NpgsqlConnection(Settings().GetConnectionString());
        other.Open();
        using var command = other.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("t", Table);
        return System.Convert.ToInt64(command.ExecuteScalar());
    }

    private static long Hypertables() => Count("SELECT count(*) FROM timescaledb_information.hypertables WHERE hypertable_name = @t");
    private static long RetentionJobs() => Count("SELECT count(*) FROM timescaledb_information.jobs WHERE hypertable_name = @t AND proc_name = 'policy_retention'");
    private static long Tables() => Count("SELECT count(*) FROM information_schema.tables WHERE table_name = @t");

    [Fact]
    public void The_emitters_run_inside_the_migration_s_transaction_and_roll_back_with_it()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            _output.WriteLine("SKIPPED: no live TimescaleDB. Set BIRKO_TS_HOST.");
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException("BIRKO_REQUIRE_LIVE");
            return;
        }
        using var connection = new NpgsqlConnection(Settings().GetConnectionString());
        connection.Open();
        using (var drop = connection.CreateCommand()) { drop.CommandText = $"DROP TABLE IF EXISTS \"{Table}\""; drop.ExecuteNonQuery(); }

        using var transaction = connection.BeginTransaction();
        using (var create = connection.CreateCommand())
        {
            create.Transaction = transaction;
            create.CommandText = $"CREATE TABLE \"{Table}\" (ts timestamptz NOT NULL, value double precision)";
            create.ExecuteNonQuery();
        }
        var context = new TimescaleDBMigrationContext(connection, transaction, new TimescaleDBConnector(Settings()));

        new Probe().Convert(context);

        Hypertables().Should().Be(0, "another connection must not see the uncommitted conversion");
        RetentionJobs().Should().Be(0, "nor the uncommitted policy job");

        transaction.Rollback();

        Tables().Should().Be(0);
        Hypertables().Should().Be(0, "a failed migration rolls its hypertable conversion back");
        RetentionJobs().Should().Be(0, "and its retention policy");
    }
}
