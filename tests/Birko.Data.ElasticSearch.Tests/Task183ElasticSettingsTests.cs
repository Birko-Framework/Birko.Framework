using System; using FluentAssertions; using Xunit;
namespace Birko.Data.ElasticSearch.Tests;
/// <summary>TASK-183: SH-L260.</summary>
public class Task183ElasticSettingsTests
{
    [Fact] public void Index_settings_are_never_null_and_the_id_composes()
    {
        var s = new Birko.Data.ElasticSearch.Stores.Settings();
        s.IndexSettings.Should().NotBeNull().And.BeEmpty();
        var index = new Birko.Data.ElasticSearch.Stores.IndexSettings();
        index.TypeName.Should().NotBeNull(); index.Name.Should().NotBeNull();
        s.Invoking(x => x.GetId()).Should().NotThrow();
    }

    private sealed class Doc183 { }

    [Fact] // an IndexSettings with no Name falls back to the default index name, as it did when Name was null
    public void An_index_settings_without_a_name_uses_the_default_index_name()
    {
        var s = new Birko.Data.ElasticSearch.Stores.Settings { Name = "app",
            IndexSettings = new[] { new Birko.Data.ElasticSearch.Stores.IndexSettings { TypeName = typeof(Doc183).FullName!, MaxTermsCount = 5 } } };
        var unnamed = Birko.Data.ElasticSearch.Stores.ElasticSearchStoreHelper.ResolveIndexName(s, typeof(Doc183));
        var plain = Birko.Data.ElasticSearch.Stores.ElasticSearchStoreHelper.ResolveIndexName(new Birko.Data.ElasticSearch.Stores.Settings { Name = "app" }, typeof(Doc183));
        unnamed.Should().Be(plain).And.NotBe("app_");
    }
}
