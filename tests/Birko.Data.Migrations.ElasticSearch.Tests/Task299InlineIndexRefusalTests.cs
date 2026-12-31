using System;
using Birko.Data.Migrations.ElasticSearch.Context;
using Birko.Data.Patterns.Schema;
using FluentAssertions;
using Nest;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Migrations.ElasticSearch.Tests;

/// <summary>TASK-299: an index declared on a field descriptor is refused by this collection builder, naming CreateIndex, never accepted and dropped.</summary>
public sealed class Task299InlineIndexRefusalTests : IDisposable
{
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_ES_URL");
    private readonly ITestOutputHelper _output;
    private readonly string _index = "t299-" + Guid.NewGuid().ToString("N").Substring(0, 8);
    private ElasticClient? _client;

    public Task299InlineIndexRefusalTests(ITestOutputHelper output) => _output = output;

    private ElasticClient? Client()
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            const string message = "SKIPPED: no live ElasticSearch. Set BIRKO_ES_URL; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            _output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return null;
        }
        return _client = new ElasticClient(new ConnectionSettings(new Uri(Url!)));
    }

    public void Dispose() { try { _client?.Indices.Delete(_index); } catch { } }

    [Fact]
    public void An_inline_index_is_refused()
    {
        var client = Client();
        if (client == null) return;
        var field = new FieldDescriptor { Name = "Code", Type = Birko.Data.Patterns.Schema.FieldType.String };
        field.Indexes.Add(new FieldIndex("ix_code", 0, false, false));
        var collection = new ElasticSearchSchemaBuilder(client).CreateCollection(_index);

        var act = () => collection.WithField(field);

        act.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("ix_code").And.Contain("CreateIndex");
    }
}
