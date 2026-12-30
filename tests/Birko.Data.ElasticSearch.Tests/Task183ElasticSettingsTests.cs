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
}
