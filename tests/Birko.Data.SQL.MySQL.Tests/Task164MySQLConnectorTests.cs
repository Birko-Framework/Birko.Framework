using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.MySQL.Tests
{
    /// <summary>TASK-164, SH-M289's MySQL half: a SqlSettings that is not a MySqlSettings keeps its connection timeout.</summary>
    public class Task164MySQLConnectorTests
    {
        private sealed class OtherSql : SqlSettings
        {
            public OtherSql() : base("server", "db", "u", "p", 3306) { }
            public override string GetConnectionString() => string.Empty;
        }

        [Fact]
        public void A_SqlSettings_keeps_its_connection_timeout()
        {
            var settings = new OtherSql { ConnectionTimeout = 45 };

            using var connection = new MySQLConnector(settings).CreateConnection(settings);

            new MySqlConnector.MySqlConnectionStringBuilder(connection.ConnectionString).ConnectionTimeout.Should().Be(45u);
        }
    }
}
