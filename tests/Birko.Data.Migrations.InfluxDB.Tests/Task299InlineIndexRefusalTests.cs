using System;
using Birko.Data.Migrations.InfluxDB.Context;
using Birko.Data.Patterns.Schema;
using FluentAssertions;
using InfluxDB.Client;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Migrations.InfluxDB.Tests;

/// <summary>TASK-299: an index declared on a field descriptor is refused by this collection builder, naming CreateIndex, never accepted and dropped.</summary>
public sealed class Task299InlineIndexRefusalTests : IDisposable
{
    private const string Org = "birko";
    private readonly ITestOutputHelper _output;
    private readonly string _bucket = "t299" + Guid.NewGuid().ToString("N").Substring(0, 8);
    private InfluxDBClient? _client;

    public Task299InlineIndexRefusalTests(ITestOutputHelper output) => _output = output;

    private InfluxDBClient? Client()
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_INFLUX_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            const string message = "SKIPPED: no live InfluxDB. Set BIRKO_INFLUX_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            _output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return null;
        }
        var port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_INFLUX_PORT"), out var p) ? p : 8086;
        var user = Environment.GetEnvironmentVariable("BIRKO_INFLUX_USER") ?? "birko";
        var password = Environment.GetEnvironmentVariable("BIRKO_INFLUX_PASSWORD") ?? "birkopassword";
        return _client = new InfluxDBClient(new InfluxDBClientOptions($"http://{host}:{port}") { Username = user, Password = password });
    }

    public void Dispose()
    {
        if (_client == null) return;
        try { new InfluxDBSchemaBuilder(_client, Org).DropCollection(_bucket); } catch { }
        _client.Dispose();
    }

    [Fact]
    public void An_inline_index_is_refused()
    {
        var client = Client();
        if (client == null) return;
        var field = new FieldDescriptor { Name = "Code", Type = FieldType.String };
        field.Indexes.Add(new FieldIndex("ix_code", 0, false, false));
        var collection = new InfluxDBSchemaBuilder(client, Org).CreateCollection(_bucket);

        var act = () => collection.WithField(field);

        act.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("ix_code").And.Contain("CreateIndex");
    }
}
