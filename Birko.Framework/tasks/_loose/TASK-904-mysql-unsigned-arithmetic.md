---
id: TASK-904
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-10
depends-on: [TASK-890]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# MySQL unsigned integer arithmetic may overflow silently

## Context

Recorded by TASK-890 (2026-11-10), not measured: TASK-890's MySQL guard wraps `int` / `short` / `sbyte` results only;
`uint` / `ulong` results are still computed in BIGINT and would answer instead of failing (an offset trick breaks on
UNSIGNED columns). Only relevant if unsigned columns are mapped (TASK-870's review found byte/uint/ulong are not
mappable columns today).

## Acceptance criteria

- [x] Establish whether an unsigned member can reach SQL arithmetic at all; if not, record and close.
- [x] If it can: measure against checked C# and guard or refuse by name; tests red before the fix.

## Out of scope

- Signed arithmetic (TASK-890, done).

## Outcome (2026-12-24): closed by measurement, nothing to guard

**An unsigned value cannot reach SQL arithmetic** (the first criterion). The SQL field factory
(`AbstractField`'s type dispatch) maps `int`, `long`, `short`, `float`, `double`, `decimal`, `bool`, `char`, `string`,
`Guid`, `DateTime`, `TimeSpan`, `TimeOnly` and int-backed enums, and no unsigned type: a `uint`, `ulong`, `ushort` or
`byte` property fails at table load with a named `FieldAttributeException` (SH-H037), and an enum backed by `uint` or
`ulong` is refused (TASK-154). An enum backed by `ushort` / `byte` maps to a signed integer column, which TASK-890's guard
covers. So TASK-890's MySQL guard has no unsigned case today.

**Pinned:** `Task904UnsignedColumnsAreNotMappedTests` (six types refused at table load), contract pins that fail the day
an unsigned mapping is added, which is when TASK-890's guard must be extended to it.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan
