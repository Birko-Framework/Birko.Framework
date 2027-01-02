---
id: TASK-1189
parent: null
status: todo
priority: P2
assignee: ai
created: 2027-01-02
depends-on: []
blocks: []
related: [TASK-143]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Stores: a SaveCore seam, so the upsert's miss-to-create is done once

## Context

The user's decision at [[TASK-143]] (2027-01-02): stores override protected `*Core` methods for the jobs the base
class does once, converted step by step. Four stores override `SaveAsync` (Cosmos DB, InfluxDB, MongoDB, RavenDB) and each re-implements the upsert; InfluxDB's lacked the catch that turns an update miss into a create until TASK-1183 added it. The base does that once, and the stores keep their native save.

## Acceptance criteria

- [ ] A protected seam in the abstract bases, reached through a non-virtual public wrapper that does the shared job once
      (rule 12's shape)
- [ ] Every listed override moves to the seam; its copy of the shared job is deleted, not left as dead defence
- [ ] Each affected backend's suite passes unchanged, live where it has live tests, and the shared job is proven red on
      one converted store with the wrapper's job removed
- [ ] The converted entries leave `Task143PublicCrudOverrideTests`' allowlist

## Human test plan

N/A — headless, covered by the backend suites.
