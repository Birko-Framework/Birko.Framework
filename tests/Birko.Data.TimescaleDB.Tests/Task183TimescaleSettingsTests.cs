using System; using FluentAssertions; using Xunit;
using Birko.Data.SQL.TimescaleDB.Stores;
namespace Birko.Data.TimescaleDB.Tests;
/// <summary>TASK-183: SH-L253, L255.</summary>
public class Task183TimescaleSettingsTests
{
    [Fact] public void A_parameterless_instance_has_the_default_port() => new TimescaleDBSettings().Port.Should().Be(5432);
    [Fact] public void The_constructor_can_require_TLS()
        => new TimescaleDBSettings("h", "db", "u", "p", 5432, useSecure: true).GetConnectionString().Should().Contain("SSL Mode=Require");
}
