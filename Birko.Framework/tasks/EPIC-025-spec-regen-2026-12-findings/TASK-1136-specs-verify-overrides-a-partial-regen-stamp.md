---
id: TASK-1136
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-14]
pr: null
github-issue: null
jira-key: null
---

# /specs verify reads a deliberately older stamp as fresh after a partial regen is committed

## Context

Found in the 2026-12-23 spec regen (see TASK-1134). The specs skill's verify anchors on the later of `generated-at` and the spec's own last commit, so that a spec committed after its stamp is not reported stale. A partial regen that leaves `generated-at` at the last full harvest on purpose, to keep the area stale, is defeated by that rule: its own commit becomes the anchor. The skill lives at `C:\Users\FinStat\.claude\skills\specs` (shared user-level; verify.md, regen.md).

Spec area: `specs skill`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] A partial regen has a way to stay stale that verify honours (e.g. a frontmatter marker such as `harvest: partial` that makes verify anchor on `generated-at` alone), recorded in the skill
- [ ] The roadmap's DV7 and `/specs verify` report views-and-aggregation stale until TASK-1134 runs

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
