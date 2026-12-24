---
id: TASK-1134
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] `/specs regen views-and-aggregation` reads every source as of now, diffed against the spec, with each change reviewed (split the area if one harvest cannot read it whole)
- [x] The stamp is a full harvest's, so the area reads fresh only when it is

## Outcome (2026-12-24)

**Full harvest at `242a2d7e`.** All 82 sources re-read as of that commit (five slices: definitions and managers; the SQL
view engine and providers; PostgreSQL materialized views, MongoDB and RavenDB; Elasticsearch and Cosmos DB; the
aggregation contract, SQL aggregation, sort, time intervals, paging), each diffed against the spec as of `22cd73f`, the
last full harvest, under the stable-wording rule.

**55 changes, all accepted as intended by the user** (38 changed, 15 added, 1 removed, 1 renamed; 45 → 51 requirements,
212 → 265 scenarios). The causes are closed tasks the spec never absorbed, chiefly TASK-851, 858, 867, 872, 878, 885 to
887, 890 to 892, 895 to 899, 901, 902, 905 to 907, 909, 911, 1017, 1024, 1025 and 1036. Among them: SUM over no rows is 0
(TASK-886), the provider dialect renders every aggregate (TASK-892), string MIN/MAX is ordinal on every backend
(TASK-907), MongoDB time buckets (TASK-906, newly specced), the index an Elasticsearch view reads (TASK-1024 / 1036), the
Cosmos DB filter pre-pass. New requirements also cover the Elasticsearch view Ensure, the MongoDB store aggregation
pipeline and its builder, Cosmos DB store aggregates, and the aggregate string-order rules.

**Stamp:** `generated-at` is the harvest's HEAD and `harvest: partial` (TASK-1136) is gone, so the area reads fresh only
because it is. Sources re-resolved from the map: `FacetAggregationHelper.cs` (deleted at TASK-877) dropped, three added.
`shaped-by` gains FEATURE-026 (append-only); `shaped-by-unresolved` is now this run's 141.

**Suspected bugs, specced as they are, filed by the user's choice:** TASK-1137 to TASK-1147 (11). Two harvest notes were
left out on purpose: the decimal AVG sort on the server versus the C# value (documented as deliberate in the code) and
TASK-912's known MongoDB view collation gap.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
