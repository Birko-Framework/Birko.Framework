using FluentAssertions;
using Xunit;

namespace Birko.Data.MongoDB.Tests
{
    /// <summary>TASK-164: the Mongo settings findings.</summary>
    public class Task164MongoSettingsTests
    {
        /// <summary>SH-M287: the auth database, replica set and TLS are part of the identity.</summary>
        [Fact]
        public void Auth_database_replica_set_and_tls_are_part_of_the_identity()
        {
            var plain = new Birko.Data.MongoDB.Stores.Settings("m", "db", "u", "p");
            var rs = new Birko.Data.MongoDB.Stores.Settings("m", "db", "u", "p") { ReplicaSet = "rs0" };
            var auth = new Birko.Data.MongoDB.Stores.Settings("m", "db", "u", "p") { AuthDatabase = "other" };
            var tls = new Birko.Data.MongoDB.Stores.Settings("m", "db", "u", "p") { UseSecure = !plain.UseSecure };

            new[] { rs.GetId(), auth.GetId(), tls.GetId() }.Should().NotContain(plain.GetId());
        }

        /// <summary>A raw connection string redefines the target, so it is part of the identity (hashed: it carries the
        /// password).</summary>
        [Fact]
        public void A_raw_connection_string_is_part_of_the_identity()
        {
            var x = new Birko.Data.MongoDB.Stores.Settings("", "app") { RawConnectionString = "mongodb://u:secret@x/app" };
            var y = new Birko.Data.MongoDB.Stores.Settings("", "app") { RawConnectionString = "mongodb://u:secret@y/app" };

            x.GetId().Should().NotBe(y.GetId());
            x.GetId().Should().NotContain("secret");
        }
    }
}
