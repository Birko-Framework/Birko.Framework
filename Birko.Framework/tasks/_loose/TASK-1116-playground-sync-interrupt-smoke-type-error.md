---
id: TASK-1116
parent: null
feature: null
status: todo
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
related: [TASK-052]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Playground: `sync-interrupt-smoke.ts` does not type-check

## Context

Found while running TASK-052: `tsc --noEmit -p tsconfig.json` in `Consumers/Birko.Web.Playground` reports
`src/sync-interrupt-smoke.ts(194,15): error TS2554: Expected 2-3 arguments, but got 1.` on
`await s.strand(old);`. It is there on the Playground's main without TASK-052's change. Nothing catches it: the
Playground bundles with esbuild, which strips types, and neither its CI nor Birko.Web's runs `tsc` over it. The smoke
itself passes, so the call works at runtime; the helper's signature and its use disagree.

## Acceptance criteria

- [ ] `tsc --noEmit -p tsconfig.json` in the Playground reports nothing.
- [ ] The smoke still passes (`verify.mjs`).
- [ ] Decide whether the Playground's CI (or Birko.Web's playground job) type-checks the harnesses, so the next one is caught.

## Human test plan

N/A — fully covered by automated checks.
