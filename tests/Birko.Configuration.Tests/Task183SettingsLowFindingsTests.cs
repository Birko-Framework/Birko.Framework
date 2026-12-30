using System; using FluentAssertions; using Xunit;
namespace Birko.Configuration.Tests;
/// <summary>TASK-183: low spec-harvest findings in the settings chain (verdicts in SPEC-HARVEST-FINDINGS-2026-07-30.md).</summary>
public class Task183SettingsLowFindingsTests
{
    private sealed class ForeignSettings : ISettings { public string GetId() => "foreign"; public void LoadFrom(ISettings data) { } }

    [Fact] // SH-L256
    public void LoadFrom_a_foreign_ISettings_is_refused_by_name()
    {
        var target = new Settings("loc", "name");
        var act = () => target.LoadFrom((ISettings)new ForeignSettings());
        act.Should().Throw<ArgumentException>().WithMessage("*ForeignSettings*");
        target.Location.Should().Be("loc");
    }

    [Fact] // SH-L257
    public void Location_Name_and_UserName_are_empty_by_default_not_null()
    {
        new Settings().Location.Should().NotBeNull().And.BeEmpty();
        new Settings().Name.Should().NotBeNull().And.BeEmpty();
        new RemoteSettings().UserName.Should().NotBeNull().And.BeEmpty();
    }

    [Fact] // SH-L261
    public void RemoteSettings_constructor_coerces_a_null_user_name()
        => new RemoteSettings("loc", "name", null!, "pw", 1).UserName.Should().BeEmpty();
}
