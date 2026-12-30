using Birko.Data.Migrations.ElasticSearch.Settings;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Migrations.ElasticSearch.Tests;

/// <summary>TASK-178, SH-L183 (rule 55): a setting nothing read is gone rather than accepted and ignored.</summary>
public class Task178EsMigrationSettingsTests
{
    [Fact]
    public void UseAliases_is_gone() => typeof(ElasticSearchMigrationSettings).GetProperty("UseAliases").Should().BeNull();
}
