---
id: TASK-1036
parent: EPIC-014
feature: FEATURE-014
# status: todo | in-progress | verify | done | cancelled
status: done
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

- [x] A view's source index is named by `ElasticSearchStoreHelper.ResolveIndexName`, given the settings of the store
      whose data it reads, the same producer the store uses (prefix, `IndexSettings`, sanitizing)
- [x] A live test: a store with a prefix writes, and an OnTheFly view over its type reads those documents back; red
      before the change
- [x] A Persistent view's own index name (`definition.Name`) is unchanged

## Out of scope

- The other backends' views, which already use the store's name (MongoDB) or read a container they are given (Cosmos DB).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

Drafted 2026-12-02 at pick: the view store has no store settings, so it cannot reach the store's producer. Add a
constructor that takes the source store's `Settings`, and a public `Settings.IndexNameFor(type)` over
`ElasticSearchStoreHelper.ResolveIndexName`. Public because that helper is `internal`, and a consumer that compiles the
store and its views into different assemblies could not reach it. Mark the settings-less constructor `[Obsolete]`
rather than removing it: it still serves an index written outside a Birko store, and Symbio's factory keeps compiling.

## Outcome (2026-12-02)

- `Settings.IndexNameFor(type)` (Birko.Data.ElasticSearch): the store's producer (prefix, `IndexSettings`, sanitizing),
  public.
- `ElasticSearchViewStore(client, definition, sourceSettings)`: an on-the-fly or Auto view reads
  `sourceSettings.IndexNameFor(PrimarySource)`. The resolver takes the settings, and without them it keeps the old bare
  name.
- The two-argument constructor is `[Obsolete]`. The 7 older test files index documents straight into the unprefixed
  index, so each carries a `CS0618` pragma that says why.
- `ElasticSearchViewManager` is unchanged: it only ensures a Persistent named view's own index, and that name is
  unchanged.
- Tests: `Task1036EsViewStoreIndexLiveTests`, live on Elasticsearch.
  - Red first: the three read tests failed with the new constructor wired to the old name. They cover a prefixed
    store's documents, an `IndexSettings` name, and a `[Table]` name with a space that only the store's producer
    sanitizes.
  - The fourth test pins a Persistent named view's own index.
  - Green: the views suite 44/44 live. Symbio.Birko builds.
- Consumer: Symbio's `ViewStoreFactory.CreateElasticStore` uses the obsolete constructor. It builds with a CS0618
  warning; Symbio is not warnings-as-errors. Its Elasticsearch views read nothing from its own stores until it passes
  the settings. Symbio was told.
