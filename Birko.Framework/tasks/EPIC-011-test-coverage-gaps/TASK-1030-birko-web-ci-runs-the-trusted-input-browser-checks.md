---
id: TASK-1030
parent: EPIC-011
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P3
assignee: unassigned
created: 2026-12-01
depends-on: [TASK-674]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Web's CI runs the Playground's trusted-input and device checks too

## Context

Split from [[TASK-674]], which added `build-and-test` to Birko.Web. It type-checks the libraries, bundles the
Playground, and runs `entry-points-check.mjs` and `verify.mjs`. The Playground's other browser checks are still local
gates only:

- `keyboard-check.mjs`, `table-rows-keyboard-check.mjs`, `leave-guard-check.mjs`, `locale-switch-check.mjs` and the
  other trusted-input checks. Locally they show environmental focus flakes now and then; a red CI that a rerun turns
  green would teach everyone to ignore it.
- `device-fix-check.mjs`: headless Chrome on `ubuntu-latest` has no pointing device, so its fine-pointer half cannot
  be represented there (the Playground's `pages.yml` records the measurement).

## Change

Run them in Birko.Web's CI where they can pass reliably: measure the flake rate on the runner first (for example 20
runs), then either add them to a job with a fix for the flake, or record why one stays local. For `device-fix-check`,
find a runner or launch option that has a fine pointer, or split its coarse-pointer half (which the runner can
represent) into CI.

## Acceptance criteria

- [ ] Each Playground check is either in Birko.Web's CI or listed in the workflow file as local-only, with its reason.
- [ ] The flake rate of each check added is measured on the runner and recorded here.

## Human test plan

N/A — covered by automated checks.
