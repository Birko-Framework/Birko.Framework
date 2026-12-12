using System.Text.Json;
using Birko.Configuration;
using FluentAssertions;
using Xunit;

namespace Birko.Configuration.Tests;

/// <summary>
/// TASK-033: the settings chain every store and connector is configured through (ISettings → Settings →
/// PasswordSettings → RemoteSettings; the SQL and document-store settings derive from these in their own projects,
/// and are tested there). Pins the chain's shape and that each level survives a JSON round-trip, which is how a
/// consumer's configuration reaches it.
/// </summary>
public class SettingsChainTests
{
    [Fact]
    public void Each_level_is_the_one_above_it()
    {
        typeof(Settings).Should().Implement<ISettings>();
        typeof(PasswordSettings).Should().BeDerivedFrom<Settings>();
        typeof(RemoteSettings).Should().BeDerivedFrom<PasswordSettings>();
    }

    [Fact]
    public void The_chain_constructs_through_every_level()
    {
        ISettings settings = new RemoteSettings("db.local", "orders", "app", "secret", 5432, useSecure: true);
        var remote = (RemoteSettings)settings;
        remote.Location.Should().Be("db.local");
        remote.Name.Should().Be("orders");
        remote.Password.Should().Be("secret");
        remote.UserName.Should().Be("app");
        remote.Port.Should().Be(5432);
        remote.UseSecure.Should().BeTrue();
        settings.GetId().Should().Be("db.local:orders:app:5432");
    }

    [Fact]
    public void Settings_round_trips_through_JSON()
    {
        var s = new Settings("C:/data", "store");
        JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s)).Should().BeEquivalentTo(s);
    }

    [Fact]
    public void PasswordSettings_round_trips_through_JSON_password_included()
    {
        var s = new PasswordSettings("C:/data", "store", "pw");
        JsonSerializer.Deserialize<PasswordSettings>(JsonSerializer.Serialize(s)).Should().BeEquivalentTo(s);
    }

    [Fact]
    public void RemoteSettings_round_trips_through_JSON()
    {
        var s = new RemoteSettings("db.local", "orders", "app", "secret", 5432, useSecure: true);
        var back = JsonSerializer.Deserialize<RemoteSettings>(JsonSerializer.Serialize(s))!;
        back.Should().BeEquivalentTo(s);
        back.GetId().Should().Be(s.GetId());
    }

    [Fact]
    public void A_PasswordSettings_read_from_JSON_without_a_password_has_an_empty_one_not_null()
    {
        var back = JsonSerializer.Deserialize<PasswordSettings>("{\"Location\":\"x\",\"Name\":\"y\"}")!;
        back.Password.Should().BeEmpty();
    }
}
