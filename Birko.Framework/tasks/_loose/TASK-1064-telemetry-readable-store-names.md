---
id: TASK-1064
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-04
depends-on: []
blocks: []
related: [TASK-1063, TASK-1062]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Telemetry: readable store span names and store-type tags

## Context

Asked for by DraCode (its TASK-124, seen in the Aspire dashboard); the user chose "build it" (2026-12-04). DraCode wraps a
factory store through its interface, `factory.GetAsyncStore<T>().WithAsyncBulkInstrumentation<IAsyncBulkStore<T>, T>()`,
and the span was named from `typeof(TStore).FullName`:
`Birko.Data.Stores.IAsyncBulkStore`1[[DraCode.KoboldLair.Data.Entities.DragonHistoryEntity, DraCode.KoboldLair,
Version=1.0.0.0, Culture=neutral, PublicKeyToken=null]].Read`. The same string was the `birko.store.type` tag on every
metric series.

## Acceptance criteria

- [x] Spans are named `"{Entity}.{Operation}"` (`DragonHistoryEntity.Read`).
- [x] `birko.store.type` is the inner store's runtime type, short (`AsyncInMemoryStore<Order>`): no namespace, arity or
      assembly; `birko.store.entity_type` the short entity name. Metrics carry the same values.
- [x] Tests (`Task1064ReadableNamesTests`): an async and a sync store wrapped through its interface name the span and
      tags readably, in spans and metrics (red before: the 182-character name above); the name helper on nested generics
      and arrays. `StoreInstrumentationTests`' span-name expectation updated to the new shape. Birko.Telemetry,
      .OpenTelemetry and .AspNetCore suites pass.
- [x] Docs: docs/telemetry.md, Birko.Telemetry CLAUDE.md, Birko.Telemetry.OpenTelemetry README, Recent Updates.

A changed signal: dashboards or alerts keyed on the old span names or `birko.store.type` values need the new ones. Symbio
uses the wrappers (told).

## Human test plan

DraCode, in its Aspire dashboard: a Dragon reply's store spans read `DragonHistoryEntity.Read` (or the entity concerned),
with `birko.store.type` a short store name and no assembly version anywhere in the span or the store metrics.

## Outcome (2026-12-04)

Done; signed off by the user. Checked in DraCode's Aspire dashboard: store spans read `UserEntity.Read`,
`DragonHistoryEntity.Update` and so on, with no assembly version, under the /dragon request beside its `chat glm-5.3` span.
