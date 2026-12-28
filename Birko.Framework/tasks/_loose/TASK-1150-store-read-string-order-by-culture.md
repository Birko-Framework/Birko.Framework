---
id: TASK-1150
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-12]
pr: null
github-issue: null
jira-key: null
---

# Store reads ordered by a string sort by the process culture on the in-memory, JSON, XML and InfluxDB stores

## Context

Found at TASK-1145. `OrderByHelper.ApplyTo(IEnumerable<T>, OrderBy<T>)` sorts with the default comparer, so a store read
ordered by a string property (`Read(filter, orderBy, …)`) on the in-memory, JSON, XML and InfluxDB stores orders strings
in the current culture (`"apple"` before `"Banana"`), and a page holds different rows on machines with different
cultures. The SQL stores order by the column's collation, the document servers by their own rules. TASK-909 settled the
order for aggregates (ordinal); nothing settles it for entity reads. TASK-1145 added an overload taking a comparer, used
only by the Elasticsearch grouped view.

**Decided by the user (2026-12-28), with TASK-1158:** every store's sorted read follows C#'s order: strings ordinal, NULL first ascending, Guid as `Guid.CompareTo`. In-memory stores use an ordinal comparer; SQL adds the ordinal key, the NULL-first term and the Guid key; a store with no form refuses a string ORDER BY by name.

## Acceptance criteria

- [ ] Decide (the user) what order a store read by a string promises across backends, and record it
- [ ] The in-memory backends follow it, with tests; any backend that cannot is refused or documented by name

## Human test plan

N/A — fully covered by automated tests.
