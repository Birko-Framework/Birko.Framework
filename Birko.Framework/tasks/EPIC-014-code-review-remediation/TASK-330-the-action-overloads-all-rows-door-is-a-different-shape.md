---
id: TASK-330
parent: EPIC-014
feature: FEATURE-014
status: done
priority: P3
assignee: ai
created: 2026-09-09
depends-on: []
blocks: []
related: [TASK-215, TASK-329]
findings: [SH-H002]
pr: null
github-issue: null
affects: [Birko.Data.Stores, Birko.Data.SQL]
---

# Decide whether the `Action<T>` destructive overloads need an all-rows door of their own shape

## Context

Spawned at [[TASK-329]]'s close, from its own "flagged, not fixed" bullet — filed rather than left as
prose because § *findings become tasks* treats an unowned "Z is also awkward" as work that evaporates.

`RequireBoundedFilter` refuses a filter that reduces to every row and, per § SH-H037 / [[TASK-215]],
its message names the all-rows door **this caller** has. For the `Action<T>` overloads that message
currently says `UpdateAll(updates)` / `UpdateAllAsync(updates)` — and measured 2026-09-09, the two SQL
bulk stores **declare no `Action<T>` form of that door at all**, while the portable bases do:

| Class | all-rows update door(s) declared |
|---|---|
| `AbstractBulkStore<T>` | `UpdateAll(PropertyUpdate<T>)` **and** `UpdateAll(Action<T>)` (lines 93, 99) |
| `AbstractAsyncBulkStore<T>` | `UpdateAllAsync(PropertyUpdate<T>, ct)` **and** `UpdateAllAsync(Action<T>, ct)` (lines 157, 163) |
| `DataBaseBulkStore<DB,T>` | `UpdateAll(PropertyUpdate<T>)` **only** |
| `AsyncDataBaseBulkStore<DB,T>` | `UpdateAllAsync(PropertyUpdate<T>, ct)` **only** |

That table was **measured** on all four classes 2026-09-09 (declared public surface, not inferred), but
§ TASK-283's rule is that a recorded measurement expires — re-run it before working this, since it is the
whole premise.

⚠ **The portable bases have the milder half of the same problem, and it is easy to miss.** They *do*
declare `UpdateAll(Action<T>)`, yet their refusal still says `UpdateAll(updates)` — so an action-overload
caller there is pointed at the `PropertyUpdate<T>` door when the one they want exists beside it. Same
sentence, different fix: the SQL stores lack the door, the portable bases merely mis-name it. Answering
one without the other would leave two behaviours behind one message.

So the refusal on a SQL store is not wrong — the named door exists and reaches the intended whole-table
write — but it is a **different shape** from the call being refused: a caller passing
`r => { r.A = f(r.B); }` cannot express that as a `PropertyUpdate<T>`, and the honest remedy left to them
is the `x => true` synonym, which the message does not mention.

## Why this is a decision and not a defect

Nothing is broken and nothing silently does the wrong thing. Three answers are defensible and they differ
in what they add to public surface:

1. **Add `UpdateAll(Action<T>)` / `UpdateAllAsync(Action<T>, ct)` to the two SQL bulk stores**, matching
   the portable bases. Removes the asymmetry, and the read-then-loop implementation already exists one
   overload over. Cost: two new public methods on a widely-derived class, and a second destructive
   all-rows door per store to keep guarded.
2. **Name `x => true` in the refusal when the refused call is the action overload.** No new API. Cost: the
   message becomes overload-dependent, which means the door name stops being the single thing a caller
   passes to `BoundedFilterGuard.Require` — the parameter TASK-329 deliberately kept to one string.
3. **Nothing, recorded.** The synonym works and is tested sync and async. Cost: § SH-H037's *the refusal
   names a door this caller has* is satisfied only in the letter.

## Acceptance criteria

- [x] The table above **re-measured** on both hierarchies, and the answer recorded even if it changed
- [x] The portable bases' mis-named door answered in the same change, or the split explained
- [x] One of the three answers taken, with the measurement that decided it — in particular whether any
      caller anywhere (framework, tests, all 16 consumer repos) passes an `Action<T>` to a filter-based
      destructive overload at all. A zero there argues for answer 3 and makes answer 1 speculative API
