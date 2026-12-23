---
id: TASK-1030
parent: EPIC-011
feature: FEATURE-011
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] Each Playground check is either in Birko.Web's CI or listed in the workflow file as local-only, with its reason.
- [x] The flake rate of each check added is measured on the runner and recorded here.

## Human test plan

N/A — covered by automated checks.

## Progress (2026-12-03)

Done together with TASK-1055 and TASK-139 (the owner: "prepare it and we push it with the changes").

- **The runner's missing pointer, reproduced and fixed here.** Launching Chrome with the pointer type set to none
  reproduced pages.yml's measurement exactly: desktop → phone → desktop read fine, coarse, none. Declaring a fine
  pointer at launch (`--blink-settings=primaryPointerType=4,…`) reads fine, coarse, fine. The Playground's shared
  `launch-browser.mjs` now declares it; a machine with a mouse reports fine anyway.
- **The job:** Birko.Web's build-and-test gains `browser-checks`, one job per check (26), each run once per push; a
  manual run with `repeat` runs each that many times and writes "<check>: N of M runs failed" to the job summary.
  device-fix-check is among them. Local only, each with its reason in the workflow: cross-engine-check (Firefox) and
  webkit-check (WebKit) need browsers the job does not install; subpath-check is the Pages deploy's gate;
  entry-points-check and verify.mjs already run in the playground job.
- **Locally:** all 26 pass, once each, judged by exit code as the job judges them.
- **Still to do:** the runner measurement, 20 runs of each (`workflow_dispatch`, `repeat: 20`) after the push. A
  check that is not 20 / 20 there is either fixed or moved to the local-only list with its rate; the rates go here.

## Runner measurement (2026-12-03, run 47121040775, 20 runs each)

The push to main (run 47120984010) and the measurement both went red on the same seven; every failure was 20 of 20,
deterministic, none a flake.

| Check | Runner | Now |
|---|---|---|
| 19 checks, device-fix-check included | 20 / 20 pass | in CI |
| category-ribbon-check | 0 / 20: Chrome refused to start ("No usable sandbox"); it was the one check launched without `--no-sandbox` | fixed (Playground af3e887), in CI |
| leave-guard, escape-in-modal, country-select-po, testing-smoke | 0 / 20: "Cannot find Playwright" (found in a Reps checkout or BIRKO_PLAYWRIGHT locally) | local only; installing Playwright in the job would bring them in |
| a11y-description-check | 0 / 20: "Could not find Firefox" | local only |
| keyboard-check | 0 / 20: the right-click Quick Access menu is not open after the click on Linux | local only until [[TASK-1056]] |

Birko.Web dc0f928 moves the six to the local-only list with these reasons, so main goes green with 20 checks in CI. The
fine-pointer declaration (Playground 4425944) is confirmed on the runner: device-fix-check passed 20 of 20 there.
Still open: confirm the next push's CI green on 20 checks; then done.
- Confirmed: the push of dc0f928 ran green, 22 of 22 jobs (run 47130702082), 20 browser checks in CI. Done.
