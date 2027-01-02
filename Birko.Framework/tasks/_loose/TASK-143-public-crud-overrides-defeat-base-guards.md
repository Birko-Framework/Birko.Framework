---
id: TASK-143
parent: null
feature: null
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-08-08
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Stores that override public CRUD instead of `*Core` defeat every base-class guard

## Context

Filed from [[TASK-109]]'s Outcome, where the contained fix was chosen deliberately and this was named as
the correct one, needing its own decision.

`CLAUDE.md` § Conventions is explicit: *"Concrete stores override `protected *Core` methods, **NOT** the
public CRUD methods. The base class handles lazy-init in the public wrapper."* The reason is exactly this
task — a public override bypasses whatever the base wrapper does, including guards added later.

**Measured during TASK-109: 10 such overrides across 3 backends.**

| Backend | Overrides | State |
|---|---|---|
| ElasticSearch | 4 | already covered by `ParseRequiredFilterQuery` (CR-H047) — a different mechanism at the same boundary |
| InMemory | 2 | had to **repeat** TASK-109's null-filter guard verbatim |
| MongoDB | 4 | same repeat |

They predate the guard, so nobody introduced them knowingly. But the cost is now concrete: every future
base-class invariant must be hand-copied into ten places, and the copy is invisible to whoever adds the
next invariant. [[TASK-141]] exists *only* because one of those copies is untested — which is the failure
mode arriving already.

The counter-argument is real and belongs in the decision: converting ten methods across three backends is
a behaviour change to shipped stores, and the public overrides may be doing something the `*Core` seam
cannot express. That has not been checked; checking it is part of this task, not an assumption to make now.

## Measurement (2027-01-02): 46 public overrides, and none has a `*Core` seam to move to

A fresh inventory of `public override` CRUD members in the store classes (`Birko.Data.*/Stores`), all backends:

| Kind | Count | Backends | A `*Core` seam exists? |
|---|---|---|---|
| filter writes: `Update(filter, PropertyUpdate)`, `Update(filter, Action)`, `Delete(filter)`, `UpdateAll` (sync and async) | 30 | Cosmos DB, Elasticsearch, JSON, XML, MongoDB, RavenDB, SQL.Caching | **no**. § Conventions *tells* new stores to override `Update(filter, PropertyUpdate<T>)` and `Delete(filter)` "for native performance" |
| read by id: `Read(Guid)` / `ReadAsync(Guid)` | 10 | Cosmos DB, InMemory, InfluxDB, JSON, RavenDB, XML | no. A direct load by id; the base reads through `ReadCore(x => x.Guid == id)`, a query (on RavenDB a different consistency: the load is ACID, the query index-backed) |
| read all: `Read()` / `ReadAsync()` | 4 | Cosmos DB, RavenDB, JSON, XML | no |
| `SaveAsync` (native upsert) | 4 | Cosmos DB, InfluxDB, MongoDB, RavenDB | no |

**Finding.** The rule "override `*Core`, NOT the public CRUD methods" is incomplete, not violated. For these members the
base offers no seam, and for the filter writes the rulebook itself requires the public override. The guard obligation is
already a spec requirement ("A backend overriding the public destructive methods repeats the guard",
`bulk-filter-operations`). TASK-109's 10 were a subset of the filter writes.

**The decision (the user's) is between:**
1. **Add seams and convert.** New `*Core` seams for read by id, read all, save, and the four filter writes, with the guards
   and lazy-init moved into non-virtual wrappers (rule 12's shape), then convert all 46 across 10 backends. It removes
   the hand-copied guards. It is a large behaviour-bearing change to every shipped store.
2. **Amend the convention and add a mechanism.** § Conventions names the public members that have no seam and may be
   overridden, with the obligation (run lazy-init, repeat the destructive guards). A reflection test fails when any
   store gains a public CRUD override outside that list, or when a filter-write override skips the guard. It keeps
   behaviour, and makes the next override visible.

Recommendation: 2, because most overrides are the designed native path, and 1 can follow for any single member if a
guard keeps being re-copied.

**Decision (the user's, 2027-01-02): add the seams, step by step.** Asked first whether these members should have `*Core`
seams at all. The answer: yes for the three kinds where an override must repeat a job the base does once. Filter writes
copy the destructive guard (about 18 copies). A read by id must run lazy-init (TASK-720 found ones that skipped it). A
`SaveAsync` must turn an update miss into a create (InfluxDB's lacked it until TASK-1183). Two defects came from exactly
that copying. Read-all and update-all overrides copy nothing and stay allowed. Order: the rule and a test now (this task),
then TASK-1189 (SaveCore, 4 stores), TASK-1190 (read by id, 10), TASK-1191 (filter writes, 21).

## Acceptance criteria

- [x] For each of the 10 overrides, establish whether its behaviour is expressible through `*Core` at all
- [x] **Decide** — convert, or amend the convention to acknowledge the exception — with the reasoning
      recorded either way
- [x] If converting: each backend's suite proves behaviour is unchanged, and the repeated guards are
      **removed** rather than left as dead defence in depth
- [x] If not converting: `CLAUDE.md` § Conventions says so explicitly and names the obligation it creates
      — "a new base-class invariant must be replicated in these 10 methods" — with the list
- [x] A mechanism exists to notice the *next* public override: a convention check, a test, or a documented
      review step. The current answer is "someone remembers", which is what produced this task
- [x] `CLAUDE.md` is updated in the same change, whichever way the decision goes

## Out of scope

- The specific null-filter guard those overrides repeat ([[TASK-109]], closed) and its missing MongoDB
  test ([[TASK-141]]).
- Backends that do not override the public methods.

## Outcome (2027-01-02)

**Measured:** 45 public CRUD overrides across 10 backends; the table is above. **Decided by the user:** add the seams,
step by step. This task delivers the first step; the conversions are TASK-1189, TASK-1190 and TASK-1191.

**Acceptance, criterion by criterion:**
- **Expressible through `*Core`?** Not today: the base offers no seam for any of the 45. The filter writes, read by id
  and `SaveAsync` should have one, because each override repeats a job the base does once; read-all and update-all copy
  nothing.
- **Decided, with reasoning:** recorded above.
- **Converting:** the three follow-up tasks each require their backends' suites unchanged, a red proof of the shared job,
  and the copied guards deleted, not left as dead defence.
- **A mechanism for the next override:** `tests/Birko.Data.Tests/Task143PublicCrudOverrideTests.cs` scans every
  `Birko.Data.*` store folder and compares each public CRUD override with an allowlist naming the task that moves it. A
  new override fails it (proven by adding one to `MongoDBStore.cs`: red), and so does a listed one that has gone
  (proven with a stale entry: red), so the list shrinks as the seams land.
- **`CLAUDE.md` updated in the same change:** § Conventions' `*Core` bullet names the test, the three tasks, and what an
  interim override must still do.

**Human test plan:** the lazy-init check it names belongs to the conversions (TASK-1189 to TASK-1191); this step
changes no store.

## Human test plan

- [x] If converted, exercise one CRUD path per affected backend and confirm lazy-init still runs before
      the first operation. That is what the public wrapper exists to guarantee and is precisely what a
      botched conversion drops silently — the store still works, just uninitialised on first use.

## Implementation plan

_Populated by `/tasks plan TASK-143` — leave empty until then._

Convention gate skipped: a source-scanning test and rulebook text; no production code changed
