---
id: EPIC-026
# status — one of: planned, in-progress, done, cancelled
status: in-progress
created: 2027-01-01
owner: ai
affects: [Birko.Data.InfluxDB]
---

# Birko.Data.InfluxDB: an opt-in point layout

## Area of concern

Decided by the user on 2027-01-01 in [[TASK-910]], after measuring both layouts live. Today the InfluxDB store writes every
entity as one point whose id is a **tag** and whose timestamp is the **write time**, so every entity is its own series.
At 1M entities, reading everything takes about 7.5 minutes and a grouped sum about 10.5 minutes.

A model can now **opt in** to the measured alternative:
- the id becomes a **field**;
- declared low-cardinality properties become the **tags**;
- a declared property becomes the point's **timestamp**.

At 1M, that reads everything about 30 times faster and aggregates about 18,000 times faster. Finding one entity by id
becomes a scan (about 8 s at 1M), which is the accepted cost.

A model that declares nothing keeps today's layout, byte for byte, so Symbio.Affiliate's existing data needs no migration.

**The hazard, measured:** two entities with the same tags and the same timestamp are one point, and the second overwrites
the first. It is refused by name wherever the store can detect it, never accepted silently (rule 22).

## Tasks

| Task | What |
|---|---|
| TASK-1180 | The declaration: how a model opts in, resolved once, with invalid declarations refused |
| TASK-1181 | Writing in the new layout, with the collision refusal |
| TASK-1182 | Reading, counting and aggregating in the new layout, over the whole storable range |
| TASK-1183 | Update and delete by id in the new layout |
| TASK-1184 | Re-measure through the store, and native Flux aggregation (TASK-908) |
| TASK-1185 | Docs, and a check that today's layout and Symbio.Affiliate are unaffected |
| TASK-1188 | Native Flux aggregation for the cases proven exact (the user's decision at TASK-1184) |
