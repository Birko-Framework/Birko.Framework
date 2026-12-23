---
id: TASK-1134
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-12]
pr: null
github-issue: null
jira-key: null
---

# Regenerate views-and-aggregation from its last full harvest (22cd73f): a partial regen hid 94 commits

## Context

Found in the 2026-12-23 spec regen. TASK-917's partial regen (2026-11-15) re-read two requirements and deliberately left `generated-at` at `22cd73f`, but /specs verify anchors on the spec's own last commit, so the area read fresh while 94 commits (46 sources, TASK-851 to 919) went unharvested. Kept requirements contradict the code: "Pure aggregate computation" says a Sum over all nulls is null (TASK-886 made it 0), "SQL native aggregation" still says `{FN}({column})`, and nothing covers TASK-906's MongoDB time buckets or TASK-907/909/911's ordinal MIN/MAX, row order and grouping on the document stores. The 2026-12-23 delta harvest (from `debbba24`) is in that run's scratch and was not written.

Spec area: `views-and-aggregation`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] `/specs regen views-and-aggregation` reads every source as of now, diffed against the spec, with each change reviewed (split the area if one harvest cannot read it whole)
- [ ] The stamp is a full harvest's, so the area reads fresh only when it is

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
