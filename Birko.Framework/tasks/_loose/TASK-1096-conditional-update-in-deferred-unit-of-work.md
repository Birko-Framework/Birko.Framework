---
id: TASK-1096
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

## Acceptance criteria

- [ ] RavenDB, Cosmos DB and Elasticsearch: `UpdateIfAsync` inside a unit of work checks now and enforces at commit; a write in between fails the commit with `StoreConcurrencyException`
- [ ] The claim callers reviewed for behaviour inside a unit of work
- [ ] TASK-1093's refusal note removed from `FactoryWorkflowInstanceStore`; a workflow save inside each unit of work tested
- [ ] Live tests on RavenDB, Cosmos DB (emulator) and Elasticsearch

## Human test plan

N/A — fully covered by automated tests (live suites).
