using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Models;
using Birko.Data.Views;
using FluentAssertions;
using Nest;
using IndexSettings = Birko.Data.ElasticSearch.Stores.IndexSettings;
using Settings = Birko.Data.ElasticSearch.Stores.Settings;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Views.Tests;

/// <summary>
/// TASK-1036 (CR-M276), live: an on-the-fly view over a Birko store reads the index that store writes. The view named its
/// source index on its own (<c>StorageName.Of(type)</c>, lower-cased), with no <c>Settings.Name</c> prefix, no
/// <c>IndexSettings</c> and no sanitizing, so over any store it read an index nobody wrote and found nothing. It now names
/// it through the store's producer, <see cref="Settings.IndexNameFor"/>, given the store's settings.
/// <para>Gated on <c>BIRKO_ES_URL</c>; set <c>BIRKO_REQUIRE_LIVE</c> to make its absence a failure.</para>
/// </summary>
public sealed class Task1036EsViewStoreIndexLiveTests : IDisposable
{
    private static readonly HttpClient Http = new();
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_ES_URL");
    private readonly ITestOutputHelper _output;
    private readonly string _prefix = "birko1036" + Guid.NewGuid().ToString("N")[..12];

    public Task1036EsViewStoreIndexLiveTests(ITestOutputHelper output) => _output = output;

    public class T1036Order : AbstractModel
    {
        public string? Code { get; set; }
        public int Qty { get; set; }
    }

    /// <summary>A [Table] name the store sanitizes (a space): the view must sanitize it the same way.</summary>
    [System.ComponentModel.DataAnnotations.Schema.Table("T1036 Spaced")]
    public class T1036Spaced : AbstractModel
    {
        public string? Code { get; set; }
    }

    public class CodeView { public string? Code { get; set; } }

    private bool Ready()
    {
        if (!string.IsNullOrWhiteSpace(Url)) return true;
        const string message = "SKIPPED: no live Elasticsearch. Set BIRKO_ES_URL; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Url)) return;
        try { Http.DeleteAsync(Url!.TrimEnd('/') + "/" + _prefix + "*").GetAwaiter().GetResult(); } catch { }
    }

    private Settings StoreSettings(params IndexSettings[] indexes)
        => new() { Location = Url!, Name = _prefix, IndexSettings = indexes };

    private static async Task Write<T>(Settings settings, params T[] items) where T : AbstractModel
    {
        var store = new AsyncElasticSearchStore<T>();
        store.SetSettings(settings);
        foreach (var item in items) await store.CreateAsync(item, null, CancellationToken.None);
        Http.PostAsync(settings.Location.TrimEnd('/') + "/_refresh", null).GetAwaiter().GetResult().EnsureSuccessStatusCode();
    }

    private static ViewDefinition CodesOf<T>(System.Linq.Expressions.Expression<Func<T, string?>> code) where T : class
        => new ViewDefinitionBuilder<CodeView>().From<T>().Select(code, v => v.Code).Build();

    [Fact]
    public async Task An_on_the_fly_view_reads_what_a_prefixed_store_wrote()
    {
        if (!Ready()) return;
        var settings = StoreSettings();
        await Write(settings, new T1036Order { Guid = Guid.NewGuid(), Code = "a", Qty = 1 }, new T1036Order { Guid = Guid.NewGuid(), Code = "b", Qty = 2 });

        var view = new ElasticSearchViewStore<CodeView>(new ElasticClient(new ConnectionSettings(new Uri(Url!))), CodesOf<T1036Order>(o => o.Code), settings);

        (await view.QueryAsync()).Select(v => v.Code).Should().BeEquivalentTo("a", "b");
        (await view.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task The_view_follows_the_stores_IndexSettings_name()
    {
        if (!Ready()) return;
        var settings = StoreSettings(new IndexSettings { TypeName = typeof(T1036Order).FullName!, Name = "custom_orders" });
        await Write(settings, new T1036Order { Guid = Guid.NewGuid(), Code = "x", Qty = 3 });

        var view = new ElasticSearchViewStore<CodeView>(new ElasticClient(new ConnectionSettings(new Uri(Url!))), CodesOf<T1036Order>(o => o.Code), settings);

        (await view.QueryAsync()).Should().ContainSingle().Which.Code.Should().Be("x");
    }

    [Fact]
    public async Task The_view_sanitizes_a_table_name_as_the_store_does()
    {
        if (!Ready()) return;
        var settings = StoreSettings();
        await Write(settings, new T1036Spaced { Guid = Guid.NewGuid(), Code = "s" });

        var view = new ElasticSearchViewStore<CodeView>(new ElasticClient(new ConnectionSettings(new Uri(Url!))), CodesOf<T1036Spaced>(o => o.Code), settings);

        (await view.QueryAsync()).Should().ContainSingle().Which.Code.Should().Be("s");
    }

    [Fact]
    public void A_persistent_named_view_keeps_its_own_index()
    {
        var definition = new ViewDefinitionBuilder<CodeView>().From<T1036Order>().Select<T1036Order, string?>(o => o.Code, v => v.Code)
            .HasName("t1036_summary").HasQueryMode(ViewQueryMode.Persistent).Build();

        ElasticSearchViewIndexResolver.Resolve(definition, new Settings { Location = "http://unused", Name = "prefix" })
            .Should().Be("t1036_summary", "a persistent view's index is its own, named after it, not the source store's");
    }
}
