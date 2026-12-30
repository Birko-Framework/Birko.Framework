using System;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.IndexManagement;
using Birko.Data.Patterns.IndexManagement;
using FluentAssertions;
using Nest;
using Xunit;

namespace Birko.Data.ElasticSearch.Tests
{
    /// <summary>
    /// TASK-192: SH-L209, index sizes in tb and pb were read as not-a-number; SH-L216, a geo or hashed field was built as
    /// nothing at all, with no signal. Both refusals happen before any request, so no server is needed.
    /// </summary>
    public class Task192IndexManagementTests
    {
        [Theory]
        [InlineData("1.5tb", 1.5 * 1024 * 1024 * 1024 * 1024)]
        [InlineData("2pb", 2.0 * 1024 * 1024 * 1024 * 1024 * 1024)]
        [InlineData("3gb", 3.0 * 1024 * 1024 * 1024)]
        [InlineData("512b", 512.0)]
        public void Sizes_in_every_unit_parse(string size, double expected)
            => ElasticSearchIndexManagerAdapter.ParseSizeToBytes(size).Should().Be((long)expected);

        [Theory]
        [InlineData(IndexFieldType.Geo2d)]
        [InlineData(IndexFieldType.Geo2dSphere)]
        [InlineData(IndexFieldType.Hashed)]
        public async Task A_geo_or_hashed_field_is_refused_by_name(IndexFieldType type)
        {
            var adapter = new ElasticSearchIndexManagerAdapter(new ElasticClient(new ConnectionSettings(new Uri("http://127.0.0.1:1"))));
            var create = () => adapter.CreateAsync(new Birko.Data.Patterns.IndexManagement.IndexDefinition { Name = "ix", Fields = new[] { new Birko.Data.Patterns.IndexManagement.IndexField { Name = "loc", FieldType = type } } });
            await create.Should().ThrowAsync<NotSupportedException>().WithMessage($"*{type}*");
        }
    }
}
