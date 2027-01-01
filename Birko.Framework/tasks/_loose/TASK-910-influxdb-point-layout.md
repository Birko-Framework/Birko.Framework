---
id: TASK-910
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-11
depends-on: [TASK-908]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# InfluxDB: how the store lays out points (series per point, write-time timestamps)

## Context

Filed at the user's request (2026-11-11), from TASK-907's measurement:
- `InfluxDBStore` / `AsyncInfluxDBStore.ModelToPoint` writes every entity as one point tagged `Guid=<entity id>`, with
  every other property as a field. A tag is part of the series key, so **every entity is its own series**: reading
  or aggregating N entities makes InfluxDB stitch N series back together (pivot). Measured at 100k points: reading
  takes 45–50 s; a server-side Flux aggregate 46–49 s; aggregating the read rows in memory 51–79 ms. High series
  cardinality is also InfluxDB's documented main cost driver for memory and index size.
- The point timestamp is `DateTime.UtcNow` at write time, not a property of the entity (TASK-906 found time buckets
  grouped on write time).
- **Consumer:** Symbio.Affiliate's `Affiliate.Import` stores import/synchronization logs and stats in InfluxDB
  (`ImportErrorLogStore`, `SynchronizationLogStore`, `SynchronizationProgressLogStore`, `Stats`) — existing data was
  written in the current layout.

Options to weigh (not decided): the entity id as a field instead of a tag, with chosen low-cardinality properties
declared as tags (e.g. an attribute); a declared timestamp property; how reads, updates and deletes by id work without
the tag (Flux delete predicates accept only tags and time); migration or dual-read of existing data.

Native Flux aggregation (TASK-908) is only worth re-measuring after this change: with few series it may become faster
than reading everything.

**Decided by the user (2026-12-29):** measure first, then decide. Measure the current layout against the candidates (the Guid as a field with declared low-cardinality tags; a declared timestamp property) for reads, by-id update / delete and aggregates at 10k / 100k points, and bring the numbers with a migration plan for Symbio's Affiliate.Import before changing anything.

## Measurement (2026-12-29, live InfluxDB 2 in Docker, `Task910InfluxLayoutMeasureTests`)

Both layouts written and queried through the raw client with the same Flux. **Current** = the store's `ModelToPoint`
(the id a tag, so one series per entity; every other property a field; write-time timestamp). **Candidate** = the id a
field, `Kind` (10 values) a tag, the entity's own timestamp. One fresh bucket per case; times in ms.

| points | layout | write | read all | read by id | sum by Kind | update by id | delete by id |
|---|---|---|---|---|---|---|---|
| 10k | candidate | 384 | 314 | 92 | 13 | 107 | 20 |
| 10k | current | 520 | 4,541 | 10 | 4,288 | 16 | 40 |
| 100k | candidate | 1,462 | 2,438 | 717 | 19 | 722 | 21 |
| 100k | current | 2,452 | 38,538 | 8 | 50,509 | 18 | 554 |
| 1M | candidate | 11,230 | 14,661 | 8,006 | 34 | 8,077 | 16 |
| 1M | current | 24,984 | 450,985 | 33 | 635,105 | 535 | 2,216 |

- Reading everything and aggregating cost the current layout 15–30× and 1,500–18,000× more; both grow with the number
  of series, which is the number of entities.
- The candidate loses on one entity by id (read, update): with the id a field, finding it scans every point (8 s at
  1M). Delete by id is fast once the point's timestamp and tags are known (a delete predicate accepts only tags and time).
- **The candidate's hazard, measured:** two entities with the same tag values and the same timestamp are ONE point; the
  second overwrote the first (`Candidate_entities_sharing_tags_and_timestamp_collide`). A layout without the id tag must
  guarantee distinct timestamps within a tag set, or lose rows silently.

## Note from TASK-1176 (2027-01-01): the store's reads miss future and pre-1970 points

Measured live in TASK-1176: a Flux `range(start: 0)` with no stop ends at now() and starts at 1970, so a point stamped in
the future or before 1970 is left out. The migrator's count was fixed there (it reads the whole storable range). The
InfluxDB **store** still reads, counts and aggregates over `range(start: 0)`, in `InfluxDBStore`,
`AsyncInfluxDBStore` and `InfluxReadPlan`. An entity whose timestamp is in the future (a scheduled reading) or before 1970
is invisible to it. This is part of the point-layout question here: which timestamp an entity's point carries, and
therefore which range the store must read.

## Decision (2027-01-01, the user): the new layout, opt-in per model

A model opts into the measured candidate layout by declaring it: the entity id as a field, declared low-cardinality
properties as tags, and a declared property as the point's timestamp. A model that declares nothing keeps today's layout.
Symbio.Affiliate's existing data therefore needs no migration; a model switches when it is ready.

- **The collision hazard** (two entities with the same tags and timestamp become one point, measured) is refused by
  name wherever the store can detect it, never accepted silently (rule 22).
- **Finding one entity by id** is slower in the new layout (a scan); that is the accepted cost for the models that opt
  in.
- **The read range:** a model on the new layout carries its own timestamp, so the store must read the whole storable
  range for it (the TASK-1176 note above); today's layout stamps write time and is unaffected.

Decomposed 2027-01-01 into EPIC-026 (TASK-1180 to TASK-1185); this task stays the decision record. Was: decompose into tasks before any code (the declaration; write, read, update and delete by id in the new layout; the
collision refusal; the range; re-measuring native Flux aggregation, TASK-908).

## Acceptance criteria

- [x] Measure the current layout's cost (reads, updates/deletes by id, aggregates; 10k/100k/1M points) and the
      candidate layouts' (rule 54).
- [ ] The user decides the layout and the migration path for existing data (Symbio.Affiliate).
- [ ] Implement with tests red before; re-measure native Flux aggregation and record the decision.

## Out of scope

- The configurable read timeout (TASK-908).

## Human test plan

- Run Symbio.Affiliate's import against an InfluxDB holding data written in the old layout; confirm its logs and
  stats still read (or migrate as decided).

## Implementation plan
