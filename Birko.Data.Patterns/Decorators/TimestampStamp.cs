using System;
using Birko.Data.Models;
using Birko.Data.Stores;

namespace Birko.Data.Patterns.Decorators;

/// <summary>TASK-187: how the Timestamp decorators stamp, in one place for the four of them.</summary>
internal static class TimestampStamp
{
    /// <summary>
    /// A create. Inside <see cref="TimestampImportScope"/> (SH-L309) the times the caller set are kept and only a time left at its
    /// default is stamped; otherwise CreatedAt and UpdatedAt are now and PrevUpdatedAt is cleared.
    /// </summary>
    public static void OnCreate(ITimestamped item, DateTime now)
    {
        if (TimestampImportScope.IsActive)
        {
            if (item.CreatedAt == default) item.CreatedAt = now;
            if (item.UpdatedAt == default) item.UpdatedAt = item.CreatedAt;
            return;
        }
        item.CreatedAt = now;
        item.UpdatedAt = now;
        item.PrevUpdatedAt = null;
    }

    /// <summary>
    /// An update. SH-L300 (the user's decision): PrevUpdatedAt is the <b>stored</b> UpdatedAt, read before the write. It was the
    /// caller's in-memory value, so an entity built from a DTO recorded 0001-01-01 and a stale copy recorded a time never stored.
    /// </summary>
    public static void OnUpdate(ITimestamped item, DateTime? storedUpdatedAt, DateTime now)
    {
        item.PrevUpdatedAt = storedUpdatedAt;
        item.UpdatedAt = now;
    }
}
