using System;
using System.Linq;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.TimescaleDB.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.TimescaleDB.Tests
{
    /// <summary>
    /// TASK-1155: a TimescaleDB connector is cached per <c>GetId()</c> (<c>DataBase.GetConnector</c>), and the time column and
    /// chunk interval decide what it creates (a hypertable on that column, the Guid key left out, TASK-567). They were not
    /// part of the identity, so two settings for one database with different time columns shared the connector created
    /// first: a store whose rows carry <c>Ts</c> got the connector configured for <c>At</c>, kept the Guid key and made a
    /// plain table. Measured on CI: <c>UpdateMissSyncRows_pkey</c> refused a duplicate Create the hypertable accepts,
    /// whenever <c>Task1147TimeBucketUtcKindLiveTests</c> (time column <c>At</c>, same per-run database) ran first.
    /// </summary>
    public class Task1155ConnectorIdentityTests
    {
        [Fact]
        public void The_time_column_and_chunk_interval_are_part_of_the_identity()
        {
            var ts = new TimescaleDBSettings("h", "db", "u", "p", 5433, "Ts", "1 day");
            var at = new TimescaleDBSettings("h", "db", "u", "p", 5433, "At", "1 day");
            var week = new TimescaleDBSettings("h", "db", "u", "p", 5433, "Ts", "7 days");

            ts.GetId().Should().NotBe(at.GetId());
            ts.GetId().Should().NotBe(week.GetId());
            ts.GetId().Should().Be(new TimescaleDBSettings("h", "db", "u", "p", 5433, "Ts", "1 day").GetId());
        }

        [Fact]
        public void Two_time_columns_on_one_database_get_two_connectors()
        {
            var ts = new TimescaleDBSettings("h", "t1155db", "u", "p", 5433, "Ts", "1 day");
            var at = new TimescaleDBSettings("h", "t1155db", "u", "p", 5433, "At", "1 day");

            var first = Birko.Data.SQL.DataBase.GetConnector<Birko.Data.SQL.Connectors.TimescaleDBConnector>(at);
            var second = Birko.Data.SQL.DataBase.GetConnector<Birko.Data.SQL.Connectors.TimescaleDBConnector>(ts);

            second.Should().NotBeSameAs(first);
        }

        [Table("T1155AtRows")]
        public class AtRow : AbstractModel { public DateTime At { get; set; } = DateTime.UtcNow; }

        [Table("T1155TsRows")]
        public class TsRow : AbstractModel { public string? Name { get; set; } public DateTime Ts { get; set; } = DateTime.UtcNow; }

        /// <summary>CI's order, live: a store configured for <c>At</c> first, then one configured for <c>Ts</c> on one database.</summary>
        [Fact]
        public void A_store_with_another_time_column_on_the_same_database_still_makes_its_hypertable()
        {
            var host = Environment.GetEnvironmentVariable("BIRKO_TS_HOST");
            if (string.IsNullOrWhiteSpace(host))
            {
                if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException("no live TimescaleDB");
                return;
            }
            var port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_TS_PORT"), out var p) ? p : 5432;
            var db = LiveDatabase.Name("TS");
            var atStore = new TimescaleDBStore<AtRow>();
            atStore.SetSettings(new TimescaleDBSettings(host, db, "postgres", "postgres", port, "At", "1 day"));
            atStore.Destroy();
            atStore.Create(new AtRow());

            var tsStore = new TimescaleDBStore<TsRow>();
            tsStore.SetSettings(new TimescaleDBSettings(host, db, "postgres", "postgres", port, "Ts", "1 day"));
            tsStore.Destroy();
            var guid = Guid.NewGuid();
            tsStore.Create(new TsRow { Guid = guid, Name = "first" });
            tsStore.Create(new TsRow { Guid = guid, Name = "duplicate" });   // a hypertable carries no Guid key (TASK-567)

            tsStore.Count(x => x.Guid == guid).Should().Be(2);
            atStore.Destroy();
            tsStore.Destroy();
        }
    }
}
