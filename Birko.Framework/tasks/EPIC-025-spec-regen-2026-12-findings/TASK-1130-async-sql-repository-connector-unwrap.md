---
id: TASK-1130
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-08]
pr: null
github-issue: null
jira-key: null
---

# AsyncSqlModelRepository.Connector does not unwrap its store, unlike the other SQL repositories

## Context

Read from code: `AsyncSqlModelRepository<T>.Connector` reads `(Store as ISqlConnectedStore)?.Connector` without unwrapping decorators. Harmless today, because the constructor only accepts the SQL store itself, but it differs from how the other SQL repositories resolve `Connector`, so a future constructor taking a decorated store would get null.

Spec area: `repository-contract`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [x] Decide: align it with the others (unwrap), or record why not
- [x] A test pins the chosen behaviour

## Outcome (2026-12-23)

**Decided: align (unwrap).** Every other SQL repository finds its connector through `GetUnwrappedStore`, and the store
property's setter is protected, so a subclass can wrap the store; `AsyncSqlModelRepository<T>.Connector` then answered
null. Aligning changes nothing for an undecorated store (the only shape the constructor builds), only turns that null
into the connector; keeping it would leave one repository that silently differs, with nothing it earns. Not a decision
for the user: no caller sees a different value except one that saw null.

**Fix:** `Connector => Store?.GetUnwrappedStore<T, ISqlConnectedStore>()?.Connector`.

**Pinned:** `Task1130AsyncSqlRepositoryConnectorTests` (SQLite): `The_connector_is_found_through_a_decorator` (a subclass
wrapping its store in `AsyncDefaultStoreWrapper`) fails on the old code; `The_connector_of_an_undecorated_store_is_its_own`
is a contract pin. Data.SQL.SqLite (new tests), Data.SQL 1288, Data.StoreFactory 26. Spec `repository-contract`
respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
