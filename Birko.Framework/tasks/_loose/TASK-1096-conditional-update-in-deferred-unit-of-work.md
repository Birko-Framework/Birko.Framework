---
id: TASK-1096
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-1093, TASK-1013]
spawned-from: TASK-1093
pr: null
github-issue: null
jira-key: null
---

# A conditional update inside a RavenDB, Cosmos DB or Elasticsearch unit of work: check now, enforce at commit

## Context

Decided by the user on 2026-12-18 at TASK-1093 ("we need to do it properly"; "New task, then it lifts").
`IAsyncConditionalUpdateStore.UpdateIfAsync` is refused (`InvalidOperationException`) inside a RavenDB session, a Cosmos DB
transactional batch and the Elasticsearch bulk unit of work, whose writes happen only at commit. So a workflow save of a
stored instance (TASK-1093's version check is an `UpdateIfAsync`) throws inside one; before TASK-1093 it worked.

Each backend has a native commit-time precondition: RavenDB stores with the document's change vector (a `SaveChanges`
conflict is `ConcurrencyException`); a Cosmos batch item takes `IfMatchEtag`; an Elasticsearch bulk item takes
`if_seq_no` / `if_primary_term`. Inside a unit of work the store can read the document, ask the condition now, apply the
update and enlist the write with that precondition, so a write by anyone in between fails the commit
(`StoreConcurrencyException`) instead of being overwritten. SQL transactions and MongoDB sessions already decide in the
statement. Note: inside a unit of work "exactly one caller gets the entity" becomes "exactly one commit succeeds" — the
claim callers (OAuth, outbox, grants) must be checked for anything they act on before commit. Elasticsearch's bulk is not
atomic, so a refused item leaves its siblings applied (as its unit of work documents).

## Measured (2026-12-18, live RavenDB 7.x, raw driver probes)

| Write in between | Then | Result |
|---|---|---|
| a plain session writes the document | the cluster-wide (unit of work) commit | **committed, overwrote it** — the atomic guard does not see plain writes |
| another cluster-wide session writes it | the cluster-wide commit | refused, `ClusterTransactionConcurrencyException` |
| a cluster-wide write | a plain optimistic-concurrency write | refused, `ConcurrencyException` |
| — | `Store(entity, changeVector, id)` in a cluster-wide session | `NotSupportedException` |

Elasticsearch (`if_seq_no`) and Cosmos DB (`IfMatchEtag`) version every write, so their commit-time check sees any writer.

## Decision (the user's, 2026-12-18)

**RavenDB: allow, guarded partly** — inside a unit of work, check now and rely on the cluster-wide atomic guard at commit:
a cluster-wide writer in between is caught, a plain write is overwritten; documented as partial. Rejected: keep refusing.
Each backend's commit keeps its own conflict exception (its unit of work's documented type) rather than a rewrap.

## Acceptance criteria

