---
id: TASK-150
parent: EPIC-014
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-08-08
depends-on: []
blocks: []
findings: [SH-H037]
pr: null
github-issue: null
jira-key: null
---

# `char?`, `TimeSpan` and `DateTimeOffset` have no column mapping — they now fail loudly instead of quietly

## Context

Filed from [[TASK-112]]'s Outcome, where the fail-fast turned each of these from a silent drop into a
table-load failure. That change is the improvement; this task is the resolution.

TASK-112 mapped `long` / `short` / `double` / `float` / `byte[]` and made an unmappable property throw
`FieldAttributeException` rather than producing no column.

> **This list was incomplete, and the omission reached a consumer before the list did.** `TimeOnly`
> was on neither this task nor TASK-112's CLAUDE.md note, and it is the type that actually fired —
> Symbio hit it on a schedule model and lost every route on the entity, since the throw happens at
> table load. Mapped and closed separately as [[TASK-197]]. The lesson for whoever picks this up: an
> inventory of what the *mapper* omits is worth less than an inventory of what *consumer models
> actually declare*. Grep the consumer trees before assuming the three below are the remainder.

Three CLR types are known to be on the wrong side of that line:

- **`char?`** — the sharpest case, and the one that proves the fail-fast was worth having. `char` maps to
  `CharField(length: 1)`, but the dispatch tests `PropertyType == typeof(char)`, which `Nullable<char>`
  fails; it is not an enum either, so it falls through. It was **silently dropped before TASK-112** — the
  exact SH-H037 data-loss shape, found only because the throw surfaced it. The fix looks like one arm
  next to the existing `char` one, but see the open question below.
- **`TimeSpan`** — no `ConvertType` arm on any provider either, so it needs a storage decision (ticks as
  `BIGINT`? an interval type where one exists?) before a field class means anything.
- **`DateTimeOffset`** — the closest to free: **all four** `ConvertType` implementations already have a
  `DbType.DateTimeOffset` arm (`TIMESTAMPTZ` / `DATETIME` / `DateTimeOffset` / SQLite `INTEGER`). It was
  left out of TASK-112 because **SQLite has no native type for it** and its current arm is plainly wrong,
  so the round-trip needs designing rather than wiring.

Collections and complex types are **not** in scope and should keep throwing — `[NotMapped]` is the
answer there, and that is what the message says.

## Approach

Take `char?` first; it is a genuine defect with a live data-loss history, while the other two are
capability gaps that were never claimed to work.

**Check `CharField` before adding the arm.** `schema-index-and-ddl` records a scenario stating that
`CharField.Read` assigns `reader.GetString(index)` via `Property.SetValue`, so a `char` property raises a
type mismatch at runtime — i.e. `CharField` round-trips `string` properties, not `char` ones. If that
holds, `char` is *already* broken on read and mapping `char?` onto the same class would ship a second
broken mapping. Verify it by hand (TASK-112's step 3 found the finding's own cost model wrong; do not
trust this paragraph either) and fix `char` in the same pass if it does.

## Rescoped 2026-11-04 — part of this was done by later work

Found re-checking EPIC-014's open tasks against the code. **Done:** a non-nullable `char` reads back correctly (`CharField.cs`, [[TASK-154]], `7b1e59c2`).
**Remaining, and this is the task now:** `AbstractField.cs` still matches only `typeof(char)`, so a `char?` property
still has no column mapping; `TimeSpan` and `DateTimeOffset` still have neither a mapping nor a recorded decision.
The criteria below that concern plain `char` are met.

## Acceptance criteria

- [x] `char`'s existing read path is verified by hand and fixed if the `GetString` → `char` mismatch is
      real — a `char` property round-trips through `Write()` / `Read()` end-to-end (TASK-154, per the rescope)
- [x] `char?` maps to a column and round-trips, including a null
- [x] **Decide** `TimeSpan` and `DateTimeOffset` explicitly — map (with the SQLite storage choice named
      and justified) or record them as permanently `[NotMapped]`-only, with the reasoning
- [x] Whatever stays unmapped still throws, and the message still names the opt-out
- [x] Regression tests, with the step-6 revert split recorded by name
- [x] `/specs regen` for `schema-index-and-ddl` — the *Nullable char raises the unmapped-type failure*
      scenario and the `CharField` read scenario both change

## Out of scope

- Collections, complex types and object graphs (`FieldType.Json`) — these should keep failing loudly.
- Migrating consumer tables, exactly as in [[TASK-112]].

## Human test plan

N/A — covered by automated tests; there is no visual surface.

## Implementation plan

1. Inventory what consumer models declare (the task's own warning): Symbio's `AlarmRule` and `DeviceAutomation` keep
   `[NotMapped] TimeSpan?` beside a ticks shadow property (string in one, long in the other); no persisted entity
   declares `DateTimeOffset` or `char?`.
2. Decisions (the user, 2026-11-28): `TimeSpan` as BIGINT ticks on every provider (over native interval types);
   `DateTimeOffset` stays unmapped until a consumer needs one.
3. `TimeSpanField` / `NullableTimeSpanField`; a `char?` arm onto `CharField`; the dispatch comment records the
   `DateTimeOffset` decision.
4. Tests: dispatch unit tests, a live contract on the four providers, the old `char?` refusal pin inverted (rule 56).

## Evidence 2026-11-28

- **`TimeSpanCharContract`** (new, shared), 11/11 on SQLite and live on PostgreSQL, MySQL and SQL Server: round trip
  of zero, negative, sub-millisecond, 40 days + 7 ticks, `MaxValue` / `MinValue`, null, and `char?` values incl. `ž`
  and null; filters (`>`, `<=`, `==`, `!=`, `== null`, a list `Contains`) count and read what C# does; ordering by a
  `TimeSpan`; a `PropertyUpdate` set of a `TimeSpan`, a null and a `char`, then a filter on the set value.
- **Red, split by name** (step 6): with the dispatch arms removed, every contract test failed at table load
  ("type 'System.TimeSpan' has no SQL column mapping"), and in `Task150TypeMappingTests` the three
  `The_type_maps_to_its_field` cases and `A_TimeSpan_is_stored_as_its_ticks` failed; the two `DateTimeOffset` tests
  (refused naming `[NotMapped]`; a `[NotMapped]` one left out) passed both ways, as decisions should.
- **Inverted pin:** `PrimitiveTypeMappingTests.NullableChar_NowReportsItselfInsteadOfVanishing` →
  `NullableChar_IsMappedNow_NeitherDroppedNorRefused`.
- **Found:** a filter comparing a char column with a char is refused (the compiler widens both to `int`; TASK-860
  refuses that conversion), for `char` as for `char?`: filed as [[TASK-1025]].
- **Spec regen (2026-11-28, accepted by the user):** `schema-index-and-ddl` stamped at `e8913b4b`. "CLR-type to SQL field
  mapping" maps `TimeSpan` and `char?`, keeps `DateTimeOffset` refused, and its scenario *Nullable char raises the
  unmapped-type failure* became *Nullable char maps to a nullable one-character column*; "Reader materialisation per
  field type" reads `TimeSpanField` ticks. The `CharField` read scenario (a `char` property gets the first character)
  still holds and is unchanged. Symbio's ticks shadow properties can now become plain `TimeSpan` properties (a column
  change on its side, which Symbio declined for now; migrating consumer tables is out of scope).
