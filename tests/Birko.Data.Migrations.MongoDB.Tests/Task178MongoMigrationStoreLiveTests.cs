using System;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.MongoDB;
using FluentAssertions;
using MongoDB.Bson;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Migrations.MongoDB.Tests;

/// <summary>TASK-178, SH-L184: the unique Version index is ensured on an existing collection too. Gated on BIRKO_MONGO_HOST.</summary>
public class Task178MongoMigrationStoreLiveTests
{
    private readonly ITestOutputHelper _output;
    public Task178MongoMigrationStoreLiveTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public async Task An_existing_collection_without_the_index_gets_it()
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            const string message = "SKIPPED: no live MongoDB. Set BIRKO_MONGO_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            _output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var settings = new Birko.Data.MongoDB.Stores.Settings(host, "birko_task178_" + Guid.NewGuid().ToString("N"));
        var client = new MongoDBClient(settings);
        try
        {
            var migrationSettings = new Settings.MongoMigrationSettings();
            await client.Database.CreateCollectionAsync(migrationSettings.MigrationsCollection); // made without the index

            new MongoMigrationStore(client.Database, migrationSettings).Initialize();

            var indexes = global::MongoDB.Driver.IAsyncCursorExtensions.ToList(
                client.Database.GetCollection<BsonDocument>(migrationSettings.MigrationsCollection).Indexes.List());
            indexes.Should().Contain(i => i.Contains("unique") && i["unique"].AsBoolean, "the unique Version index was created on the existing collection");
        }
        finally
        {
            await client.Database.Client.DropDatabaseAsync(settings.Name);
        }
    }
}
