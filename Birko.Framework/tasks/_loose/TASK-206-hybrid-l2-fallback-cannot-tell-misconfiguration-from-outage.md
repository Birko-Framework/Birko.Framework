---
id: TASK-206
parent: null
feature: null
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-08-12
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# `HybridCache`'s L2 fallback filter cannot tell a misconfiguration from an outage

## Context

Filed from [[TASK-117]]'s spec-diff review, where the new degradation path was **recorded but deliberately
not changed** — fixing it alters the Hybrid fallback contract for every failure mode, which is a decision
this task exists to make.

`HybridCache` wraps every L2 interaction in `catch when (_options.FallbackToL1OnL2Failure)`
(`../Birko.Caching.Hybrid/HybridCache.cs:234-247` for `ClearAsync`), default `true`. The filter is
**unqualified**, so it catches everything the L2 can throw and reports success.

TASK-117 made `RedisCache.ClearAsync` refuse with `WholeDatabaseDeleteException` when no `KeyPrefix` gives it
a namespace of its own. That is the right answer for the cache — but under a `HybridCache`, the refusal is
swallowed: **L1 is cleared, L2 is not, and the caller sees no exception.** The operator's Redis is
misconfigured and the only symptom is a cache that stops clearing its shared tier.

Before TASK-117 the same configuration flushed the whole database. So this is not a regression the fix
introduced — it is a *pre-existing* blind spot in the filter that the fix newly reaches, and it converts a
loud misconfiguration into a quiet one. The `caching` spec now records it as shipped behaviour: *"A refusing
L2 clear degrades to an L1-only clear"*.

**This family is already known.** The same unqualified filter catches `OperationCanceledException` — spec'd as
*"Cancellation is swallowed as a miss"*. So there are now at least two exception classes flowing through a
filter written for "the L2 is unreachable", and neither is one.

## Acceptance criteria

- [x] **Decide** whether `FallbackToL1OnL2Failure` should mean "tolerate *transport* faults" rather than
      "tolerate everything", and if so what the discriminator is — an allow-list of transport exception types,
      an exclusion list (`WholeDatabaseDeleteException`, `OperationCanceledException`,
      `ArgumentException`-family), or a delegate on `HybridCacheOptions`
- [x] The reasoning is recorded either way, **including the cost of being wrong in each direction**: a filter
      that is too narrow turns a transient outage into a caller-visible exception (the thing the flag exists to
      prevent), and one that is too wide is what produced this task
- [x] `OperationCanceledException` is decided in the same pass — it is the same hole and the spec already
      records it. Deciding only the new half would leave the task half-done
- [x] Whatever is chosen, a misconfigured L2 is **observable**: at minimum the condition is reported (a log,
      a counter, an event) rather than returning success. A silent no-op on a "clear the cache" call is the
      failure mode TASK-117 refused to ship in `RedisCache`, and forwarding it through `HybridCache` re-ships
      it one layer up
- [x] Tests pin the chosen behaviour for both exception classes, and the `caching` spec scenarios
      *"A refusing L2 clear degrades to an L1-only clear"* and *"Cancellation is swallowed as a miss"* are
      regenerated to match
- [x] (not applicable: the answer is a change) If the answer is "no change", both spec scenarios stay and `Birko.Caching.Hybrid/CLAUDE.md` says
      explicitly that the flag tolerates *any* L2 exception, so the next reader does not have to rediscover it

## Out of scope

- The `RedisCache` refusal itself ([[TASK-117]]) — it is correct at its own layer.
- `HybridCache`'s write-through and read-through paths, except insofar as the same filter governs them.

## Human test plan

- [x] Point a `HybridCache` at a Redis L2 with no `KeyPrefix`, call `ClearAsync`, and confirm the operator can
      tell — from logs or an exception — that L2 was not cleared. Today nothing distinguishes it from a
      successful clear, which is the whole point of the task.

## Implementation plan

Decided 2026-12-02 with the user: **outages only; refusals throw; report everything absorbed.**

- **The discriminator is an exclusion list.**
  - A new `CacheRefusedException : InvalidOperationException` in Birko.Caching, the base of Redis's
    `WholeDatabaseDeleteException`, plus `ArgumentException` and `NotSupportedException`, propagate even with the
    flag on. Everything else (connection, timeout) is absorbed.
  - An allow-list of transport types was not possible: `HybridCache` sees only `ICache` and cannot know each L2's
    transport exceptions.
  - A delegate was offered and not chosen.
- **The cost of being wrong in each direction**, as recorded with the user:
  - Too narrow: an L2 that signals an *outage* with one of the excluded types now throws to the caller. That is
    unlikely for these three, which a client library uses for misuse.
  - Too wide: what produced this task, a refused clear reported as a success.
- **Cancellation (same pass):** already settled by SH-M037. The caller's own cancellation propagates. An
  `OperationCanceledException` the caller did not ask for (an L2 timeout) is an outage and stays absorbed. Pinned
  again here.
- **Observable:** every absorbed failure goes to `HybridCacheOptions.OnL2Failure` (a `HybridCacheL2Failure`: operation,
  key, exception). With no handler it is a `Trace` warning. A throwing handler does not fail the call (rule 25).

## Outcome (2026-12-02)

- `HybridCache.IsL2FailureToAbsorb` excludes refusals, and `ReportL2Failure` is called at all eight absorb sites.
  `HybridCacheOptions.OnL2Failure` and `HybridCacheL2Failure` are new. `WholeDatabaseDeleteException` now derives
  from `CacheRefusedException`, still an `InvalidOperationException`.
- **Tests:**
  - `Task206HybridCacheTests`, 12: the refused clear throws and L1 is still cleared; argument, not-supported and
    refused propagate unreported; connection and timeout are absorbed with one report per operation (GetOrSet
    reports its write too); Trace by default; a throwing handler; the flag off; cancellation.
  - Without the exclusion, the 4 refusal cases fail.
  - `Task206RefusalTypeTests` (Redis) pins the type.
  - Suites: Hybrid 69/69, Redis 49/49, Caching 57/57, SQL caching 43/43.
- **Spec:** `caching`, scoped. The requirement text gains the refusal and the report. The scenario "A refusing L2
  clear degrades to an L1-only clear" becomes "A refusing L2 clear is not absorbed", and two scenarios are added.
  The cancellation scenario already matched SH-M037 and is unchanged. The user accepted the diff.
- **Docs:** Hybrid CLAUDE.md and README, Caching CLAUDE.md, Redis CLAUDE.md, docs/caching.md.
- **Symbio (the user of HybridCache), checked:** it never calls `ClearAsync` on the cache, and its `RemoveByPrefixAsync`
  calls all carry a prefix, so nothing it does becomes an exception. It now gets Trace warnings for absorbed outages
  until it sets `OnL2Failure`.

## Human test plan, as run (2026-12-02, by the agent with the user's OK)

On the existing `birko-live-redis` container (Redis 7.4.11), database 15, with a throwaway test:
- A `HybridCache` over a `RedisCache` with no `KeyPrefix` had another app's key (`other-app:job`) in the same database.
- `ClearAsync` threw `WholeDatabaseDeleteException` to the caller, L1 was cleared, and the other key was kept.
- `OnL2Failure` got no report, since a refusal is not an absorbed outage.

The Redis suite also passed live (`BIRKO_REDIS_HOST`, `BIRKO_REQUIRE_LIVE`). The container is stopped again.
