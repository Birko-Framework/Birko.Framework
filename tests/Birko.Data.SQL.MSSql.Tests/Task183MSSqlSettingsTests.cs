using System; using FluentAssertions; using Xunit;
using Birko.Data.SQL.MSSql.Stores;
namespace Birko.Data.SQL.MSSql.Tests;
/// <summary>TASK-183: SH-L251, L255, L264, L266.</summary>
public class Task183MSSqlSettingsTests
{
    [Fact] public void A_parameterless_instance_has_the_default_port() => new MSSqlSettings().Port.Should().Be(1433); // SH-L255
    [Fact] public void The_command_timeout_reaches_the_connection_string() // SH-L251
        => new MSSqlSettings("h", "db", "u", "p") { CommandTimeout = 45 }.GetConnectionString().Should().Contain("Command Timeout=45");
    [Fact] public void Empty_credentials_are_left_out() // SH-L264
    {
        var cs = new MSSqlSettings("h", "db", "", "").GetConnectionString();
        cs.Should().NotContain("User ID").And.NotContain("Password");
    }
    [Fact] public void The_base_refusal_names_the_real_type() // SH-L266
    {
        var act = () => new Birko.Data.SQL.Stores.SqlSettings().GetConnectionString();
        act.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("MSSqlSettings"); // case-sensitive, unlike WithMessage
    }
}
