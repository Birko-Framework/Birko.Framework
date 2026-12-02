using Birko.Data.SQL.Fields;
using Birko.Security.OAuth.Server.Models.Persistence;
using FluentAssertions;
using Xunit;

namespace Birko.Security.OAuth.Server.StoreFactory.Tests;

/// <summary>
/// TASK-1037 (the user's follow-up, 2026-12-02) — <see cref="OAuthClientEntity"/> derives from the plain log model, so its
/// audit times were wall clocks on SQL. It is marked <c>[UtcTimestamps]</c> now: instants, read back as UTC.
/// </summary>
public class Task1037OAuthClientUtcTests
{
    [Fact]
    public void The_client_entity_maps_its_audit_times_as_instants()
    {
        Load("CreatedAt").Should().BeOfType<UtcDateTimeField>();
        Load("UpdatedAt").Should().BeOfType<UtcDateTimeField>();
        Load("PrevUpdatedAt").Should().BeOfType<NullableUtcDateTimeField>();
    }

    private static AbstractField Load(string property)
        => Assert.Single(Birko.Data.SQL.DataBase.LoadField(typeof(OAuthClientEntity).GetProperty(property)!, typeof(OAuthClientEntity)));
}
