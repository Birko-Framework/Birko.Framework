---
id: TASK-1146
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-10]
pr: null
github-issue: null
jira-key: null
---

# A Cosmos DB view with a string MIN/MAX runs its grouping query twice

## Context

Read from code: `CosmosViewStore` calls `ThrowIfStringOrderUnsoundAsync`, which runs the whole grouping statement before the real one: double request charge, and the two reads are not one snapshot.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [x] Measured (request charge of one read), or closed
- [x] If real: one query answers both, or the cost is documented and decided

## Outcome (2026-12-24)

**Real, measured on the emulator:** a grouped view with a string MIN/MAX sent **2** query requests per read
(`ThrowIfStringOrderUnsoundAsync` ran the whole grouping statement again to read TASK-907's check columns): twice the
request charge, and the rows checked were not the rows answered (two reads, not one snapshot).

**Fix:** such a view runs its statement once through `GetItemQueryStreamIterator`; each page is buffered and deserialized
twice through the client's own serializer (`ClientOptions.Serializer`, or the SDK's default Newtonsoft.Json when none is
set), as a dictionary for the check columns and as the view type. Views without a string extreme keep the typed iterator.

**Pinned:** `Task1146CosmosStringExtremeOneQueryTests`, counting query requests with a `RequestHandler`, under the SDK's
default serializer and Birko's `CosmosGuidIdSerializer`: 1 request (2 on the old code, which fails it); the answer and the
TASK-907 refusal unchanged. CosmosDB.Views 176/176 live. Spec `views-and-aggregation` respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
