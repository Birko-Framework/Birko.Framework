---
id: TASK-1145
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-09]
pr: null
github-issue: null
jira-key: null
---

# An Elasticsearch grouped view sorts string keys by the process culture

## Context

Read from code: `ElasticSearchViewStore` orders grouped rows with `OrderByHelper.ApplyTo`, the default comparer, so string keys sort by culture, unlike TASK-909's ordinal row order for store aggregates, SQL views and the Cosmos grouped view.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [x] Reproduced with keys whose culture and ordinal orders differ, or closed
- [x] If real: ordinal, as the other backends, with a test

## Outcome (2026-12-24)

**Real, reproduced live** (Elasticsearch 7.17): a grouped view ordered by a string key returned `apple, Banana, cherry`
(culture) where TASK-909's ordinal order is `Banana, apple, cherry`. `ElasticSearchViewStore` sorted the grouped rows in
memory with `OrderByHelper.ApplyTo`, the default comparer. One of TASK-912's unchecked view row orders.

**Fix:** `OrderByHelper.ApplyTo(IEnumerable<T>, OrderBy<T>?, IComparer<object?>?)`, a new overload (the old one passes
null, the default comparer, so its callers are unchanged); the grouped view passes
`AggregateMath.ValueComparer(StringComparison.Ordinal)`.

**Pinned:** `Task1145EsGroupedViewOrdinalOrderLiveTests` (both directions), failing on the old code with the culture
order. ES.Views 45/45 live; InMemory 516, JSON 521, XML 599 (the unchanged overload's callers). Spec
`views-and-aggregation` respecced (the grouped ordering and the shared sort requirement).

**Spawned:** TASK-1150, entity reads ordered by a string on the in-memory, JSON, XML and InfluxDB stores follow the
culture too; what a store read promises across backends is a decision, not a fix.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