- [x] If answer 1: the new doors are guarded on the same terms as the existing ones, and § Conventions'
      naming rule holds (`*All`, never a short name), with a test that the emitted work covers every row
- [x] ~~If answer 2~~ (answer 1 taken, so not applicable):: `BoundedFilterGuard.Require`'s single-`allRowsDoor` shape is preserved — the caller
      composes the string, the guard does not learn about overloads
- [x] Whichever answer, the deliberate asymmetry between the SQL stores and the portable bases is either
      removed or **asserted by a test**, so the next reader meets a decision rather than an oversight
      (§ TASK-263 / TASK-257)

## Out of scope

- The guard itself and its placement — [[TASK-329]] closed that; this is only about which door the
  refusal is entitled to name.

## Human test plan

- [ ] N/A — the deliverable is a decision plus either API or a pinned asymmetry, both covered by tests.

## Done (2026-12-08), the user's decision: build it, and check every provider

**Re-measured (2026-12-08), declared all-rows doors:**

| Class | before | after |
|---|---|---|
| `AbstractBulkStore<T>` / `AbstractAsyncBulkStore<T>` | `UpdateAll(PropertyUpdate)`, `UpdateAll(Action)`, `DeleteAll()` (async twins) | unchanged |
| `DataBaseBulkStore<DB,T>` / `AsyncDataBaseBulkStore<DB,T>` | `UpdateAll(PropertyUpdate)`, `DeleteAll()` only | **+ `UpdateAll(Action<T>)` / `UpdateAllAsync(Action<T>, ct)`** |
| CosmosDB, Elasticsearch, MongoDB, RavenDB, JSON, XML, InMemory, InfluxDB stores | inherit the portable bases (RavenDB overrides only the PropertyUpdate door) | unchanged |
| Tenant, soft-delete, event-sourcing, default and validating wrappers | none | none (they wrap; a caller deliberately targets every row with `x => true`, which keeps the wrapper's own behaviour) |

**What was wrong besides the missing doors (the user asked to look):**
- Every code-block (`Action<T>`) update overload refused an all-rows filter naming `UpdateAll(updates)`, the PropertyUpdate
  door, also in its null-filter message: the two portable bases, the two SQL stores and the two Cosmos stores (which
  override the action overload). They now name `UpdateAll(updateAction)` / `UpdateAllAsync(updateAction)`. Mongo,
  Elasticsearch and RavenDB do not override the action overload, so they inherit the fix.
- `DefaultStoreWrapper` (sync and async) and `AsyncValidatingBulkStoreWrapper` named `UpdateAll(updateAction)` /
  `UpdateAllAsync(updateAction)`, methods they do not declare (the validating one for its PropertyUpdate overload
  too). They now say "a filter that names the rows", as the tenant, soft-delete and event-sourcing wrappers do; the
  message still offers `x => true`.

The helpers (`RequireFilter`, `RequireBoundedFilter`) in the four bulk classes take an optional door name; the caller
composes it, and `BoundedFilterGuard.Require` keeps its single-`allRowsDoor` shape.

**Tests:** `BulkStoreActionUpdateBoundedFilterTests` (SQLite): `UpdateAll(Action)` sync and async rewrite every row,
and a reflection test pins that all four bulk hierarchies declare both forms of the door (the asymmetry, asserted).
The two wording assertions there and the one in `PortableUnboundedFilterGuardTests` now expect the action door.
`Task330DefaultWrapperRefusalTests` (2) and one test in `AsyncValidatingBulkStoreWrapperTests`: no method the wrapper
lacks, "a filter that names the rows", `x => true`. Reverting the base, wrapper and validating changes: 4 failed
(InMemory 1, Patterns 2, Validation 1); the SQLite tests cannot compile without the new methods. Green on the fix:
SqLite 3310, InMemory 516, Patterns 168, Validation 140, Core 179, MongoDB 602, EventSourcing 54; Cosmos DB 664/664 live
on the emulator. No consumer asserts the old wording.
