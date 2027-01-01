---
id: TASK-1185
parent: EPIC-026
status: todo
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

- [ ] `Birko.Data.InfluxDB` README and CLAUDE.md document the declaration, the trade-off and the collision rule, and the
      spec (InfluxDB store area) is updated
- [ ] Symbio.Affiliate builds against the change and its InfluxDB stores read existing data

## Human test plan

Run Symbio.Affiliate's import against an InfluxDB holding data written before the change, and confirm its logs and stats
still read.
