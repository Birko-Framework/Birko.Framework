using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Security.Desktop;

/// <summary>
/// TASK-1156 (asked by Latent; the user's decision: Credential Manager): an <see cref="ISecretProvider"/> that keeps each
/// secret as a generic credential in the Windows Credential Manager of the signed-in user, on this machine. Windows protects
/// it with the user's logon; it is visible (and removable) under Control Panel, Credential Manager, as
/// <c>{prefix}{key}</c>.
/// <para>
/// It answers as <see cref="InMemorySecretProvider"/> does: a missing key reads as null and deletes as nothing, the list is
/// the keys starting with the given path, in ordinal order. Two differences belong to Windows. Keys ignore case
/// (<c>Key</c> and <c>key</c> are one secret): every target name is stored lower-cased, because Credential Manager's own
/// matching of names that differ only in case was measured inconsistent (a read after an overwrite in another case
/// sometimes returned the old value, and a delete sometimes found nothing); the key as last written is kept in the
/// credential's comment and is what the list returns. And a value holds at most 2560 bytes of UTF-8, beyond which
/// <see cref="SetSecretAsync"/> refuses rather than truncates. Nothing is ever stored in plain text by this provider.
/// </para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsCredentialSecretProvider : ISecretProvider
{
    private readonly string _prefix;

    /// <param name="prefix">
    /// What every target name starts with, so one application's secrets stay apart from everything else in the vault
    /// (e.g. <c>"Latent/"</c>). Required; <see cref="DesktopSecretProvider.ForCurrentUser"/> builds it from an app name.
    /// </param>
    /// <exception cref="PlatformNotSupportedException">Not running on Windows.</exception>
    public WindowsCredentialSecretProvider(string prefix)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("The Windows Credential Manager exists only on Windows. (TASK-1156)");
        _prefix = prefix;
    }

    /// <summary>The prefix every key is stored under.</summary>
    public string Prefix => _prefix;

    /// <inheritdoc />
    public bool IsHierarchical => false;

    /// <inheritdoc />
    public Task<string?> GetSecretAsync(string key, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Task.FromResult(Read(key)?.Value);
    }

    /// <inheritdoc />
    public Task<SecretResult?> GetSecretWithMetadataAsync(string key, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Task.FromResult(Read(key));
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException">The value is longer than Credential Manager holds (2560 bytes of UTF-8).</exception>
    public Task SetSecretAsync(string key, string value, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(value);
        var blob = Encoding.UTF8.GetBytes(value);
        if (blob.Length > CredentialManagerNative.MaxBlobBytes)
            throw new ArgumentException($"The secret '{key}' is {blob.Length} bytes of UTF-8; the Windows Credential Manager holds at "
                + $"most {CredentialManagerNative.MaxBlobBytes}. (TASK-1156)", nameof(value));
        var target = Target(key);

        var targetPtr = Marshal.StringToCoTaskMemUni(target);
        var commentPtr = Marshal.StringToCoTaskMemUni(key);
        var userPtr = Marshal.StringToCoTaskMemUni(Environment.UserName);
        var blobPtr = Marshal.AllocCoTaskMem(Math.Max(1, blob.Length));
        try
        {
            Marshal.Copy(blob, 0, blobPtr, blob.Length);
            var credential = new CredentialManagerNative.Credential
            {
                Type = CredentialManagerNative.CredTypeGeneric,
                TargetName = targetPtr,
                Comment = commentPtr,
                CredentialBlobSize = blob.Length,
                CredentialBlob = blobPtr,
                Persist = CredentialManagerNative.CredPersistLocalMachine,
                UserName = userPtr,
            };
            if (!CredentialManagerNative.CredWrite(ref credential, 0))
                throw Failure("write", key, Marshal.GetLastWin32Error());
        }
        finally
        {
            // The value's bytes are cleared before the memory is released: no copy of a secret is left behind.
            Marshal.Copy(new byte[blob.Length], 0, blobPtr, blob.Length);
            Array.Clear(blob);
            Marshal.FreeCoTaskMem(blobPtr);
            Marshal.FreeCoTaskMem(targetPtr);
            Marshal.FreeCoTaskMem(commentPtr);
            Marshal.FreeCoTaskMem(userPtr);
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteSecretAsync(string key, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!CredentialManagerNative.CredDelete(Target(key), CredentialManagerNative.CredTypeGeneric, 0))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != CredentialManagerNative.ErrorNotFound) throw Failure("delete", key, error);
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListSecretsAsync(string? path = null, CancellationToken ct = default)
    {
        var filter = (_prefix + (path ?? string.Empty)).ToLowerInvariant();
        // CredEnumerate's filter is "prefix*" only; '*' anywhere else in it is not escapable, so filter in code instead.
        var enumerateFilter = filter.Contains('*') ? null : filter + "*";
        if (!CredentialManagerNative.CredEnumerate(enumerateFilter, 0, out var count, out var list))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == CredentialManagerNative.ErrorNotFound) return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
            throw Failure("list", path ?? string.Empty, error);
        }
        try
        {
            var keys = new List<string>(count);
            for (var i = 0; i < count; i++)
            {
                var credential = Marshal.PtrToStructure<CredentialManagerNative.Credential>(Marshal.ReadIntPtr(list, i * IntPtr.Size));
                if (credential.Type != CredentialManagerNative.CredTypeGeneric) continue;
                var target = Marshal.PtrToStringUni(credential.TargetName) ?? string.Empty;
                if (!target.StartsWith(filter, StringComparison.OrdinalIgnoreCase)) continue;
                keys.Add(Marshal.PtrToStringUni(credential.Comment) is { Length: > 0 } written ? written : target.Substring(_prefix.Length));
            }
            keys.Sort(StringComparer.Ordinal);
            return Task.FromResult<IReadOnlyList<string>>(keys);
        }
        finally
        {
            CredentialManagerNative.CredFree(list);
        }
    }

    private SecretResult? Read(string key)
    {
        if (!CredentialManagerNative.CredRead(Target(key), CredentialManagerNative.CredTypeGeneric, 0, out var pointer))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == CredentialManagerNative.ErrorNotFound) return null;
            throw Failure("read", key, error);
        }
        try
        {
            var credential = Marshal.PtrToStructure<CredentialManagerNative.Credential>(pointer);
            var blob = new byte[credential.CredentialBlobSize];
            if (blob.Length > 0) Marshal.Copy(credential.CredentialBlob, blob, 0, blob.Length);
            var value = Encoding.UTF8.GetString(blob);
            Array.Clear(blob);
            var written = CredentialManagerNative.ToUtc(credential.LastWritten);
            return new SecretResult
            {
                Key = key,
                Value = value,
                UpdatedAt = written,
                Metadata = new Dictionary<string, string> { ["target"] = Marshal.PtrToStringUni(credential.TargetName) ?? Target(key) },
            };
        }
        finally
        {
            CredentialManagerNative.CredFree(pointer);
        }
    }

    private string Target(string key)
    {
        var target = (_prefix + key).ToLowerInvariant(); // one spelling per key: see the class remarks
        if (target.Length > CredentialManagerNative.MaxTargetLength)
            throw new ArgumentException($"The secret key '{key}' is too long for a Credential Manager target name. (TASK-1156)", nameof(key));
        return target;
    }

    private static InvalidOperationException Failure(string operation, string key, int error)
        => new($"The Windows Credential Manager could not {operation} the secret '{key}'. (TASK-1156)", new Win32Exception(error));
}
