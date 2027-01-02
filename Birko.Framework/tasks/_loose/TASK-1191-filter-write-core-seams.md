---
id: TASK-1191
parent: null
status: done
priority: P2
assignee: ai
created: 2027-01-02
depends-on: [TASK-1190]
blocks: []
related: [TASK-143]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Stores: filter-write seams, so the destructive guards are not copied into every backend

## Context

The user's decision at [[TASK-143]] (2027-01-02): stores override protected `*Core` methods for the jobs the base
class does once, converted step by step. Twenty-one stores override `Update(filter, …)` / `Delete(filter)` for native bulk writes (Cosmos DB, Elasticsearch, JSON, MongoDB, RavenDB, SQL.Caching, XML), and about eighteen copy `RequireFilter` / `RequireBoundedFilter`; every new guard must be copied into all of them. The base guards once (the seam family of TASK-1167's `ReadWriteTargets`).

## Acceptance criteria

- [x] A protected seam in the abstract bases, reached through a non-virtual public wrapper that does the shared job once
      (rule 12's shape)
- [x] Every listed override moves to the seam; its copy of the shared job is deleted, not left as dead defence
- [x] Each affected backend's suite passes unchanged, live where it has live tests, and the shared job is proven red on
      one converted store with the wrapper's job removed
- [x] The converted entries leave `Task143PublicCrudOverrideTests`' allowlist

## Outcome (2027-01-02)

**The seams.** In both abstract bulk stores, the public `Update(filter, PropertyUpdate)`, `Update(filter, Action)` and
`Delete(filter)` (and their async twins) now run, in order:
- the null check on the update (SH-L029);
- `RequireFilter` and `RequireBoundedFilter`;
- the lazy-init gate;
- the empty-update early return (SH-M032);
- then the new protected `UpdateCore(filter, …)` / `DeleteCore(filter)` (`…CoreAsync(…, ct)`).

The defaults are today's read-modify-save and read-then-delete, through TASK-1167's `ReadWriteTargets`.

**Eighteen native writes moved onto the seams.** They are Cosmos DB, Elasticsearch, JSON, MongoDB, RavenDB and XML, sync
and async. Each dropped its copied guards and the comments explaining them; MongoDB's sat after its span rewrite.
Fallbacks to `base.Update(…)` / `base.Delete(…)` became `base.UpdateCore(…)` / `base.DeleteCore(…)`. That includes Cosmos
DB's chunked writes, which had re-entered the public method and re-run its plan for every chunk.

**The three SQL.Caching overrides stay, as allowed.** They decorate the SQL bulk store, the separate hierarchy in
§ Architecture, which has no abstract-bulk seam. `Task143PublicCrudOverrideTests` now allows 13 public overrides: 10
that copy nothing (read all, update all) and these 3.

**Found on the way and fixed: the JSON and XML filtered updates skipped `EnsureWritable()`.** It is the check every
other write seam in those stores runs first. The public override had hidden them from the XML suite's seam scan, which
caught it once they became seams. All four now call it first.

**The guards moved, with two consequences:**
- MongoDB's copies guarded the span-rewritten filter. The base guards the original, and `PredicateScope` unwraps span
  conversions (TASK-218), so the span form is still refused. MongoDB's live span tests pass.
- Elasticsearch never called `RequireFilter` or null-checked `updates`. The base now does both, and its 871 tests pass.

**Proof.** With `RequireBoundedFilter` removed from the base `Delete(filter)` wrappers, the native deletes fail their
whole-table refusal tests: MongoDB 23, Elasticsearch 22, JSON 19, XML 18. **Cosmos DB was not proven locally:** its
live guard tests skip, because the local emulator answers 503; CI's live job is the check.

**Regression:**

| Suite | Passed |
|---|---|
| `Birko.Data.Tests` | 344 |
| InMemory | 574 |
| JSON | 566 |
| XML | 644 |
| Patterns | 174 |
| Tenant | 126 |
| Aggregates | 66 |
| Repositories | 28 |
| Sync | 101 |
| Cosmos DB | 728 |
| Elasticsearch (live) | 871 |
| MongoDB (live) | 669 |
| BackgroundJobs JSON | 17 |
| BackgroundJobs XML | 17 |
| BackgroundJobs MongoDB | 23 |
| BackgroundJobs Elasticsearch | 24 |
| BackgroundJobs RavenDB | 25 |
| **RavenDB (live), its 224 filter, update and delete tests** | 224 |

The full RavenDB run lost 7 aggregate, ordering and concurrency tests, all to server timeouts ("Waited for 00:00:15 for
task with index …", a database create timing out). The local container carries 96+ leftover test databases and was
loaded by a parallel run. CI's fresh server is the check.

**Docs:** the spec `bulk-filter-operations` (the guard-repetition requirement is now "the base guards once"),
§ Conventions (native filter writes override the seams), the `new-store-backend` skill, and Recent Updates.

**Human test plan:** N/A — headless, covered by the backend suites.

## Human test plan

N/A — headless, covered by the backend suites.

Convention gate: clean; breaking-change rule does not apply (public signatures unchanged, protected virtuals added); Cosmos DB guard proof deferred to CI (local emulator 503) (generic + verify-birko-conventions)
