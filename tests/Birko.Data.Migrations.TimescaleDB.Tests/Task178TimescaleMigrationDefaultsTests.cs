using System;
using Birko.Data.Migrations.Context;
using Birko.Data.Migrations.TimescaleDB;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Migrations.TimescaleDB.Tests;

/// <summary>TASK-178, SH-L188: a TimescaleDB migration gets AbstractMigration's metadata defaults.</summary>
public class Task178TimescaleMigrationDefaultsTests
{
    private sealed class Bare : TimescaleDBMigration
    {
        public override long Version => 1;
        public override string Name => "bare";
        public override void Up(IMigrationContext context) { }
        public override void Down(IMigrationContext context) { }
    }

    [Fact]
    public void Description_defaults_to_the_name_and_CreatedAt_is_set()
    {
        var m = new Bare();
        m.Description.Should().Be("bare");
        m.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }
}
