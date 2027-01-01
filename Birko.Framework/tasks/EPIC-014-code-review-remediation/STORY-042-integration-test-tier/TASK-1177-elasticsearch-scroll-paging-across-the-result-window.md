---
id: TASK-1177
parent: STORY-042
status: done
priority: P3
assignee: ai
created: 2027-01-01
depends-on: []
blocks: []
findings: [CR-M089]
---

# Elasticsearch store: scroll paging across `max_result_window`, proven live

## Context

STORY-042 cluster 5, re-checked 2027-01-01. Most of CR-M089 has been covered since it was filed: nine live test files
(aggregates, updates by query, index creation, mapping drift and more) and `ReadAllRoutingTests`. What is still untested is
the item the finding rated highest: `ReadStreamAsync` scrolling with an offset and a limit across the
`max_result_window` boundary (10000), where the skip and end bookkeeping lives.

## Acceptance criteria

- [x] A live test (`BIRKO_ES_URL`) seeds an index past 10000 documents and reads windows that start before, at and past
      the boundary, with an offset and a limit; each returns exactly the expected documents in order
- [x] Red with an off-by-one introduced in the skip or end bookkeeping
- [x] Any defect found is fixed in the same task, or filed if it is not contained

## Outcome (2027-01-01) — proven live; no defect, no production change

**Measured on a live Elasticsearch** (`Task1177ScrollPagingLiveTests`, `BIRKO_ES_URL`). An index of 10050 documents
ordered by `N`. `ReadStreamAsync` returns exactly the expected documents, in order, for six reads:

| Read | Path | Result |
|---|---|---|
| no limit | scroll | all 10050, past 10000 |
| limit 10 at offset 20 | plain `from`/`size` | 20–29 |
| limit 20 at offset 9990 | across the boundary, scroll with skip | 9990–10009 |
| limit 10 at offset 10000 | starting at the boundary | 10000–10009 |
| limit 100 at offset 10040 | running past the last document | 10040–10049 |
| no limit at offset 10030 | | 10030–10049 |

**A hypothesis falsified, not adopted (rule 54).** Reading the code suggested that a read with no limit would stop at
10000: it ends at `searchResponse.Total`, and the store never sets `track_total_hits`. Measured, it does not. That path
always scrolls, and a scroll request gets an exact total. Recorded so the next reader does not re-derive it.

**Proof:**
- *skip off by one* (`skip = count + 1`): fails the window across the boundary;
- *end off by one*: fails the inner window.

The remaining CR-M089 items were covered since it was filed: bulk, updates and deletes by query, and aggregates, by the
live suites.

**Human test plan:** N/A — covered by a live test.

## Human test plan

N/A — headless, covered by a live test.

Convention gate skipped: test-only change (one new live test class) plus the task file; no production code changed
