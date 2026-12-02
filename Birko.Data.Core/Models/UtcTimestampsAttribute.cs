using System;

namespace Birko.Data.Models;

/// <summary>
/// Declares that the model's <see cref="ITimestamped"/> audit times (<c>CreatedAt</c>, <c>UpdatedAt</c>,
/// <c>PrevUpdatedAt</c>) are instants, stamped from <c>DateTime.UtcNow</c>, not wall clocks (TASK-1037). A backend that
/// stores the two differently stores these as instants: on SQL each is mapped as <c>[UtcField]</c> is, a timezone-aware
/// column read back as <see cref="DateTimeKind.Utc"/>.
/// </summary>
/// <remarks>
/// Backend-neutral, so a model kept free of SQL attributes (Birko.Models.Users, Birko.Data.Tagging) can declare it, and
/// needs no mapping registered to take effect. A model deriving from a marked one is marked too. The plain
/// <see cref="AbstractLogModel"/> is deliberately not marked: an unmarked model's audit times stay wall clocks, so a
/// consumer's existing tables keep their column type until the consumer marks the model and runs the type change. The
/// SQL log base, <c>AbstractDatabaseLogModel</c>, carries <c>[UtcField]</c> on the properties themselves (TASK-1027).
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class UtcTimestampsAttribute : Attribute
{
}
