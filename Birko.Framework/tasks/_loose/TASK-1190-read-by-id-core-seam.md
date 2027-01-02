---
id: TASK-1190
parent: null
status: todo
priority: P2
assignee: ai
created: 2027-01-02
depends-on: [TASK-1189]
blocks: []
related: [TASK-143]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Stores: a ReadCore(Guid) seam, so a read by id cannot skip lazy-init

## Context

The user's decision at [[TASK-143]] (2027-01-02): stores override protected `*Core` methods for the jobs the base
class does once, converted step by step. Ten stores override `Read(Guid)` / `ReadAsync(Guid)` for a direct load by id (Cosmos DB, InfluxDB, InMemory, JSON, RavenDB, XML) and each must run lazy-init itself; TASK-720 found reads by id that skipped it. The base runs it once.

## Acceptance criteria

- [ ] A protected seam in the abstract bases, reached through a non-virtual public wrapper that does the shared job once
      (rule 12's shape)
- [ ] Every listed override moves to the seam; its copy of the shared job is deleted, not left as dead defence
- [ ] Each affected backend's suite passes unchanged, live where it has live tests, and the shared job is proven red on
      one converted store with the wrapper's job removed
- [ ] The converted entries leave `Task143PublicCrudOverrideTests`' allowlist

## Human test plan

N/A — headless, covered by the backend suites.
