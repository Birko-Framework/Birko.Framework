using System;
using System.Threading.Tasks;
using Birko.Data.MongoDB.Views;
using FluentAssertions;
using MongoDB.Driver;
using Xunit;

namespace Birko.Data.MongoDB.Views.Tests;

/// <summary>
/// TASK-1140: <c>MongoViewManager.EnsureAsync(null)</c> throws <see cref="ArgumentNullException"/>, as the RavenDB,
/// Elasticsearch and Cosmos DB managers do; it threw a <see cref="NullReferenceException"/>. No server is contacted.
/// </summary>
public class Task1140MongoEnsureNullTests
{
    [Fact]
    public async Task A_null_definition_is_refused_by_name()
    {
        var database = new MongoClient("mongodb://127.0.0.1:1").GetDatabase("unused");
        await new MongoViewManager(database).Invoking(m => m.EnsureAsync(null!))
            .Should().ThrowAsync<ArgumentNullException>().WithParameterName("definition");
    }
}
