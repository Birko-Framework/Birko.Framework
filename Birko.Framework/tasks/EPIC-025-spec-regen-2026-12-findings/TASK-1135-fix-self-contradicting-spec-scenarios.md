---
id: TASK-1135
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-13]
pr: null
github-issue: null
jira-key: null
---

# Correct three spec statements that contradict the code or themselves

## Context

Found in the 2026-12-23 spec regen, which kept them word for word (the stable-wording rule): repository-contract's scenario "Null store still makes the async Update and Delete silent no-ops" contradicts its own requirement (they throw since TASK-646); llm-provider-and-agents' TASK-1100 scenario says `Tools` "always holds all nine" under a scenario listing eleven; backend-store-implementations (around line 179) lists only Cosmos DB, RavenDB and Elasticsearch as implementing `IAsyncConditionalUpdateStore`, though `AsyncMongoDBStore` has since 7a13a8d9 (store-crud-contract already says so).

Spec area: `repository-contract`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Each statement matches the code, through a scoped `/specs regen` of its area with the change reviewed

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
