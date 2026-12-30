using System; using FluentAssertions; using Xunit;
namespace Birko.Data.MongoDB.Tests;
/// <summary>TASK-183: SH-L254.</summary>
public class Task183MongoSettingsTests
{
    [Fact] public void The_constructor_takes_a_port_and_TLS()
    {
        var cs = new Birko.Data.MongoDB.Stores.Settings("h", "db", port: 27018, useSecure: true).GetConnectionString();
        cs.Should().Contain("h:27018").And.Contain("tls=true");
    }
}
