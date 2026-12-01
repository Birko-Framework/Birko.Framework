---
id: TASK-1036
parent: EPIC-014
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
findings: [CR-M276]
pr: null
github-issue: null
jira-key: null
---

# An on-the-fly Elasticsearch view queries an index the store never writes

## Context

Found by [[TASK-1024]]'s close-gate code review (2026-12-01, its finding 2, pre-existing; filed as CR-M276, continuing EPIC-014's CR series at medium severity). The store names a type's index
through `ElasticSearchStoreHelper.ResolveIndexName`: `{Settings.Name}_{IndexSettings name, else StorageName.Of(type)}`,
sanitized. `ElasticSearchViewIndexResolver` names an OnTheFly or Auto view's source index on its own:
`StorageName.Of(PrimarySource).ToLowerInvariant()`, with no `Settings.Name` prefix, no `IndexSettings`, and no
sanitizing. So a view over a store with any prefix reads an index the store never writes, and gets nothing or an error.
TASK-1024 made it somewhat worse: a `[Table]` name with a space or `/` is sanitized on the store side only. That breaks
CLAUDE-conventions rule 16 (a name one layer creates and another reads back has one producer).

## Acceptance criteria

- [ ] A view's source index is named by `ElasticSearchStoreHelper.ResolveIndexName`, given the settings of the store
      whose data it reads, the same producer the store uses (prefix, `IndexSettings`, sanitizing)
- [ ] A live test: a store with a prefix writes, and an OnTheFly view over its type reads those documents back; red
      before the change
- [ ] A Persistent view's own index name (`definition.Name`) is unchanged

## Out of scope

- The other backends' views, which already use the store's name (MongoDB) or read a container they are given (Cosmos DB).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-1036` — leave empty until then._
