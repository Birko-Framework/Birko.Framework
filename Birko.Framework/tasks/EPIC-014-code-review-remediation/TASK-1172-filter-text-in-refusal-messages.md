---
id: TASK-1172
parent: EPIC-014
feature: FEATURE-014
status: done
priority: P3
assignee: ai
created: 2026-12-31
depends-on: []
blocks: []
findings: []
---

# Refusal messages interpolate filter text: decide shape-only or keep, for the whole family

## Context

Spawned by [[TASK-448]], whose sweep is the deliverable this task acts on. The rule (CLAUDE-conventions.md, the TASK-308
entry, corrected by TASK-448) is that a refusal carries the node's type, never `expr.ToString()`. Measured by
`Task448ExpressionRenderingTests`: a rendered filter leaks inline literals always, and closure-captured values on any path
that normalized first.

**Sites that interpolate part of a filter**, so can carry data (2026-12-31 sweep):

- `Birko.Data.ElasticSearch/ElasticSearch/ElasticSearch.cs:193` — the entity guard's "could not be translated: {filter}";
- `ElasticSearch.cs:628`, `:660` — operand / boolean sub-expression refusals (`'{expr}'`);
- `Birko.Data.ElasticSearch.Views/ElasticSearchViewStore.cs:509`, `:513` — the view guard; both are reachable (the parser
  returns null for any node kind it does not know, and the catch takes any other exception);
- `Birko.Data.SQL/SQL/DataBase.cs:2072`, `:2172` — operand / boolean sub-expression refusals;
- `Birko.Data.Core/Expressions/CharComparison.cs:112` — the char-ordering refusal (`({node})`);
- `Birko.Data.Stores/ComputedValue.cs:109`, `:185`, `:191`, `:192` — computed-set refusals (`'{node}'`, `'{whole}'`).

**Sites that interpolate a member selector** (`x => x.Name`) carry no data and are not in scope:
`Birko.Data.Aggregates` ExpressionHelper, `DataBase_Field.cs` 403/438/453, `DataBase_View.cs`, `DataBase_ViewOrderBy.cs`,
`ViewDefinitionBuilder.cs`, `ModelMap.cs`, `Birko.Validation` PropertyRule.

**Why a decision, not a sweep-and-replace.** These messages are the diagnostic a developer reads when a filter is refused;
replacing the text with a node type makes some of them much harder to act on. Changing one site alone is the half-fix
§ TASK-215 names, so the family moves together or not at all.

## Decision (the user's, 2026-12-31): keep the text, blank the values

Every site keeps the filter's shape in its message, with each constant replaced by a placeholder: `v => (v.Name == <value>)`.
A developer still sees what was refused; no value reaches a log or an error response. One shared helper, used by every site.
Rejected: shape only (too hard to debug from), and the full text (it leaks values).

## Acceptance criteria

- [x] A decision recorded (the user's): shape only everywhere, the text kept everywhere, or the text kept with literals
      redacted. With its reason
- [x] Every site listed above follows it, each with a test that a literal in the filter does not reach the message (if
      redacting), red with the old interpolation restored
- [x] The rulebook entry updated to say which

## Outcome (2026-12-31) — the user's decision: keep the text, blank the values

**One producer.** `Birko.Data.Expressions.ExpressionText.Redacted` (new `Birko.Data.Core/Expressions/ExpressionText.cs`)
renders an expression with every non-null constant replaced by a parameter named `<value>` of the same type, so every
node stays valid:
- `v => (v.Name == "secret")` renders `v => (v.Name == <value>)`;
- a raw closure capture renders `<value>.secret`;
- `null` still renders `null`.

**Every listed site uses it:**
- the ElasticSearch untranslatable-filter guard on the entity store (`ElasticSearch.cs:193`) and on the view store (both
  lines);
- the ElasticSearch script operand and boolean sub-expression refusals (`:628`, `:660`);
- the SQL operand and boolean sub-expression refusals (`DataBase.cs:2072`, `:2172`);
- the char-ordering refusal (`CharComparison.RefuseOrdering`);
- every computed-set message in `ComputedValue`: `Refuse`'s `whole`, the unsupported node, the evaluation failure, the
  null and wrong-type value, and the not-a-top-level-property member, which the sweep had not listed.

**Tests** — each asserts the literal is absent and `<value>` present:

| Suite | Tests | Covers |
|---|---|---|
| `Task1172ExpressionTextTests` (Data.Core) | 4 | inline literal blanked with the shape kept; captured value blanked after normalization; raw capture renders its member name; null |
| ElasticSearch | 1 | the guard; also checks every inner exception's message |
| SQLite | 1 | the operand refusal |
| Data.Core | 1 | the char refusal |
| Data.Tests | 1 | the computed set |

**Proof**, six named reverts, each red:
- each of the four sites back to the raw interpolation;
- `ComputedValue.Refuse`'s `whole` raw;
- the helper redacting nothing (3 of its tests fail).

**Not directly tested:** no filter shape was found that reaches these, so they are covered only by sharing the helper
call:
- the ElasticSearch script refusals (628/660), which surface through the guard;
- the view store lines;
- SQL 2172;
- the other `ComputedValue` messages.

**Regression:** the full offline suite, every `tests/*` project, is green.
- `Birko.Data.SQL.Tests.ForeignAttributes` has no tests (a helper library).
- `Birko.Xaml.Avalonia.Tests` failed 1 of 538 under the full-suite load, then passed 538 of 538 twice alone. This change
  does not reach it; the failing test was not captured.

**Docs:**
- `CLAUDE-conventions.md` (the TASK-308 entry) names `ExpressionText.Redacted` as the way a message shows an expression.
- `filter-expression-translation` gains "A refusal message shows the filter's shape, never its values".

**Human test plan:** N/A — headless, covered by automated tests.

## Human test plan

N/A — headless framework behaviour, covered by automated tests.
