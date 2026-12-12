---
id: TASK-033
feature: FEATURE-011
parent: STORY-022
status: done
priority: P2
assignee: ai
created: 2026-05-28
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Configuration + Birko.Contracts DTO tests

## Context

Lightweight DTO-shape tests on `Birko.Configuration` and `Birko.Contracts`. Mostly POCOs, so the surface is small but worth pinning to catch accidental rename / removal that would break consumers.

## Acceptance criteria

- [x] `Birko.Configuration.Tests` / `Birko.Contracts.Tests` exist
- [x] Settings hierarchy chain instantiation (ISettings → Settings → PasswordSettings → RemoteSettings → SqlSettings → typed descendants)
- [x] Contract interface presence (ILoadable, ICopyable, IDefault, ITimestamped, IGuidEntity, ILogEntity, RetryPolicy)
- [x] Serialization round-trip for representative types
- [x] Wired into `Birko.Framework.slnx`

## Out of scope

- Heavy integration with downstream consumers (covered elsewhere)

## Done (2026-12-12)

Both projects existed when picked (Configuration 12 tests on LoadFrom and GetId; Contracts 8 on RetryPolicy), both in
the `.slnx`. Added:

- `Birko.Contracts.Tests/ContractShapeTests` (7): the member names and types of IGuidEntity, ITimestamped, ILogEntity
  (exactly IGuidEntity + ITimestamped, nothing of its own), IDefault, ILoadable and ICopyable, so a rename or a type
  change fails here on purpose; RetryPolicy round-trips through JSON, and partial JSON keeps the unnamed defaults.
- `Birko.Configuration.Tests/SettingsChainTests` (6): the chain's derivation, construction through every level with
  GetId, JSON round-trips of Settings, PasswordSettings (the password is serialized in plain text, as the type
  stores it) and RemoteSettings, and a PasswordSettings read without a password has an empty one, not null.

The typed SQL and document-store settings derive from these in their own projects and are tested there.

