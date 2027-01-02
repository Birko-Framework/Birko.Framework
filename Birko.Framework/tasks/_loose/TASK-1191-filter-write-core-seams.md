---
id: TASK-1191
parent: null
status: todo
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

- [ ] A protected seam in the abstract bases, reached through a non-virtual public wrapper that does the shared job once
      (rule 12's shape)
- [ ] Every listed override moves to the seam; its copy of the shared job is deleted, not left as dead defence
- [ ] Each affected backend's suite passes unchanged, live where it has live tests, and the shared job is proven red on
      one converted store with the wrapper's job removed
- [ ] The converted entries leave `Task143PublicCrudOverrideTests`' allowlist

## Human test plan

N/A — headless, covered by the backend suites.
