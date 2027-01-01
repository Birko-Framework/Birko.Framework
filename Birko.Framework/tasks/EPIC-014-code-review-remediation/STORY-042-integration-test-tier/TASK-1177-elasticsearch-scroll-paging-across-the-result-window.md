---
id: TASK-1177
parent: STORY-042
status: todo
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

- [ ] A live test (`BIRKO_ES_URL`) seeds an index past 10000 documents and reads windows that start before, at and past
      the boundary, with an offset and a limit; each returns exactly the expected documents in order
- [ ] Red with an off-by-one introduced in the skip or end bookkeeping
- [ ] Any defect found is fixed in the same task, or filed if it is not contained

## Human test plan

N/A — headless, covered by a live test.
