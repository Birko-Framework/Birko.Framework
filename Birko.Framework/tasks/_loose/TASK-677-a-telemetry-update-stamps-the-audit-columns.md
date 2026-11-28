---
id: TASK-677
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P3
assignee: ai
created: 2026-10-19
depends-on: []
blocks: []
# findings: ids this task remediates — from a review/audit/harvest/drill pass, or from ordinary
# field use with no pass behind it at all. Prefixes: see /tasks intake
findings: [FIELD-050]
pr: null
github-issue: null
jira-key: null
---

# A counter update through the decorator chain stamps `UpdatedBy` / `UpdatedAt`, so an anonymous hit erases who last edited the row

## Context

Found in the field by Symbio, in the close-gate review of its TASK-774 (2026-09-26). Recorded in Symbio
`tasks/EPIC-024-module-feature-gaps/STORY-079-storefront-readiness-flowerfurstudio/TASK-814-redirect-hit-counter-vs-staff-edits.md`,
which says: "the mechanism is a framework change — for example a way to mark columns or updates as not
audited in Birko's decorators. File that in `Framework/Birko.Framework/tasks` rather than bypassing the
decorators here, because bypassing them also skips tenant and soft delete."

**What happens.** Symbio counts redirect hits with one `IncrementWhereAsync` per anonymous request, a
`PropertyUpdate<T>` `Increment` through the whole decorator chain. The chain has to stay: tenant scoping
and soft delete must apply. But two wrappers also stamp every filter update unconditionally:

- `AsyncAuditBulkStoreWrapper.UpdateAsync(filter, PropertyUpdate<T>)`
  (`Birko.Data.Patterns/Decorators/AsyncAuditBulkStoreWrapper.cs:64-69`) adds
  `.Set(x => x.UpdatedBy, _auditContext.CurrentUserGuid)`. For an anonymous request that is `null`.
- The Timestamp wrapper (`AsyncTimestampBulkStoreWrapper`, and the sync twins) stamps `UpdatedAt` the same way.

So a crawler hitting a redirect overwrites "who last changed this redirect and when" with "nobody, just
now". The counter itself is exact. Only the audit trail is lost.

**This applies to any write that is not an edit**: view counters, last-seen timestamps, hit and download
counts, a background job's progress column. Today the only way past the stamp is to bypass the
decorators, and that also skips tenant scoping and soft delete.

## Acceptance criteria

- [x] Decide the mechanism and record why. Options include:
      - a flag on the `PropertyUpdate<T>` (e.g. "not an edit"), honoured by the Audit and Timestamp wrappers;
      - a per-property declaration that a column is telemetry, so updates touching only such columns are not stamped;
      - a scoped ambient suppression.
      The choice must keep tenant scoping and soft delete applied. Per rule 55, a declaration the
      wrappers do not honour must be refused, never silently ignored.
- [x] The Audit and Timestamp bulk wrappers, async and sync, honour it on the filter-based
      `Update(filter, PropertyUpdate<T>)`. Measured: decide whether the entity-based `Update(T)` needs it too.
- [x] Tests: an exempt increment leaves `UpdatedBy` / `UpdatedAt` unchanged and still bumps the
      counter. The same update through a tenant-scoped chain still cannot touch another tenant's row.
      A normal update is still stamped. Each test goes red when its half is reverted.
- [x] Docs (`Birko.Data.Patterns/CLAUDE.md`, `docs/`) and a Recent Updates entry. The entry names
      Symbio TASK-814 as able to adopt it.

## Out of scope

- Symbio's second problem in TASK-814: a staff `PUT` writing back a stale `HitCount`. That is Symbio's
  read-modify-write in `RedirectService`, fixed there.
- Rate limiting or sampling hits.

## Human test plan

N/A — covered by automated tests.

## Implementation plan

1. Decide the mechanism with the user. 2. Red tests over the real chain (tenant → soft delete → timestamp → audit →
SQLite), async and sync. 3. One answer (`PropertyUpdate.IsExemptFromStamping`) and the scope flag, read by all eight
Audit and Timestamp wrappers. 4. Prove each mechanism's tests fail with only that mechanism disabled. 5. Docs.

## Evidence 2026-11-28

- **Decision (the user):** all three, after I advised the attribute and the flag (the scope reaches every update inside
  it, an edit included): `[NotAuditedField]` on a property (an update touching only such columns is not stamped),
  `PropertyUpdate<T>.NotAnEdit()` (that update; `Clone()` keeps it), and `AuditSuppression.Begin()` (an `AsyncLocal`
  scope; every update inside it, entity, `Action<T>` and `PropertyUpdate`, never a create). All in Birko.Data.Stores.
- **Entity `Update(T)`:** the attribute and the flag do not apply (an entity update writes every column, so it is an
  edit); the scope does. Rule 55: nothing is declared that a wrapper ignores; the attribute's meaning is stated as
  "a filtered update touching only such columns", and the entity path is documented as stamped.
- **Wiring:** the `PropertyUpdate` overloads of the four bulk wrappers ask `IsExemptFromStamping` (the one producer:
  the flag, the scope, or every assignment on a `[NotAuditedField]` property); the entity and `Action<T>` overloads of
  all eight ask `AuditSuppression.IsActive`. Tenant scoping and soft delete are untouched (the exemption only skips
  the stamping assignment). Nothing else in the framework stamps these columns (grep).
- **Tests** (`Birko.Data.Tenant.Tests/Task677NotAnEditTests`, 9): red 4 of 9 before the wiring; green 9/9. Each half
  reverted on its own: flag off → the NotAnEdit test and the sync chain test fail; attribute off → the attribute test
  and the sync chain test; scope off → the scope test. Every exempt case also checks that another tenant's row and a
  soft-deleted row did not move. An ordinary update and one that also sets an ordinary column are stamped.
