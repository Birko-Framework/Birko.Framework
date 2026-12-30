using System; using FluentAssertions; using Xunit;
using Birko.Redis;
namespace Birko.Redis.Tests;
/// <summary>TASK-183: SH-L262, L263, L267.</summary>
public class Task183RedisSettingsTests
{
    [Fact] public void GetConnectionString_is_virtual()
        => typeof(RedisSettings).GetMethod(nameof(RedisSettings.GetConnectionString), Type.EmptyTypes)!.IsVirtual.Should().BeTrue();
    [Fact] public void An_empty_host_is_localhost()
        => new RedisSettings { Location = "" }.GetConnectionString().Should().StartWith("localhost:6379");
    [Fact] public void A_negative_database_index_is_refused()
    {
        var act = () => new RedisSettings { Database = -1 };
        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("Database");
        new RedisSettings { Database = 20 }.Database.Should().Be(20); // a server configured with more than 16
    }
}
