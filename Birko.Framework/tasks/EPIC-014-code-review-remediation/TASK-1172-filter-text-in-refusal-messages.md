---
id: TASK-1172
parent: EPIC-014
feature: FEATURE-014
status: todo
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

## Acceptance criteria

- [ ] A decision recorded (the user's): shape only everywhere, the text kept everywhere, or the text kept with literals
      redacted. With its reason
- [ ] Every site listed above follows it, each with a test that a literal in the filter does not reach the message (if
      redacting), red with the old interpolation restored
- [ ] The rulebook entry updated to say which

## Human test plan

N/A — headless framework behaviour, covered by automated tests.
