using System; using FluentAssertions; using Xunit;
namespace Birko.Security.Vault.Tests;
/// <summary>TASK-183: Location now defaults to empty (SH-L257), so the default address answers an empty one too.</summary>
public class Task183VaultSettingsTests
{
    [Fact] public void A_cleared_address_is_the_local_default()
        => new Birko.Security.Vault.VaultSettings { Location = "" }.Address.Should().Be("http://127.0.0.1:8200");
}
