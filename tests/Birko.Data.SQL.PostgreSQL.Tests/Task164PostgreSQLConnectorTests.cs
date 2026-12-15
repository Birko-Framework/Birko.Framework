using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>TASK-164, SH-M289's PostgreSQL half: a SqlSettings that is not a PostgreSqlSettings (TimescaleDBSettings is
/// the one in the framework) keeps its timeouts through the connector.</summary>
public class Task164PostgreSQLConnectorTests
{
    private sealed class OtherSql : SqlSettings
    {
        public OtherSql() : base("server", "db", "u", "p", 5432) { }
        public override string GetConnectionString() => string.Empty;
    }

    [Fact]
    public void A_SqlSettings_keeps_its_timeouts()
    {
        var settings = new OtherSql { ConnectionTimeout = 45, CommandTimeout = 300 };

        using var connection = new PostgreSQLConnector(settings).CreateConnection(settings);
        var cs = new Npgsql.NpgsqlConnectionStringBuilder(connection.ConnectionString);

        cs.Timeout.Should().Be(45);
        cs.CommandTimeout.Should().Be(300);
    }
}
