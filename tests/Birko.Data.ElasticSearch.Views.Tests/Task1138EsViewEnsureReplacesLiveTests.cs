using System;
using System.Net.Http;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Views;
using Birko.Data.Views;
using FluentAssertions;
using Nest;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Views.Tests;

/// <summary>
/// TASK-1138 (the user's decision), live: Ensure on an Elasticsearch persistent view replaces an existing destination
/// index, as the SQL, MongoDB and RavenDB managers replace their view, so a changed definition takes effect; what an
/// external process wrote into it is gone. It returned once the index existed.
/// <para>Gated on <c>BIRKO_ES_URL</c>; set <c>BIRKO_REQUIRE_LIVE</c> to make its absence a failure.</para>
/// </summary>
public sealed class Task1138EsViewEnsureReplacesLiveTests(ITestOutputHelper output) : IDisposable
{
    private static readonly HttpClient Http = new();
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_ES_URL");
    private readonly string _name = "birko1138" + Guid.NewGuid().ToString("N")[..12];

    public class Source { public string? Code { get; set; } }
    public class CodeView { public string? Code { get; set; } }

    private bool Ready()
    {
        if (!string.IsNullOrWhiteSpace(Url)) return true;
        const string message = "SKIPPED: no live Elasticsearch. Set BIRKO_ES_URL; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Url)) return;
        try { Http.DeleteAsync(Url!.TrimEnd('/') + "/" + _name).GetAwaiter().GetResult(); } catch { }
    }

    [Fact]
    public async Task Ensure_on_an_existing_index_replaces_it()
    {
        if (!Ready()) return;
        var client = new ElasticClient(new ConnectionSettings(new Uri(Url!)));
        var definition = new ViewDefinitionBuilder<CodeView>().From<Source>().Select<Source, string?>(s => s.Code, v => v.Code)
            .HasName(_name).HasQueryMode(ViewQueryMode.Persistent).Build();
        var manager = new ElasticSearchViewManager(client);

        await manager.EnsureAsync(definition);
        (await client.IndexAsync(new CodeView { Code = "old" }, i => i.Index(_name).Refresh(Elasticsearch.Net.Refresh.True))).IsValid.Should().BeTrue();
        (await client.CountAsync<CodeView>(c => c.Index(_name))).Count.Should().Be(1);

        await manager.EnsureAsync(definition);

        (await manager.ExistsAsync(_name)).Should().BeTrue();
        (await client.CountAsync<CodeView>(c => c.Index(_name))).Count.Should().Be(0, "the index was deleted and created again");
    }
}
