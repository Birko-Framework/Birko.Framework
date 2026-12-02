using System;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.MongoDB.Serialization;
using Birko.Data.MongoDB.Stores;
using FluentAssertions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Tests.Serialization;

/// <summary>
/// TASK-1045 — on MongoDB an <c>Unspecified</c> <see cref="DateTime"/> is stored as the clock reading it was given, as on
/// every other backend. Before, the driver took it as the machine's local time: on UTC+1, 10:00 was stored and read back
/// as 09:00 (08:00 in summer). A <c>Local</c> value is converted and a <c>Utc</c> one kept, as before, and every value
/// reads back <c>Utc</c>, as before (the user's decision). The shift exists only off UTC, so these tests are red on a
/// non-UTC machine without the fix and green either way on a UTC one; CI's MongoDB job runs with
/// <c>TZ=Europe/Bratislava</c> for that reason.
/// </summary>
public sealed class Task1045DateTimeTests
{
    public Task1045DateTimeTests() => MongoSerialization.EnsureRegistered();

    public sealed class Clock : AbstractLogModel
    {
        public DateTime At { get; set; }
        public DateTime? Maybe { get; set; }

        [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
        public DateTime Opted { get; set; }
    }

    private static readonly DateTime Ten = new(2026, 6, 1, 10, 0, 0);
    private static readonly DateTime TenUtc = DateTime.SpecifyKind(Ten, DateTimeKind.Utc);
    private static readonly DateTime TenLocal = DateTime.SpecifyKind(Ten, DateTimeKind.Local);

    private static (BsonDocument Doc, Clock Back) RoundTrip(Clock clock)
    {
        var doc = clock.ToBsonDocument();
        return (doc, BsonSerializer.Deserialize<Clock>(doc));
    }

    [Fact]
    public void An_unspecified_DateTime_is_stored_as_the_clock_reading_given()
    {
        var (doc, back) = RoundTrip(new Clock { At = Ten, Maybe = Ten, CreatedAt = Ten });

        doc["At"].ToUniversalTime().Should().Be(TenUtc, "it names no zone, so it is not shifted by the machine's offset");
        doc["Maybe"].ToUniversalTime().Should().Be(TenUtc);
        doc["CreatedAt"].ToUniversalTime().Should().Be(TenUtc);
        back.At.Should().Be(TenUtc);
        back.At.Kind.Should().Be(DateTimeKind.Utc, "every value reads back Utc, as before");
        back.Maybe.Should().Be(TenUtc);
    }

    [Fact]
    public void A_utc_DateTime_is_stored_and_read_back_unchanged()
    {
        var (doc, back) = RoundTrip(new Clock { At = TenUtc, CreatedAt = TenUtc });

        doc["At"].ToUniversalTime().Should().Be(TenUtc);
        back.At.Should().Be(TenUtc);
        back.CreatedAt.Should().Be(TenUtc);
        back.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void A_local_DateTime_is_converted_to_utc_as_before()
    {
        var (doc, back) = RoundTrip(new Clock { At = TenLocal });

        doc["At"].ToUniversalTime().Should().Be(TenLocal.ToUniversalTime(), "a local value names its zone");
        back.At.Should().Be(TenLocal.ToUniversalTime());
    }

    [Fact]
    public void A_null_nullable_DateTime_stays_null()
    {
        var (doc, back) = RoundTrip(new Clock { At = Ten });

        doc["Maybe"].IsBsonNull.Should().BeTrue();
        back.Maybe.Should().BeNull();
    }

    [Fact]
    public void A_member_that_declares_its_own_options_keeps_them()
    {
        var map = BsonClassMap.LookupClassMap(typeof(Clock));
        map.GetMemberMap(nameof(Clock.Opted)).GetSerializer().Should().NotBeSameAs(BirkoDateTimeSerializer.Instance);
        map.GetMemberMap(nameof(Clock.At)).GetSerializer().Should().BeSameAs(BirkoDateTimeSerializer.Instance);

        var (_, back) = RoundTrip(new Clock { Opted = TenLocal });
        back.Opted.Kind.Should().Be(DateTimeKind.Local, "[BsonDateTimeOptions] is the driver's, not Birko's");
    }
}

/// <summary>TASK-1045 against a live MongoDB: the store keeps the clock reading, and a filter on it matches.</summary>
/// <remarks>Gated on <c>BIRKO_MONGO_HOST</c>; set <c>BIRKO_REQUIRE_LIVE</c> to make its absence a failure.</remarks>
public sealed class Task1045DateTimeLiveTests(ITestOutputHelper output)
{
    public sealed class Appointment : AbstractLogModel
    {
        public DateTime At { get; set; }
    }

    private string? ResolveHost()
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");
        if (!string.IsNullOrWhiteSpace(host)) return host;
        const string message = "SKIPPED: no live MongoDB. Set BIRKO_MONGO_HOST to exercise this test; "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return null;
    }

    [Fact]
    public async Task An_unspecified_clock_reading_round_trips_through_the_store_and_its_filter_matches()
    {
        var host = ResolveHost();
        if (host == null) return;
        var settings = new Settings(host, "birko_task1045_" + Guid.NewGuid().ToString("N"));
        var store = new AsyncMongoDBStore<Appointment>();
        store.SetSettings(settings);
        var ten = new DateTime(2026, 6, 1, 10, 0, 0);
        output.WriteLine($"machine offset {TimeZoneInfo.Local.GetUtcOffset(ten)}");

        try
        {
            var stamped = DateTime.UtcNow;
            var guid = await store.CreateAsync(new Appointment { At = ten, CreatedAt = stamped });

            var read = await store.ReadAsync(guid);
            read!.At.Should().Be(DateTime.SpecifyKind(ten, DateTimeKind.Utc), "10:00 stays 10:00 whatever the machine's offset");
            read.CreatedAt.Should().BeCloseTo(stamped, TimeSpan.FromMilliseconds(1), "a UtcNow stamp is unchanged");
            read.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
            (await store.CountAsync(x => x.At == ten)).Should().Be(1);
            (await store.CountAsync(x => x.At > ten.AddMinutes(-1) && x.At < ten.AddMinutes(1))).Should().Be(1);
        }
        finally
        {
            await new Birko.Data.MongoDB.MongoDBClient(settings).Database.Client.DropDatabaseAsync(settings.Name);
        }
    }
}
