using System.Linq;
using Birko.Data.Patterns.Schema;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Migrations.Tests;

/// <summary>
/// TASK-298 (EPIC-014): a migration could declare a column default (<c>WithField(..., defaultValue: x)</c>,
/// <c>FieldDescriptor.DefaultValue</c>), and all six schema builders (SQL, CosmosDB, Elasticsearch, InfluxDB, MongoDB,
/// RavenDB) accepted it and dropped it, so the author got a column with no default and no error. Nothing on the model
/// side declares a default either. The user's decision (2026-12-07): remove the option, so a migration that sets one does
/// not compile rather than silently losing it. These tests fail if the option comes back.
/// </summary>
public class Task298NoColumnDefaultTests
{
    [Fact]
    public void WithField_takes_no_default_value()
    {
        var parameters = typeof(ICollectionBuilder).GetMethods()
            .Where(m => m.Name == nameof(ICollectionBuilder.WithField))
            .SelectMany(m => m.GetParameters())
            .Select(p => p.Name);

        parameters.Should().NotContain(n => n!.Contains("default", System.StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_field_descriptor_carries_no_default_value()
    {
        typeof(FieldDescriptor).GetProperties().Select(p => p.Name)
            .Should().NotContain(n => n.Contains("Default", System.StringComparison.Ordinal));
    }
}
