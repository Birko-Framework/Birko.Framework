using System;
using Birko.Models.ValueObjects;
using Birko.Serialization.Json;
using FluentAssertions;
using Xunit;

namespace Birko.Models.Tests;

/// <summary>
/// TASK-031: the value objects are immutable, with one public constructor and no setters, so a JSON round-trip only
/// works because System.Text.Json binds the constructor's parameters by name. These pin that through the framework's
/// own serializer (camelCase), and that a deserialized value goes through the constructor's invariants.
/// </summary>
public class ValueObjectJsonTests
{
    private static readonly SystemJsonSerializer Json = new();

    private static T RoundTrip<T>(T value) where T : class
    {
        var text = Json.Serialize(value);
        var back = Json.Deserialize<T>(text);
        back.Should().NotBeNull(text);
        return back!;
    }

    [Fact]
    public void Money_round_trips_amount_and_currency()
    {
        var money = new Money(1234.5678m, "EUR");
        Json.Serialize(money).Should().Be("{\"amount\":1234.5678,\"currencyCode\":\"EUR\"}");
        RoundTrip(money).Should().Be(money);
    }

    [Fact]
    public void Money_from_JSON_still_refuses_a_blank_currency()
    {
        var act = () => Json.Deserialize<Money>("{\"amount\":1,\"currencyCode\":\" \"}");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MoneyWithTax_round_trips_values_and_nulls()
    {
        RoundTrip(MoneyWithTax.FromNetAndVat(100m, 20m)).Should().Be(MoneyWithTax.FromNetAndVat(100m, 20m));
        RoundTrip(MoneyWithTax.Empty).Should().Be(MoneyWithTax.Empty);
        RoundTrip(new MoneyWithTax(10m, null, 20m)).Should().Be(new MoneyWithTax(10m, null, 20m));
    }

    [Fact]
    public void Percentage_round_trips()
    {
        RoundTrip(new Percentage(12.5m)).Should().Be(new Percentage(12.5m));
        RoundTrip(Percentage.Zero).Should().Be(Percentage.Zero);
    }

    [Fact]
    public void PostalAddress_round_trips_with_and_without_a_state()
    {
        var withState = new PostalAddress("Main", "12", "Springfield", "12345", "US", "IL");
        var withoutState = new PostalAddress("Hlavná", "1", "Košice", "040 01", "SK");
        RoundTrip(withState).Should().Be(withState);
        RoundTrip(withoutState).Should().Be(withoutState);
        RoundTrip(withoutState).State.Should().BeNull();
    }

    [Fact]
    public void PostalAddress_from_JSON_still_refuses_a_missing_required_field()
    {
        var act = () => Json.Deserialize<PostalAddress>("{\"street\":\"Main\",\"streetNumber\":\"1\",\"zip\":\"1\",\"country\":\"SK\"}");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Quantity_round_trips_amount_and_unit()
    {
        var q = new Quantity(2.75m, "kg");
        RoundTrip(q).Should().Be(q);
    }
}
