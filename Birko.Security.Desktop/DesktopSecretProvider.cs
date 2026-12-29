using System;

namespace Birko.Security.Desktop;

/// <summary>
/// TASK-1156: the operating system's per-user secret store for a desktop application, chosen by platform. Windows keeps the
/// secrets in Credential Manager (<see cref="WindowsCredentialSecretProvider"/>). Linux (Secret Service) and macOS
/// (Keychain) are follow-up tasks; until they are built this refuses there by name. It never falls back to a file or to
/// memory, since either would keep a secret the user believes the operating system protects.
/// </summary>
public static class DesktopSecretProvider
{
    /// <summary>
    /// The current user's secret store, for the application <paramref name="appName"/>: its keys are stored under
    /// <c>"{appName}/"</c>, so two applications never share a secret by accident.
    /// </summary>
    /// <exception cref="PlatformNotSupportedException">The platform has no supported secret store yet.</exception>
    public static ISecretProvider ForCurrentUser(string appName)
    {
        ArgumentException.ThrowIfNullOrEmpty(appName);
        if (OperatingSystem.IsWindows()) return new WindowsCredentialSecretProvider(appName + "/");
        var platform = OperatingSystem.IsLinux() ? "Linux (Secret Service)" : OperatingSystem.IsMacOS() ? "macOS (Keychain)" : "this platform";
        throw new PlatformNotSupportedException(
            $"Birko.Security.Desktop has no secret store for {platform} yet; only Windows (Credential Manager) is supported. "
            + "It does not fall back to a file or to memory. (TASK-1156)");
    }
}
