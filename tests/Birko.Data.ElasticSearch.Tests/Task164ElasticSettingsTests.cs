using System.Collections.Generic;
using Birko.Data.ElasticSearch.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.ElasticSearch.Tests
{
    /// <summary>TASK-164: the Elastic settings findings.</summary>
    public class Task164ElasticSettingsTests
    {
        private static Settings With(string index) => new()
        {
            Location = "http://es:9200",
            Name = "app",
            IndexSettings = new List<IndexSettings> { new() { TypeName = "Order", Name = index } }
        };

        /// <summary>SH-M285: two index mappings on one cluster are two identities, so the store cache cannot hand one of
        /// them the other's store (it compares only simple values, not this collection).</summary>
        [Fact]
        public void The_index_mapping_is_part_of_the_identity()
        {
            With("orders-a").GetId().Should().NotBe(With("orders-b").GetId());
            With("orders-a").GetId().Should().Be(With("orders-a").GetId());
            var limited = With("orders-a");
            foreach (var i in limited.IndexSettings) i.MaxTermsCount = 1000;
            limited.GetId().Should().NotBe(With("orders-a").GetId(), "the terms limit decides how a Contains is split");
        }

        /// <summary>SH-M278: a copy carries the index mapping.</summary>
        [Fact]
        public void A_copy_carries_the_index_mapping()
        {
            var target = new Settings();

            target.LoadFrom((Birko.Configuration.Settings)With("orders-a"));

            target.IndexSettings.Should().ContainSingle().Which.Name.Should().Be("orders-a");
        }
    }
}
