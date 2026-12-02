using System;

namespace Birko.Data.Models;

/// <summary>
/// Declares that a <see cref="DateTime"/> property holds an <b>instant</b>, not a wall clock. On SQL it is stored in the
/// provider's timezone-aware column type and read back as <see cref="DateTimeKind.Utc"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Backend-neutral (moved from <c>Birko.Data.SQL.Attributes</c>, 2026-12-02, the user's decision).</b> A model that
/// carries no SQL attributes (an AI resilience usage record, a Users or Tagging model) can declare an instant without a
/// SQL dependency, as <see cref="UtcTimestampsAttribute"/> already let it declare its audit times. The name, the meaning
/// and the SQL behaviour are unchanged; only the namespace moved, to the one <c>AbstractModel</c> lives in. The SQL
/// loader turns it into its internal <c>UtcInstantField</c>, as it does the fluent <c>IsUtc()</c> and
/// <c>[UtcTimestamps]</c>.
/// </para>
/// <para>
/// <b>The two rules, and why both exist (TASK-256, TASK-263).</b> A plain Birko <c>DateTime</c> column is a <i>wall
/// clock</i>: it stores the value's date and time components as supplied, <c>DateTimeKind</c> is not persisted, and every
/// read returns <c>Unspecified</c>. That is correct for a local calendar date (a notice date, an opening time), but it
/// cannot say <i>which instant</i> a timestamp names. Marking the property <c>[UtcField]</c> switches it to the other
/// meaning: the value is normalised to UTC on write, stored in <c>TIMESTAMPTZ</c> / <c>DATETIMEOFFSET</c> where the
/// provider has one, and read back as <c>DateTimeKind.Utc</c>. The two coexist per property on the same entity.
/// </para>
/// <para>
/// <b>What it does NOT promise: your original offset.</b> A caller's offset is normalised away on every SQL provider,
/// deliberately: MySQL's <c>DATETIME</c> and SQLite's numeric affinity cannot carry one, and a field cannot behave
/// differently per provider. So the <b>instant is exact</b>, and it reads back as UTC. This is why the opt-in is an
/// attribute on a <c>DateTime</c> rather than a <c>DateTimeOffset</c> property.
/// </para>
/// <para>
/// <b>A value with no <c>Kind</c> is read as UTC</b>, not as local: the attribute is a declaration that the property holds
/// UTC, so <c>Unspecified</c> is taken at its word. <c>Local</c> is converted.
/// </para>
/// <para>
/// Applying this to a non-<c>DateTime</c> property throws <c>FieldAttributeException</c> at SQL table load: an attribute
/// that silently did nothing would leave the model claiming an instant while the column stored a wall clock.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public sealed class UtcFieldAttribute : Attribute
{
}
