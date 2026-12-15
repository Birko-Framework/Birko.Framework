using FluentAssertions;
using Xunit;

namespace Birko.Data.CosmosDB.Tests
{
    /// <summary>TASK-164, SH-M286: the partition key path is part of the identity.</summary>
    public class Task164CosmosSettingsTests
    {
        [Fact]
        public void The_partition_key_path_is_part_of_the_identity()
        {
            var a = new Birko.Data.CosmosDB.Stores.Settings("https://c", "db") { PartitionKeyPath = "/id" };
            var b = new Birko.Data.CosmosDB.Stores.Settings("https://c", "db") { PartitionKeyPath = "/tenantId" };

            a.GetId().Should().NotBe(b.GetId());
        }

        /// <summary>An empty path is "/id", so both name one container; the connection mode shapes the client.</summary>
        [Fact]
        public void An_empty_path_is_id_and_the_connection_mode_is_part_of_the_identity()
        {
            var empty = new Birko.Data.CosmosDB.Stores.Settings("https://c", "db") { PartitionKeyPath = "" };
            var id = new Birko.Data.CosmosDB.Stores.Settings("https://c", "db") { PartitionKeyPath = "/id" };
            var gateway = new Birko.Data.CosmosDB.Stores.Settings("https://c", "db")
                { ConnectionMode = Microsoft.Azure.Cosmos.ConnectionMode.Gateway };

            empty.GetId().Should().Be(id.GetId());
            gateway.GetId().Should().NotBe(id.GetId());
        }
    }
}
