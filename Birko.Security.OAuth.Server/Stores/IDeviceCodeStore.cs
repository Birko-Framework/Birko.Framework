using System;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Stores;
using Birko.Security.OAuth.Server.Models;

namespace Birko.Security.OAuth.Server.Stores;

/// <summary>
/// Persistence for in-flight RFC 8628 device authorization requests.
/// </summary>
public interface IDeviceCodeStore : IAsyncStore<DeviceCodeRecord>
{
    Task<DeviceCodeRecord?> GetByDeviceCodeAsync(string deviceCode, CancellationToken ct = default)
        => ReadAsync(d => d.DeviceCode == deviceCode, ct);

    Task<DeviceCodeRecord?> GetByUserCodeAsync(string userCode, CancellationToken ct = default)
        => ReadAsync(d => d.UserCode == userCode, ct);

    /// <summary>
    /// Applies <paramref name="change"/> to the stored record if, and only if, its status is still
    /// <paramref name="expected"/>. Returns false when it is not (or the record no longer exists): another caller got
    /// there first. On true, <paramref name="change"/> is applied to <paramref name="record"/> too.
    /// </summary>
    /// <remarks>
    /// TASK-1148: every write the endpoints make to a device code goes through this, so a decision, a redemption and a
    /// poll's timestamp cannot overwrite one another, and of two concurrent redemptions of one code exactly one wins.
    /// The default re-reads the stored record by its Guid and writes it back: NOT atomic. Override it with a conditional
    /// update wherever the store can express one (the factory and in-memory stores do).
    /// </remarks>
    async Task<bool> TryUpdateIfStatusAsync(DeviceCodeRecord record, DeviceCodeStatus expected, Action<DeviceCodeRecord> change,
        CancellationToken ct = default)
    {
        if (record.Guid is not { } guid) return false;
        var current = await ReadAsync(guid, ct).ConfigureAwait(false);
        if (current == null || current.Status != expected) return false;
        change(current);
        await UpdateAsync(current, ct: ct).ConfigureAwait(false);
        change(record);
        return true;
    }
}
