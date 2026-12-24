using System;
using System.IO;
using System.Threading.Tasks;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.Views;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Views.Tests;

/// <summary>
/// TASK-1140: <c>SqlViewManager.EnsureAsync(null)</c> throws <see cref="ArgumentNullException"/>, as the RavenDB,
/// Elasticsearch and Cosmos DB managers do; it threw a <see cref="NullReferenceException"/>.
/// </summary>
public class Task1140SqlEnsureNullTests
{
    [Fact]
    public async Task A_null_definition_is_refused_by_name()
    {
        var connector = new SqLiteConnector(new SqLiteSettings(Path.GetTempPath(), $"birko-t1140-{Guid.NewGuid():N}.db"));
        await new SqlViewManager(connector).Invoking(m => m.EnsureAsync(null!))
            .Should().ThrowAsync<ArgumentNullException>().WithParameterName("definition");
    }
}
