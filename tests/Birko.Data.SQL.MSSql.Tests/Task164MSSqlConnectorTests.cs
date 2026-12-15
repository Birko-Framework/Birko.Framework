using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.MSSql.Tests
{
    /// <summary>TASK-164, SH-M289: a plain SqlSettings keeps its timeouts through the SQL Server connector.</summary>
    public class Task164MSSqlConnectorTests
    {
        private sealed class PlainSql : SqlSettings
        {
            public PlainSql() : base("server", "db", "u", "p", 1433) { }
            public override string GetConnectionString() => string.Empty;
        }

        [Fact]
        public void A_plain_SqlSettings_keeps_its_connection_timeout()
        {
            var settings = new PlainSql { ConnectionTimeout = 60 };
            var connector = new MSSqlConnector(settings);

            using var connection = connector.CreateConnection(settings);

            connection.ConnectionString.Should().Contain("Connect Timeout=60");
        }
    }
}
