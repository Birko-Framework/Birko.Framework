using FluentAssertions;
using Xunit;

namespace Birko.Data.InfluxDB.Tests
{
    /// <summary>TASK-164, SH-M277: a base-typed copy keeps the token and organisation.</summary>
    public class Task164InfluxSettingsTests
    {
        [Fact]
        public void A_base_typed_copy_keeps_the_token_and_organisation()
        {
            var source = new Birko.Data.InfluxDB.Stores.Settings("http://influx:8086", "bucket", "tok", "org");
            var target = new Birko.Data.InfluxDB.Stores.Settings();

            target.LoadFrom((Birko.Configuration.Settings)source);

            target.Token.Should().Be("tok");
            target.Organization.Should().Be("org");
        }
    }
}
