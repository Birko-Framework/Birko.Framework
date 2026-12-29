using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Birko.Security.Desktop;

/// <summary>
/// TASK-1156: the Windows Credential Manager API (advapi32), generic credentials only. Kept to the four calls the provider
/// needs; every string is UTF-16 (the W entry points).
/// </summary>
[SupportedOSPlatform("windows")]
internal static class CredentialManagerNative
{
    internal const int CredTypeGeneric = 1;
    internal const int CredPersistLocalMachine = 2; // per user, on this machine; not roamed
    internal const int ErrorNotFound = 1168;
    /// <summary>CRED_MAX_CREDENTIAL_BLOB_SIZE: 5 * 512 bytes.</summary>
    internal const int MaxBlobBytes = 2560;
    /// <summary>CRED_MAX_GENERIC_TARGET_NAME_LENGTH.</summary>
    internal const int MaxTargetLength = 32767;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct Credential
    {
        public int Flags;
        public int Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern bool CredRead(string target, int type, int flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern bool CredWrite(ref Credential credential, int flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern bool CredDelete(string target, int type, int flags);

    [DllImport("advapi32.dll", EntryPoint = "CredEnumerateW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern bool CredEnumerate(string? filter, int flags, out int count, out IntPtr credentials);

    [DllImport("advapi32.dll", SetLastError = false)]
    internal static extern void CredFree(IntPtr buffer);

    internal static DateTime ToUtc(System.Runtime.InteropServices.ComTypes.FILETIME time)
        => DateTime.FromFileTimeUtc(((long)(uint)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime);
}
