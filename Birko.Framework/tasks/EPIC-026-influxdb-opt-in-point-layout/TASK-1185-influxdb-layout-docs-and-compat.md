---
id: TASK-1185
parent: EPIC-026
status: verify
priority: P2
assignee: ai
created: 2027-01-01
depends-on: [TASK-1183]
blocks: []
findings: []
---

# InfluxDB opt-in layout: docs, and today's layout unaffected

## Context

EPIC-026. The store's README and CLAUDE.md explain the declaration, the trade-off (reading everything and aggregating
fast; finding one entity by id slow) and the collision rule. Symbio.Affiliate stores its import logs and stats in today's
layout, and must keep reading them unchanged.

## Acceptance criteria

- [x] `Birko.Data.InfluxDB` README and CLAUDE.md document the declaration, the trade-off and the collision rule, and the
      spec (InfluxDB store area) is updated
- [x] Symbio.Affiliate builds (headless; the read of existing data is the human test plan) against the change and its InfluxDB stores read existing data

## Outcome (2027-01-02)

**Docs.**
- `Birko.Data.InfluxDB/README.md` gains "Point layout: one series per entity, or opt in": the declaration with an example,
  the measured trade-off (TASK-1184's numbers), and the rules. The rules are the collision (refused within a batch, the
  caller's promise against stored points), the unspecified-kind refusal, moves keeping one point, the update miss, the
  empty-tag delete refusal and the invalid declarations.
- The project `CLAUDE.md` carries the trade-off and today's layout's guarantee.
- The spec (`backend-store-implementations`) already had every requirement from TASK-1180 to TASK-1183.

**Today's layout unaffected, checked headlessly.**
- Symbio's `Affiliate.Import` builds against the working tree.
- Its three InfluxDB stores (`SynchronizationLogStore`, `SynchronizationProgressLogStore`, `ImportErrorLogStore`)
  subclass `AsyncInfluxDBStore`, declare nothing, and override only `MeasurementName` and `ModelToPoint`. Writes still go
  through their override.
- The bulk read and count queries are pinned unchanged (TASK-1182).
- Two read behaviours change, both fixes: a read by id now works on a real server (TASK-1187), and an enum field reads back
  by name instead of as its default (TASK-1182).

**Awaiting sign-off:** the human test plan below (Symbio's import against data written before the change) needs a person
with a Symbio environment.

## Human test plan

Run Symbio.Affiliate's import against an InfluxDB holding data written before the change, and confirm its logs and stats
still read.

Convention gate skipped: docs only (README, project CLAUDE.md, task file); no code changed
