using Birko.Data.SQL.TimescaleDB.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.TimescaleDB.Tests
{
    /// <summary>TASK-164, SH-M276: a base-typed copy keeps the hypertable's time column and chunk interval.</summary>
    public class Task164TimescaleSettingsTests
    {
        [Fact]
        public void A_base_typed_copy_keeps_the_hypertable_settings()
        {
            var source = new TimescaleDBSettings("db", "metrics", "u", "p", 5432, "recorded_at", "1 day");
            var target = new TimescaleDBSettings();

            target.LoadFrom((Birko.Configuration.Settings)source);

            target.TimeColumn.Should().Be("recorded_at");
            target.ChunkTimeInterval.Should().Be("1 day");
            target.Location.Should().Be("db");
        }
    }
}
