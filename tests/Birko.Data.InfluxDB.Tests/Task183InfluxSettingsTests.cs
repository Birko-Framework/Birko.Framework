using System; using FluentAssertions; using Xunit;
namespace Birko.Data.InfluxDB.Tests;
/// <summary>TASK-183: SH-L258.</summary>
public class Task183InfluxSettingsTests
{
    [Fact] public void Token_Organization_and_the_url_are_never_null()
    {
        var s = new Birko.Data.InfluxDB.Stores.Settings();
        s.Token.Should().NotBeNull(); s.Organization.Should().NotBeNull(); s.GetConnectionString().Should().NotBeNull();
    }
}