- [x] RavenDB, Cosmos DB and Elasticsearch: `UpdateIfAsync` inside a unit of work checks now and enforces at commit; a write in between fails the commit with `StoreConcurrencyException` (rescoped: Elasticsearch's store never joins its unit of work; each backend keeps its own commit exception; opt-in, see Outcome)
- [x] The claim callers reviewed for behaviour inside a unit of work
- [x] TASK-1093's refusal note removed from `FactoryWorkflowInstanceStore`; a workflow save inside each unit of work tested
- [x] Live tests on RavenDB, Cosmos DB (emulator) and Elasticsearch (RavenDB live here; Cosmos DB in CI — the local emulator times out; Elasticsearch out of scope)

## Human test plan

N/A — fully covered by automated tests (live suites).

## Decisions (continued, 2026-12-18)

- **Claims refuse** (the user's, after the review found the double-spend): single-winner claims (OAuth redemption and
  revoke, invitations, outbox and job claims) must never "win" inside a unit of work that writes at commit.
- **Refusing is the default** (the merge gate's, implementing that decision safely): a conditional update inside such a
  unit of work refuses unless the caller opts in with `DeferredDecision.Allow()`; only the workflow store's versioned save
  does. So no claim site has to remember anything, and claims outside the framework keep the old refusal.

## Outcome

`DeferredDecision.Allow()` (Birko.Data.Stores) lets a flow's conditional updates be decided now and enforced at the commit
of a unit of work that writes only then; without it `UpdateIfAsync` refuses there, as before. Allowed:

- **Cosmos DB** (inside a transactional batch): reads the item now, asks the condition, queues the replace with the read's
  `IfMatchEtag` (claiming the batch's partition only then) — any write in between fails the whole batch at commit (412,
  the unit of work's `UnitOfWorkException`). An item the batch already writes is refused (this store object only).
- **RavenDB** (inside a session): loads in the session (refusing a copy the session already changed), asks the condition,
  applies the update (evicting the document if the callback throws), and stamps its metadata so the commit always writes
  it. A plain session pins the change vector (any write in between: `ConcurrencyException`); `RavenDbUnitOfWork`'s
  cluster-wide session refuses an explicit change vector, so only its atomic guard applies — a cluster-wide write in
  between fails the commit (`ClusterTransactionConcurrencyException`), **a plain write in between is overwritten**
  (measured; the user's "guarded partly"), including the workflow store's own save outside a unit of work.
- **Elasticsearch**: rescoped out — its store never joins its unit of work (a bulk buffer callers fill), so `UpdateIfAsync`
  there runs at once and is sound.
- **Workflow store**: opts in for its versioned save; one save of an instance per unit of work (a second is refused); a
  conflict surfaces at the commit as that unit of work's exception; after a failed or rolled-back commit the instance is
  reloaded (TASK-1093's rule).

Measured first (raw-driver probes, RavenDB 7): the table above. Claim callers reviewed: none runs inside a unit of work today
(no per-request unit of work, no consumer uses `RavenDbUnitOfWork` / `CosmosDbUnitOfWork`), and with refusing the default
they need no change.

Tests: RavenDB 10 live facts in `Task665UpdateIfLiveTests` (the refusal test inverted, rule 56: decided now and written at
commit; a cluster-wide write in between fails the commit; a plain write in between is overwritten — the limit, pinned; a
plain session's save fails; without opting in it is refused; a changed copy is refused; a no-op update is still checked; a
throwing callback leaves nothing to commit); Cosmos DB 5 in `Task661UpdateIfLiveTests` (run by CI; the local emulator
answers 503); the workflow store's RavenDB unit-of-work fact inverted (a save over a stored instance applies at commit).
Split (both stores reverted to HEAD): the four RavenDB in-unit-of-work facts and the workflow fact fail. Regression: 22 of
24 suites green (RavenDB, Cosmos DB, workflow, outbox, grants, OAuth, job queues, migrations for Cosmos DB, views, sync);
the core RavenDB suite passed on rerun (2 transient failures), and the RavenDB migrations suite fails different tests each
run on server timeouts (a patch operation's status poll) — the same with the old store, so environment (the local server
held 228 test databases).

Merge gate, correctness: three passes. Pass 1: the claim double-spend (the user's decision), Cosmos' same-batch write
(refused), the workflow version after rollback (TASK-1093's rule). Pass 2: refusing made the default (opt-in); the RavenDB
session's changed copy; the no-op update; two store objects in one Cosmos batch (documented). Pass 3: a throwing callback
(evicted); one save per unit of work and the workflow's own plain-save overwrite (documented, the accepted limit).

## Progress log

- 2026-12-18 picked (the user: "do 1096")
- 2026-12-18 measured RavenDB, implemented (opt-in DeferredDecision; RavenDB and Cosmos DB), three review passes; specs backend-store-implementations, store-crud-contract and workflow-state-machine, store docs
