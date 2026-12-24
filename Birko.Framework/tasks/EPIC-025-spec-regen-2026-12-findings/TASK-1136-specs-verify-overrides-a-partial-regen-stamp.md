---
id: TASK-1136
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] A partial regen has a way to stay stale that verify honours (e.g. a frontmatter marker such as `harvest: partial` that makes verify anchor on `generated-at` alone), recorded in the skill
- [x] The roadmap's DV7 and `/specs verify` report views-and-aggregation stale until TASK-1134 runs

## Outcome (2026-12-24)

**Fixed in the specs skill** (project-lifecycle-skills `d774fac`, its TASK-434, field finding FIELD-032): a spec changed by
anything short of a full harvest, while sources it did not read had changed, carries `harvest: partial`; `/specs
verify` then anchors on `generated-at` alone and tags the area `(partial harvest)`, and a full `/specs regen` drops the
key. The roadmap's DV7 reads the same definition (its field list now names `harvest`).

**Checked here:** `views-and-aggregation` now carries the marker (this commit). Anchored on its own last commit
(`debbba24`) verify saw 4 changed sources; anchored on its stamp `22cd73f` it sees 44, so DV7 and `/specs verify` report
it stale until TASK-1134's full regen removes the marker.

**Note for this repo:** the single-requirement respecs done at story and fix close (e.g. TASK-1123 to TASK-1133) moved
`generated-at` to HEAD and need no marker: each area was fresh before, and the respec read exactly the change made. The
marker is for a respec on an area that was already stale.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
