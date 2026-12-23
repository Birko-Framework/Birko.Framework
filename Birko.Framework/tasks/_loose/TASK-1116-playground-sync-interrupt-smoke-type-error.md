---
id: TASK-1116
parent: null
feature: null
status: done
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

- [x] `tsc --noEmit -p tsconfig.json` in the Playground reports nothing.
- [x] The smoke still passes (`verify.mjs`).
- [x] Decide whether the Playground's CI (or Birko.Web's playground job) type-checks the harnesses, so the next one is caught.

## Outcome (2026-12-23)

`strand(id, retries, syncingSince?)` was called as `strand(old)`, so the stranded action got `retries = undefined`. The
comment says what was meant, an action written by an older version with no timestamp, never retried: `strand(old, 0)`.
The outcome is the same (it is reclaimed and resent), so the smoke passed before and passes now (25/25); `tsc --noEmit`
in the Playground is clean.

**CI (the user's decision: both).** `tsc --noEmit -p tsconfig.json`, TypeScript 5.6.3 pinned as Birko.Web's typecheck
job installs it, not saved:
- the Playground's `pages.yml`, before the build: catches a harness edit;
- Birko.Web's `build-and-test`, playground job, against the commit under test: catches a Birko.Web API change that
  breaks a harness's call. Both check out `Birko/Web` beside `Birko/Consumers`, which the tsconfig's `../../Web` paths
  expect.

The step fails on the old call (the error above) and passes on the fix; both workflow files parse. Its first CI run is
the next push.

Closed 2026-12-23 on the user's sign-off (merged).

## Human test plan

N/A — fully covered by automated checks.
