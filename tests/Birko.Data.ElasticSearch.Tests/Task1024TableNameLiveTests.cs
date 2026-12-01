using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Net.Http;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Tests;

/// <summary>
/// TASK-1024, live Elasticsearch: a type carrying the BCL <c>[Table]</c> is stored in <c>{prefix}_{that name}</c> (as on
/// SQL), explicit <c>IndexSettings</c> still win, and a type without it keeps the class name. Gated on <c>BIRKO_ES_URL</c>.
/// </summary>
public sealed class Task1024TableNameLiveTests : IDisposable
{
    [Table("task1024_rows")]
    public sealed class TabledDoc : AbstractModel
    {
        public string? Name { get; set; }
    }

    public sealed class PlainDoc : AbstractModel
    {
        public string? Name { get; set; }
    }

    private static readonly HttpClient Http = new();
    private readonly ElasticLive _live;
    public Task1024TableNameLiveTests(ITestOutputHelper output) => _live = new ElasticLive(output);
    public void Dispose() => _live.Dispose();

    private static async Task<bool> IndexExists(string name) =>
        (await Http.SendAsync(new HttpRequestMessage(HttpMethod.Head,
            Environment.GetEnvironmentVariable("BIRKO_ES_URL")!.TrimEnd('/') + "/" + name))).IsSuccessStatusCode;

    [Fact]
    public async Task A_Table_type_lands_in_the_index_of_that_name_and_reads_back()
    {
        if (!_live.Ready()) return;
        var settings = _live.NewSettings();
        var store = new AsyncElasticSearchStore<TabledDoc>();
        store.SetSettings(settings);

        var id = await store.CreateAsync(new TabledDoc { Name = "a" });

        (await IndexExists($"{settings.Name}_task1024_rows")).Should().BeTrue();
        (await IndexExists($"{settings.Name}_tableddoc")).Should().BeFalse();
        ElasticLive.Refresh();   // near-real-time: a write is searchable after a refresh
        (await store.ReadAsync(id))!.Name.Should().Be("a");
    }

    [Fact]
    public async Task Explicit_IndexSettings_still_win()
    {
        if (!_live.Ready()) return;
        var settings = _live.NewSettings();
        settings.IndexSettings = new List<IndexSettings> { new() { TypeName = typeof(TabledDoc).FullName!, Name = "explicit_rows" } };
        var store = new AsyncElasticSearchStore<TabledDoc>();
        store.SetSettings(settings);

        await store.CreateAsync(new TabledDoc { Name = "x" });

        (await IndexExists($"{settings.Name}_explicit_rows")).Should().BeTrue();
        (await IndexExists($"{settings.Name}_task1024_rows")).Should().BeFalse();
    }

    [Fact]
    public async Task A_type_without_Table_keeps_its_class_name()
    {
        if (!_live.Ready()) return;
        var settings = _live.NewSettings();
        var store = new AsyncElasticSearchStore<PlainDoc>();
        store.SetSettings(settings);

        await store.CreateAsync(new PlainDoc { Name = "p" });

        (await IndexExists($"{settings.Name}_plaindoc")).Should().BeTrue();
    }
}
