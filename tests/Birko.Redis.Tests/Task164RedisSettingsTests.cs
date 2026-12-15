using Birko.Configuration;
using Birko.Redis;
using FluentAssertions;
using Xunit;

namespace Birko.Redis.Tests
{
    /// <summary>TASK-164: the medium settings findings that live in RedisSettings.</summary>
    public class Task164RedisSettingsTests
    {
        /// <summary>SH-M275: a source that is not a RedisSettings still gives its base fields; it used to give nothing, so
        /// the target stayed at localhost:6379.</summary>
        [Fact]
        public void A_plain_settings_source_gives_its_base_fields()
        {
            var target = new RedisSettings();

            target.LoadFrom((Settings)new RemoteSettings("redis.example", "ignored", "u", "p", 6380));

            target.Location.Should().Be("redis.example");
        }

        /// <summary>SH-M288: the key prefix and a raw connection string are part of the identity, the latter hashed so the
        /// password does not appear in the id.</summary>
        [Fact]
        public void Key_prefix_and_raw_connection_string_are_part_of_the_identity()
        {
            var plain = new RedisSettings();
            var prefixed = new RedisSettings { KeyPrefix = "tenant-a:" };
            var raw = new RedisSettings { RawConnectionString = "other:6379,password=secret" };

            prefixed.GetId().Should().NotBe(plain.GetId());
            raw.GetId().Should().NotBe(plain.GetId());
            raw.GetId().Should().NotContain("secret");
            new RedisSettings { KeyPrefix = "tenant-a:" }.GetId().Should().Be(prefixed.GetId());
        }
    }
}
