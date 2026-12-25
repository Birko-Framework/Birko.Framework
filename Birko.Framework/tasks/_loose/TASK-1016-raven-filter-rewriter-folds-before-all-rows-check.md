---
id: TASK-1016
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-28
depends-on: []
blocks: []
related: [TASK-1008, TASK-867, TASK-865, TASK-215]
findings: []
pr: null
github-issue: null
jira-key: null
---

# RavenFilterRewriter folds a null ordering before its all-rows check

## Context

Found by [[TASK-1008]]'s pass 1 (NULL semantics) on 2026-11-28; the user asked for it to be filed.

`RavenFilterRewriter.Rewrite` (`Birko.Data.RavenDB/Expressions/RavenFilterRewriter.cs`, line 70) runs
`NullOrderingFold.Rewrite` before `PredicateScope.IsExplicitAllRows`. So `!(x.Score > nul)` with a null `nul` folds to
`true` and is returned as "no predicate", which a write treats as every document. Today that is safe only because the
public write guard (TASK-865) refuses the filter before `Rewrite` runs. A future caller of `Rewrite` on a write path
that does not guard first would write the whole collection with no exception.

## Acceptance criteria

- [x] Every write path that calls `Rewrite` is listed and shown to guard first (or the ones that do not are fixed,
  red first).
- [x] `Rewrite` no longer turns a folded-to-true filter into "no predicate" silently on a write: either the order is
  changed so only an explicit `x => true` drops the predicate, or a write-path test pins the guard-first order.
- [x] RavenDB's live suite passes.

## Outcome (2026-12-25): the guard-first order holds and is pinned; no code change

**Every write path that reaches `Rewrite` guards first** (the first criterion). `RavenFilterRewriter.Rewrite` is called by
the sync and async `ReadCore` / `CountCore`, the aggregates, the views and the index manager's map-reduce queries, all
reads. The filtered writes (`Update(filter, PropertyUpdate)`, `Update(filter, Action)`, `Delete(filter)`, sync and
async) call `RequireFilter` and `RequireBoundedFilter` on the caller's original filter first and reach `Rewrite` only
through `Read`, so a filter that folds to `true` (`!(x.Score > nul)`) is refused before it can become "no predicate".

**The pin already exists** (the second criterion's "a write-path test pins the guard-first order"): the shared
`NullOrderingScopeContract.Contract_A_destructive_filter_negating_a_null_ordering_is_refused`, 54 cases on RavenDB
(every shape × Delete / Update(PropertyUpdate) / Update(Action), sync and async). **Proven able to fail:** with
`RequireBoundedFilter` removed from the sync `Update` for the run, 9 of the 54 failed (every shape on that write); restored,
54/54. Changing `Rewrite`'s order was the alternative and was not needed: reads must still answer a folded-to-true filter
as every document, which is what `Rewrite` returning no predicate does.

**Live:** RavenDB's null-ordering scope contract 160/160 (Docker, 2026-12-25).

## Human test plan

N/A — fully covered by automated tests.
