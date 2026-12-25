---
id: TASK-1020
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
related: [TASK-1008, TASK-869, TASK-873, TASK-857, TASK-211]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Stale SQL translation comments and the SET refusal message

## Context

Found by [[TASK-1008]]'s pass 2 (method calls, casts and string matching) on 2026-11-28; the user asked for it to be filed.

- `Birko.Data.SQL/SQL/DataBase.cs` about lines 1012-1014 say a string method's comparison argument is intentionally
  ignored; since TASK-869 it is honoured or refused.
- About line 1311 says comparison semantics are delegated to the column collation; since TASK-873 a string list is exact
  (the comparer half is [[TASK-1017]]).
- The SET refusal message (about line 379) lists `GetValueOrDefault`, which is rewritten to `??` before it can reach
  that point, and leaves out the Math calls a SET refuses (TASK-857).
- Added by TASK-1008's pass 4: `Birko.Data.SQL/SQL/DataBase_RuleField.cs` lines 71-78 still say a bare table qualifier
  fails on PostgreSQL with 42P01, "tracked separately"; TASK-211's FROM alias fixed that.

## Acceptance criteria

- [x] The comments state what the code does now.
- [x] The SET refusal message lists what a SET actually refuses; any test asserting the message is updated.

## Outcome (2026-12-25)

- `DataBase.cs`'s string-pattern comment no longer says the comparison argument is intentionally ignored: it is honoured
  or refused by the string-method translation (TASK-869).
- The "comparison semantics are delegated to the column collation" comment the task placed near line 1311 is gone
  already (rewritten since TASK-873); nothing left to change there.
- The SET refusal message now lists what a SET value translates: `string.Replace`, `ToLower` / `ToUpper` and their
  invariant forms without a culture; it says `GetValueOrDefault` arrives as `??` and that a Math call is not translated
  in a SET value (TASK-857). No test or spec asserts the message text (searched).
- `DataBase_RuleField.cs` no longer describes PostgreSQL's 42P01 on a mixed-case qualifier as open: TASK-211's bare
  `FROM` alias fixed it.

Comments and one message only; Data.SQL 1294, SqLite 3419.

## Human test plan

N/A — fully covered by automated tests.
