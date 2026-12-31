using System;
using Birko.Data.Migrations.MongoDB.Context;
using Birko.Data.Patterns.Schema;
using FluentAssertions;
using MongoDB.Driver;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Migrations.MongoDB.Tests;

/// <summary>TASK-299: an index declared on a field descriptor is refused by this collection builder, naming CreateIndex, never accepted and dropped.</summary>
public sealed class Task299InlineIndexRefusalTests : IDisposable
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MONGO_PORT"), out var p) ? p : 27017;
    private static string Database => Environment.GetEnvironmentVariable("BIRKO_MONGO_DB") ?? "birkoview";
    private readonly ITestOutputHelper _output;
    private readonly string _collection = "T299" + Guid.NewGuid().ToString("N").Substring(0, 8);

    public Task299InlineIndexRefusalTests(ITestOutputHelper output) => _output = output;

    private IMongoDatabase Db() => new MongoClient($"mongodb://{Host}:{Port}").GetDatabase(Database);

    public void Dispose() { if (!string.IsNullOrWhiteSpace(Host)) try { Db().DropCollection(_collection); } catch { } }

    [Fact]
    public void An_inline_index_is_refused()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            const string message = "SKIPPED: no live MongoDB. Set BIRKO_MONGO_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            _output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var field = new FieldDescriptor { Name = "Code", Type = FieldType.String };
        field.Indexes.Add(new FieldIndex("ix_code", 0, false, false));
        var collection = new MongoSchemaBuilder(Db(), null).CreateCollection(_collection);

        var act = () => collection.WithField(field);

        act.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("ix_code").And.Contain("CreateIndex");
    }
}
