using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Contracts.Tests;

/// <summary>
/// TASK-033: every model and store in the framework and its consumers implements these, so a rename, a removed member
/// or a changed type breaks them all at once. This pins each contract's shape (member names and types), so such a
/// change fails here first and on purpose.
/// </summary>
public class ContractShapeTests
{
    private static string Shape(Type t) => string.Join(", ", t.GetProperties().OrderBy(p => p.Name)
        .Select(p => $"{p.PropertyType.Name}{(Nullable.GetUnderlyingType(p.PropertyType) is { } u ? $"<{u.Name}>" : "")} {p.Name}"));

    [Fact]
    public void IGuidEntity_is_a_nullable_Guid() =>
        Shape(typeof(IGuidEntity)).Should().Be("Nullable`1<Guid> Guid");

    [Fact]
    public void ITimestamped_has_created_updated_and_previous_updated() =>
        Shape(typeof(ITimestamped)).Should().Be("DateTime CreatedAt, Nullable`1<DateTime> PrevUpdatedAt, DateTime UpdatedAt");

    [Fact]
    public void ILogEntity_is_a_guid_entity_with_timestamps_and_nothing_more()
    {
        typeof(ILogEntity).GetInterfaces().Should().BeEquivalentTo(new[] { typeof(IGuidEntity), typeof(ITimestamped) });
        typeof(ILogEntity).GetProperties(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.Instance).Should().BeEmpty();
    }

    [Fact]
    public void IDefault_is_one_bool() => Shape(typeof(IDefault)).Should().Be("Boolean IsDefault");

    [Fact]
    public void ILoadable_and_ICopyable_are_one_method_each()
    {
        var load = typeof(ILoadable<>).GetMethods().Should().ContainSingle().Subject;
        load.Name.Should().Be("LoadFrom");
        load.ReturnType.Should().Be(typeof(void));
        load.GetParameters().Single().ParameterType.Should().Be(typeof(ILoadable<>).GetGenericArguments()[0]);

        var copy = typeof(ICopyable<>).GetMethods().Should().ContainSingle().Subject;
        copy.Name.Should().Be("CopyTo");
        copy.ReturnType.Should().Be(typeof(ICopyable<>).GetGenericArguments()[0]);
    }

    [Fact]
    public void RetryPolicy_round_trips_through_JSON()
    {
        var policy = new RetryPolicy { MaxRetries = 7, BaseDelay = TimeSpan.FromMilliseconds(250), MaxDelay = TimeSpan.FromSeconds(30),
            UseExponentialBackoff = false, BackoffMultiplier = 1.5, AddJitter = true };
        var back = JsonSerializer.Deserialize<RetryPolicy>(JsonSerializer.Serialize(policy))!;
        back.Should().BeEquivalentTo(policy);
    }

    [Fact]
    public void A_RetryPolicy_read_from_partial_JSON_keeps_the_defaults_it_does_not_name()
    {
        var back = JsonSerializer.Deserialize<RetryPolicy>("{\"MaxRetries\":1}")!;
        back.MaxRetries.Should().Be(1);
        back.Should().BeEquivalentTo(new RetryPolicy { MaxRetries = 1 });
    }
}
