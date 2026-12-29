using Birko.Security;
using Birko.Security.Desktop;
using Birko.Security.Encryption;
using FluentAssertions;
using Xunit;

namespace Birko.Security.Desktop.Tests;

/// <summary>
/// TASK-1156 (asked by Latent; the user's decisions: Credential Manager on Windows, Linux and macOS as follow-ups). On
/// Windows these write real generic credentials for the current user under a prefix unique to the run, and remove them on
/// disposal. Elsewhere (CI runs on Linux) the same tests assert the refusal by name, so neither platform skips silently.
/// </summary>
public sealed class WindowsCredentialSecretProviderTests : IAsyncLifetime
{
    private readonly string _app = "BirkoTest-" + Guid.NewGuid().ToString("N")[..12];

    private ISecretProvider Provider() => DesktopSecretProvider.ForCurrentUser(_app);

    [Fact]
    public void Off_Windows_the_store_is_refused_by_name_never_a_plaintext_fallback()
    {
        if (OperatingSystem.IsWindows()) return; // the Windows tests below run instead
        var act = () => DesktopSecretProvider.ForCurrentUser(_app);
        act.Should().Throw<PlatformNotSupportedException>().WithMessage("*only Windows*does not fall back*TASK-1156*");
    }

    [Fact]
    public async Task A_secret_is_set_read_with_metadata_updated_and_deleted()
    {
        if (!OperatingSystem.IsWindows()) return;
        var secrets = Provider();
        var before = DateTime.UtcNow.AddMinutes(-1);

        (await secrets.GetSecretAsync("api/openai")).Should().BeNull("nothing is stored yet");
        await secrets.SetSecretAsync("api/openai", "sk-first ✓");
        (await secrets.GetSecretAsync("api/openai")).Should().Be("sk-first ✓", "UTF-8 round-trips");
        await secrets.SetSecretAsync("api/openai", "sk-second");

        var result = await secrets.GetSecretWithMetadataAsync("api/openai");
        result!.Key.Should().Be("api/openai");
        result.Value.Should().Be("sk-second", "a set overwrites");
        result.UpdatedAt.Should().BeAfter(before);
        result.Metadata["target"].Should().Be((_app + "/api/openai").ToLowerInvariant());

        await secrets.DeleteSecretAsync("api/openai");
        (await secrets.GetSecretAsync("api/openai")).Should().BeNull();
        (await secrets.GetSecretWithMetadataAsync("api/openai")).Should().BeNull();
        await secrets.Invoking(s => s.DeleteSecretAsync("api/openai")).Should().NotThrowAsync("deleting a missing secret does nothing");
    }

    [Fact]
    public async Task The_list_is_this_apps_keys_under_a_path_in_ordinal_order()
    {
        if (!OperatingSystem.IsWindows()) return;
        var secrets = Provider();
        await secrets.SetSecretAsync("b", "2");
        await secrets.SetSecretAsync("a/x", "1");
        await secrets.SetSecretAsync("a/y", "1");
        var other = DesktopSecretProvider.ForCurrentUser(_app + "-other");
        await other.SetSecretAsync("a/z", "elsewhere");
        try
        {
            (await secrets.ListSecretsAsync()).Should().Equal("a/x", "a/y", "b");
            (await secrets.ListSecretsAsync("a/")).Should().Equal("a/x", "a/y");
            (await secrets.ListSecretsAsync("nothing/")).Should().BeEmpty();
        }
        finally { await other.DeleteSecretAsync("a/z"); }
    }

    [Fact]
    public async Task Keys_ignore_case_as_Credential_Manager_does()
    {
        if (!OperatingSystem.IsWindows()) return;
        var secrets = Provider();
        await secrets.SetSecretAsync("Key", "one");
        await secrets.SetSecretAsync("key", "two");
        (await secrets.GetSecretAsync("KEY")).Should().Be("two", "keys ignore case: one secret, stored under one lower-cased name");
        (await secrets.ListSecretsAsync()).Should().Equal(new[] { "key" }, "the list returns the key as last written");
        await secrets.DeleteSecretAsync("KEY");
        (await secrets.GetSecretAsync("Key")).Should().BeNull("deleting in any case removes it");
    }

    [Fact]
    public async Task Invalid_input_is_refused_and_a_value_past_the_limit_is_not_truncated()
    {
        if (!OperatingSystem.IsWindows()) return;
        var secrets = Provider();
        await secrets.Invoking(s => s.GetSecretAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
        await secrets.Invoking(s => s.SetSecretAsync("", "v")).Should().ThrowAsync<ArgumentException>();
        await secrets.Invoking(s => s.SetSecretAsync("k", null!)).Should().ThrowAsync<ArgumentNullException>();
        await secrets.Invoking(s => s.SetSecretAsync("big", new string('x', 2561)))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*2561 bytes*at most 2560*");
        (await secrets.GetSecretAsync("big")).Should().BeNull("nothing was stored");
        await secrets.SetSecretAsync("max", new string('x', 2560));
        (await secrets.GetSecretAsync("max")).Should().HaveLength(2560);
        secrets.IsHierarchical.Should().BeFalse();
    }

    /// <summary>The documented recipe: the field cipher's master secret is generated once and kept by Windows.</summary>
    [Fact]
    public async Task The_field_cipher_master_secret_is_generated_once_and_kept_by_the_store()
    {
        if (!OperatingSystem.IsWindows()) return;
        var secrets = Provider();
        async Task<FieldCipher> Open()
        {
            if (await secrets.GetSecretAsync("field-cipher-k1") is null)
                await secrets.SetSecretAsync("field-cipher-k1", FieldCipher.GenerateMasterSecret());
            return await FieldCipher.FromSecretProviderAsync(secrets, "k1");
        }

        await Open();
        var stored = await secrets.GetSecretAsync("field-cipher-k1");
        await Open();
        (await secrets.GetSecretAsync("field-cipher-k1")).Should().Be(stored, "the second start reuses the master secret");
        Convert.FromBase64String(stored!).Length.Should().BeGreaterOrEqualTo(FieldCipher.MinimumMasterSecretBytes);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    /// <summary>Removes this run's credentials. IAsyncLifetime, not IAsyncDisposable: xUnit 2 does not call the latter on a
    /// test class (measured: the entries were left in Credential Manager).</summary>
    public async Task DisposeAsync()
    {
        if (!OperatingSystem.IsWindows()) return;
        var secrets = Provider();
        foreach (var key in await secrets.ListSecretsAsync()) await secrets.DeleteSecretAsync(key);
    }
}
