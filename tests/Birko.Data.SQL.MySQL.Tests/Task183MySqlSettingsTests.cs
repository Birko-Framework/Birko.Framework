using System; using FluentAssertions; using Xunit;
using Birko.Data.SQL.MySQL.Stores;
namespace Birko.Data.SQL.MySQL.Tests;
/// <summary>TASK-183: SH-L251, L255, L264.</summary>
public class Task183MySqlSettingsTests
{
    [Fact] public void A_parameterless_instance_has_the_default_port() => new MySqlSettings().Port.Should().Be(3306);
    [Fact] public void The_command_timeout_reaches_the_connection_string()
        => new MySqlSettings("h", "db", "u", "p") { CommandTimeout = 45 }.GetConnectionString().Should().Contain("Default Command Timeout=45");
    [Fact] public void Empty_credentials_are_left_out()
        => new MySqlSettings("h", "db", "", "").GetConnectionString().Should().NotContain("User ID").And.NotContain("Password");
}
