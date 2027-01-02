---
area: filter-expression-translation
generated-at: 733d41263a0c87d138dbd2d35148bfda7827426a
generated-on: 2026-12-29
sources:
  - ../Birko.Data.Core/Expressions/BoundedFilterGuard.cs
  - ../Birko.Data.Core/Expressions/CharComparison.cs
  - ../Birko.Data.Core/Expressions/DateTruncation.cs
  - ../Birko.Data.Core/Expressions/ExpressionNormalizer.cs
  - ../Birko.Data.Core/Expressions/ExpressionParameterReplacer.cs
  - ../Birko.Data.Core/Expressions/NullOrderingFold.cs
  - ../Birko.Data.Core/Expressions/PredicateScope.cs
  - ../Birko.Data.Core/Expressions/SpanContains.cs
  - ../Birko.Data.Core/Text/LikePatternRegex.cs
  - ../Birko.Data.Core/Text/OrdinalCaseClasses.cs
  - ../Birko.Data.Core/Filters/IFilter.cs
  - ../Birko.Data.Core/Filters/ModelByGuid.cs
  - ../Birko.Data.Core/Filters/ModelsByGuid.cs
  - ../Birko.Data.ElasticSearch/ElasticSearch/ElasticSearch.cs
  - ../Birko.Data.ElasticSearch/Stores/AsyncElasticSearchStore.cs
  - ../Birko.Data.ElasticSearch/Stores/ElasticSearchStore.cs
  - ../Birko.Data.RavenDB/Expressions/RavenFilterRewriter.cs
  - ../Birko.Data.SQL.MSSql/Database/Connector/MSSqlConnector.cs
  - ../Birko.Data.SQL.MSSql/Database/Connector/MSSqlConnector_ColumnNames.cs
  - ../Birko.Data.SQL.MSSql/Database/Connector/MSSqlValueFragmentDialect.cs
  - ../Birko.Data.SQL.MySQL/Database/Connectors/MySQLConnector.cs
  - ../Birko.Data.SQL.MySQL/Database/Connectors/MySQLConnector_ColumnNames.cs
  - ../Birko.Data.SQL.MySQL/Database/Connectors/MySqlValueFragmentDialect.cs
  - ../Birko.Data.SQL.PostgreSQL/Database/Connectors/PostgreSQLConnector.cs
  - ../Birko.Data.SQL.PostgreSQL/Database/Connectors/PostgreSQLConnector_ColumnNames.cs
  - ../Birko.Data.SQL.PostgreSQL/Database/Connectors/PostgreSqlValueFragmentDialect.cs
  - ../Birko.Data.SQL.SqLite/Database/Connectors/SqLiteConnector.cs
  - ../Birko.Data.SQL.SqLite/Database/Connectors/SqLiteConnector_ColumnNames.cs
  - ../Birko.Data.SQL.SqLite/Database/Connectors/SqLiteDecimal.cs
  - ../Birko.Data.SQL.SqLite/Database/Connectors/SqLiteExactFunctions.cs
  - ../Birko.Data.SQL.SqLite/Database/Connectors/SqLiteStringMatch.cs
  - ../Birko.Data.SQL.SqLite/Database/Connectors/SqLiteValueFragmentDialect.cs
  - ../Birko.Data.SQL/SQL/Conditions/Condition.cs
  - ../Birko.Data.SQL/SQL/Conditions/Join.cs
  - ../Birko.Data.SQL/SQL/Conditions/RuleConditionConverter.cs
  - ../Birko.Data.SQL/SQL/Conditions/SqlConversion.cs
  - ../Birko.Data.SQL/SQL/Conditions/SqlStringMatch.cs
  - ../Birko.Data.SQL/SQL/Conditions/SqlValueFragmentDialect.cs
  - ../Birko.Data.SQL/SQL/Connectors/AbstractConnectorBase.cs
  - ../Birko.Data.SQL/SQL/Connectors/IConditionStrategy.cs
  - ../Birko.Data.SQL/SQL/Connectors/SqlBuilderContext.cs
  - ../Birko.Data.SQL/SQL/Connectors/Strategies/ComparisonConditionStrategy.cs
  - ../Birko.Data.SQL/SQL/Connectors/Strategies/EqualConditionStrategy.cs
  - ../Birko.Data.SQL/SQL/Connectors/Strategies/InConditionStrategy.cs
  - ../Birko.Data.SQL/SQL/Connectors/Strategies/LikeConditionStrategy.cs
  - ../Birko.Data.SQL/SQL/Connectors/Strategies/NullConditionStrategy.cs
  - ../Birko.Data.SQL/SQL/DataBase.cs
  - ../Birko.Data.SQL/SQL/DataBase_BooleanPredicate.cs
  - ../Birko.Data.SQL/SQL/DataBase_CallTranslation.cs
  - ../Birko.Data.SQL/SQL/DataBase_Field.cs
  - ../Birko.Data.SQL/SQL/DataBase_OrderBy.cs
  - ../Birko.Data.SQL/SQL/DataBase_RuleField.cs
  - ../Birko.Data.SQL/SQL/DataBase_Table.cs
  - ../Birko.Data.SQL/SQL/SqlLiteral.cs
  - ../Birko.Data.TimescaleDB/Database/Connectors/TimescaleDBConnector.cs
# source-commits: omitted — every source is inside this repo, so `generated-at` covers them (regen step 5c).
shaped-by: [FEATURE-014, FEATURE-026, FEATURE-028]
# Evidence pass 2026-12-23 over 706 feature-linked tasks: 565 resolved, 141 did not (no reachable commit whose subject
# leads with the id, the state gate, or a collided id: TASK-554, 597 and 812 each named two tasks). A consumer's own id ("Symbio TASK-819") is not evidence. Earlier entries kept append-only.
shaped-by-derived: true
shaped-by-unresolved: 141
# 2026-11-15 (TASK-917): SqlValueFragmentDialect gained SqlValueFragmentDialect_View.cs (CreateOrReplaceViewSql,
# ViewExistsSql) and each provider dialect overrides them. Their behaviour is specified in views-and-aggregation
# ("Provider view DDL and existence"). TASK-1008 moved that file and SqlValueFragmentDialect_Aggregate.cs to
# views-and-aggregation in the map, so neither is a source of this area.
---
# LINQ filter expression translation to backend queries

## Purpose

Every Birko store accepts its filter as a C# lambda — `Expression<Func<T, bool>>`. Backends that own a
LINQ provider (MongoDB, CosmosDB, RavenDB) hand the tree straight to their driver; backends that
compile a delegate (InMemory, JSON, XML) just run it. Handing the tree over is not the same as it being
understood: a driver's translator supports the methods it knows, and `SpanContains` (below) exists
because MongoDB's does not know the one the C# compiler now picks for `array.Contains`. The two backends specified here — **SQL** (four
providers: SQLite, PostgreSQL, MySQL, MSSQL) and **ElasticSearch** — have neither, so each carries a
hand-rolled translator that walks the expression tree and emits a native query: a tree of
`Birko.Data.SQL.Conditions.Condition` objects rendered into a parameterised `WHERE` clause, or a NEST
`QueryBase`.

Because the two translators are independent hand-written walkers, the *same* C# predicate can be
translated differently — or, for shapes neither walker understands, not at all. This document records
what each translator actually produces, including the shapes that are silently dropped or widened,
because those are the cases where a filter returns the wrong rows rather than failing. A shared
pre-pass, `ExpressionNormalizer` (in `Birko.Data.Core`), runs at the lambda boundary of both
translators. It is not the only piece the two backends share: `PredicateScope` decides for both what an
explicit all-rows filter is, and `NullOrderingFold`, which ElasticSearch runs at its lambda boundary, is what
`PredicateScope` asks about an ordering against null (both in `Birko.Data.Core`, specified below).

## Requirements

### Requirement: Filter abstraction

The system SHALL expose `IFilter<TModel>` with a single member `Expression<Func<TModel, bool>>? Filter()`
whose return value MAY be `null`, and SHALL ship two reusable implementations: `ModelByGuid<TModel>`
(returns `x => x.Guid == Guid`) and `ModelsByGuid<TModel>` (returns
`x => x.Guid != null && Guids.Contains(x.Guid.Value)`).

#### Scenario: Guid filter for a single model

- **Given** a `ModelByGuid<Foo>` constructed with the guid `11111111-1111-1111-1111-111111111111`
- **When** `Filter()` is called
- **Then** the returned lambda body compares `x.Guid` for equality against that guid, captured from the filter instance's `Guid` property

#### Scenario: A null guid collection is refused

- **Given** `new ModelsByGuid<Foo>(null)`, or `Guids = null` on an existing one
- **When** it runs
- **Then** `ArgumentNullException` is thrown (TASK-189, SH-L134). A null collection used to make `Filter()` answer no
  filter, which a store reads as every row, while an empty one matches none

#### Scenario: Empty guid collection yields a real filter

- **Given** a `ModelsByGuid<Foo>` constructed with an empty `IEnumerable<Guid>`
- **When** `Filter()` is called
- **Then** it returns the `x.Guid != null && Guids.Contains(x.Guid.Value)` lambda — an empty-collection `Contains`, not `null`

### Requirement: Funcletization of parameter-free subtrees

`ExpressionNormalizer.Normalize` SHALL replace every subtree that references no `ParameterExpression`
with a `ConstantExpression` carrying that subtree's evaluated value, except subtrees whose node type is
`Constant`, `Parameter`, `Lambda` or `Quote`, and except subtrees of type `void`. When evaluation
throws, the node SHALL be left unchanged rather than propagating the exception — except `OperationCanceledException` and
`OutOfMemoryException`, which propagate (TASK-189, SH-L136).

#### Scenario: Closure variable collapses to a constant

- **Given** a predicate `x => x.Name == prefix + suffix` where `prefix` and `suffix` are captured locals
- **When** `ExpressionNormalizer.Normalize` visits the body
- **Then** the whole right-hand side is replaced by a single `ConstantExpression` holding the concatenated string

#### Scenario: Parameter-free ternary collapses before any parser sees it

- **Given** a predicate `x => x.Status == (useDraft ? Draft : Active)` where `useDraft` is a captured bool
- **When** the body is normalized
- **Then** the `ConditionalExpression` is gone, replaced by the constant value of the surviving branch

#### Scenario: A subtree that throws is left for the parser

- **Given** a parameter-free subtree whose evaluation throws (for example a division by a captured zero)
- **When** `TryFold` compiles and invokes it
- **Then** the exception is swallowed and the original node is returned unchanged

#### Scenario: Cancellation inside a parameter-free subtree propagates

- **Given** a parameter-free subtree whose evaluation throws `OperationCanceledException`
- **When** it is normalized
- **Then** the cancellation propagates instead of being swallowed

#### Scenario: Nested lambda keeps funcletization conservative

- **Given** a subtree that wraps an inner lambda with its own parameter
- **When** `ContainsParameter` inspects it
- **Then** the inner lambda's parameter counts as "contains a parameter", so the subtree is not folded

#### Scenario: Null input

- **Given** a `null` expression
- **When** `ExpressionNormalizer.Normalize(null)` is called
- **Then** it returns `null`

### Requirement: A lifted ordering of two values read from the row is guarded against null

`NullOrderingFold` SHALL also rewrite a lifted `<`, `<=`, `>` or `>=` both of whose operands read the entity
(`x.A > x.B`, `x.N > x.B`) into the same ordering behind a `!= null` test of each operand that can be null:
`x.A != null && x.B != null && x.A > x.B`. That is what C# means by it, since a lifted ordering with a null operand is
`false` (TASK-1053). An operand widened from a non-nullable type (`Convert(x.N, Int32?)`) SHALL NOT be guarded, because
it is never null; an ordering against a value, and an ordering that is not lifted, SHALL be left as they are. Every
translator that runs the fold receives the guarded form: MongoDB and its views, Cosmos DB, Elasticsearch and RavenDB.

#### Scenario: MongoDB no longer matches the null rows

- **Given** rows whose `A` / `B` are 5 / 3, 1 / 3, 3 / 3, 5 / null, null / 3 and null / null, and `x => x.A > x.B`
- **When** it is read on MongoDB
- **Then** only the 5 / 3 row is returned, and `!(x.A > x.B)` returns the other five. Before TASK-1053 MongoDB ranked
  null below every value and returned 5 / null too (and missed it under the negation), for nullable ints, an int against
  a nullable one and nullable chars alike (`tests/Shared/StoreContract/NullPairOrderingContract.cs`, all eleven backends)

#### Scenario: Cosmos DB no longer matches two nulls

- **Given** the same rows and `x => x.A >= x.B`
- **When** it is read on Cosmos DB
- **Then** the 5 / 3 and 3 / 3 rows are returned. Before TASK-1053 the null / null row matched too

#### Scenario: Only an operand that can be null is guarded

- **Given** `x => x.A > x.B`, `x => x.N > x.B` (`N` an `int`) and `x => x.A > 3`
- **When** `NullOrderingFold.Rewrite` runs
- **Then** the first gains two `!= null` tests, the second one (on `B`), and the third is returned by reference; each
  rewritten filter selects the same rows as the original compiled delegate
  (`tests/Birko.Data.Core.Tests/Task1053NullPairOrderingTests.cs`)

### Requirement: Desugaring boolean ternary and boolean null-coalescing

`ExpressionNormalizer` SHALL rewrite a parameter-dependent `ConditionalExpression` of type `bool` into
`(test && ifTrue) || (!test && ifFalse)`, and a `Coalesce` node of type `bool` into
`(left == true) || (left == null && right)`. A `ConditionalExpression` or `Coalesce` of any other type
SHALL be left intact for the value parser. A `ConditionalExpression` whose test folded to a constant
`bool` SHALL be replaced by the surviving branch outright.

#### Scenario: Boolean ternary becomes boolean algebra

- **Given** the predicate body `x.Vip ? x.Premium : x.Active` (all `bool`)
- **When** `VisitConditional` runs
- **Then** the result is `OrElse(AndAlso(x.Vip, x.Premium), AndAlso(Not(x.Vip), x.Active))` — only AND/OR/NOT remain

#### Scenario: Nullable-bool coalesce becomes boolean algebra

- **Given** the predicate body `x.Approved ?? x.Active` where `x.Approved` is `bool?`
- **When** `VisitBinary` sees the `Coalesce` node with `node.Type == typeof(bool)`
- **Then** it emits `(x.Approved == true) || (x.Approved == null && x.Active)` and re-visits the result

#### Scenario: Numeric ternary survives for the value parser

- **Given** the operand `(x.Vip ? x.Premium : x.Score)` of type `int` inside a comparison
- **When** `VisitConditional` runs
- **Then** the `ConditionalExpression` is returned updated but intact, to be rendered later as `CASE WHEN … END` (SQL) or a Painless ternary (ElasticSearch)

#### Scenario: Constant test collapses the ternary

- **Given** a ternary whose test funcletized to `Constant(true)`
- **When** `VisitConditional` runs
- **Then** the `ifTrue` branch is returned and the `ifFalse` branch is discarded **without being visited**, so it is
  never folded and nothing in it is evaluated (TASK-189, SH-L136: a side effect in the discarded branch used to run once)

### Requirement: Boolean constants left by the expansions are reduced away

`ExpressionNormalizer` SHALL reduce the boolean constants its own expansions produce: `X && true` to
`X`, `X && false` to `Constant(false)`, `X || false` to `X`, `X || true` to `Constant(true)`, and the
negation of a constant test to the opposite constant. The reduction SHALL be semantics-preserving — the
normalized predicate SHALL agree with the original lambda for every input — and SHALL NOT suppress the
expansion itself: a ternary with non-constant branches still yields an `OrElse` of two `AndAlso` nodes.

This exists because a downstream parser is entitled to be surprised by a dangling constant operand.
RavenDB renders the unreduced `X && true` as the malformed RQL `where (Score = $p0 and)` rather than
rejecting it (TASK-222).

#### Scenario: A ternary with literal branches collapses to its test

- **Given** the predicate body `x.Score == null ? true : false`
- **When** the expansion `(c && true) || (!c && false)` is reduced
- **Then** only the test survives — the result is the `Equal` node, with no boolean constant anywhere in the tree

#### Scenario: The expansion itself is not suppressed

- **Given** a ternary whose branches are both real predicates
- **When** the normalizer runs
- **Then** the result is still an `OrElse` of two `AndAlso` nodes — SQL and ElasticSearch depend on receiving AND/OR/NOT here, so the reduction must not go further than the constants

### Requirement: A lifted ordering against null is folded to false before a document-store translator sees it

`Birko.Data.Expressions.NullOrderingFold.Fold` / `Rewrite` SHALL replace every lifted `<`, `<=`, `>` or `>=` one of
whose operands is null — the null constant, or a subtree that does not read the entity and evaluates to null — with
`Constant(false)`, the value C# defines it as, and SHALL then reduce the boolean constants that leaves (`&&`, `||`,
`!`, a conditional whose test became constant, and `==` / `!=` / `^` of two constants). `IsNullOrdering` SHALL NOT
claim `==` / `!=` against null (an ordinary filter on the null rows), an ordering that is not lifted or is lifted to
null, or an operand whose evaluation throws. A filter with no null ordering and no ordering of two values read from
the row (§ *A lifted ordering of two values read from the row is guarded against null*) SHALL be returned by reference.
`MatchesNothing` SHALL be true only for a filter whose body is the constant `false`.

It is the one producer of "which comparison is a null ordering": `PredicateScope` asks `IsNullOrdering` (TASK-865), and
the translators that hand a tree to a backend whose null semantics differ call the fold (TASK-867) — RavenDB
(`RavenFilterRewriter`), Cosmos DB, MongoDB and their views, and Elasticsearch (`ParseLambda`, which renders a
folded constant as match-none / match-all). The stores apply it after their write guard, because a folded
`!(x.Score > nul)` is the constant `true`, which `PredicateScope.IsExplicitAllRows` reads as the all-rows synonym.
SQL does not use it: its parser represents the same comparison as the empty `IN` (§ *SQL null and HasValue
translation*).

#### Scenario: A null ordering folds to false and the filter still answers what C# answers

- **Given** a captured `int? nul` that is null and the filters `x.Score > nul`, `nul < x.Score`, `x.Score <= (int?)null`,
  `!(x.Score > nul)`, `x.Score > nul || x.A > 4` and `!(x.Score > nul || x.A > 3)`
- **When** `NullOrderingFold.Rewrite` runs
- **Then** the bodies are `False`, `False`, `False`, `True`, `(x.A > 4)` and `Not((x.A > 3))`, and each folded filter
  selects the same rows as the original compiled delegate (`tests/Birko.Data.Core.Tests/NullOrderingFoldTests.cs`)

#### Scenario: A filter with no null ordering is untouched

- **Given** `x.Score == nul`, `x.Score != nul` or `x.Score > 3`
- **When** the fold runs
- **Then** the same lambda instance is returned

#### Scenario: An operand that throws is not claimed null

- **Given** `x => x.Score > boom()` where `boom` throws when invoked
- **When** the fold runs
- **Then** the filter is returned unchanged

#### Scenario: Only a filter folded to false matches nothing

- **Given** `x => x.Score > nul && x.A > 1` and `x => !(x.Score > nul)`
- **When** each is folded and `MatchesNothing` asked
- **Then** the first is `true` and the second (folded to `true`) is `false`; a `null` filter is `false`

### Requirement: A member reached through an interface is rebound to the concrete property

`ExpressionNormalizer` SHALL rewrite a property access whose member is declared on an **interface** to an
access of the concrete receiver type's own property of the same name and property type, searched
most-derived first (`DeclaredOnly` on each type up the `BaseType` chain). A `Convert` / `TypeAs` of a
concrete receiver to the interface SHALL be stripped first. The member SHALL be left as it is when the
receiver is itself interface-typed, when no public instance property of that name and type exists (an
explicit implementation), or when the member is not a property.

This exists because in generic code `k => k.Scope == s` written against `TKnowledge : ISyncKnowledgeItem`
binds `k.Scope` to the interface property, which carries none of the model's mapping attributes, so a
translator that names fields from those attributes built the wrong field (TASK-157).

#### Scenario: An interface-bound member takes the model's mapping

- **Given** a model whose `Scope` property carries `[Keyword(Name = "scope")]`, and a predicate built in
  generic code so that `k.Scope` binds to `ISyncKnowledgeItem.Scope`
- **When** the normalizer visits the member
- **Then** the access is rebound to the model's own `Scope` property, so ElasticSearch queries the declared
  `scope` field rather than a dynamic `.keyword` sub-field that does not exist, and SQL honours a
  `[NamedField]` remap

#### Scenario: A constrained type parameter's Convert is stripped

- **Given** `Convert(x, IFace).Member` — the shape a type parameter without a class constraint produces —
  where `x` is a concrete model
- **When** the normalizer visits it
- **Then** the result is the concrete property accessed directly off `x`

#### Scenario: An explicit implementation keeps the interface member

- **Given** a model that implements the interface property explicitly, so it declares no public property of
  that name
- **When** the normalizer visits the access
- **Then** the interface member is kept unchanged

### Requirement: Parameter-sharing predicate composition

`ExpressionParameterReplacer` SHALL combine two `Expression<Func<T, bool>>` lambdas with `AndAlso` /
`OrElse` by rewriting the right lambda's parameter to the left lambda's parameter — never by emitting
an `InvocationExpression` — and SHALL return the right lambda unchanged when the left is `null`. Both combinators SHALL refuse a null `right`, and the replacer a null parameter, with
`ArgumentNullException` (TASK-189, SH-L137).

#### Scenario: Two predicates share one parameter

- **Given** `left = a => a.Active` and `right = b => b.Age > 18`
- **When** `ExpressionParameterReplacer.AndAlso(left, right)` is called
- **Then** the returned lambda has exactly one parameter (`left`'s) and its body is `AndAlso(a.Active, a.Age > 18)` with every occurrence of `b` replaced by `a`

#### Scenario: Null left side

- **Given** `left = null` and any `right`
- **When** `OrElse(left, right)` is called
- **Then** `right` is returned by reference, unmodified

### Requirement: SQL predicate parsing starts at the lambda boundary

`DataBase.ParseConditionExpression` SHALL, on encountering a `LambdaExpression`, take the first
parameter's type as the column-resolution type, run `ExpressionNormalizer.Normalize` over the body, then
`RewriteBooleanComparisons` over the result (TASK-863), and then parse that body.

#### Scenario: Normalizer runs exactly once, at the boundary

- **Given** any predicate lambda
- **When** `ParseConditionExpression` is called with it
- **Then** the body is normalized before any condition object is built, so the recursive parser below never encounters a parameter-free ternary, `??`, or closure arithmetic

#### Scenario: Parameter type drives column resolution

- **Given** the lambda `(Invoice x) => x.Number == "FV1"`
- **When** the body is parsed
- **Then** `typeof(Invoice)` is threaded through as `exprType` and used by `ResolveColumnName` to map `Number` to its SQL select name

### Requirement: SQL constant-boolean predicates

`DataBase.ParseConditionExpression` SHALL translate a predicate whose normalized body is
`Constant(true)` into an EMPTY condition sequence (meaning "no filter"), and a body of
`Constant(false)` into a single condition with `Name = "1"`, an empty `Values` and
`Type = ConditionType.In` — the empty `IN`, rendered `1 = 0` (`MakeFalseCondition`). It is the one always-false leaf
`AbstractConnectorBase.ConstantTruth` knows, so a negation the parser has already put on the condition reduces it to
always-true (TASK-861). The same two outcomes SHALL be produced when an AND/OR tree short-circuits to a constant.

When the always-true outcome is reached on a parent that carries an enclosing `Not` (`IsNot` set), it SHALL consume
that negation and produce the always-false condition instead of the empty sequence (`AlwaysTrue(parent)`: NOT TRUE is
FALSE, TASK-1012). Likewise `IsConstantBoolCondition` SHALL read an operand that was left untouched (no `Name`, no
sub-conditions, no `Values`) as `true`, or `false` when it carries `IsNot`.

#### Scenario: Always-true predicate produces no WHERE clause

- **Given** the predicate `_ => true`
- **When** `ParseConditionExpression` runs and the resulting (empty) sequence reaches `AbstractConnectorBase.AddWhere`
- **Then** `ConditionDefinition` returns an empty string and no ` WHERE ` text is appended to the command

#### Scenario: Always-false predicate produces an impossible WHERE

- **Given** the predicate `_ => false`
- **When** the condition is rendered by `InConditionStrategy`
- **Then** the SQL is `1 = 0` and no parameter is bound. Before TASK-861 it was `1 = @p` bound to `0`, which nothing
  reduced, so under a negation it rendered a WHERE that is true of every row

#### Scenario: AND with a false operand short-circuits

- **Given** `x => false && x.Active`
- **When** `TryGetLiteralBool` resolves the left operand to `false` without allocating a condition, and returns `null` for the parameter-bound right operand
- **Then** `MakeFalseCondition` is returned — but only after `x.Active` has been parsed into a condition that is then discarded, so an operand the parser refuses still throws beside a constant `false`

#### Scenario: OR with a true operand widens to no filter

- **Given** `x => true || x.Active`
- **When** the AND/OR branch resolves the literal bools
- **Then** an empty condition sequence is returned — the predicate matches every row

#### Scenario: A surviving operand is unwrapped, not wrapped in a group

- **Given** `x => true && x.Active`
- **When** the left operand resolves to constant true
- **Then** `ReturnSingleSubCondition` makes the parent the right condition's predicate (`BecomePredicateOf`: its `Name`, `Type`, `Values`, `SubConditions` and the other predicate properties), XORs the two `IsNot` flags and takes the survivor's own `IsOr` (or returns it standalone), so no redundant group is emitted

#### Scenario: A negated always-true group matches no row

- **Given** `x => !(x.A > 3 || true)`
- **When** the `Not` branch toggles `IsNot` on the condition it hands down and the OR branch finds its right operand constant-true
- **Then** `AlwaysTrue(parent)` clears the `IsNot` and returns the always-false condition, so the SQL is `1 = 0` and a read
  returns no row, as C# does. Before TASK-1012 the empty sequence was returned whatever the parent carried, the NOT was
  dropped and a read returned every row (measured on SQLite: 6 of 6, C# 0); destructive writes refused it
- **And** `x => x.A > 0 && !(x.A > 3 || true)` reduces the same way to no row, and `x => x.A > 0 || !(x.A > 3 || true)`
  to `A > 0` (`tests/Birko.Data.SQL.Tests/Task1002ScopeReductionCorpusTests.cs`)

### Requirement: SQL comparison operators

`DataBase.ParseConditionExpression` SHALL map `Equal` to `ConditionType.Equal`, `NotEqual` to
`ConditionType.Equal` with `IsNot = true`, `LessThan` to `Less`, `LessThanOrEqual` to `LessAndEqual`,
`GreaterThan` to `Greather`, and `GreaterThanOrEqual` to `GreatherAndEqual`; and the rendering
strategies SHALL invert each comparison operator when `IsNot` is set. Because a condition is rendered
`column op value` whichever side each operand came from, a comparison whose parameter-free operand is on
the LEFT and parameter-bound operand on the right SHALL swap the operands and mirror the operator via
`FlipComparison` before the condition is built (SH-M123, TASK-153). A binary node that is none of the six
comparisons and not AND/OR, or an AND/OR whose operands are not `bool`, SHALL be refused with
`NotSupportedException` naming the operator when it references the parameter (`RefuseNode`, TASK-860).

#### Scenario: Not-equal renders as `<>`

- **Given** `x => x.Status != 3`
- **When** `EqualConditionStrategy.BuildSql` renders the resulting condition
- **Then** the SQL is `Status <> @param` because `IsNot` is set

#### Scenario: Negated greater-than inverts the operator

- **Given** a `Greather` condition with `IsNot = true`
- **When** `ComparisonConditionStrategy.GetOperator` runs
- **Then** it returns `" <= "`, not `"NOT >"`

#### Scenario: An ordering comparison with the constant on the left mirrors the operator

- **Given** `x => 5 > x.Age`
- **When** the comparison branch assigns `ConditionType.Greather` from the node type, finds the left operand parameter-free and the right parameter-bound, swaps them and flips the type to `Less`
- **Then** the rendered SQL is `Age < @param(5)`, meaning what C# means. Before TASK-153 the operands were swapped without flipping and `25 > x.Age` returned the ages 30–60 where C# selects 10 and 20; an equality is symmetric and is unaffected

#### Scenario: A binary node the switch does not cover is refused when it reads the row

- **Given** a binary node over the row that is neither AND/OR nor one of the six comparison node types — a `bool?` XOR, an array index, a shift — or an `&` / `|` over integers
- **When** the condition type is chosen
- **Then** `NotSupportedException` naming the operator is thrown. Before TASK-860 it was parsed as an `==` of its operands
- **And** a parameter-free node stays at the initialised `ConditionType.Equal` and is folded by parse-time evaluation

### Requirement: SQL parse-time evaluation of parameter-free comparisons

When neither side of a non-AND/OR binary comparison references a lambda parameter,
`DataBase.ParseConditionExpression` SHALL evaluate the whole comparison at parse time and return
`AlwaysTrue(parent)` for `true` (the empty sequence, or the always-false condition when the parent carries a
`NOT`) or `MakeFalseCondition` for `false`; if evaluation throws, it SHALL fall through to normal parsing. A
lambda's body is funcletized first, so this branch is reached through the public entry given an expression
that is not a lambda (TASK-1014).

#### Scenario: A closure-only comparison folds away

- **Given** `x => configId == null` where `configId` is a captured nullable and is in fact `null`
- **When** the comparison is parsed
- **Then** `EvaluateExpression` yields `true` and an empty condition sequence is returned — no column is referenced

#### Scenario: Evaluation failure degrades to normal parsing

- **Given** a parameter-free comparison whose evaluation throws
- **When** the `try` block catches the exception
- **Then** parsing continues into the value-expression / operand branches instead of propagating

#### Scenario: A negated true constant comparison matches no row

- **Given** `Expression.Not(Expression.Equal(Constant(1), Constant(1)))` passed to `ParseConditionExpression` (not a lambda)
- **When** it is parsed
- **Then** the result is the always-false condition, not an empty sequence, and `WouldTargetEveryRow` does not call it
  a whole-table write. Before TASK-1014 the `true` was "no condition" whatever the parent carried, so the `NOT` was
  dropped and the filter read every row (`tests/Birko.Data.SQL.Tests/Task1014ConstantComparisonNotTests.cs`)

### Requirement: SQL null and HasValue translation

The SQL translator SHALL emit `ConditionType.IsNull` for an equality (`==` / `!=`) against the literal `null`, for a
closure operand that evaluates to `null`, and for `Nullable<T>.HasValue`; `HasValue` SHALL toggle
`IsNot` so a bare `x.Prop.HasValue` becomes `IS NOT NULL` and `!x.Prop.HasValue` becomes `IS NULL`.
`NullConditionStrategy` SHALL render `IsNull` as `Name IS NULL` or `Name IS NOT NULL` and SHALL never
bind a parameter.

A lifted ordering (`<`, `<=`, `>`, `>=`) against a `null` value — literal, closure or the constant side of a value
comparison — SHALL become the empty `IN` (`ComparedWithNull`): `1 = 0`, because C# answers `false` for every row, and
under a negation the always-true term that is reduced away (TASK-859). `AbstractConnectorBase.ConstantTruth` reduces
the enclosing groups with it, so a filter that therefore means every row (`!(x.Score > nul)`) reads every row and is
refused by a destructive statement. A negated group whose only child is that empty `IN` SHALL be folded into the leaf
as an empty `NOT IN`.

The translator SHALL make a filter answer what the C# predicate answers when an operand is NULL (TASK-859, always on,
no flag). The parser records each comparison operand that can be NULL (`Condition.NullableOperands`, with
`NullOperandMatches`): a plain column whose CLR type holds null and which is not declared NOT NULL or primary, a value
fragment whose type holds null, or either side of a column-versus-column comparison. Once the whole tree is built,
`ApplyCSharpNullSemantics` SHALL add a leg only where SQL's UNKNOWN and C# differ:

- outside a negation, a comparison C# answers `true` on NULL (`!=`, a `NOT IN` whose list held no `null`, an `IN` whose
  list held one) SHALL gain `OR operand IS NULL`;
- inside a negation, a comparison C# answers `false` on NULL (`==`, an ordering, an `IN` whose list held no `null`)
  SHALL gain `AND operand IS NOT NULL`.

Every other comparison, a comparison over an operand that cannot be NULL, and a condition built by hand SHALL keep
its SQL. A `null` in a `Contains` list SHALL be taken out of the bound `IN` and recorded as "a NULL operand matches"
(`MarkNullableIn`); a list holding only `null` SHALL become the operand's `IS [NOT] NULL`; over an operand that cannot
be NULL the `null` is simply dropped. The shared `tests/Shared/StoreContract/NullFilterContract.cs` asks these shapes
of all four providers against C#.

#### Scenario: Literal null equality becomes IS NULL

- **Given** `x => x.DeletedAt == null`
- **When** the right operand (a null `ConstantExpression`) is parsed under the comparison's parent condition
- **Then** `parent.Type` is set to `ConditionType.IsNull` and the SQL is `DeletedAt IS NULL`

#### Scenario: A closure variable holding null becomes IS NULL, not `= NULL`

- **Given** `x => x.ConfigId == configId` where the captured `configId` evaluates to `null`
- **When** the normalizer has folded that closure member to `Constant(null)` and the constant branch finds a parent whose `Type` is not `In`
- **Then** `parent.Type` becomes `ConditionType.IsNull`, avoiding a `Col = NULL` predicate that SQL would evaluate as UNKNOWN for every row

#### Scenario: Bare HasValue becomes IS NOT NULL

- **Given** `x => x.ClosedAt.HasValue`
- **When** `TryParseHasValue` runs with `isNegated: false`
- **Then** the condition is `IsNull` with `IsNot` toggled on, rendering `ClosedAt IS NOT NULL`

#### Scenario: Negated HasValue becomes IS NULL

- **Given** `x => !x.ClosedAt.HasValue`
- **When** the `Not` branch calls `TryParseHasValue` with `isNegated: true`
- **Then** `IsNot` is left alone, rendering `ClosedAt IS NULL`

#### Scenario: HasValue on a closure nullable is a bool constant

- **Given** `x => x.Flag == filterId.HasValue` where `filterId` is a captured nullable
- **When** the closure `HasValue` member is parsed under a parent condition
- **Then** the evaluated bool is bound as the parent's single value rather than becoming a null check

#### Scenario: A nullable not-equal gains its IS NULL leg

- **Given** a nullable `Score` column and `x => x.Score != 5`
- **When** the tree is built and `ApplyCSharpNullSemantics` runs
- **Then** the clause is `(Score <> @p OR Score IS NULL)`, so the NULL rows match as they do in C#
  (`tests/Birko.Data.SQL.SqLite.Tests/Task859NullComparisonTests.cs`: 59 of 60 rows)

#### Scenario: A negated equality gains IS NOT NULL inside the negation

- **Given** the same column and `x => !(x.Score == 5)`
- **Then** the clause is `NOT ((Score = @p AND Score IS NOT NULL))`, which is true of the NULL rows, as C# is
- **And** a plain `x => x.Score == 5` keeps `Score = @p`, since SQL and C# already agree there

#### Scenario: A column that cannot be NULL keeps its SQL

- **Given** a non-nullable `Amount` column and `x => x.Amount != 2` or `x => !(x.Amount == 2)`
- **Then** the clauses are `Amount <> @p` and `NOT (Amount = @p)`, with no leg

#### Scenario: An ordering against a null value matches no row

- **Given** `x => x.Score > nul` or `x => x.Score <= nul`, where the captured `int? nul` is `null`
- **When** the comparison is parsed
- **Then** the condition is the empty `IN` and the SQL is `1 = 0`, matching no row as in C#. Before TASK-859 the closure's
  `null` made the comparison `Score IS NULL`, which matched the NULL rows

#### Scenario: The negation of an ordering against null matches every row

- **Given** `x => !(x.Score > nul)` with `nul` null
- **When** the negated group around the empty `IN` is folded into an empty `NOT IN`
- **Then** no WHERE is rendered and a read returns every row, while `Delete` with that filter throws
  `WholeTableWriteException` and leaves every row

#### Scenario: A list holding null matches the NULL rows

- **Given** a nullable `Score` column and `x => list.Contains(x.Score)` where `list` holds values and `null`
- **When** the `Contains` arm builds the `In`
- **Then** the `null` is removed from the bound values and the clause is `(Score IN (…) OR Score IS NULL)`; its negation
  renders `Score NOT IN (…)` with no leg, and a list holding only `null` renders `Score IS NULL`. Before TASK-859 the
  `null` was dropped (no NULL row matched) or bound (`NOT IN (5, NULL)` matched no row at all)

### Requirement: SQL bare boolean column access

The SQL translator SHALL translate a `bool`-typed member accessed directly off the lambda parameter
(optionally through a `Convert`) into an explicit equality condition with `Values = { true }` and the
column name resolved with the table qualifier.

#### Scenario: Bare boolean member

- **Given** `s => s.IsActive`
- **When** the top-level `MemberExpression` reaches the bare-boolean branch
- **Then** the condition is `Name = ResolveColumnName(exprType, "IsActive", withTableName: true)`, `Type = Equal`, `Values = { true }`

#### Scenario: Unresolvable column falls back to the property name

- **Given** a bare boolean member whose property has no mapped field and no `ResolveFieldSelectName` hit
- **When** the condition name is assigned
- **Then** the raw C# member name is used as the column name

### Requirement: A boolean compared with a boolean is rewritten before the SQL parser sees it

`DataBase.ParseConditionExpression` SHALL, once at the lambda boundary and after `ExpressionNormalizer`, run
`RewriteBooleanComparisons` (TASK-863). It SHALL walk predicate positions only — `&&`, `||`, `&` and `|` over `bool`,
and `!` — and SHALL rewrite each `==` / `!=` whose two operands are typed `bool` and which has no operator method:
`e == true` and `e != false` (the constant on either side) into `e`; `e == false` and `e != true` into `!e`, a `!` over
a `!` cancelling; a predicate compared with a predicate into `(a && b) || (!a && !b)` for `==` and
`(a && !b) || (!a && b)` for `!=`. It SHALL rewrite `x.Opt.Value` of a `bool?` read from the row into the lifted
`x.Opt == true`, `!x.Opt.Value` into `x.Opt == false`, and `x.Opt.Value == c` / `!= c` into `x.Opt == c` / `x.Opt == !c`,
so a NULL row matches none of them. It SHALL leave alone a plain `bool` column (read straight off the parameter, through
a `Convert` too) compared with a constant, which stays a column-against-value condition; two plain `bool` columns,
which the column-comparison builder renders; two constants; and a lifted `bool?` comparison (`x.Opt != true`), whose
NULL rows TASK-859's legs handle. The rewrite is exact because each rewritten operand is a non-nullable C# `bool`.

#### Scenario: HasValue compared with false is IS NULL

- **Given** `x => x.Score.HasValue == false` (or `!= true`, or `false == x.Score.HasValue`)
- **When** the rewrite turns it into `!x.Score.HasValue`
- **Then** the SQL is `Score IS NULL`. Before TASK-863 it rendered `Score IS NOT NULL`, the complement, so a delete
  removed exactly the rows the caller meant to keep (measured on SQLite, PostgreSQL, MySQL and SQL Server)

#### Scenario: A comparison or a group compared with false is negated

- **Given** `x => (x.Score == x.Peer) == false` or `x => (x.Score == 5 && x.Amount > 1) == false`
- **When** the rewrite turns each into `!(…)`
- **Then** the negated condition is parsed, with TASK-859's NULL legs, and matches the rows C# matches. Before TASK-863
  the bare comparison or group was rendered and the constant was lost

#### Scenario: A translated method compared with a bool keeps its pattern

- **Given** `x => x.Name.StartsWith("a") == true` or `x => x.Name.Contains("b") != true`
- **When** the rewrite turns them into `x.Name.StartsWith("a")` and `!x.Name.Contains("b")`
- **Then** the `LIKE` binds the search pattern. Before TASK-863 the bool was bound as the LIKE (or IN) value

#### Scenario: The Value of a nullable bool is compared with true

- **Given** `x => x.Opt.HasValue && x.Opt.Value` and `x => x.Opt.HasValue && !x.Opt.Value`
- **When** `x.Opt.Value` becomes `x.Opt == true` and `!x.Opt.Value` becomes `x.Opt == false`
- **Then** each returns the rows C# returns and a NULL row matches neither. Before TASK-863 `x.Opt.Value` resolved to
  the column with no value and rendered `Opt = NULL`, which matched nothing

#### Scenario: A plain bool column against a constant is unchanged

- **Given** `x => x.Flag == false`
- **When** the rewrite meets it
- **Then** the node is left as it is and parsed as `Flag = @p` with `false` bound

#### Scenario: Every shape agrees with C# on four providers

- **Given** the 83 shapes of `tests/Shared/StoreContract/BoolComparisonContract.cs` (HasValue, comparisons, groups,
  string and IN calls, `bool` and `bool?` columns, `.Value`, `??`, predicate against predicate)
- **When** each is read, counted, deleted and updated on SQLite, PostgreSQL, MySQL and SQL Server
- **Then** each touches exactly the rows `Compile()` matches. With the rewrite off, 80 of 166 cases failed per provider

### Requirement: SQL string pattern methods

The SQL translator SHALL map `StartsWith` to `ConditionType.StartsWith`, `EndsWith` to
`ConditionType.EndsWith`, and `String.Contains` to `ConditionType.Like`; SHALL take ONLY the first
argument as the search pattern for those three methods, a `char` pattern being rewritten to a
one-character string first (TASK-860); SHALL honour or refuse an explicit `StringComparison` as
§ *An explicit StringComparison on a SQL string call is translated exactly or refused* says, and refuse the
`(string, bool, CultureInfo)` overload (TASK-869). Without a comparison the match follows the column's
collation (TASK-869, the user's decision). For that form `SqlBuilderContext.FormatValue` SHALL wrap the bound value with
`value%`, `%value%` and `%value` respectively, after `SqlBuilderContext.EscapeLikePattern` has prefixed
each LIKE metacharacter in the value — `%`, `_`, `[` (SQL Server's character class) and the escape
character itself — with `SqlBuilderContext.LikeEscapeCharacter` (`!`). `LikeConditionStrategy` SHALL render
` LIKE ` or ` NOT LIKE ` followed by the bound value and ` ESCAPE '!'`. The escape character is not the
backslash, because inside a MySQL string literal a backslash is itself an escape (SH-M134, TASK-153).

A `String.StartsWith` / `EndsWith` / `Contains` whose object AND pattern argument both reference the
parameter (`x.Name.StartsWith(x.Code)`) SHALL be refused with `NotSupportedException`: a LIKE pattern built
from a column needs string concatenation, which the providers do not spell alike (SH-M125). A call whose
searched string is a value and whose pattern is a column (`"Abcdef".StartsWith(x.Code)`) SHALL be refused
too: LIKE answers the reverse question (TASK-860).

Before anything runs, each escaped LIKE pattern SHALL pass the dialect's `RequireLikePattern`. Only SQL
Server's refuses: a pattern longer than `MaxLikePatternLength` (4000 characters, the `%` wildcards and `!`
escapes included) throws `NotSupportedException` (TASK-874).

#### Scenario: A char pattern is a one-character string

- **Given** `x => x.Code.Contains('b')`
- **When** the predicate is parsed
- **Then** the call is rewritten to `Contains("b")` and binds `%b%`. Before TASK-860 the char was bound as
  itself, which no provider compares as text, and `Contains('b')` matched only `"B"` (measured)

#### Scenario: A value searched for a column pattern is refused

- **Given** `x => "Abcdef".StartsWith(x.Code)`
- **Then** `NotSupportedException` is thrown. Before TASK-860 it rendered `Code LIKE 'Abcdef%'`, the reverse question

#### Scenario: A LIKE term past SQL Server's limit is refused

- **Given** `x => x.Code.Contains(term)` on SQL Server, where `term` is 3999 plain characters
- **When** `LikeConditionStrategy` formats the pattern `%term%` (4001 characters)
- **Then** `NotSupportedException` naming the 4000-character limit is thrown and nothing runs. Before TASK-874
  a count, update or delete failed with Msg 8152 and a read returned 0 rows with the matching row stored.
  SQLite, PostgreSQL and MySQL run the same term (`tests/Shared/StoreContract/StringComparisonFilterContract.cs`,
  `tests/Birko.Data.SQL.MSSql.Tests/LikePatternLimitTests.cs`)

#### Scenario: A metacharacter in the search term stays literal

- **Given** `x => x.Code.StartsWith("A_1")` over rows `A_1` and `A21`
- **When** the value is formatted
- **Then** the bound pattern is `A!_1%` and only `A_1` is returned; before TASK-153 the pattern was `A_1%`,
  the `_` matched any character, and `A21` was returned too. `Contains("100%")` binds `%100!%%` likewise

#### Scenario: A column used as the pattern is refused

- **Given** `x => x.Name.StartsWith(x.Prefix)`
- **When** the method branch sees a parameter-bound object and a parameter-bound first argument
- **Then** `NotSupportedException` is thrown. Before this both columns were parsed into one condition, the
  object overwriting the pattern, and the rendered `Name LIKE NULL` matched no row

#### Scenario: StartsWith wildcards only on the right

- **Given** a `StartsWith` condition with the string value `"FV"`
- **When** `FormatValue` runs
- **Then** the bound parameter value is `"FV%"`

#### Scenario: Negated pattern match

- **Given** a `Like` condition with `IsNot = true`
- **When** `LikeConditionStrategy.BuildSql` runs
- **Then** the SQL operator is ` NOT LIKE `

### Requirement: SQL method calls outside the recognised set

A method call that references the parameter SHALL be one the parser translates, or be refused with
`NotSupportedException` naming the call before anything runs (`RequireTranslatableCall`, TASK-860). The
translated calls in predicate position are: a string `StartsWith` / `EndsWith` / `Contains` on a column
with a value pattern; the static `string.Equals(row, value, comparison)` (§ *An explicit StringComparison on
a SQL string call is translated exactly or refused*); a set `Contains` whose collection reads no row (IN);
a case fold (`ToLower` / `ToUpper` and their invariant forms, without a culture); and
`string.IsNullOrEmpty` over a column. A comparison operand that reads the row SHALL likewise be a column, a
nullable's `.Value` / `.HasValue`, a column's `.Date`, a case fold or a value fragment
(`RequireTranslatableComparand`); any other call or member is refused by name (`RefuseCall`, `RefuseMember`).
Before TASK-860 the parser parsed such a call's arguments into the condition and lost its operation.

For a call that references no parameter and matches no case (a conversion operator inside a `Contains`),
`DataBase.ParseConditionExpression` SHALL leave the
condition type at its incoming value (`ConditionType.Equal` for a freshly created condition), parse each
non-skipped argument into that condition, then parse the call's `Object` into it, and return the
condition.

`string.IsNullOrEmpty(arg)` over a parameter-bound argument SHALL be translated to the OR group
`(Col IS NULL OR Col = @p)` with `@p` bound to the empty string and compared exactly (TASK-873), nested as a sub-condition of the incoming
condition so that an enclosing `!` negates the whole group; an argument that does not resolve to a single
column SHALL be refused with `NotSupportedException` (SH-M127, TASK-153).

#### Scenario: String.IsNullOrEmpty is a null-or-empty test

- **Given** `x => string.IsNullOrEmpty(x.Name)`
- **When** the method branch probes the argument and it resolves to the column `Table.Name`
- **Then** the clause is `(Table.Name IS NULL OR Table.Name = @p)` with `@p = ''`, and its negation renders `NOT (…)`, which is right under three-valued logic. Before TASK-153 the condition was `Name = NULL`, so both the call and its negation matched no row. ElasticSearch translates the same call to "missing OR the exact empty string" (§ *ElasticSearch string and collection methods*)

#### Scenario: A conversion operator call is recursed through

- **Given** the `op_Implicit` array-to-span conversion .NET inserts as the source argument of `MemoryExtensions.Contains`
- **When** the call reaches the method-call branch, matches no case, and its arguments are parsed
- **Then** the wrapped array expression is reached and evaluated as the condition's values, so the `In` condition is still populated

#### Scenario: A call over the row the parser does not translate is refused by name

- **Given** `x => string.IsNullOrWhiteSpace(x.Name)`, `x => x.Code.Substring(1) == "bc"`, `x => string.Compare(x.Code, "b") > 0` or `x => x.At.Year == 2026`
- **When** the predicate is parsed
- **Then** `NotSupportedException` naming the call or member is thrown before any statement runs. Before
  TASK-860 the first rendered `Name = NULL`, the second compared `Code` with `'bc'`, the third compared `Code`
  with 0, and the fourth failed with an unrelated error (`tests/Shared/StoreContract/CallCastFilterContract.cs`)

#### Scenario: A set Contains over a collection read from the row is refused

- **Given** `x => x.Tags.Contains("a")` where `Tags` is a collection on the entity
- **Then** `NotSupportedException` is thrown: only a list of values searched for a column is translated

### Requirement: Translatable calls over the row are rewritten before the SQL parsers see them

Both SQL parsers — the condition parser and the SET value parser — SHALL run `RewriteTranslatableCalls` on
the lambda body before `ExpressionNormalizer`, touching only nodes that reference the parameter
(TASK-860). It SHALL rewrite `x.Opt.GetValueOrDefault()` / `GetValueOrDefault(d)` into `x.Opt ?? default` /
`x.Opt ?? d`; a typed `a.Equals(b)` into `a == b`; `Equals(object)` on a nullable or an enum whose boxed
argument has the receiver's own type into `==` (an enum compared as its integer); the static
`string.Equals(a, b)` into `a == b`; a string `Equals` with `StringComparison.Ordinal` into `a == b`
(TASK-895), and with any other comparison into the static `string.Equals(row, value, comparison)` with the
row's side first (TASK-869); a non-nullable `bool` XOR into `!=`; and a string `Contains` / `StartsWith` /
`EndsWith` with a `char` into the overload with a one-character string. Any other `Equals(object)` and a
lifted `bool?` XOR SHALL be left alone, and the parser refuses them.

#### Scenario: GetValueOrDefault keeps the NULL rows

- **Given** `x => x.Score.GetValueOrDefault() != 5` over rows whose `Score` is NULL
- **When** the call is rewritten to `(x.Score ?? 0) != 5`
- **Then** the NULL rows are returned, as C# returns them. Before TASK-860 the parser dropped the call and
  compared the bare column, missing every NULL row (measured on all four providers)

#### Scenario: Equals between two operands is equality

- **Given** `x => x.Hits.Equals(x.Score.Value)`
- **Then** it is parsed as `x.Hits == x.Score.Value`, a column-versus-column comparison. Before TASK-860 it matched nothing

#### Scenario: An Ordinal string Equals is the exact ==

- **Given** `x => x.Code.Equals(value, StringComparison.Ordinal)` or `string.Equals(x.Code, x.Other, StringComparison.Ordinal)`
- **Then** it becomes `==` and renders through the exact string equality (§ *SQL string equality and IN compare
  ordinally*), with no LIKE pattern limit, over a value or another column (TASK-895)

### Requirement: An explicit StringComparison on a SQL string call is translated exactly or refused

A string `Contains` / `StartsWith` / `EndsWith` over a column, and `string.Equals(row, value, comparison)`,
with `StringComparison.Ordinal` or `StringComparison.OrdinalIgnoreCase` SHALL carry that comparison in
`Condition.Comparison` and render through the provider dialect's `StringMatch`, matching exactly what C#
matches (TASK-869). `string.Equals` SHALL become a `ConditionType.TextEqual` condition: a NULL column is
not equal to a value, and a null value is the column's `IS NULL`. A negated match SHALL render
`NOT (…)`. Every other comparison (`CurrentCulture*`, `InvariantCulture*`), a comparison read from the row, a
null comparison, a null term, a column as the term, and `string.Equals` with `OrdinalIgnoreCase` between two
columns SHALL be refused with `NotSupportedException` before anything runs. The base dialect's `StringMatch`
refuses, so a provider without an exact form fails rather than matching by its collation.

The provider forms are: SQLite, the registered C# function `birko_string_match`; PostgreSQL, `LIKE` under
`COLLATE "C"` for Ordinal and a `~` regular expression of C#'s case classes under `COLLATE "C"` for
OrdinalIgnoreCase; MySQL, `LIKE` under `utf8mb4_bin` and `REGEXP_LIKE(…, 'c')` of the case classes; SQL
Server, `LIKE` under `Latin1_General_100_BIN2` with the escaped term or with bracket classes of C#'s case
variants (`SqlStringMatch.LikeCaseClassPattern`). SQL Server SHALL refuse an OrdinalIgnoreCase term holding a
cased letter outside the Basic Multilingual Plane, and any pattern past its 4000-character LIKE limit.

#### Scenario: OrdinalIgnoreCase matches C#'s case classes

- **Given** `x => x.Title.Contains(query, StringComparison.OrdinalIgnoreCase)`
- **When** the statement is rendered on each provider
- **Then** it returns the rows C# returns. Before TASK-869 the comparison was ignored and the column's
  collation decided: 49, 5, 113 and 104 of 240 cases differed on SQLite, PostgreSQL, MySQL and SQL Server
  (`tests/Shared/StoreContract/StringComparisonFilterContract.cs`)

#### Scenario: A culture comparison is refused

- **Given** `x => x.Title.StartsWith(t, StringComparison.CurrentCultureIgnoreCase)`, or `x.Title.StartsWith(t, true, culture)`
- **Then** `NotSupportedException` is thrown: no SQL collation reproduces .NET's culture data

#### Scenario: Equals with OrdinalIgnoreCase is a NULL-aware text equality

- **Given** `x => !string.Equals(x.Code, "abc", StringComparison.OrdinalIgnoreCase)`
- **When** it is parsed
- **Then** the condition is `TextEqual` with `Comparison = OrdinalIgnoreCase`, and the negation includes the rows whose `Code` is NULL, as C# does

#### Scenario: A non-BMP cased letter is refused on SQL Server

- **Given** an OrdinalIgnoreCase term holding a Deseret letter, on SQL Server
- **Then** `NotSupportedException` is thrown: a bracket class of surrogate pairs matched nothing (measured)

### Requirement: A computed boolean SET value is refused

The SET value parser SHALL accept a value of type `bool` / `bool?` only when it is a column of the row or holds no
reference to the row; any other boolean value — a comparison, `HasValue` or a nullable bool compared with a constant,
`!`, `&&` / `||`, `??`, a string equality — SHALL be refused with `NotSupportedException` naming it and TASK-1021
(`DataBase.RequirePlainBooleanSetValue`, called by the connectors' expression `Update`). The SET path renders a boolean
as written, without the filter path's rewrites (TASK-863's boolean comparisons, TASK-859's two-valued NULL logic,
TASK-873's exact string equality). Measured before (TASK-1021) through the connector's expression `Update` with the
shared bool-comparison contract's 82 shapes: 26 stored a wrong value or failed on SQLite and PostgreSQL, 27 on MySQL and
45 on SQL Server; a string equality matched `ABC` on MySQL and SQL Server (TASK-1018's SET half).

#### Scenario: A comparison as a boolean SET value is refused

- **Given** `connector.Update<T, bool>(table, { x => x.Flag: x => (x.Score == 5) == false }, conditions)`
- **When** it runs
- **Then** `NotSupportedException` naming the value is thrown and nothing is written; `{ x => x.Flag: x => x.Other }`
  (a column) and `{ x => x.Flag: x => true }` (no row) are written as before

### Requirement: An unrecognised call in an UPDATE SET value is refused, never invoked

`DataBase.ParseExpression`'s method-call fallback — the branch that folds a call to a bound constant —
SHALL refuse a call that references the entity, throwing `NotSupportedException`. Only a
parameter-**free** call may be folded, and the normalizer has already folded every such call, so a
parameter-bound one arriving here cannot be expressed as a SET value at all.

`EvaluateExpression`'s `MethodCallExpression` arm SHALL likewise decline a tree containing a parameter,
falling through to the same `null` its compiled-lambda fallback already returns for one. ⚠ That half is
**defensive, not witnessed**: removing it reds 0 of 1,638 tests, because the call-site refusal fires
first. It is kept because without it the method holds two contradictory contracts across 19 call sites —
one arm refusing a parameter-bound tree while the other fabricates a value from it — and that
inconsistency is the root cause being closed.

#### Scenario: A parameter-bound Concat is refused rather than storing a fabricated value

- **Given** `SET Name = string.Concat(r.Name, "-", r.Name)` on the row where `Amount == 10`
- **When** the UPDATE is issued
- **Then** `NotSupportedException` is thrown and every row keeps its name. Before this,
  `EvaluateExpression` evaluated each argument — a lambda parameter yields `null` — and
  `Method.Invoke` succeeded, so `Concat(null, "-", null)` returned `"-"` and the column was **silently
  set to `"-"`** with no exception and no log entry

#### Scenario: A translated call still works

- **Given** `SET Name = r.Name.Replace("r", "R")`
- **Then** the statement is issued and the row's name becomes `R1` — `Replace`, `ToLower` and `ToUpper`
  are translated to SQL and are unaffected

#### Scenario: A SET that binds no constant is still issued

- **Given** `SET Name = r.Name.ToUpper()` (`UPPER(Name)`) or `SET Amount = r.Amount + r.Amount` — SET clauses that
  bind no parameter
- **When** the UPDATE is issued through `Update(tableName, fields, values, conditions, isExpressionValues: true)`
- **Then** the statement runs and the value reads back changed. The empty-payload gate keys on `fields` (the SET
  clauses) on the expression path and on `values` on the value path; before TASK-331 it keyed on `values` for
  both, so a clause binding no constant was skipped with no exception and no log entry
- **And** with no filter it reaches the whole-table write refusal like any other UPDATE
- **And** an empty payload on either path still issues nothing and throws nothing

#### Scenario: A parameter-free call is still folded to a constant

- **Given** `SET Name = string.Concat("fixed", suffix)` where `suffix` is a captured local
- **Then** the value is evaluated and bound as `@Const0`, so the guard is not a blanket refusal of every
  method call in a SET value — it keys on whether the entity is referenced

#### Scenario: Reach of the affected surface

- **Given** the two `Update<T, P>(…, IDictionary<Expression, Expression>, …)` overloads that are the only
  callers of this `ParseExpression` overload
- **Then** no store reaches them — `PropertyUpdate<T>.Set` takes a value, not an expression — so this is
  public connector surface a consumer must call directly

### Requirement: A span-bound array Contains is rewritten before a driver sees it

`Birko.Data.Expressions.SpanContains.Rewrite` SHALL rewrite every
`MemoryExtensions.Contains(ReadOnlySpan<T>, T)` node — the method the C# compiler binds on .NET 9+ for an
**array**'s instance-style `set.Contains(x.Col)` — to the equivalent
`Enumerable.Contains(IEnumerable<T>, T)`, and SHALL return the predicate unchanged (by reference) when it
contains no such node. The three-argument overload SHALL be rewritten only when its comparer is a constant
`null`; a real comparer SHALL be left intact rather than silently dropped. `SpanContains.UnwrapSpanConversion`
SHALL be the single producer of the span-unwrap, shared with `PredicateScope`.

The rewrite SHALL be wired into the **MongoDB and CosmosDB** stores, at each method that accepts a caller
filter, and SHALL NOT be wired into any other backend. The full classification, measured 2026-08-16 on
.NET 10 (TASK-218, TASK-220):

- **Compile the delegate — not at risk:** InMemory, JSON, XML, InfluxDB. The lambda runs on the real
  runtime, which knows `MemoryExtensions.Contains`.
- **Hand-rolled parser — measured correct already:** SQL (four providers) renders `IN (1,5)` and
  ElasticSearch `terms=(1,5)` for all four spellings, because both evaluate the operand themselves.
- **Raw expression to a driver — affected:** MongoDB and CosmosDB both raise
  `NotSupportedException: Specified method is not supported` for the array spelling while rendering the
  `List<T>` one correctly.
- **RavenDB — excluded from *this* rewrite deliberately.** *Every* collection `Contains` spelling fails
  there, not just the span-bound one, so this rewrite would change one failure into an identical one. It
  has its own rewrite instead — see the requirement below.

#### Scenario: An array Contains binds MemoryExtensions, not Enumerable

- **Given** `int[] arr` and the lambda `x => arr.Contains(x.Count)` compiled on .NET 9+
- **When** the body's `MethodCallExpression` is inspected
- **Then** its declaring type is `MemoryExtensions` and its first argument is typed `ReadOnlySpan<int>` — the premise the rewrite exists for

#### Scenario: MongoDB rejects the span-bound call untranslated

- **Given** the same lambda handed to the MongoDB driver's LINQ translator without the rewrite
- **When** the filter is rendered
- **Then** it throws `NotSupportedException: Specified method is not supported`, naming no method — while the `List<T>` spelling one keystroke away renders `{ "Amount": { "$in": [1, 5] } }`

#### Scenario: The rewritten predicate selects the same documents

- **Given** documents with `Amount` 1, 5 and 9 and the filter `x => wanted.Contains(x.Amount)` where `wanted` is `int[] { 1, 5 }`
- **When** the MongoDB store reads with that filter, and with its negation
- **Then** the first returns exactly the 1 and 5 documents and the second exactly the 9 — a rewrite that widened to match everything would satisfy "no longer throws" while being equally wrong

#### Scenario: An enum array still binds the comparer overload and is still rewritten

- **Given** `Status[] states` and `x => states.Contains(x.State)`, where an enum is not `IEquatable<T>` so the three-argument overload binds with a compiler-inserted `null` comparer
- **When** the rewrite runs
- **Then** the node becomes a two-argument `Enumerable.Contains` — the null comparer carries no meaning to preserve

#### Scenario: A real comparer is left for the driver to reject

- **Given** `MemoryExtensions.Contains(arr, x.Count, EqualityComparer<int>.Default)`
- **When** the rewrite runs
- **Then** the node is unchanged, because `Enumerable.Contains(source, item)` cannot honour a comparer and rewriting would silently change the predicate's meaning

#### Scenario: CosmosDB renders the array spelling identically to the list spelling

- **Given** `int[] arr` and `List<int> list` holding the same values, and a CosmosDB store
- **When** each is used as `x => set.Contains(x.Amount)` and the query is rendered
- **Then** both produce `SELECT VALUE root FROM root WHERE (root["Amount"] IN (1, 5))`; without the rewrite the array spelling raises `NotSupportedException`

#### Scenario: The stores apply the rewrite, not merely expose it

- **Given** a MongoDB or CosmosDB store constructed against an unreachable backend
- **When** a read is issued with an array-backed `Contains` filter
- **Then** it fails reaching the backend rather than with `NotSupportedException` — the filter translated, so the rewrite was applied by the store and not only available to it

#### Scenario: A predicate with no span Contains is returned unchanged

- **Given** a filter using only `List<T>.Contains` and a comparison
- **When** the rewrite runs
- **Then** the same lambda instance is returned, so the pre-pass allocates nothing on the overwhelming majority of reads

### Requirement: RavenDB's rejected portable spellings are rewritten to its own operators

`Birko.Data.RavenDB.Expressions.RavenFilterRewriter.Rewrite` SHALL be applied to the caller's filter at
each RavenDB store method that accepts one, and SHALL perform two rewrites, both because RavenDB's LINQ
provider rejects a spelling every other backend accepts:

- `constCollection.Contains(x.Member)` SHALL become `x.Member.In(constCollection)`, in every collection
  spelling including an array (whose span conversion is unwrapped via
  `SpanContains.UnwrapSpanConversion`);
- a predicate that is **explicitly all rows** — `x => true`, this framework's documented read-all / `*All`
  synonym — SHALL become **no predicate**, judged by `PredicateScope.IsExplicitAllRows` so that this and
  the destructive guards cannot disagree about what "explicitly everything" means.

After the normalizer it SHALL refuse a `char` ordering (`CharComparison.RequireNoOrdering`), and every RavenDB query
SHALL take the rewritten filter through `RavenFilterRewriter.Apply`, which runs every filter with exact matching
(§ *RavenDB compares a string exactly*, TASK-1054; before, only a filter that read a `char`, TASK-1025).

It SHALL NOT rewrite `x.CollectionMember.Contains(constValue)`, which is the opposite direction of
membership and already translates, nor `string.Contains`, which RavenDB refuses deliberately with
guidance naming `Search()`.

It SHALL additionally run `ExpressionNormalizer` over the filter. RavenDB does **not** reject a boolean
ternary or boolean `??` — it emits **no `where` clause at all**, or malformed RQL, and returns every
document (TASK-222). Five further shapes — `string.Contains`, `ToLower`, and the three computed-operand
shapes (`?? `, `+`, `*` inside a comparison) — are **accepted refusals**: they need a Raven static index
or an analyzer, not a tree rewrite, and each is recorded in the matrix suite's ledger with its reason.

Before anything else it SHALL fold every lifted ordering against `null` to `false` (`NullOrderingFold.Rewrite`,
TASK-867): RQL ranks null below every value, so `Score > null` matched every non-null `Score` where C# matches none
(measured). A filter that folds to `false` entirely SHALL be reported by `RavenFilterRewriter.MatchesNothing`, and the
store answers empty without a query, because RavenDB refuses a constant predicate; one that folds to `true` is the
explicit all-rows predicate above and is dropped.

#### Scenario: An ordering against null matches no document

- **Given** `x => x.Score > nul || x.A > 4` with `nul` null
- **When** the rewrite runs
- **Then** the filter becomes `x => x.A > 4`, and RavenDB returns the documents C# selects rather than every non-null `Score`
- **And** `x => x.Score > nul && x.A > 1` folds to `false`, `MatchesNothing` is true and the store issues no query

#### Scenario: A boolean ternary produces a where clause instead of vanishing

- **Given** `x => x.Amount > 4 ? x.Active : x.Score == null` and a RavenDB store
- **When** the query is rendered
- **Then** it emits boolean algebra (`where (Amount > $p0 and Active = $p1) or (...)`) and returns the same documents as the compiled delegate; untranslated it emitted `from 'Docs'` with **no** `where` clause and matched everything

#### Scenario: A ternary with literal branches collapses rather than emitting malformed RQL

- **Given** `x => x.Score == null ? true : false`
- **When** the normalizer's expansion is reduced and the query rendered
- **Then** the dangling `&& true` is gone and the clause is well formed; unreduced, RavenDB emitted `where (Score = $p0 and)`

#### Scenario: The portable set-membership spelling translates

- **Given** a captured collection of ids and a filter `x => ids.Contains(x.Amount)`, in any of the array, `List<T>`, `IEnumerable<T>` or `Enumerable.Contains` spellings
- **When** the RavenDB store reads with it
- **Then** the query renders `from 'Docs' where Amount in ($p0)` and returns the matching documents; untranslated, every one of those spellings raises `NotSupportedException`

#### Scenario: A collection field holding a constant is untouched

- **Given** `x => x.Tags.Contains("red")` — membership running the other way, which RavenDB already translates
- **When** the rewrite runs
- **Then** the rendered RQL is identical to the un-rewritten query (`from 'Docs' where Tags = $p0`)

#### Scenario: The read-all synonym drops its predicate

- **Given** `x => true`, which RavenDB rejects with *"Constants expressions such as Where(x => true) are not allowed"*
- **When** the RavenDB store reads with it
- **Then** no `where` clause is emitted and every document is returned

#### Scenario: RavenDB's own deliberate refusals survive

- **Given** `x => x.Name.Contains("et")`, a substring test RavenDB refuses on purpose
- **When** the rewrite runs
- **Then** the same exception is raised with the same message, still naming `Search()` — the rewrite neither translates it nor rewords the guidance

### Requirement: SQL non-operand method arguments are skipped

`DataBase.IsNonOperandArgument` SHALL return true — and the argument SHALL be skipped — for arguments
typed `StringComparison`, `CultureInfo`, non-generic `IEqualityComparer`/`IComparer`, or generic
`IEqualityComparer<>`/`IComparer<>`, regardless of whether the argument's value is null.

#### Scenario: Trailing null comparer of the span Contains overload

- **Given** `statuses.Contains(x.Status)` where `statuses` is an array of an enum type, which on .NET 9+ binds `MemoryExtensions.Contains(ReadOnlySpan<T>, T, IEqualityComparer<T>?)` with a trailing `null` comparer
- **When** the arguments are iterated
- **Then** the `IEqualityComparer<T>` argument is skipped, so it cannot flip the condition to `IsNull` and the `IN` predicate keeps its operand

#### Scenario: A non-null comparer is skipped as an operand, and read as the comparison

- **Given** `set.Contains(x.Name, StringComparer.OrdinalIgnoreCase)`
- **When** the arguments are iterated
- **Then** the comparer is skipped as an operand, so the `In` keeps its column and values, and its meaning is read
  onto the condition (§ *SQL list Contains with a comparer*, TASK-1017): `Comparison` is `OrdinalIgnoreCase`
  (`tests/Birko.Data.SQL.Tests/Connectors/EnumParameterBindingTests.cs`)

### Requirement: SQL list Contains with a comparer

`DataBase.ApplyContainsComparer` SHALL read the comparer of a value list's `Contains(column, comparer)` onto the
condition before the ordinal default is applied: `StringComparer.Ordinal` SHALL be the exact `IN` (§ *SQL string
equality and IN compare ordinally*); `StringComparer.OrdinalIgnoreCase` SHALL set `Comparison =
OrdinalIgnoreCase`, which `InConditionStrategy` SHALL render as one `StringMatch(TextEqual, …, OrdinalIgnoreCase)`
per value, OR-ed as a balanced tree (a flat chain of 1503 terms passed SQLite's expression depth of 1000), and
negated as `NOT (…)`; a null or default comparer SHALL change nothing; any other comparer (a culture comparer, a
custom one) SHALL be refused with `NotSupportedException` naming it, before anything runs (TASK-1017). A null
value is moved out of the list and a NULL operand handled by the NULL legs, as for any `IN`.

#### Scenario: A case-insensitive list matches what C# matches

- **Given** `x => names.Contains(x.Text, StringComparer.OrdinalIgnoreCase)`
- **When** a read, count, filtered update or filtered delete runs on SQLite, PostgreSQL, MySQL or SQL Server
- **Then** it touches the rows C# matches. Before, the comparer was skipped and the list matched exactly: too few
  rows on all four providers, with no exception (`tests/Shared/StoreContract/StringEqualityContract.cs`)

#### Scenario: A culture or custom comparer is refused

- **Given** `names.Contains(x.Text, StringComparer.InvariantCultureIgnoreCase)`, `StringComparer.CurrentCulture`, or a
  custom `IEqualityComparer<string>`
- **When** a read or a delete is issued
- **Then** `NotSupportedException` is thrown before anything runs, naming the comparer

#### Scenario: A case-insensitive list past the parameter limit is split once per row

- **Given** a list past the provider's parameter limit holding `abc`, `ABC` and `aBC` in different positions, with
  `StringComparer.OrdinalIgnoreCase`
- **When** a filtered increment runs
- **Then** each matching row is incremented once: the planner de-duplicates ignoring case, so the chunks stay
  disjoint (without it, rows were read up to 4 times; `tests/Shared/StoreContract/StringEqualityLeftoversContract.cs`)

### Requirement: SQL IN translation and empty sets

A non-`String` `Contains` SHALL produce `ConditionType.In`. `InConditionStrategy` SHALL render an
EMPTY value set as the constant `1 = 0` when not negated — never `Col IN ()`. An empty NEGATED set
matches every row and SHALL NOT be rendered at all: it carries no SQL at this layer and is reduced
away by the enclosing chain (`AbstractConnectorBase.IsAlwaysTrueCondition`), so no always-true
constant is emitted anywhere in the framework's SQL. A collection operand that evaluates to `null` or to
an empty collection SHALL leave the condition an `In` with an empty value array rather than degrading to
`IsNull`. A collection that holds `null` SHALL be kept whole and handled as § *SQL null and HasValue
translation* says (TASK-859).

The reduction is three-valued (`AbstractConnectorBase.ConstantTruth`, TASK-861; specified with the guard in
§ *bulk-filter-operations*): the empty `IN` is false and its `IsNot` inverts it; a group reduces by Kleene logic and
its own `IsNot` then inverts a constant. A group that reduces to always-false SHALL render `1 = 0` alone, an
always-false child of an OR group SHALL be dropped, and a negated always-false group is always-true and SHALL be
reduced away like any other always-true term.

The two halves are deliberately asymmetric. An always-FALSE term cannot be dropped — `A AND FALSE` is
`FALSE`, not `A` — and `1 = 0` carries no injection connotation, so it is rendered. An always-TRUE term
can always be dropped (`A AND TRUE` is `A`), and the constant that would express it, `1 = 1`, is both
the signature of `' OR 1=1--` and a non-empty `WHERE` that constrains nothing — which satisfied the
whole-table write guard in § *bulk-filter-operations* and let an ordinary filter reach a whole-table
DELETE.

**The VALUE operand of a set `Contains` is a value expression, not a nested predicate.** The arm receives
both the collection and the value as arguments, and SHALL resolve the parameter-referencing one to the
condition's `Name` — a plain column through the ordinary column path, anything computed through
`RenderValueFragment` (§ *SQL value-expression operands in predicates*). It SHALL NOT recurse into a
computed operand as though it were a predicate: doing so fabricated a **subcondition** on the very
condition being built, and because the renderer branches on `SubConditions` before it consults `Type`,
the `In` and its values were then ignored and a **different predicate** was emitted — silently, with no
exception and no log entry. An operand `RenderValueFragment` cannot express SHALL therefore raise
`NotSupportedException` rather than resolve to something else.

#### Scenario: Empty IN is always false on every provider

- **Given** an `In` condition whose `Values` enumerates zero elements
- **When** `InConditionStrategy.BuildSql` runs
- **Then** it returns `"1 = 0"` with no parameters — valid on SQLite, PostgreSQL, MySQL and MSSQL alike, where `Col IN ()` is a syntax error on the latter two

#### Scenario: Empty NOT IN has no rendering and is reduced away

- **Given** the same empty `In` condition with `IsNot = true`
- **When** the condition tree is rendered through `ConditionDefinition`
- **Then** the term contributes nothing to the emitted SQL, because "not a member of the empty set" is true of every row; the predicate is not inverted, and no always-true constant appears

#### Scenario: The strategy refuses the always-true case rather than inventing SQL for it

- **Given** the same empty negated `In` condition handed directly to `InConditionStrategy.BuildSql`
- **When** it is asked to render a term whose truth does not depend on any row
- **Then** it throws `InvalidOperationException` naming `IsAlwaysTrueCondition` and the reduction that
  owns the case — it returns neither a constant (a tautology is the defect) nor an empty string (which a
  chain would silently join between two separators). Nothing in the framework reaches this: the assembler
  skips such terms before `BuildSingleCondition` is called

#### Scenario: A sole empty NOT IN renders no WHERE clause

- **Given** a filter `x => !ids.Contains(x.Field)` where `ids` is empty, as the whole predicate
- **When** `ConditionDefinition` renders the resulting single-leaf tree
- **Then** the result is the empty string, exactly as for `x => true` — which on a read means read-everything, and on a destructive statement is what the whole-table write guard refuses

#### Scenario: An always-true term is dropped from an AND chain

- **Given** `x => x.Amount > 10 && !ids.Contains(x.Amount)` with `ids` empty
- **When** the AND group is assembled
- **Then** only the real term is emitted, with no leftover separator — the SQL says what the remaining conditions say, and the row set is unchanged from the constant-rendering behaviour

#### Scenario: An OR chain containing an always-true term collapses instead of dropping it

- **Given** `x => x.Amount > 20 || !ids.Contains(x.Amount)` with `ids` empty
- **When** the OR group is assembled
- **Then** the whole group reduces to always-true and renders nothing, because `A OR TRUE` is `TRUE` — dropping only the term would leave `A` and silently narrow the result set from every row to A's rows

#### Scenario: Precedence is respected because the parser nests rather than flattens

- **Given** `x => x.Amount > 20 || x.Name == "r1" && !ids.Contains(x.Amount)` with `ids` empty
- **When** the tree is assembled — an OR group whose second child is an AND group
- **Then** only the inner AND run drops its always-true term; the outer OR does not collapse, because
  `A OR (B AND TRUE)` is `A OR B` and still constrains rows

#### Scenario: A negated group that reduces to always-true renders always-FALSE

- **Given** `x => !(x.Amount > 20 || !ids.Contains(x.Amount))` with `ids` empty, which parses to a group with `IsNot = true, IsOr = true`
- **When** the group is rendered
- **Then** it emits the always-false constant `1 = 0`, because `NOT (A OR TRUE)` is `FALSE` — reducing the group away instead of flipping it would invert the filter from matching no rows to matching every row

#### Scenario: A negated AND group keeps its negation after the term is dropped

- **Given** `x => !(x.Amount > 20 && !ids.Contains(x.Amount))` with `ids` empty
- **When** the always-true term is dropped, leaving one child
- **Then** the group still renders as `NOT (…)` over the remaining condition, since `NOT (A AND TRUE)` is `NOT A`

#### Scenario: A negated group holding an always-false term matches every row

- **Given** `x => !(empty.Contains(x.A) && x.A > 0)` with `empty` empty, or `!(x.Score > nul && x.A > 0)` with `nul` null
- **When** `ConstantTruth` reduces the AND group (`FALSE AND A` is FALSE) and the group's `IsNot` inverts it
- **Then** the tree is always-true: no WHERE is rendered, a read returns every row and a destructive statement refuses
  it. Before TASK-861 it rendered `NOT (1 = 0 AND …)`, a non-empty WHERE true of every row, and `Delete` / `Update`
  wrote every row with no exception on all four providers (measured, 6 of 6;
  `tests/Shared/StoreContract/AlwaysFalseGroupContract.cs`)

#### Scenario: An always-false group renders the constant alone, and an always-false OR term is dropped

- **Given** an AND group of a real term and the empty `IN`, and an OR group of the same two
- **When** each is rendered
- **Then** the AND group renders `1 = 0` and the OR group renders only the real term
  (`tests/Birko.Data.SQL.Tests/AlwaysFalseGroupReductionTests.cs`)

#### Scenario: An arithmetic operand becomes the condition's name

- **Given** `x => ids.Contains(x.Amount + 1)` with `ids = { 1, 5 }`
- **When** the `Contains` arm resolves the parameter-referencing argument
- **Then** the condition is `Name = "(Table.Amount + 1)"`, `Type = In`, `Values = { 1, 5 }` and **no
  subconditions**, rendering `(Table.Amount + 1) IN (@p0, @p1)`
- **And** the row set equals the compiled-delegate oracle's, in both the plain and negated forms —
  previously the emitted predicate was `Amount = 1`, answering 1 row where C# answers 0, and 3 where C#
  answers 4

#### Scenario: A coalescing operand becomes the condition's name

- **Given** `x => ids.Contains(x.Score ?? 0)`
- **When** the operand is resolved
- **Then** the condition's `Name` is `COALESCE(Table.Score, 0)` with the `0` inlined, and `Type` stays `In`

#### Scenario: A plain column operand keeps its existing path

- **Given** `x => ids.Contains(x.Amount)`
- **When** the operand is resolved
- **Then** it takes the ordinary column path and the condition is `Name = "Table.Amount"`, `Type = In` —
  the value-fragment route applies only to operands that are not directly resolvable columns, so no
  already-working shape changes

#### Scenario: An untranslatable Contains operand fails loud

- **Given** `x => ids.Contains(x.Name.Length)`, whose operand has no fragment translation
- **When** the arm resolves it through `RenderValueFragment`
- **Then** `NotSupportedException` naming the operand is thrown — a caller sees the predicate refused
  instead of receiving rows selected by a substituted predicate

#### Scenario: An empty negated Contains over a computed operand still matches every row

- **Given** `x => !empty.Contains(x.Score ?? 0)` with an empty collection
- **When** the condition is built and then reduced
- **Then** it is a well-formed always-true `In` (`Values` empty, `IsNot`), so
  `IsAlwaysTrueCondition` recognises it and the term is reduced away, matching every row — including rows
  whose `Score` is NULL, which the previously fabricated `NOT (Score = 0)` excluded under SQL's
  three-valued logic
- **And** on a `DELETE` / `UPDATE` it reaches the whole-table write refusal, which the fabricated
  subcondition had hidden from the guard entirely

#### Scenario: An all-null collection matches the NULL rows, or nothing

- **Given** `ids.Contains(x.Guid)` where `ids` yields only nulls
- **When** the constant branch keeps the list whole under the `In` parent and `MarkNullableIn` takes the nulls out
- **Then** over a column that can be NULL the condition becomes `Guid IS NULL`, as C# matches the null rows (TASK-859);
  over a column that cannot be NULL `parent.Values` is empty and the clause renders `1 = 0`

#### Scenario: A NULL collection variable also matches nothing

- **Given** `x => ids.Contains(x.Guid)` where `ids` is a captured local whose value is `null`
- **When** the normalizer has already folded that closure `MemberExpression` to `Constant(null)` at the lambda boundary, so the collection operand reaches the `ConstantExpression` branch under the `In` parent condition and `InvokeExpression` yields `null`
- **Then** `parent.Values` is set to `Array.Empty<object>()` and the rendered SQL is `1 = 0`, exactly as for an empty collection and as ElasticSearch's `MatchNoneQuery` — the closure `MemberExpression` branch's `IsNull` path is not reached, because every entry point hands `ParseConditionExpression` a lambda and the normalizer folds every evaluatable closure operand before the parser sees it

#### Scenario: Empty inline array literal

- **Given** a `NewArrayExpression` with no initialisers as the collection operand
- **When** the array branch iterates its (zero) expressions
- **Then** `parent.Values` stays `null`, `IsEmpty` reports empty, and `1 = 0` is rendered

#### Scenario: Populated set is fully parameterised

- **Given** an `In` condition with three values and `IsField = false`
- **When** `BuildInClause` runs
- **Then** the SQL is `Name IN (@WHEREName0_n, @WHEREName1_n, @WHEREName2_n)` with one bound parameter per element

### Requirement: RavenDB compares a string exactly

`RavenFilterRewriter.Apply`, the one place a RavenDB query takes a filter, SHALL run every filter with RavenDB's exact
matching (`Where(filter, exact: true)`), so `==`, `!=` and a list's `Contains` on a string answer what C# answers, as
on every other backend (TASK-1054, the user's decision). RavenDB compares text ignoring case unless asked; accents and a
trailing space were already compared exactly. A case-insensitive match is therefore not expressible on RavenDB, as on
SQL (§ *SQL string equality and IN compare ordinally*); `ToLower()` is a recorded RavenDB refusal.

#### Scenario: A string equality does not match the other case

- **Given** documents whose `Code` is `abc`, `ABC`, `abc `, `cafe`, `café` and `CAFÉ`, and `x => x.Code == "abc"`
- **When** it is read on RavenDB
- **Then** only `abc` is returned, `x.Code != "abc"` returns the other five, and `{"abc"}.Contains(x.Code)` only `abc`.
  Before TASK-1054 RavenDB returned `ABC` with `abc` and left it out of the `!=`
  (`tests/Shared/StoreContract/StringExactContract.cs`, all eleven backends)

### Requirement: SQL string equality and IN compare ordinally

`DataBase.MarkOrdinalText` SHALL mark as `StringComparison.Ordinal` every string or `char` `Equal` or `In` leaf the
condition parser builds (a `char` is stored as one-character text; TASK-1025) — a column, case fold or value fragment compared with a value, two columns
compared, a `Contains` on a list of strings, an `Equals` rewritten to `==`. `EqualConditionStrategy` and `InConditionStrategy` SHALL render a marked leaf through
the dialect's `OrdinalTextEquality`: `(plain AND exact)`, where the plain `=` / `IN` keeps the index seek and
the exact term compares UTF-16 code units, and a negation (`!=`, `NOT IN`) as `NOT (plain AND exact)`
(TASK-873). The exact forms are: SQLite `(x) COLLATE BINARY`; PostgreSQL `(x)::text COLLATE "C"`; MySQL
`CONVERT(x USING utf8mb4) COLLATE utf8mb4_0900_bin`; SQL Server `(x + N'|') COLLATE Latin1_General_100_BIN2`
on both sides, the terminator defeating its padding of trailing spaces, with two row-read operands cast to
`NVARCHAR(MAX)` and a value of 4000 characters or more offered a second time uncut. A condition built by hand
SHALL keep the plain comparison, which follows the column's collation.

A marked string `IN` list past the provider's parameter limit SHALL be split into chunks like any other
splittable list (`InListChunkPlanner`, TASK-895): the chunks are disjoint, values are de-duplicated ordinally (an
`OrdinalIgnoreCase` list ignoring case, TASK-1017), and the NULL leg goes in the first chunk only. A hand-built
string list, a `char` list and a `NOT IN` past the limit SHALL still be refused.

#### Scenario: String equality is exact where the collation is not

- **Given** `x => x.Code == "abc"` over rows `abc`, `ABC` and `abc ` on SQL Server
- **When** the read is issued
- **Then** only `abc` is returned. Before TASK-873 `=` followed the collation: SQL Server matched all three (and
  `ß` for `"ss"`), MySQL also `cafe` for `café`; SQLite and PostgreSQL differed on none
  (`tests/Shared/StoreContract/StringEqualityContract.cs`)

#### Scenario: A char equality and a list of chars are exact

- **Given** rows whose `char` column holds `h` and `H`, and `x => x.Letter == 'h'` or `x => lowerH.Contains(x.Letter)`
- **When** the read is issued on SQL Server or MySQL
- **Then** only the `h` row is returned. Before TASK-1025 the equality was refused and the list's `IN` followed the
  collation and matched `H` too (`tests/Shared/StoreContract/CharFilterContract.cs`)

#### Scenario: The exact form keeps the index

- **Given** an indexed string column and `x => ids.Contains(x.Code)`
- **When** it is rendered
- **Then** the SQL is `(Code IN (…) AND exact(Code) IN (exact(…)))`, so the plain term is answered by the index
  (a seek on all four providers, measured on 100,000 rows) and the exact term filters what it found

#### Scenario: A long string IN list is split

- **Given** `x => codes.Contains(x.Code)` with more strings than one command may bind
- **When** the statement is planned
- **Then** it runs as disjoint chunks whose union is C#'s answer. Before TASK-895 it was refused past the limit
  (`tests/Birko.Data.SQL.SqLite.Tests/Task833InListChunkingTests.cs`)

### Requirement: SQL negated groups keep their negation

`AbstractConnectorBase.AppendSubConditionsTo` SHALL join a condition's sub-conditions with the
PARENT's `IsOr` flag (` OR ` when set, otherwise ` AND `), SHALL parenthesise when there is more than
one child or when the group is negated, and SHALL prefix `NOT ` when the group's `IsNot` is set.
`ParseConditionExpression` SHALL implement `Not` by toggling `IsNot` on the condition it passes down.

When one operand of an `&&` / `||` is a constant, `ReturnSingleSubCondition` collapses the group to the
surviving operand and SHALL **combine** the two negations — `parent.IsNot ^ surviving.IsNot` — never
assign the survivor's over the parent's. The `Not` branch has already toggled `IsNot` on the very object
it hands down as the parent, so an assignment discards an enclosing negation. XOR rather than OR, because
two negations cancel: `!(x.A != 1 && true)` is `x.A == 1`.

The collapse SHALL keep the survivor's own separator — `parent.IsOr = surviving.IsOr` — never the collapsed operator's
(TASK-866). On a group `IsOr` says how its children combine, and the children are now the survivor's; the collapsed
`&&` / `||` joined two operands, one of which is gone.

#### Scenario: A collapsed group keeps its own AND/OR

- **Given** `x => !((x.A == 10 || x.A == 20) && t)` with `t` true
- **When** the AND branch collapses onto the surviving OR group
- **Then** the rendered SQL is `NOT (A = @p0 OR A = @p1)`. Before TASK-866 the survivor took the AND's flag, the SQL was
  `NOT (A = @p0 AND A = @p1)`, and a `Delete` removed every row with no `WholeTableWriteException` (measured on SQLite,
  PostgreSQL, MySQL and SQL Server; `tests/Birko.Data.SQL.Tests/DataBase/CollapsedGroupSeparatorTests.cs`,
  `tests/Shared/StoreContract/CollapsedGroupContract.cs`)

#### Scenario: A negation around a collapsed group survives the collapse

- **Given** `x => !(x.Amount == 10 && trueFlag)` over rows 10, 20 and 30
- **When** the AND branch finds the right operand constant-true and collapses to the left
- **Then** the rendered SQL is `WHERE NOT (Amount = @p)` and the read returns rows 20 and 30. Before this
  the collapse assigned the survivor's `IsNot` (false) over the toggled parent, the SQL was
  `WHERE Amount = @p`, and the read returned **row 10** — the exact complement

#### Scenario: The same predicate on a destructive write deletes the rows it names

- **Given** the same predicate passed to `DeleteAsync`
- **Then** rows 20 and 30 are deleted and row 10 survives. Before this the call **threw nothing** and
  deleted row 10 instead — the clause is non-empty, so SH-H002's whole-table guard had nothing to refuse.
  This was the only finding in its area whose destructive path was unguarded

#### Scenario: Two negations cancel rather than stacking

- **Given** `x => !(x.Amount != 10 && trueFlag)`
- **Then** the read returns row 10 only. `!=` is `ConditionType.Equal` with `IsNot` set on the *comparison
  leaf*, and the comparison branch nests that leaf under the parent — so the survivor handed to the
  collapse is the wrapper, whose own `IsNot` is false, and the composed tree is `NOT (Amount <> @p)`

#### Scenario: An un-negated collapse is unchanged

- **Given** `x => x.Amount == 10 && trueFlag`
- **Then** the collapsed condition's `IsNot` is false — the XOR is the identity where there is no
  enclosing negation, which is the overwhelmingly common case

#### Scenario: Negated OR group

- **Given** `x => !(x.A == 1 || x.B == 2)`
- **When** the `Not` branch toggles `IsNot` and the OR branch sets `IsOr` on the same condition
- **Then** the rendered SQL is `NOT (A = @p1 OR B = @p2)` — the negation is not dropped

#### Scenario: Single-child negated group is still parenthesised

- **Given** a negated group with exactly one child
- **When** `AppendSubConditionsTo` finishes
- **Then** parentheses are inserted anyway (because `condition.IsNot` is set) and `NOT ` is prefixed

#### Scenario: Children's own IsOr flags are ignored inside a group

- **Given** a parent condition with `IsOr = false` whose children each carry `IsOr = true`
- **When** the group is rendered
- **Then** the children are joined with ` AND `, because only the parent's flag selects the separator

#### Scenario: A top-level condition list uses each element's own flag

- **Given** a sequence of three sibling conditions where the second and third have `IsOr = true`
- **When** `ConditionDefinition(IEnumerable<Condition>, DbCommand)` renders them
- **Then** the separators are taken from each subsequent element's `IsOr`, so the SQL is `c1 OR c2 OR c3`

### Requirement: Predicate SCOPE is analysed separately from predicate translation

`Birko.Data.Expressions.PredicateScope` and `Birko.Data.Expressions.BoundedFilterGuard` fall inside this
area's `Expressions/*.cs` glob but answer a different question from everything else here: not *how does this
predicate become a query* but *how much does it constrain*. They are consumed by the destructive-write
guards, and their requirements and scenarios live with them in
[`bulk-filter-operations`](bulk-filter-operations.md) — recorded here so a reader of this area knows the
files are specced rather than uncovered.

In outline: `IsExplicitAllRows` is the one-node normalized-constant test (the `DeleteAll()` synonym) and
`ReducesToAllRows` is the broader "covers every entity" reduction over `&&` / `||` / `!` and an empty
negated `Contains`. It deliberately answers `false` when uncertain, because its consumers refuse writes.
Its always-false leaves are an empty-set `Contains` — a span-bound `Contains` over a `null` array counts as empty,
because C# converts it to an empty span (TASK-1011) — and a lifted ordering against `null`, which it asks of
`NullOrderingFold.IsNullOrdering` (TASK-865, TASK-867). The SQL bulk stores ask the parsed condition tree instead
(`DataBase.RequireBoundedFilter` over `AbstractConnectorBase.WouldTargetEveryRow`, TASK-861), and
`tests/Birko.Data.SQL.Tests/Task1002ScopeReductionCorpusTests.cs` asks one corpus of both reductions.
`BoundedFilterGuard.Require` is the single producer that composes those two answers into the refusal —
explicit-door check first, then the reduction — so that every store hierarchy asks the question in exactly
one way and supplies only its own all-rows door name.

### Requirement: SQL value-expression operands in predicates

When either side of a comparison (after stripping `Convert`) is numeric arithmetic, a `Coalesce`, a
`ConditionalExpression`, or a `Math` / `MathF` / `decimal` call or numeric unary operator over the row
(§ *SQL Math calls and unary minus over the row*), `DataBase` SHALL render that side to a RAW SQL fragment — `(A + B)`,
`COALESCE(a, b)`, `CASE WHEN … THEN … ELSE … END` — place it in the condition's `Name`, and compare it
to the other side. The same rendering SHALL serve the value operand of a set `Contains` (§ *SQL IN
translation and empty sets*), so a computed operand resolves identically whether it appears in a
comparison or in an `IN` — one renderer, not one per operator. The condition SHALL also carry a re-render
of the fragment for the provider's dialect (§ *A value fragment is re-rendered in the provider's dialect*).
Constants inside such a fragment SHALL be inlined as portable SQL literals in the `Name`, rather
than parameterised; a string constant containing a backslash SHALL be refused with
`NotSupportedException`, because MySQL's default `sql_mode` reads `\'` as an escaped quote, so doubling `'`
does not contain the literal there and the renderer has no dialect (SH-M139, TASK-153). When the value expression is on the LEFT and the constant on the right, the
operator SHALL be used as-is; when the constant is on the left and the parameter-bearing expression on
the right, the comparison SHALL be flipped via `FlipComparison`. A bare `bool` column used as a CASE test
SHALL be rendered `(column = '1')` (`BoolColumnTest`), which all four providers accept: `column <> 0` is
`boolean <> integer` on PostgreSQL and a bare BIT is no predicate on SQL Server (SH-M135/SH-M136). A `==` / `!=` of two strings in a CASE test SHALL be the provider's exact text equality
(`SqlValueFragmentDialect.OrdinalTextEquality`), as a WHERE string equality is since TASK-873 (TASK-1018: it was a plain
`=`, which follows the column collation; measured, `x.Label == "abc" ? 1 : 0` took the "abc" branch for `ABC` and `abc `
on SQL Server and for `ABC` on MySQL).

When both sides reference the parameter — any operator, whether or not either side is a value
expression — the comparison SHALL be built by `BuildColumnComparison` before the value-expression,
`.Date`-range and ordinary paths are consulted: each side is rendered through `RenderValueFragment`, the
right fragment emitted verbatim with `IsField = true`. An `==` or `!=` where either operand's type can be
null SHALL be rendered null-safe, so it answers what C# answers: `A = B OR (A IS NULL AND B IS NULL)`, and
`A <> B OR (A IS NULL AND B IS NOT NULL) OR (A IS NOT NULL AND B IS NULL)`. A column's `.Date` on either side
SHALL be refused with `NotSupportedException`, since no date truncation is portable (TASK-574).

#### Scenario: Column arithmetic in WHERE

- **Given** `x => x.A + x.B > 5`
- **When** `BuildValueComparison` sees a parameter-bearing left and a constant right
- **Then** the condition is `Name = "(Table.A + Table.B)"`, `Type = Greather`, `Values = { 5 }`, rendering `(Table.A + Table.B) > @param`

#### Scenario: Null-coalescing operand

- **Given** `x => (x.Score ?? 0) > 5`
- **When** the operand is rendered
- **Then** the fragment is `COALESCE(Table.Score, 0)` with the `0` inlined as a literal

#### Scenario: CASE in WHERE

- **Given** `x => (x.Vip ? x.Premium : x.Score) > 100`
- **When** `RenderValueFragment` handles the `ConditionalExpression`
- **Then** the fragment is `CASE WHEN (Table.Vip = '1') THEN Table.Premium ELSE Table.Score END`, the boolean test rendered by `RenderBoolFragment` with a bare bool column compared to the literal `'1'`. Before TASK-153 it was `(Table.Vip <> 0)`, which PostgreSQL refused with `operator does not exist: boolean <> integer`

#### Scenario: Column-versus-column comparison

- **Given** `x => x.Total == x.A + x.B`
- **When** both sides reference the parameter
- **Then** the condition is created with `isField: true` and the right fragment is emitted verbatim, not bound as a parameter

#### Scenario: Two plain columns are both rendered

- **Given** `x => x.A == x.B` over non-nullable columns
- **When** `BuildColumnComparison` runs
- **Then** the clause is `Table.A = Table.B`. Before TASK-574 both operands were parsed into one condition,
  the right one's name overwrote the left's and no value was bound, so the clause was `Table.B = NULL` and
  matched no row, for every operator

#### Scenario: A nullable column equality is null-safe

- **Given** `x => x.A == x.B` where either column is nullable
- **Then** the clause is `(Table.A = Table.B OR (Table.A IS NULL AND Table.B IS NULL))`, so two null values
  match as `null == null` does in C#; `!=` renders the three-arm form and matches a row where exactly one is null

#### Scenario: A column's .Date against another column is refused

- **Given** `x => x.OpenedAt.Date == x.ClosedAt.Date`, or `x.Start.Date < x.End`
- **Then** `NotSupportedException` is thrown, naming the comparison — `DATE()` is not T-SQL and
  `CAST(… AS DATE)` reads SQLite's stored text as a number, so refusing replaces a wrong answer

#### Scenario: A backslash in an inlined string is refused

- **Given** `x => (x.Code ?? fallback) == target` where `fallback` is `\' OR 1=1 -- `
- **When** `InlineConstant` reaches the string
- **Then** `NotSupportedException` is thrown. Before TASK-153 the literal `'\'' OR 1=1 -- '` was emitted,
  which MySQL at its default `sql_mode` read as a closed literal followed by executable SQL

#### Scenario: Constant on the left flips the operator

- **Given** a comparison whose left side is a constant and right side a value expression with `Type = Less`
- **When** `BuildValueComparison` takes the flip branch
- **Then** the condition type becomes `Greather` so the column expression stays on the left of the rendered operator

#### Scenario: Null-valued equality inside a value comparison becomes IS NULL

- **Given** a value comparison whose evaluated constant side is `null` and whose type is `Equal`
- **When** `MakeValueCondition` runs
- **Then** it returns an `IsNull` condition with no values

#### Scenario: An ordering against null inside a value comparison is constant

- **Given** a value comparison whose evaluated constant side is `null` and whose type is an ordering, such as `(x.Score ?? 0) > nul`
- **When** `MakeValueCondition` runs
- **Then** `ComparedWithNull` makes it the empty `IN`, rendered `1 = 0` — false for every row, as C# answers (TASK-859)

#### Scenario: Non-portable literal fails loud

- **Given** a value fragment containing a `DateTime` or `Guid` constant
- **When** `InlineConstant` is reached
- **Then** a `NotSupportedException` is thrown rather than emitting non-portable SQL

#### Scenario: Untranslatable operand fails loud

- **Given** a parameter-bearing operand inside a value fragment that is none of column access, arithmetic, coalesce, ternary, nullable `.Value`, a translated `Math` call, a unary minus or a conversion
- **When** `RenderValueFragment` reaches its default branch
- **Then** a `NotSupportedException` naming the operand is thrown instead of silently dropping it

#### Scenario: Boolean sub-expression it cannot inline fails loud

- **Given** a CASE test containing a string `LIKE`-style method call
- **When** `RenderBoolFragment` reaches its default branch and the expression contains a parameter
- **Then** a `NotSupportedException` is thrown

### Requirement: A value fragment is re-rendered in the provider's dialect

A condition whose `Name` is a value fragment SHALL carry a re-render (`Condition.NameFragment`, and
`FieldFragment` for a fragment on the right) that the connector applies through its `FragmentDialect` when
the statement is built; the portable form stays in `Name` (TASK-856). Every connector's dialect is not
`Portable`, so every provider renders its own form. The re-render SHALL reuse the columns and constants the
parse resolved (TASK-858). On SQLite, where a `decimal` is TEXT, a decimal fragment SHALL be computed in C#'s
decimal through the registered `birko_decimal_add` / `_sub` / `_mul` / `_div` / `_mod` functions, a decimal
constant SHALL be the TEXT a decimal parameter binds as, and a decimal comparison SHALL name
`COLLATE BIRKO_DECIMAL`; a conversion of a decimal fragment to another type SHALL be refused there. Other
providers render the portable operators, with the steps the next requirements name.

#### Scenario: A decimal fragment compares as a decimal on SQLite

- **Given** `x => small.Contains(x.Amount + 0m)` or `x => x.Amount + 0m == 10.10m` on SQLite
- **When** the condition is rendered
- **Then** the fragment is `birko_decimal_add(Table.Amount, …)` with the `0m` inlined as decimal TEXT, compared under
  `COLLATE BIRKO_DECIMAL`, and the rows C# selects are returned. Before TASK-856 `Amount + 0` was a REAL, which SQLite orders below every TEXT:
  `Contains` and `==` matched nothing, `<` every row, and `COALESCE` / `CASE` compared byte-wise
  (`tests/Birko.Data.SQL.SqLite.Tests/DecimalValueFragmentComparisonTests.cs`)

### Requirement: A char comparison answers what C# answers

C# has no comparison operators on `char`, so `x.Letter == 'h'` is compiled as `Convert(x.Letter, Int32) == 104` (`Int32?`
for a `char?`; a `char` met by a `char?` is widened twice). `CharComparison.NarrowEquality` (Birko.Data.Core) SHALL be
the one producer that turns such an equality back into a comparison of the characters: both widening levels undone, the
non-nullable side lifted when the other is nullable, a constant code converted to its character, and a code no char has
(below 0, above U+FFFF) folded to the constant C# gives (`== -1` is `false`, `!= 70000` is `true`). `ExpressionNormalizer`
SHALL apply it to every `==` / `!=` (so SQL, Elasticsearch and RavenDB receive the narrowed form), and Cosmos DB's
`CosmosFilterRewrite.Prepare` SHALL apply `CharComparison.Narrow` to the whole filter first, since Cosmos DB does not run
the normalizer (TASK-1025).

A narrowed equality SHALL match the **exact** character on every backend (the user's decision): SQL through TASK-873's
ordinal equality (`MarkOrdinalText` treats a `char` as a `string`), RavenDB through `RavenFilterRewriter.Apply`, which
runs every filter with `exact: true` (TASK-1054), and Elasticsearch and Cosmos DB as they compare the stored text already.

An **ordering** of a widened `char` (`<`, `<=`, `>`, `>=`) SHALL be left widened by the normalizer and refused with
`NotSupportedException` naming the char (`CharComparison.RefuseOrdering` / `RequireNoOrdering`) on the backends that
store a char as text: Elasticsearch, RavenDB and Cosmos DB through `CharComparison`, the SQL four as a lossy conversion
(§ *A conversion over the row is translated only when it is exact*). None of them orders text by character code by
default, so a translated ordering would give other rows than C#. MongoDB (which stores a char as its number) and the
in-memory and file stores answer it.

Two char columns (`x.Opt == x.Letter`) SHALL be compared where the backend compares two fields; Elasticsearch and
RavenDB refuse any field-to-field comparison, and still refuse this one.

#### Scenario: A char equality on a document store

- **Given** rows whose `Letter` is `a`, `h`, `H`, `z`, and `x => x.Letter == 'h'`
- **When** it is read on Elasticsearch, RavenDB or Cosmos DB
- **Then** only the `h` row is returned. Before TASK-1025 the stored text was compared with 104: `== 'h'` matched no
  row and `!= 'h'` every row, with no error, and a filtered update by it reached no row or every row
  (`tests/Shared/StoreContract/CharFilterContract.cs`, all eleven backends)

#### Scenario: A char equality on SQL

- **Given** the same rows and `x => x.Letter == 'h'` or `x => x.Opt != 'h'` on SQLite, PostgreSQL, MySQL or SQL Server
- **When** it is read
- **Then** C#'s rows are returned, `H` not matching `h`. Before TASK-1025 the conversion of `char` to `Int32` was refused

#### Scenario: A code no char has

- **Given** `x => x.Letter == -1`
- **When** it is normalized
- **Then** the filter is the constant `false`, as C# answers for every row (`Task1025CharComparisonTests`)

#### Scenario: A char ordering is refused by name

- **Given** `x => x.Letter < 'b'` on Elasticsearch, RavenDB, Cosmos DB or a SQL provider
- **When** it is read
- **Then** `NotSupportedException` naming the char is thrown before any request (on Elasticsearch as the inner
  exception of its translation error); on MongoDB and the in-memory and file stores C#'s rows are returned

### Requirement: A conversion over the row is translated only when it is exact

`SqlConversion.Classify` SHALL be the one classification of a C# conversion the SQL parsers meet (TASK-860):
**transparent** — the same type, a nullable lift, an enum to its integer, a widening integer cast, `float` to
`double`, a reference conversion to a base type or interface; **widening** — an integer to `decimal`, `double`
or `float`; **lossy** — everything else (a narrowing integer, a fraction to an integer, `char`, `bool`, an
unboxing). A `char` equality never reaches this classification: the normalizer has narrowed it to a comparison of the
characters (TASK-1025, § *A char comparison answers what C# answers*); a `char` ordering still does, and is refused as
lossy. A lossy conversion over the row SHALL be refused with `NotSupportedException` naming both types,
in a predicate, a comparison operand, a value fragment and a SET value (`RequireTranslatableConversion`); a
parameter-free lossy one inside a fragment SHALL be computed by C#. Inside a fragment a widening SHALL be an
explicit cast — `CAST(x AS DECIMAL(p,0))` with `p` the integer type's digits, `CAST(x AS DOUBLE PRECISION)` or
`REAL` for a `float` (MySQL `DOUBLE` / `FLOAT`, SQLite `REAL`; SQLite's integer to decimal is `birko_decimal_add(x, '0.0')`) — and
an integer widened to `int` or `long` SHALL be `CAST(x AS INTEGER)` / `CAST(x AS BIGINT)` on PostgreSQL and
SQL Server, and nothing on MySQL and SQLite (`IntegerWidening`, TASK-890).

The one exception is an update SET whose whole value is an integer narrowed to the column's own type
(`SET Sh = (short)(Sh + 1)`): it SHALL be translated through `NarrowedInteger`, which keeps the value on the
servers, whose store fails an overflow, and range-checks it through `birko_checked_int` on SQLite (TASK-890).

#### Scenario: A narrowing cast in a filter is refused

- **Given** `x => (int)x.Amount == 10`
- **Then** `NotSupportedException` naming `Decimal` and `Int32` is thrown. Before TASK-860 the conversion was
  dropped and the decimal compared

#### Scenario: An integer widened to a fraction divides as a fraction

- **Given** `x => x.Hits / 4.0 == 0.75` or `x => (decimal)x.Hits / 4m == 0.75m`
- **When** the fragment is rendered
- **Then** the integer is cast before the division and the row with `Hits = 3` is returned. Before TASK-860 the
  cast was dropped and two integers were divided (measured on SQLite for `4.0`, on PostgreSQL and SQL Server for
  `4m`; `tests/Shared/StoreContract/CallCastFilterContract.cs`)

#### Scenario: Integer arithmetic is computed in C#'s type

- **Given** `x => x.Sh * x.Sh > 1000` over a `short` column, or `(long)x.Hits * 2 > 0` at `int.MaxValue`
- **When** it runs on PostgreSQL or SQL Server
- **Then** the operands are cast to `INTEGER` / `BIGINT` and the rows C# selects are returned. Before TASK-890 the
  servers computed in the column's type and failed with an overflow C# never has

#### Scenario: A narrowing SET fails on overflow instead of storing

- **Given** `SET Sh = (short)(Sh + 1)` on a row holding 32767
- **Then** the statement fails on every provider (MySQL under its default strict `sql_mode`) and the row keeps
  32767; an in-range row is updated. Before
  TASK-890 SQLite was refused outright, and before TASK-860 it stored 32768 silently

### Requirement: SQL arithmetic over the row computes what checked C# computes, or fails

Arithmetic over the row, in a filter's value fragment and in an update's SET value alike, SHALL go through the
dialect's `Arithmetic`, `Negate` and `Abs`, so that it answers what checked C# answers or fails the statement:

- An integer `/` SHALL truncate toward zero: `/` on SQLite, PostgreSQL and SQL Server, `DIV` on MySQL (TASK-860).
- The divisor of a `/` or `%` SHALL fail the statement when it is zero, for every numeric type and every provider
  (TASK-888, the user's decision): PostgreSQL and SQL Server fail natively; SQLite wraps it in the registered
  `birko_divisor`; MySQL in a `CASE` that raises error 1411 naming the cause. A NULL divisor stays NULL.
- Integer arithmetic, negation and `Abs` SHALL fail on overflow of the C# type (TASK-890): natively on PostgreSQL and
  SQL Server after `IntegerWidening`, through `birko_checked_int` on SQLite, and on MySQL by wrapping an `int`,
  `short` or `sbyte` result as `((v * 2^(64-n)) DIV 2^(64-n))`, which raises error 1690 exactly on overflow.
- A `decimal` division by a constant whose reciprocal terminates (`/ 2m`, `/ 4m`, `/ 2.5m`, `/ 100m`, at most 10
  significant digits) SHALL be rewritten to the exact product (`x.Amount * 0.25m`) before parsing
  (`TerminatingReciprocal`, TASK-870). Any other decimal division SHALL be refused with `NotSupportedException` by
  the PostgreSQL, MySQL and SQL Server dialects, and computed in C#'s decimal on SQLite. In a SET, a `/` or `%` of an
  integer converted to `decimal` SHALL be refused on every provider.
- In a SET, `&`, `|`, `^`, the shifts, `~` and a `!` over the row SHALL be refused, as SET operators exist only for
  numeric arithmetic, comparisons and `bool` AND / OR (`SetValueOperator`, TASK-860).

#### Scenario: Integer division truncates on MySQL

- **Given** `x => x.Hits / 4 == 0` on MySQL
- **Then** the fragment divides with `DIV` and the rows with `Hits` below 4 are returned. Before TASK-860 MySQL's
  `/` divided fractions and missed 4 of 5 rows

#### Scenario: A division by zero fails on every provider

- **Given** `x => 10 / x.Hits > 1` over a row whose `Hits` is 0, as a read, a count, a `Delete` or a SET
- **Then** the statement fails and no row changes. Before TASK-888 SQLite answered NULL on every path (its
  `Delete` and `Update` included) and MySQL on every read
  (`tests/Birko.Data.SQL.Views.Tests/Task888DivideByZeroTests.cs`)

#### Scenario: An integer overflow fails on MySQL

- **Given** `x => x.Hits * 2 / 2 == x.Hits` over a row holding `int.MaxValue`, or `SET Hits = Hits * 2 / 2` on it
- **Then** the statement fails, as checked C# throws. Before TASK-890 MySQL computed in `BIGINT`, matched the row and
  the SET stored `int.MaxValue` (`tests/Birko.Data.SQL.Views.Tests/Task890ArithmeticOverflowTests.cs`)

#### Scenario: A decimal division by a non-terminating constant is refused on the servers

- **Given** `x => x.Amount / 3m > 1m`
- **Then** PostgreSQL, MySQL and SQL Server refuse it before anything runs, each keeping its own scale of the
  quotient (SQL Server as few as six decimals); SQLite computes it in C#'s decimal. `x => x.Amount / 2m == 5m` is
  the exact product `x.Amount * 0.5m` on all four

#### Scenario: A bitwise SET is refused

- **Given** `SET Hits = Hits | 1`
- **Then** `NotSupportedException` naming the operator is thrown. Before TASK-860 it rendered `Hits OR 1`, and
  SQLite stored 1

### Requirement: SQL Math calls and unary minus over the row

A `Math` / `MathF` / `decimal` static call or a numeric unary operator over the row SHALL be a value fragment
in a filter (TASK-857). `Math.Round` over a `decimal` with an explicit `MidpointRounding` SHALL render through the
provider's computed-set rounding (`ComputedRound`; SQLite `birko_decimal_round`), and the `Portable` form
SHALL be `BIRKO_ROUND_<MODE>(…)`, which no server knows. `Math.Abs` SHALL be `ABS(…)` — a `short` one cast
back to `SMALLINT`, a decimal on SQLite `birko_decimal_abs`, an integer range-checked on SQLite and MySQL.
A unary minus and `decimal.Negate` SHALL be `(-(…))` — on SQLite a decimal `birko_decimal_sub(0, …)` with the 0 as
decimal TEXT, and an integer range-checked on SQLite and MySQL. A unary plus SHALL be transparent. A `Math.Round` over a binary floating-point value or
without a mode, `~`, and every other `Math` / `MathF` / `decimal` call (`Floor`, `Ceiling`, `Truncate`, `Min`,
`Max`, `Sign`, `Pow`, `Sqrt`) SHALL be refused with `NotSupportedException` naming it. In an update's SET value
the unary minus and plus translate the same way, and a `Math` call over the row is refused like any other
untranslated call.

#### Scenario: Round with an explicit mode rounds as C# does

- **Given** `x => Math.Round(x.Amount, 1, MidpointRounding.ToEven) == 10.1m`
- **Then** the rows C# selects are returned on all four providers. Before TASK-857 the call was dropped and
  `Amount = 10.1` compared, matching 1 of 3 (`tests/Shared/StoreContract/MathFilterContract.cs`)

#### Scenario: Abs translates

- **Given** `x => Math.Abs(x.Amount - 10m) < 0.2m`
- **Then** the fragment is `ABS(…)` (SQLite `birko_decimal_abs(…)`), and the rows C# selects are returned. Before
  TASK-857 it matched 0 of 5

#### Scenario: An untranslated Math call is refused

- **Given** `x => Math.Floor(x.Amount) == 2m` or `x => ~x.Hits == -3`
- **Then** `NotSupportedException` naming the call or operator is thrown. Before TASK-857 `Floor` was dropped and
  `~x.Hits == -3` became `NOT (Hits = -3)`

### Requirement: SQL case-normalisation and date truncation wrappers

The SQL translator SHALL wrap a resolved column in `LOWER(...)` for `ToLower`/`ToLowerInvariant`,
and `UPPER(...)` for `ToUpper`/`ToUpperInvariant`. A parameter-bound `DateTime.Date` that is not rewritten to a range
(§ *A `.Date` comparison against a value is a half-open range on the raw column*) SHALL be refused with
`NotSupportedException` naming it: column-versus-column and a set `Contains` are refused before the condition parser,
and any other `.Date` reaching it is refused there (TASK-1019: it rendered `DATE(column)`, which is no T-SQL function,
and was unreachable, measured on SQL Server and SQLite; removed with its dead constant arm, TASK-860). `LOWER` / `UPPER` is the portable name: the condition SHALL also carry a re-render
through the dialect's `CaseFold`, which is `LOWER` / `UPPER` on PostgreSQL, MySQL and SQL Server and, on
SQLite, the registered C# function `birko_case_fold` — the current culture for `ToLower()` / `ToUpper()`, the
invariant culture for the invariant forms (TASK-870). A fold of a plain column SHALL be recorded in
`Condition.CaseFold` (`FoldColumn`, TASK-890).

#### Scenario: Case-insensitive comparison via LOWER

- **Given** `x => x.Name.ToLower() == "abc"`
- **When** the `ToLower` case runs and the inner member resolves to `Table.Name`
- **Then** the condition name becomes `LOWER(Table.Name)`

#### Scenario: SQLite folds as C# does

- **Given** `x => x.Name.ToUpperInvariant() == "ÄBC"` on SQLite
- **When** the condition is rendered through SQLite's dialect
- **Then** the fold is `birko_case_fold(Table.Name, …)` with the invariant culture, and the non-ASCII row is
  matched. Before TASK-870 SQLite's `UPPER` folded ASCII only (12 to 35 of 34 to 68 cases off;
  `tests/Shared/StoreContract/TranslationLeftoversContract.cs`)

#### Scenario: Date truncation on both column sides is refused

- **Given** `x => x.OpenedAt.Date == x.ClosedAt.Date` — both sides a column `.Date`, so no range rewrite applies
- **When** the comparison branch finds both operands parameter-bound and hands them to `BuildColumnComparison`
- **Then** `NotSupportedException` is thrown. Before TASK-574 each side's `.Date` was parsed into the same
  condition, the right side's `DATE(Table.ClosedAt)` overwrote the left's with no value bound, and the
  rendered `DATE(Table.ClosedAt) = NULL` matched no row

#### Scenario: Date truncation on the constant side

- **Given** the right-hand side `filter.From.Date` where `filter` is a closure
- **When** it is parsed — the normalizer has already folded it to a constant at the lambda boundary, and the
  non-parameter member branch claims any parameter-free member before the `.Date` branch is consulted
- **Then** the evaluated `DateTime` is bound as the parent's value like any other constant; the `.Date`
  branch's constant arm is not reached, and a parameter-bound `.Date` whose inner member resolves to no
  column is refused (TASK-860)

### Requirement: A `.Date` comparison against a value is a half-open range on the raw column

`DataBase.ParseConditionExpression` SHALL rewrite a comparison in which exactly one side (after stripping
`Convert`) is a parameter-bound column's `.Date` and the other side is parameter-free and evaluates to a
`DateTime` into a half-open range over the **raw** column, with `d` the value's `.Date` and `d+1` the next
day: `==` becomes `col >= d AND col < d+1`; `!=` becomes `col < d OR col >= d+1`; `<` becomes `col < d`;
`<=` becomes `col < d+1`; `>` becomes `col >= d+1`; `>=` becomes `col >= d`. When the column is on the right
the operator SHALL be mirrored first. The range SHALL be nested as a sub-condition of an enclosing parent
rather than merged into it, so the `!=` arm's own `IsOr` survives. A value that does not evaluate to a
`DateTime`, and a column that does not resolve, SHALL fall back to the ordinary path; column-versus-column
never reaches this rewrite, being claimed (and, with a `.Date`, refused) by `BuildColumnComparison` first.

`Birko.Data.Expressions.DateTruncation.Rewrite` SHALL perform the same rewrite at expression level, with the
same operator table, for backends that hand the raw tree to a driver; it SHALL return the filter unchanged
(by reference) when there is nothing to rewrite. It is applied by the CosmosDB stores (TASK-224), whose
driver translates `.Date` as a JSON sub-property of the stored string and silently matches nothing.

#### Scenario: Equality on a date becomes a range

- **Given** `x => x.OpenedAt.Date == d` where `d` is `2026-08-07 14:30`
- **When** the comparison is parsed
- **Then** the condition is an AND group of `Table.OpenedAt >= @p` (bound `2026-08-07 00:00`) and
  `Table.OpenedAt < @p` (bound `2026-08-08 00:00`) — no `DATE()` call, so the predicate is sargable and valid
  on every provider. The previous `DATE(col) = @p` compared a 10-character date with a full timestamp on
  SQLite and matched nothing (Symbio TASK-355)

#### Scenario: Inequality keeps its OR inside an enclosing AND

- **Given** `x => x.OpenedAt.Date != d && x.Amount > 5`
- **When** the `!=` arm is parsed under the AND's operand condition
- **Then** it is nested as an OR group `(OpenedAt < d OR OpenedAt >= d+1)` rather than having its `IsOr`
  overwritten by the enclosing node's flag, which would turn it into an unsatisfiable AND

#### Scenario: A column on the right mirrors the operator

- **Given** `x => d < x.OpenedAt.Date`
- **When** the comparison is parsed
- **Then** it becomes `OpenedAt >= d+1`, the translation of `x.OpenedAt.Date > d`

#### Scenario: The expression-level rewrite feeds the CosmosDB driver a plain range

- **Given** `x => x.CreatedAt.Date == d` passed to a CosmosDB store
- **When** `DateTruncation.Rewrite` runs before the driver sees the filter
- **Then** the driver receives `x.CreatedAt >= d && x.CreatedAt < d+1`; a filter with no column `.Date`
  comparison is returned as the same instance

### Requirement: SQL condition rendering strategy dispatch

`AbstractConnectorBase` SHALL register exactly five condition strategies —
`EqualConditionStrategy`, `ComparisonConditionStrategy`, `LikeConditionStrategy`,
`InConditionStrategy`, `NullConditionStrategy` — into a map keyed by `ConditionType`, SHALL throw
`NotSupportedException` for a condition type with no strategy, and SHALL throw
`InvalidOperationException` when a non-group condition has a null or empty `Name`. `LikeConditionStrategy` SHALL
handle `Like`, `StartsWith`, `EndsWith` and `TextEqual` (TASK-869), and SHALL refuse a `TextEqual` condition that
carries no `Comparison` with `InvalidOperationException`. Every `ConditionType` member has a strategy, so only a value
outside the enum reaches the `NotSupportedException`.

#### Scenario: Unmapped condition type

- **Given** a condition whose `Type` has no registered strategy (a value cast from outside `ConditionType`)
- **When** `BuildSingleCondition` looks it up
- **Then** a `NotSupportedException` naming the type is thrown

#### Scenario: Nameless leaf condition

- **Given** a condition with no sub-conditions and `Name = null`
- **When** `BuildSingleCondition` runs
- **Then** an `InvalidOperationException` "Condition name cannot be null or empty for non-subconditions" is thrown

#### Scenario: A condition with values but no name never reaches SQL silently

- **Given** a predicate whose column could not be resolved, leaving `Name` empty while values were bound
- **When** the condition is rendered
- **Then** the build throws rather than emitting a malformed clause

### Requirement: SQL value binding and parameter naming

`SqlBuilderContext.GenerateParameterName` SHALL produce `@WHERE{sanitizedFieldName}{index}_{parameterCount}`
where the field name is stripped of every character outside `[a-zA-Z0-9_]` and then cut to its first 64
characters (TASK-857: a value fragment can run to hundreds of characters and SQL Server refuses a parameter name over
128; the count suffix keeps a cut name unique), and SHALL throw `ArgumentException` for an empty field name. Each
strategy SHALL bind the value as a parameter only when `IsField` is false and the value is non-null; otherwise it SHALL
emit the value's `ToString()` (or the literal `NULL`) directly into the SQL. The parser turns a comparison with null
into `IsNull` or the empty `IN` (§ *SQL null and HasValue translation*), so the `NULL` literal here is reached by a
condition built by hand.

#### Scenario: Raw fragment name is sanitised into the parameter name

- **Given** a condition whose `Name` is the fragment `(Table.A + Table.B)`
- **When** a parameter name is generated for index 0 on a command with no parameters
- **Then** the name is `@WHERETableATableB0_0`

#### Scenario: A long fragment name is cut and stays unique

- **Given** a rounded `CASE` value fragment of several hundred characters as the field name
- **When** a name is generated for it, a parameter is added, and a name is generated again
- **Then** each name is at most 128 characters, the first starts `@WHERECASEWHENABSCASTTAmount` and ends `0_0`, and the
  two differ (`tests/Birko.Data.SQL.Tests/Connectors/SqlBuilderContextTests.cs`)

#### Scenario: Null value renders as the SQL literal NULL

- **Given** a hand-built `Equal` condition whose first value is `null`
- **When** `EqualConditionStrategy.BuildValueExpression` runs
- **Then** it returns the string `"NULL"` and binds no parameter, producing `Name = NULL`

#### Scenario: Missing values collection renders as NULL

- **Given** a hand-built `Less` condition with `Values = null`
- **When** `ComparisonConditionStrategy.BuildValueExpression` runs
- **Then** it returns `"NULL"`, producing `Name < NULL`

#### Scenario: Field comparison emits the operand verbatim

- **Given** a condition with `IsField = true` and a single value `"Other.Col"`
- **When** the value expression is built
- **Then** `Other.Col` is written straight into the SQL with no parameter

### Requirement: Binding a generated parameter name skips the name lookup

`AbstractConnectorBase.AddParameter` SHALL be non-virtual and SHALL replace a name the command already holds with a
newly created parameter at the same position rather than add it twice (the multi-row insert re-binds the same names
per row; TASK-852); that check is a `Parameters.IndexOf(name)` lookup, a linear scan on SQLite's and SQL Server's
collections. `SqlBuilderContext` SHALL remember the last name `GenerateParameterName` produced, the command it was produced for and that command's
parameter count at the time, and `SqlBuilderContext.AddParameter` SHALL add that name WITHOUT the lookup
(`AddUniqueParameter`) only while all three still hold — same command, same name (ordinal), unchanged count — and
then forget it. Every other name SHALL take the lookup path. Both paths SHALL apply the same provider conversion
(`ConvertParameterValue`) and parameter shape (`CreateParameter`), so an IN list of n values costs no name scans
(TASK-836; measured before: a 4,000-value IN list took 341 ms to render).

#### Scenario: An IN list is rendered without looking any name up

- **Given** an `In` condition over `Id` with 100 values, rendered on a fresh command
- **When** the clause is built
- **Then** the SQL is `Id IN (@WHEREId0_0, @WHEREId1_1, … @WHEREId99_99)`, every value is bound once under a unique
  name, and the collection is looked up by name (`Contains` or `IndexOf`) zero times

#### Scenario: The generated path keeps the value conversion

- **Given** an `In` condition over an enum `State` with one value whose underlying integer is `2`
- **When** the clause is built through the lookup-free path
- **Then** the SQL is `State IN (@WHEREState0_0)` and the bound value is the integer `2`; on SQLite a `Guid` list is
  bound as strings on this path too

#### Scenario: A name added twice is overwritten, not duplicated

- **Given** one generated name added twice through the context (values `1`, then `2`), or any name added twice
  through the connector
- **When** the second add runs
- **Then** the command holds one parameter of that name with the second value: the first add consumed the
  remembered name, so the second takes the lookup

#### Scenario: A stale or foreign generated name is looked up

- **Given** a name generated for the command, after which another parameter was added, or a name generated for a
  different command
- **When** the context adds it
- **Then** it takes the by-name lookup, because the count moved or the command differs

### Requirement: The diagnostic SQL text is built in one linear pass

`DataBase.GetGeneratedQuery(DbCommand)` — the command text with each parameter's value written in place of its
name, built eagerly by every SQL read for its diagnostics (the `InitException` command text) and never executed —
SHALL return the command text unchanged when the command has no parameters or no text; otherwise it SHALL scan the
text once and, at each position where a parameter name can start, substitute the LONGEST parameter name matching
there (names carry a `_{count}` suffix, so `@WHEREA0_5` prefixes `@WHEREA0_50`, and `@LIMIT` prefixes `@LIMITx`).
Each value SHALL be written by its CLR type, never by its `DbType` (TASK-853), in the invariant culture: `NULL` for
null and `DBNull`; a string or `char` in single quotes, an inner quote doubled by `SqlLiteral.EscapeLiteral` (TASK-850);
a `bool` as `1` / `0`; an enum as its underlying number; an integer or `decimal` unquoted; a `double` / `float`
unquoted in its round-trip form, quoted when NaN or infinite; a `Guid`, `DateTime` and `DateTimeOffset` (ISO 8601),
`DateOnly`, `TimeOnly` and `TimeSpan` quoted; a `byte[]` as a `0x` hex literal, cut after 32 bytes with the length
noted; anything else quoted. The first of two parameters with the same name wins. Text already substituted SHALL NOT be
scanned again (TASK-832; measured before: one `StringBuilder.Replace` per parameter, 6.5 s of a 6.8 s SQLite read of
2,000 ids).

#### Scenario: The longest name wins where one name prefixes another

- **Given** `SELECT 1 WHERE A IN (@WHEREA0_5, @WHEREA0_50) LIMIT @LIMIT OFFSET @LIMITx` with the string values `five`,
  `fifty` and the integers `10`, `20`
- **When** `GetGeneratedQuery` runs
- **Then** it returns `SELECT 1 WHERE A IN ('five', 'fifty') LIMIT 10 OFFSET 20`

#### Scenario: A quote inside a string value is doubled

- **Given** `SELECT 1 WHERE A = @a AND B = @b` with `@a = "O'Brien"` and `@b = "''"`
- **When** `GetGeneratedQuery` runs
- **Then** it returns `SELECT 1 WHERE A = 'O''Brien' AND B = ''''''`. Before TASK-850 it rendered `'O'Brien'`

#### Scenario: A value renders by its CLR type, whatever the parameter's DbType

- **Given** a SQLite parameter (whose `DbType` defaults to `String`) rendered while the current culture is `sk-SK`
- **When** its value is `null` (also with `DbType.Int32`), `1234.5m`, `true`, an enum member whose number is `3`, or
  `{ 0x00, 0xAB, 0xFF }`
- **Then** it renders `NULL`, `1234.5`, `1`, `3` and `0x00ABFF`. Before TASK-853 a null rendered `''` or nothing,
  numbers were quoted on SQLite and written in the current culture (`1,5`), a bool as `True` and bytes as
  `System.Byte[]` (`tests/Birko.Data.SQL.SqLite.Tests/Task853DiagnosticValueRenderingTests.cs`)

#### Scenario: A value containing a parameter name is not rewritten

- **Given** `SELECT 1 WHERE A = @a AND B = @b` with `@a = "@b"` and `@b = "x"`
- **When** `GetGeneratedQuery` runs
- **Then** it returns `SELECT 1 WHERE A = '@b' AND B = 'x'`

#### Scenario: A command without parameters is returned as is

- **Given** `SELECT 1` with no parameters
- **When** `GetGeneratedQuery` runs
- **Then** it returns `SELECT 1`

### Requirement: Each provider declares how many parameters one command may bind

`AbstractConnectorBase.MaxCommandParameters` SHALL default to `int.MaxValue` (no limit) and each provider SHALL
declare its own ceiling: SQL Server `2098` (2100 per request less the two `sp_executesql` takes, measured: 2098
binds, 2099 fails), PostgreSQL `65535` (the protocol's 16-bit count, inherited by TimescaleDB), MySQL `65535` (the
prepared-statement ceiling, kept although the framework's filtered statements are not prepared), SQLite `32766`
(`SQLITE_MAX_VARIABLE_NUMBER`). `PreferredInListChunkSize` SHALL be `1000` on every provider. `PlanInListChunks`
SHALL hand both to `InListChunkPlanner` (specified with the filtered operations), measuring a statement's
non-list parameter overhead by building it once on a command of a connection that is never opened. A read SHALL
report a sort (`ORDER BY`) or a page (limit / offset) as the reason it cannot be chunked (TASK-833).

#### Scenario: SQL Server's ceiling

- **Given** an `MSSqlConnector`
- **When** `MaxCommandParameters` is read
- **Then** it is `2098`, and a list that would take a statement past it is split or refused by the planner, never
  sent

#### Scenario: A sorted or paged read is not chunkable

- **Given** a read with order fields, or with a limit or an offset
- **When** `SortOrPageReason` runs
- **Then** it names the sort (checked first) or the page as the reason; with neither it returns `null`

### Requirement: Enum parameter normalisation across providers

`AbstractConnectorBase.NormalizeParameterValue` SHALL convert a boxed enum to its underlying integral
value and pass every other value through unchanged. The base `ConvertParameterValue` SHALL call it, and EVERY
provider's `ConvertParameterValue` override SHALL call the base first, because `AddParameter` applies only the
most-derived conversion; a provider types a new parameter by overriding `CreateParameter`.

#### Scenario: Enum bound as its integer

- **Given** a bound value that is an enum with underlying type `int`
- **When** `NormalizeParameterValue` runs
- **Then** the boxed `int` is returned, so Npgsql (which rejects an unmapped CLR enum) accepts it

#### Scenario: All four providers normalise

- **Given** `SqLiteConnector`, `MSSqlConnector`, `PostgreSQLConnector` and `MySQLConnector`
- **When** a value is bound through the shared `AddParameter`
- **Then** it passes through `NormalizeParameterValue` before the parameter is created or replaced: SQLite and
  PostgreSQL override `ConvertParameterValue` and call the base first, SQL Server overrides only `CreateParameter`,
  MySQL overrides neither

#### Scenario: SQLite additionally stringifies Guid

- **Given** a `Guid` value bound through `SqLiteConnector`'s `ConvertParameterValue`
- **When** the value is normalised
- **Then** it is additionally converted with `ToString()`, because SQLite stores `DbType.Guid` as TEXT

#### Scenario: PostgreSQL additionally strips DateTimeKind

- **Given** a `DateTime` with `Kind = Utc` bound through `PostgreSQLConnector`'s `ConvertParameterValue`
- **When** the value is normalised
- **Then** it is re-specified as `DateTimeKind.Unspecified` before binding, for a new and an overwritten parameter
  alike, so Npgsql infers `timestamp` rather than `timestamptz` and the server does not shift the instant by the
  session's time zone into the timezone-less column (TASK-256)

#### Scenario: SQL Server binds a new DateTime parameter as DATETIME2

- **Given** a `DateTime` value bound through `MSSqlConnector` under a name the command does not yet hold
- **When** the parameter is created by its `CreateParameter` override
- **Then** its `SqlDbType` is set to `DateTime2`, so the value keeps every tick and a filter on the exact value
  matches the stored row. Before TASK-656 SqlClient inferred `DateTime` and rounded to ~3.33 ms (`...56.1234567`
  bound as `...56.1233333`), and the filter matched nothing. A name the command already holds gets a new parameter
  from the same override, so it is typed `DateTime2` too (TASK-852; before, only its `Value` was replaced and the first
  value's inferred type was kept)

#### Scenario: A JSON document value is bound as its text, and as jsonb on PostgreSQL

- **Given** a `Fields.JsonText` value (what a `[JsonField]` column's field writes)
- **When** it is bound through `AddParameter`
- **Then** the base `CreateParameter` binds its text (`JsonText.Unwrap`), which SQL Server's override, SQLite and MySQL
  inherit; `PostgreSQLConnector` overrides `CreateParameter` for a `JsonText` and binds its text with
  `NpgsqlDbType.Jsonb`, because Npgsql sends an untyped string as `text`, which a `jsonb` column refuses (TASK-1094)

#### Scenario: Null becomes DBNull

- **Given** a `null` value
- **When** `AddParameter` runs on any provider
- **Then** the parameter value is set to `DBNull.Value`

### Requirement: Provider identifier quoting

`AbstractConnectorBase.QuoteIdentifier` SHALL default to ANSI double quotes with internal `"` doubled;
`MSSqlConnector` SHALL override it to `[...]` with `]` doubled; `MySQLConnector` SHALL override it to
backticks with `` ` `` doubled; SQLite and PostgreSQL SHALL keep the default.

#### Scenario: MSSQL bracket quoting

- **Given** the identifier `Order]s`
- **When** `MSSqlConnector.QuoteIdentifier` runs
- **Then** the result is `[Order]]s]`

#### Scenario: MySQL backtick quoting

- **Given** the identifier `` a`b ``
- **When** `MySQLConnector.QuoteIdentifier` runs
- **Then** the result is `` `a``b` ``

#### Scenario: PostgreSQL inherits ANSI quoting

- **Given** `PostgreSQLConnector`, which declares no `QuoteIdentifier` override
- **When** an identifier is quoted
- **Then** the base double-quote form is used

### Requirement: Only a genuinely missing relation may be answered with an empty result

`AbstractConnectorBase.IsMissingTableException` is the seam a reader consults to decide whether to yield an
empty sequence instead of faulting, so it SHALL answer true only for an error meaning *the relation does
not exist*. The base SHALL match SQLite's `no such table`; `PostgreSQLConnector` SHALL require SQLSTATE
`42P01` and SHALL EXCLUDE the `missing FROM-clause entry` shape that shares that SQLSTATE; `MySQLConnector`
SHALL require error `1146`; each SHALL walk the exception chain, and SHALL keep an untyped fallback
narrowed to its own missing-**table** wording (`relation … does not exist`, `table … doesn't exist`).
`MSSqlConnector` SHALL match SQL Server error `208` or the `Invalid object name` wording.
Each provider's `ReportCommandException` override (SQLite, PostgreSQL, MySQL, SQL Server) SHALL route through the
shared `EnsureSchemaAndReport`, which consults that same predicate; `InitException` runs it before any `OnException`
subscriber, and every subscriber then receives the exception the caller receives (TASK-894): a missing table runs
`DoInit()` (unless the connector is already initialising) and is then reported by **throwing**, never by
returning, so a write against a missing table does not report success (TASK-277); any other error SHALL be
rethrown as itself, its type and stack trace preserved and the statement text carried on `Exception.Data`.

An error answered with an empty result is a wrong answer rather than a degraded one, so the width of this
seam bounds what any read can silently misreport. Outside a transaction, a read or count that meets a missing table
SHALL run once more on `CreateSchemaFreshConnection` (null by default; SQLite's connection unpooled, which loads
the schema from the file) and answer empty only when the table is missing there too (TASK-942).

#### Scenario: An undefined column is not a missing table

- **Given** a statement selecting a column that does not exist on a table that does (SQLSTATE `42703`)
- **When** the reader runs
- **Then** the exception surfaces to the caller. Previously a bare `Message.Contains("does not exist")`
  matched it — as it also matched an undefined function or type — and the read returned zero rows

#### Scenario: The framework's own malformed statement is not a missing table

- **Given** a statement PostgreSQL rejects with `missing FROM-clause entry for table "x"`, which carries
  SQLSTATE `42P01` — the same code as a genuinely absent relation
- **When** the reader runs
- **Then** the exception surfaces. Accepting every `42P01` meant the seam classified the framework's own
  qualifier defect as a missing table, so the bug that produced the error was hidden by the handler for it

#### Scenario: A genuinely absent relation still reads as empty

- **Given** a read against a table that has not been created yet
- **When** the reader runs
- **Then** it yields an empty sequence and no exception, and the write path's `ReportCommandException` runs `DoInit()`
  and then throws, so the failed write is reported rather than discarded — the lazy create-on-first-use and
  view-existence probing that this seam exists for

#### Scenario: A stale schema image off WAL is checked on a fresh connection

- **Given** a SQLite database on the rollback journal, a pooled handle whose schema image predates the table, the
  table holding a row, and another connection holding the lock
- **When** a read or a count runs through the store, sync or async
- **Then** it answers the row (once the lock is released) instead of empty. Before TASK-942 "no such table" from the
  stale image answered 0 for a table with 1 row; on WAL the same recipe always read it
  (`tests/Birko.Data.SQL.SqLite.Tests/StaleSchemaReadTests.cs`)

#### Scenario: The positive case does not depend on the server's language

- **Given** a PostgreSQL server whose `lc_messages` is not English, raising `42P01` for an absent relation
- **When** the reader runs
- **Then** it still yields empty, because the SQLSTATE decides and the message is only ever used to
  **exclude** a shape — keying the positive case on English text would fault on such a server alone

### Requirement: SQL WHERE assembly and pagination

`AbstractConnectorBase.AddWhere` SHALL append ` WHERE ` plus the rendered clause only when both the
command and the condition sequence are non-null AND the rendered clause is non-empty.
`LimitOffsetDefinition` SHALL emit ` LIMIT @LIMIT[ OFFSET @OFFSET]` by default and `MSSqlConnector`
SHALL override it to ` OFFSET @OFFSET ROWS FETCH NEXT @LIMIT ROWS ONLY` — always emitting the `OFFSET`
half and binding `@OFFSET` to `0` when `offset` is null, because T-SQL has no standalone `FETCH`; both SHALL
emit nothing when `limit` and `offset` are both null. An `offset` with no `limit` SHALL be honoured rather
than dropped (TASK-151): the default form emits ` LIMIT {UnboundedLimit} OFFSET @OFFSET`, where the
dialect's "no limit" operand is `-1` (SQLite, the base), `ALL` (PostgreSQL) or `18446744073709551615`
(MySQL), and `MSSqlConnector` emits ` OFFSET @OFFSET ROWS` with no `FETCH`. `CreateSelectCommand` SHALL
append the paging clause when either `limit` or `offset` is set. A provider whose paging is legal only beside a sort declares
`RequiresOrderByForPaging` (SQL Server alone), and for it `CreateSelectCommand` SHALL append
` ORDER BY (SELECT NULL)` to a limited or offset SELECT the caller did not sort, before the paging clause (TASK-278).

#### Scenario: Empty rendered clause appends nothing

- **Given** a non-null but empty condition sequence
- **When** `AddWhere` runs
- **Then** `ConditionDefinition` returns an empty string and the command text is left untouched

#### Scenario: Offset without limit skips the rows it names

- **Given** `limit = null` and `offset = 20`
- **When** `LimitOffsetDefinition` runs
- **Then** the base connector returns ` LIMIT -1 OFFSET @OFFSET`, PostgreSQL ` LIMIT ALL OFFSET @OFFSET`,
  MySQL ` LIMIT 18446744073709551615 OFFSET @OFFSET` and SQL Server ` OFFSET @OFFSET ROWS`, each with only
  `@OFFSET` bound. Before TASK-151 the offset was dropped and the read returned the first page

#### Scenario: Neither limit nor offset

- **Given** `limit = null` and `offset = null`
- **When** `LimitOffsetDefinition` runs
- **Then** the base connector returns `null` (SQL Server an empty string) and no parameters are bound

#### Scenario: MSSQL pagination shape

- **Given** `limit = 10`, `offset = 20` on `MSSqlConnector`
- **When** `LimitOffsetDefinition` runs
- **Then** the fragment is ` OFFSET @OFFSET ROWS FETCH NEXT @LIMIT ROWS ONLY` with both parameters bound

#### Scenario: MSSQL limit without offset still emits the OFFSET T-SQL requires

- **Given** `limit = 10`, `offset = null` on `MSSqlConnector`
- **When** `LimitOffsetDefinition` runs
- **Then** the fragment is ` OFFSET @OFFSET ROWS FETCH NEXT @LIMIT ROWS ONLY` with `@OFFSET` bound to `0` and `@LIMIT` to `10` — a bare `FETCH NEXT` is `Msg 153` on SQL Server

#### Scenario: An unsorted limited MSSQL read gets a placeholder sort

- **Given** a limited SELECT with no order fields on `MSSqlConnector`
- **When** `CreateSelectCommand` builds it
- **Then** ` ORDER BY (SELECT NULL)` precedes the paging clause, since `OFFSET`/`FETCH` without a sort is
  `Msg 102`; on SQLite, PostgreSQL and MySQL no sort is synthesised, and the rows returned are arbitrary on
  every provider alike

### Requirement: SQL table references in a SELECT carry a bare alias

`AbstractConnectorBase.CreateSelectCommand` SHALL emit every `FROM` and `JOIN` table reference as the
**quoted** table name followed by a **bare** alias equal to that name (`SelectTableReference`), and SHALL
emit the table unaliased when its name is not a plain identifier (`\A[A-Za-z_][A-Za-z0-9_]*\z`).
The quoted relation SHALL come from `TableIdentifier`, so an entity declared in a database schema
(`[Table(Schema = …)]`, or the connection's default `ISqlSchemaSettings.Schema`) is read from
`"schema"."name"` where the provider `SupportsSchemas` (PostgreSQL, TimescaleDB, SQL Server) and from the
prefixed `schema__name` elsewhere (MySQL, SQLite), while the alias stays the bare **logical** name (TASK-272).

Every other clause this builder produces qualifies its columns with the **bare** table name — the
projection via `Table.GetSelectFields(withName: true)`, the `WHERE` via
`DataBase.ResolveColumnName(…, withTableName: true)`, and `GROUP BY` / `ORDER BY` / a join's `ON`
identically. The alias is what those qualifiers resolve against: on a provider that case-folds an unquoted
identifier the alias folds exactly as the qualifiers do, whereas the quoted relation name does not. The
alias SHALL NOT be quoted, since a quoted alias is case-sensitive again and the bare qualifiers would stop
matching it.

#### Scenario: A single-table read resolves on a case-folding provider

- **Given** an entity mapped to table `OfPersons` on PostgreSQL, whose base-table DDL stored the columns
  folded while the table kept its PascalCase
- **When** a read is built
- **Then** the statement is `SELECT OfPersons.Name, OfPersons.Guid FROM "OfPersons" AS OfPersons` and it
  returns the rows. Without the alias it was `… FROM "OfPersons"`, which PostgreSQL rejects with
  `missing FROM-clause entry for table "ofpersons"` — and the reader then classified that error as a
  missing table and returned an **empty result**, so every read of every entity whose table name was not
  already all-lower-case silently returned nothing

#### Scenario: A table in a schema keeps its logical alias

- **Given** an entity mapped to table `evts` in schema `reporting`
- **When** a filtered read is built
- **Then** the reference is `"reporting"."evts" AS evts` on PostgreSQL and `[reporting].[evts] AS evts` on
  SQL Server, and `` `reporting__evts` AS evts `` on MySQL (`"reporting__evts" AS evts` on SQLite) — the
  `WHERE`'s `evts.Column` qualifiers resolve against the alias on every provider. A model without a schema
  renders byte-identically to before

#### Scenario: A table name that cannot take a bare alias is emitted unaliased

- **Given** a table named `My Table`
- **When** the select command is built
- **Then** the reference is `"My Table"` with no alias. Such a table cannot be read through a qualified
  SELECT on any provider regardless, and an unqualified `SELECT COUNT(*)` over it keeps working

#### Scenario: An injection payload is never aliased

- **Given** a table name of `Widgets; DROP TABLE Users; --`
- **When** the select command is built
- **Then** no alias is emitted and the name appears only in its quoted, escaped form — the alias is
  interpolated bare, so it is gated on the anchored identifier pattern rather than on the caller

### Requirement: SQL join condition assembly

`AbstractConnectorBase.CreateSelectCommand` SHALL render EVERY join group, choosing its keyword through
`Join.Keyword` — the one producer shared with the view builder — which SHALL map an `Inner` join with
conditions to ` INNER JOIN `, a `LeftOuter` join with conditions to ` LEFT OUTER JOIN ` and a `Cross` join
without conditions to ` CROSS JOIN `, and SHALL refuse with `NotSupportedException` a `Cross` join that
carries conditions (it would be a cartesian product) and an `Inner` / `LeftOuter` join that carries none.
A group's conditions SHALL be rendered inside ` ON (...)` whenever there are any. A `Join` constructed or
created without a join type SHALL be `Inner` when given conditions and `Cross` otherwise, and
`Join.Create(left, right, condition)` SHALL default to `Inner` (TASK-626, SH-M147/SH-M148).

#### Scenario: Inner join with an ON clause

- **Given** a `Join` from `Invoice` to `Customer` of type `Inner` carrying one condition
- **When** the select command is built
- **Then** the text contains ` INNER JOIN "Customer" AS Customer ON (` followed by the rendered
  condition — the joined table is aliased on the same rule as the `FROM` table, because the `ON` clause's
  own operands are bare-qualified

#### Scenario: Conditionless cross join is emitted

- **Given** `Join.Create("A", "B", JoinType.Cross)` with no conditions
- **When** the select command is built
- **Then** ` CROSS JOIN "B" AS B` is emitted with no `ON`, and the read returns the product (3 rows to 6,
  measured). Before TASK-626 a conditionless group was skipped and no `CROSS JOIN` text was emitted

#### Scenario: Conditions without a join type make an inner join

- **Given** `Join.Create("A", "B", cond)` or `new Join("A", "B", conditions: [cond])` with no type
- **Then** the join is `Inner` and renders ` INNER JOIN … ON (…)`. Before TASK-626 the default was `Cross`,
  whose conditions were not rendered, so the read returned the cartesian product (6 rows where 2 were asked for)

#### Scenario: A join whose type contradicts its conditions is refused

- **Given** a `Cross` join carrying a condition, or an `Inner` / `LeftOuter` join carrying none
- **When** the select command is built
- **Then** `NotSupportedException` naming both tables is thrown, rather than a cartesian product or a
  silently dropped join

#### Scenario: Join conditions are added cumulatively

- **Given** a `Join` and two successive `AddCondition` calls
- **When** the second is added
- **Then** `Conditions` is the concatenation of both, never replaced

### Requirement: SQL value-position expression rendering

`DataBase.ParseExpression` SHALL render an expression in VALUE position (an UPDATE SET right-hand side)
as SQL text and SHALL collect every constant it meets into the supplied parameter
dictionary under keys `@Const{n}`, `n` starting at the dictionary's count and skipping any key it already holds
(TASK-189, SH-L142: a pre-seeded `@Const0` made `Add` throw mid-translation). It SHALL render a `ConditionalExpression` as
`CASE WHEN … THEN … ELSE … END` — a test that is a bare `bool` column rendered `(column = '1')`, the same
`BoolColumnTest` the WHERE-side renderer uses, qualified only when the caller asked for table names — a
`Coalesce` as `COALESCE(left, right)`, an equality against a null
constant as `(operand IS NULL)` / `(operand IS NOT NULL)`, comparison operators inside parentheses, and
the following through the connector's fragment dialect (TASK-860, TASK-870): numeric arithmetic through
`Arithmetic` (§ *SQL arithmetic over the row computes what checked C# computes, or fails*), a unary minus
through `Negate`, a conversion as § *A conversion over the row is translated only when it is exact* says,
`ToLower`/`ToLowerInvariant`/`ToUpper`/`ToUpperInvariant` through `CaseFold`, and `DateTime.Date` on a column
through `DateOf` — `CAST(column AS DATE)`, and on SQLite `(DATE(column) || ' 00:00:00')`. A unary plus SHALL be
transparent. `string.Replace(old, new)` SHALL be rendered through `ParseReplace` and the dialect's `Replace`,
matching ordinally as C# does (SQL Server under `COLLATE Latin1_General_100_BIN2`): an `old` that is null,
empty or read from the row SHALL be refused, and a null `new` removes, as in C#. Any
other parameter-free method call SHALL be evaluated and bound as a constant; a parameter-bound one is
refused (§ *An unrecognised call in an UPDATE SET value is refused, never invoked*). A parameter-free
member chain (`filter.Range.From`) SHALL be evaluated and bound as a constant; a parameter-bound member that
is not a mapped column of the entity (`x.Sub.Count`) SHALL be refused with `NotSupportedException` (SH-M149,
TASK-153). Any other node that references the parameter SHALL be refused by name (`RefuseNode`, TASK-860), and
any other parameter-free node SHALL be evaluated and bound as a constant.

#### Scenario: Ternary SET value

- **Given** the value expression `x => x.Vip ? x.Premium : x.Score`
- **When** `ParseExpression` runs
- **Then** it returns `CASE WHEN (Table.Vip = '1') THEN Table.Premium ELSE Table.Score END`. Before TASK-153
  the test was the bare `Table.Vip`, which SQL Server refused (a BIT is no predicate, error 4145); in an
  UPDATE's SET the column is unqualified, because PostgreSQL refuses `"T".col` there

#### Scenario: A nested member is refused rather than rendered as a null fragment

- **Given** the value expression `x => x.Sub.Count`
- **When** `ParseExpression` reaches the member
- **Then** `NotSupportedException` is thrown. Before TASK-153 it recursed without the entity type, produced
  a null fragment, and emitted SQL such as `( = @Const0)`; a closure chain such as `holder.Sub.Count` is
  still bound as `@Const{n}`

#### Scenario: Null test inside a CASE becomes IS NULL

- **Given** the CASE test `x.DeletedAt == null`
- **When** the binary node is rendered
- **Then** it becomes `(Table.DeletedAt IS NULL)`, because `= NULL` would be UNKNOWN

#### Scenario: Constants are parameterised, not inlined

- **Given** the value expression `x => x.Price * 2`
- **When** the constant `2` is reached
- **Then** a key `@Const{n}` is added to the parameters dictionary and that key is emitted into the SQL

#### Scenario: A Convert wrapper is rendered by its classification

- **Given** a `Convert` unary node over the row in value position
- **When** `ParseExpression` handles it
- **Then** a transparent conversion renders its operand (with `IntegerWidening`'s cast where it applies), a
  widening one an explicit cast, and a lossy one (`SET Hits = (int)x.Amount`) is refused. Before TASK-860
  every conversion was dropped, and MySQL stored 11 for `(int)10.5m`, which C# truncates to 10

#### Scenario: A node with no SET translation is refused

- **Given** a parameter-bound node that is none of lambda, conditional, binary, method call, unary minus or
  plus, `Convert`, member or constant — or a `~` / `!` over the row
- **When** `ParseExpression` runs
- **Then** `NotSupportedException` naming the operator is thrown. Before TASK-860 a unary minus, `~` or `!`
  rendered nothing (`SET Hits = WHERE …`, a syntax error); a parameter-free node is bound as `@Const{n}`, and
  only a null expression yields `null`

#### Scenario: Replace follows C#

- **Given** `SET Name = x.Name.Replace("A", null)`, or `x.Name.Replace("", "X")`
- **Then** the first removes every `A`, as C# does, and the second is refused. Before TASK-870 the first stored
  NULL and the second stored the text unchanged (measured on all four providers)

#### Scenario: .Date as a SET value

- **Given** `SET At = x.At.Date`
- **Then** the column is set to midnight of its day on every provider. Before TASK-870 SQL Server failed (`DATE`
  is no T-SQL function) and SQLite stored text no `DateTime` parameter equals
  (`tests/Shared/StoreContract/TranslationLeftoversContract.cs`)

### Requirement: Rules-to-SQL condition conversion

`RuleConditionConverter` SHALL select the same rows as `RuleSpecification` and `RuleEvaluator` for the same
rule tree. It SHALL treat a disabled rule, an empty or all-disabled group and a disabled `RuleSet` as
**matching nothing** — an always-false term (an `IN` over no values, rendered `1 = 0`), never an empty
sequence, because an empty condition list is no `WHERE` and selects every row. It SHALL skip disabled members
of an enabled group or set, so `A AND <match-nothing>` matches nothing and `A OR <match-nothing>` is `A`. It
SHALL convert a leaf `Rule` into a `Condition` whose name is the **resolved column** for the rule's `Field`
(never the `Field` string itself — see the rule-field resolution requirement below); SHALL map `NotEqual`,
`NotContains`, `NotIn` and `IsNotNull` to their positive `ConditionType` with `IsNot` inverted relative to
the rule's own `IsNegated`; SHALL push a group's negation down to the leaves by De Morgan rather than
wrapping the group in `NOT`, so a match-nothing member is never inverted into match-all; and SHALL build an
OR group as an OR sub-condition (`Condition.OrSubCondition`) and an AND group as an AND one (FIELD-026 and
`SH-M128`, fixed by TASK-559 — a disabled tree used to convert to an empty sequence, and every OR group
rendered as AND).

Each leaf operator SHALL answer what `RuleEvaluator` answers for the same rule (TASK-153), and on a NULL row what
the rule compiled to C# (`RuleExpressionConverter`) answers: `Between` SHALL be `>= lower AND <= upper`, negated by
De Morgan to `NOT >= lower OR NOT <= upper`, each bound keeping its own negation (SH-M129, TASK-864); a null
`Between` bound SHALL be C#'s lifted ordering, false, and true when negated (TASK-882 — it raised
`ArgumentException`); `Equal` / `NotEqual` with a null value SHALL be `IS NULL` / `IS NOT NULL` (SH-M130), and an
ordering against a null value SHALL be the empty `IN`, through `DataBase.ComparedWithNull`, the producer the lambda
parser uses (TASK-864); an `In` / `NotIn` whose value is a `string` SHALL bind that string as ONE value (SH-M131);
and a `Like` pattern SHALL be read by `RuleLikePattern.Parse`, the parser every rule runner uses: a `%` only at
either end, `%v%` a substring match, `%v` a suffix, `v%` a prefix and anything else a `TextEqual`, the rest of the
pattern literal (SH-M132, TASK-882). A `Like` with an interior `%` (`a%b`, more than one literal run) SHALL be a
`ConditionType.Pattern` condition compared `OrdinalIgnoreCase` (TASK-915, the user's decision; TASK-882 refused it, and
before that it ran as the literal text), rendered by the dialect's `StringMatch` through `SqlStringMatch`'s pattern forms:
the literal runs in C#'s case classes joined by `%` (a `LIKE`) or by the engine's any-run (`.*` in PostgreSQL's ARE,
`[\s\S]*` in ICU), anchored unless the pattern starts / ends with `%`; SQLite through `birko_string_match` kind 4. The
parser translates `RuleLikePattern.Matches(column, "pattern")` (the compiled rule's form) into the same condition, a NULL
column never matching. A null or empty `Like` pattern, a
null `In` / `NotIn` set and a null needle for `Contains` / `NotContains` / `StartsWith` / `EndsWith` SHALL match
nothing under any negation (TASK-156, SH-M296).

A leaf over a column that can hold NULL SHALL record that column as a nullable operand, and each converted root (or
`RuleSet` member) SHALL go through `DataBase.ApplyCSharpNullSemantics`, the one producer of `IS NULL` legs for a
lambda and a rule alike (TASK-864). A column can hold NULL when its CLR type can and it is not declared NOT NULL or
primary (`DataBase.RuleFieldCanBeNull`); a field with no entity type, or one resolved only through
`ResolveFieldSelectName`, is taken as nullable. `In` / `NotIn` SHALL take a `null` out of the list through
`MarkNullableIn`, so `In [null, 5]` matches the NULL row, `NotIn [null, 5]` no longer binds NULL into `NOT IN`, and
a list of only `null` is the column's `IS [NOT] NULL`. A rule that negates an ordering against null therefore means
every row: a read returns every row and a destructive statement refuses it as a whole-table write (TASK-861). The
shared `tests/Shared/StoreContract/RuleNullContract.cs` asks these shapes of all four providers.

Each value, and each `Between` bound, SHALL be bound in the column's stored form (TASK-882): read as a value of
the property's type by `RuleValueConverter.TryConvert`, then through `AbstractField.ToStoredValue`, the producer an
entity write and the lambda path bind through (`DataBase.TryRuleStoredValue`, rule 16). An enum given by name or
number binds its stored number; a Guid or a date given as text binds the typed value. A fraction against an
integral column, a null, and any value without column metadata (the type-less overloads) SHALL be bound as given.
A value that has no form for the column (an unknown enum name, text that is no Guid) SHALL make the leaf match
nothing under any negation, as the compiled rule does.

The rule string operators SHALL compare as the compiled rule does (the user's decisions, TASK-882 and TASK-895).
`Like`, `Contains`, `NotContains`, `StartsWith` and `EndsWith` SHALL carry `Comparison = OrdinalIgnoreCase` and
render through the provider's exact `StringMatch` (see *An explicit StringComparison on a SQL string call is
translated exactly or refused*), never the column's collation; on a column whose property is not a string they
SHALL match nothing under any negation (`DataBase.RuleColumnHoldsText`). `Equal`, `NotEqual`, `In` and `NotIn`
whose bound values are all strings, over a string column or a column nothing describes, SHALL be marked
`StringComparison.Ordinal` through `DataBase.MarkRuleOrdinalText`, which calls `MarkOrdinalText`, so they render
through `OrdinalTextEquality` (see *SQL string equality and IN compare ordinally*) and a long string `In` list is
split like a parser-built one. A column of another type (a number, a Guid) keeps the plain `=`. `GreaterThan`,
`GreaterThanOrEqual`, `LessThan`, `LessThanOrEqual` and each `Between` bound with a string value are marked the same way
and render through `SqlValueFragmentDialect.OrdinalOrdering`, both sides through the provider's Ordinal key (TASK-909's
`OrdinalOrderKey`), refused where a provider has none (TASK-916, the user's decision: they followed the collation). The
parser translates `string.CompareOrdinal(column, value) <op> 0` (either argument order, either side) into the same
condition, a NULL column answering as C# (`< 0` and `<= 0` take it); two columns, a null value, a comparison with anything
but 0 and a column under a function stay refused by name. A Guid ordering renders through `GuidOrdering`: on SQL Server
both sides as `CONVERT(CHAR(36), …) COLLATE Latin1_General_100_BIN2`, because a uniqueidentifier orders by its last group
first (measured: `Ref LessThan ffffffff-0000-…` read other rows than C#); PostgreSQL, MySQL and SQLite already order as
C#'s `Guid.CompareTo`. Of the other stores, Cosmos DB answers the compiled string ordering as C#; MongoDB, Elasticsearch
and RavenDB refuse it by name (`tests/Shared/StoreContract/RuleStringOrderingContract.cs`). Where nothing described
the column when the rule was converted (the type-less overloads), the statement resolves the mark against its own tables
(`DataBase.ResolveTextMarksAgainst`, run from every statement-by-name funnel): on a loaded table's column that is neither
text nor `char` the mark is dropped and each value converted to the column's stored form (`TryRuleStoredValue`), a
value that does not convert matching nothing (TASK-1022, the user's decision: measured, `Qty Equal "5"` and a Guid as
text failed on SQL Server with "Expression type int is invalid for COLLATE clause" and on PostgreSQL with "operator does
not exist: integer = text"; MySQL answered). The shared
`tests/Shared/StoreContract/RuleLeftoversContract.cs` and `StringEqualityLeftoversContract.cs` ask these shapes of
all four providers against C#.

A rule over a `[JsonField]` column SHALL raise `NotSupportedException` naming the column instead of matching: a
non-null value or `Between` bound (`DataBase.TryRuleStoredValue`, TASK-1094) and any string operator
(`DataBase.RuleColumnHoldsText`, TASK-1095), whatever the property's type — see *A [JsonField] column is never
compared by a filter*.

#### Scenario: A rule over a JSON column is refused

- **Given** an entity whose `Raw` property carries `[JsonField]`
- **When** a rule `Raw Equal "{}"`, `Raw In [...]`, `Raw Between …` or `Raw Contains "a"` is converted
- **Then** `NotSupportedException` naming `Raw` as a `[JsonField]` is thrown before any statement runs; a string
  operator is refused even though the property is a `string`, where a non-string column would match nothing

#### Scenario: Disabled rule matches nothing

- **Given** a `Rule` with `IsEnabled = false`
- **When** `ToConditions(rule)` is called
- **Then** a single always-false condition is returned and a read through it returns no rows; its `Field` is
  never checked or emitted, so a disabled rule carrying a SQL payload never reaches the statement

#### Scenario: A delete through a disabled rule deletes nothing

- **Given** the conditions converted from a disabled rule
- **When** they are passed to the connector's `Delete`
- **Then** no row is deleted and no `WholeTableWriteException` is raised — the clause is a non-empty
  always-false `WHERE`. (Before TASK-559 the empty list reached the whole-table guard, which refused it.)

#### Scenario: The SQL converter agrees with the in-memory engines

- **Given** any of: a disabled leaf, an empty group, an all-disabled OR group, a negated empty group,
  `A AND <empty>`, `A OR <empty>`, `NOT (A OR <empty>)`, `NOT ((A OR <empty>) AND B)`, `NOT (A AND <empty>)`,
  `NOT (A OR B)`, `A OR B`, `A OR (B AND C)`, `(A OR B) AND (B OR C)`
- **When** the converted conditions are run against SQLite and the same tree through `RuleSpecification`
- **Then** both select the same rows (`RuleConverterMatchNoneTests`)

### Requirement: Rule fields resolve against table metadata before reaching the WHERE clause

Every condition strategy interpolates `Condition.Name` directly into `CommandText`
(`EqualConditionStrategy` renders `$"{condition.Name}{op}{value}"`), so a rule's `Field` is an identifier
sink, not a value. `RuleConditionConverter` SHALL therefore refuse any `Field` it cannot account for,
before any statement is built.

Given an entity type — `ToConditions<T>(…)` or `ToConditions(Type, …)` — it SHALL resolve the `Field`
through `DataBase.ResolveRuleField`, matching a CLR property name first and then a mapped column name, and
SHALL emit the resolved, **table-qualified** select name. Without an entity type, the type-less overloads
SHALL require the `Field` to be a bare, optionally table-qualified SQL identifier
(`DataBase.ValidateRuleFieldIdentifier`) and SHALL emit it unchanged.

A `Field` that is blank, unresolvable, or not a bare identifier SHALL raise `ArgumentException` naming the
field (and, on the type-aware path, the entity type). A null `rule`/`ruleSet`/`entityType` SHALL raise
`ArgumentNullException` rather than dereferencing inside the converter.

The resolved **column** identifier SHALL NOT be quoted, for the same reason recorded for the ORDER BY sink:
this codebase emits column identifiers bare everywhere and quotes only table names, so quoting would break
a working filter on PostgreSQL, where an unquoted DDL identifier folds to lower case. The **table
qualifier** is likewise emitted bare, and that now resolves: the `FROM` clause aliases each table to its
own bare name (see *SQL table references in a SELECT carry a bare alias*), so a bare `Table.Column` folds
onto the alias on a case-folding provider. Until that alias existed the bare qualifier matched nothing on
PostgreSQL and the read returned an empty result — the rule path was correct to match the surrounding
convention rather than diverge in one sink, and the convention itself was what needed fixing.

Because a `[View]` type has no `[Table]`, its fields resolve only through the `ResolveFieldSelectName`
delegate; that delegate SHALL therefore be registered at module load, not merely as a side effect of the
first `LoadView`, so that resolution at the caller does not depend on what has already run in the process.

`DataBase.ScopeFieldResolver(resolver)` SHALL install a field resolver for the current async flow only
(an `AsyncLocal`), until the returned scope is disposed, which restores the previous one. A predicate's
column resolution (`ResolveColumnName`, the WHERE-side lookup) SHALL consult that scoped resolver BEFORE the
entity's table metadata and `ResolveFieldSelectName`, so a store that knows its own view resolves a filter on
it without registering anything process-wide (TASK-151, rule 36). Rule-field resolution
(`ResolveRuleField`) does not consult it.

#### Scenario: A view field resolves on the first call in a process

- **Given** a fresh process in which nothing has loaded a view
- **When** a rule over a `[View]` type is converted
- **Then** the field resolves, because a `[ModuleInitializer]` registered the view resolver at module load.
  Previously the delegate was registered only inside `LoadView`, so the first such call raised
  `ArgumentException` for a valid field and the identical call succeeded later — an order-dependent,
  first-call-only failure. The ORDER BY sink never had this: the connector invokes it after `LoadView`

#### Scenario: A scoped resolver answers first, and only for its own flow

- **Given** a `DataBase.ScopeFieldResolver(...)` scope opened by one caller
- **When** that caller's predicate is parsed, and a concurrent caller's predicate is parsed on another flow
- **Then** the first caller's columns come from its resolver whenever it answers non-null, falling back to
  table metadata otherwise; the other flow never sees it; and disposing the scope (once or twice) restores
  whatever resolver was in effect before it

#### Scenario: A remapped property filters on its mapped column

- **Given** an entity with `[NamedField("label_col")] string Label` and a rule with `Field = "Label"`
- **When** `ToConditions<T>(rule)` is called
- **Then** the condition's name is `TableName.label_col`, and the emitted clause is
  `TableName.label_col = @param` — previously the CLR name was emitted and the database answered
  *no such column: Label*, so a remapped property could not be filtered at all

#### Scenario: The mapped column name is also accepted

- **Given** a rule whose `Field` is the mapped column name (`"label_col"`) rather than the property name
- **When** `ToConditions<T>(rule)` is called
- **Then** it resolves to the same table-qualified name — a caller passing the column name directly worked
  before the guard existed and is drawn from the same metadata, so it is equally safe

#### Scenario: A field carrying SQL is refused before a statement is built

- **Given** a rule whose `Field` is `Rank OR 1=1 --`, `Rank; CREATE TABLE Pwned (x INTEGER); --`,
  `(SELECT count(*) FROM sqlite_master)` or `1=1 OR 1=1 --`
- **When** conditions are requested through either the type-aware or the type-less overload
- **Then** `ArgumentException` naming the field is raised and no statement is executed. Measured against
  SQLite before this held: the first returned every row for a filter matching none, the second **created
  the table**, the third evaluated the subquery as the left operand. The trailing ` = @param` the strategy
  appends is not a mitigation — `--` comments it out

#### Scenario: A field naming no column of the entity is refused

- **Given** a rule with `Field = "NoSuchProperty"` and a type-aware conversion
- **When** conditions are requested
- **Then** `ArgumentException` names both the field and the entity type, rather than letting the database
  answer with a column name it never heard of

#### Scenario: The guard reaches every rule in a tree

- **Given** a payload field on a rule nested inside an AND group, an OR group, or a `RuleSet`
- **When** conditions are requested
- **Then** the conversion raises rather than emitting it. `RuleSet` conversion is materialised rather than
  lazy so the refusal surfaces at the call, not later from inside the connector's statement builder

#### Scenario: NotIn becomes IN with IsNot

- **Given** a rule with `Operator = NotIn`, `IsNegated = false` and a collection value
- **When** `ConvertLeaf` runs
- **Then** the condition is `Type = In`, `IsNot = true`, and each element of the collection is bound as its own value, in the column's stored form, rather than the collection being wrapped in a single-element array

#### Scenario: Double negation cancels

- **Given** a rule with `Operator = NotEqual` and `IsNegated = true`
- **When** `ConvertLeaf` runs
- **Then** `IsNot` becomes `false` (`!IsNegated`), so the condition is a plain equality

#### Scenario: IsNull carries no values

- **Given** a rule with `Operator = IsNull`
- **When** `MapOperator` runs
- **Then** the values are `null`, matching `NullConditionStrategy` which binds nothing

#### Scenario: Empty group matches nothing

- **Given** a `RuleGroup` whose `Rules` collection is empty, or all of whose rules are disabled
- **When** it is converted at the root
- **Then** the always-false condition is returned; nested, it makes an enclosing AND match nothing and is
  dropped from an enclosing OR

#### Scenario: An OR rule group is an OR sub-condition

- **Given** a `RuleGroup` with `Logic = LogicOperator.Or` and two enabled leaf rules
- **When** it is converted
- **Then** it becomes `Condition.OrSubCondition`, whose `IsOr` is what `AppendSubConditionsTo` joins the children
  with, so it renders `(a OR b)`; at the root or as a member of a `RuleSet` it is wrapped in one AND term, so its
  `IsOr` never joins it to a sibling in the flat chain (it used to be `AndSubCondition` with `IsOr` set on the
  children, which the renderer ignores — the group rendered `(a AND b)`, `SH-M128`)

#### Scenario: A Between rule keeps both bounds

- **Given** a leaf rule with `Operator = ComparisonOperator.Between`, `Value = 15`, `UpperValue = 35`
- **When** `ConvertLeaf` runs
- **Then** it returns an AND sub-condition of `Field >= 15` and `Field <= 35`, and negated an OR
  sub-condition of `NOT Field >= 15` and `NOT Field <= 35`, each gaining its own `OR Field IS NULL` leg when the
  column can hold NULL (TASK-864). Before TASK-153 `MapOperator` returned a single `>=` with
  no upper bound, and `Between Age 15..35` returned the ages 20–60
- **And** a `Between` rule with a null bound matches nothing, and negated matches every row, as C#'s lifted
  ordering does; before TASK-882 it raised `ArgumentException` while both in-memory runners answered
  (`tests/Birko.Data.SQL.Tests/Task882RuleConditionTests.cs`)

#### Scenario: A null-valued equality rule is a null test

- **Given** a rule `Equal` (or `NotEqual`) with `Value = null`
- **When** `ConvertLeaf` runs
- **Then** the condition is `IsNull` (with `IsNot` for `NotEqual`, flipped again by the rule's negation),
  rendering `IS NULL` / `IS NOT NULL` — before TASK-153 both rendered `Field = NULL` and returned no rows

#### Scenario: An In rule over a string binds one value

- **Given** a rule `Name In "ABC"`
- **When** `MapOperator` runs
- **Then** the value set is `["ABC"]`, not `'A', 'B', 'C'` (which returned the row named `A`)

#### Scenario: A Like rule keeps its anchoring

- **Given** a rule `Like "FV2026%"`
- **When** `ConvertLeaf` runs
- **Then** the condition is a `StartsWith` on `FV2026` with `Comparison = OrdinalIgnoreCase`, so `XFV2026` is
  not matched and `fv2026-1` is; before TASK-153 the pattern was wrapped again as `%FV2026%%`
- **And** `Like "a%%"` is a prefix search for `a` and `Like "abc"` a `TextEqual`; before TASK-882 the SQL rule
  parsed the pattern itself and `a%%` searched for the literal prefix `a%`

#### Scenario: A Like pattern with an interior wildcard is a pattern match

- **Given** a rule `Like "a%b"` (or `"%a%b%"`)
- **When** conditions are requested through either the type-aware or the type-less overload
- **Then** one `ConditionType.Pattern` condition with `Comparison = OrdinalIgnoreCase` and the pattern as its value is
  returned, which every SQL provider answers as C# (TASK-915, measured on all four with newlines, `ı` / `I` and an
  overlapping `ab%ba`). TASK-882 refused it; before that the SQL rule compared the literal text `a%b`

#### Scenario: A rule's string operator ignores case ordinally

- **Given** a rule `Contains`, `NotContains`, `StartsWith` or `EndsWith` with the value `"Ab"` on a string column
- **When** it is converted, with or without an entity type
- **Then** the leaf carries `Comparison = OrdinalIgnoreCase` and renders through the provider's exact form, not
  the collation's `LIKE`
- **And** the same operator on a column whose property is not a string matches nothing, negated or not
  (`tests/Birko.Data.SQL.Tests/Task882RuleConditionTests.cs`)

#### Scenario: A rule's string equality is exact

- **Given** a rule `Equal "abc"` on a string column, over rows `abc`, `ABC` and `abc `
- **When** it is converted and read
- **Then** the leaf is marked `StringComparison.Ordinal` and only `abc` is returned, on every provider. Before
  TASK-895 it rendered a plain `=`, so on MySQL 30 and on SQL Server 36 of 42 string rule cases read other rows
  than the compiled rule; SQLite and PostgreSQL were already exact
- **And** an `Equal` on a number or Guid column is not marked
  (`tests/Birko.Data.SQL.Tests/Task895StringEqualityLeftoversTests.cs`)

#### Scenario: A negated comparison keeps the NULL rows C# keeps

- **Given** a nullable `int? Score` and a rule `Score NotEqual 5`
- **When** it is converted
- **Then** the leaf gains `OR Score IS NULL`, so the NULL rows are returned as C# returns them; a rule C# answers
  false on NULL (`Equal 5`) keeps its SQL, and a column that cannot hold NULL renders unchanged. Before
  TASK-864, 53 of 117 reads of 39 rule shapes differed from the compiled rule, identically on all four providers
  (`tests/Birko.Data.SQL.Tests/Task864RuleNullConditionTests.cs`, `tests/Shared/StoreContract/RuleNullContract.cs`)

#### Scenario: A null in an In list is the column's NULL test

- **Given** a rule `Score In [null, 5]`, and a rule `Score NotIn [null, 5]`
- **When** they are converted
- **Then** the first binds `IN (5)` and matches the NULL row too; the second binds `NOT IN (5)` and leaves the NULL
  row out, as C# does. Before TASK-864 the first missed the NULL row and the second bound NULL into `NOT IN` and
  returned nothing
- **And** a list holding only `null` is the column's `IS NULL` (`IS NOT NULL` for `NotIn`)

#### Scenario: A negated ordering against null means every row

- **Given** a rule `Score GreaterThan null` with `IsNegated = true`, or inside a negated AND group with
  `Amount GreaterThan 3`
- **When** it is converted
- **Then** the conversion is always true, so a read returns every row and a destructive statement refuses it as a
  whole-table write; not negated it is the always-false empty `IN`

#### Scenario: A rule value is bound in the column's stored form

- **Given** an enum column and a rule `State Equal "active"` (or `Equal 1`), a Guid column and a rule with the Guid
  as text, and a date column and a rule with `"2026-01-02"`
- **When** they are converted with an entity type
- **Then** they bind the enum's stored number, the `Guid` and the `DateTime`; before TASK-882 the raw value was
  bound: on SQLite `State Equal "Active"` matched nothing and a Guid as text missed its row, PostgreSQL refused the
  statement, and MySQL compared `'Active'` as 0 and matched the first member's rows
- **And** `State Equal "Bogus"` or a non-Guid text matches nothing under any negation, and the type-less overload
  binds `"Active"` as given (`tests/Birko.Data.SQL.Tests/Task882RuleConditionTests.cs`)

#### Scenario: Negated group is pushed down to its leaves

- **Given** an AND `RuleGroup` with `IsNegated = true` and two enabled children
- **When** it is converted
- **Then** an OR sub-condition of the two leaves with each leaf's `IsNot` inverted is returned —
  `NOT a OR NOT b` — rather than a `NOT` wrapper, so a match-nothing member stays match-nothing

### Requirement: ElasticSearch filter translation guard

`ElasticSearch.ParseFilterQuery` SHALL return `null` for a `null` filter (meaning "read everything on
purpose"), SHALL throw `NotSupportedException` when a filter was supplied but `ParseExpression`
returned `null` or threw, and SHALL pass an explicit `MatchNoneQuery` through untouched.
`ParseRequiredFilterQuery` SHALL additionally throw `ArgumentNullException` for a `null` filter. Every
read/count/aggregate site in `ElasticSearchStore` and `AsyncElasticSearchStore` SHALL use
`ParseFilterQuery`, and the four destructive by-query paths (`Delete(filter)`, `Update(filter, updates)`
and their async counterparts) SHALL use `ParseRequiredFilterQuery`. Both, and `ParseExpression`, take an
optional `maxTermsCount`, the index's terms limit (§ *ElasticSearch collection membership*), and every store site
passes its index's declared limit (TASK-851). A `maxTermsCount` below 1 SHALL throw `ArgumentOutOfRangeException`
before translation, not wrapped as an untranslatable filter.

#### Scenario: A terms limit below one is refused as itself

- **Given** `ParseFilterQuery(filter, 0)` or `ParseExpression(filter, maxTermsCount: -1)`
- **When** the limit is resolved
- **Then** `ArgumentOutOfRangeException` is thrown, not `NotSupportedException`
  (`tests/Birko.Data.ElasticSearch.Tests/Task851PerIndexTermsLimitTests.cs`)

#### Scenario: Untranslatable filter throws instead of matching all documents

- **Given** a supplied filter whose top-level translation yields `null`
- **When** `ParseFilterQuery` inspects the result
- **Then** a `NotSupportedException` is thrown, naming the filter and suggesting a simpler shape — rather than leaving `Query = null`, which ElasticSearch reads as match-all

#### Scenario: Translator exception is wrapped

- **Given** a filter whose translation throws (for example a `NotSupportedException` from `ScriptValue`)
- **When** `ParseFilterQuery` catches it
- **Then** a `NotSupportedException` with the original as `InnerException` is thrown

#### Scenario: Cancellation during translation is not wrapped

- **Given** a filter whose closure value throws `OperationCanceledException` while it is evaluated
- **When** `ParseFilterQuery` translates it
- **Then** the `OperationCanceledException` propagates as itself; only a translation failure becomes `NotSupportedException`
  (TASK-189, SH-L143). `OutOfMemoryException` likewise propagates

#### Scenario: Null filter on a destructive path is refused

- **Given** `null` passed to `ParseRequiredFilterQuery`
- **When** the guard runs
- **Then** an `ArgumentNullException` is thrown, because a missing filter on `_delete_by_query` would target every document

#### Scenario: Matches-nothing is a valid translation, not an error

- **Given** a filter whose only clause is an empty-collection `Contains`
- **When** `ParseContains` returns `MatchNoneQuery`
- **Then** `ParseFilterQuery` returns it unchanged and no exception is raised

#### Scenario: Null filter on a read path omits the query

- **Given** `ReadCore(filter: null)`
- **When** `ParseFilterQuery` returns `null` and `ReadStream(QueryContainer?, …)` receives it
- **Then** `request.Query` is left unset and the search returns everything

### Requirement: An ElasticSearch store that cannot answer refuses rather than answering empty

`ElasticSearchStore.SetSettings` and `AsyncElasticSearchStore.SetSettings` SHALL throw `ArgumentException`
for settings that are not ElasticSearch settings, rather than ignoring them and leaving the store with no
client. Every read, count, aggregate, search, highlight and filter-based write that needs the client SHALL
call `RequireConnector()`, which throws `InvalidOperationException` when there is none, instead of
answering an empty result or returning as if the write had run (SH-M146, TASK-153). `DetectMappingDrift`
still reports "unsupported" without a client. The filter-based `Delete` / `Update` SHALL inspect the
by-query response: a version conflict SHALL throw `StoreConcurrencyException`, and any other failure or a
timeout `StoreException` (TASK-502).

#### Scenario: Foreign settings are refused

- **Given** an ElasticSearch store and an `ISettings` of another kind
- **When** `SetSettings` is called
- **Then** `ArgumentException` naming the settings type is thrown. Before TASK-153 the call succeeded, and
  every write then reported success while writing nothing and every read answered empty — a misconfigured
  store indistinguishable from an empty index

#### Scenario: A filtered delete with no client throws

- **Given** a store whose client was never set
- **When** `Delete(filter)` or a read is issued
- **Then** `InvalidOperationException` is thrown; previously `if (Connector == null) return;` reported success

### Requirement: ElasticSearch predicate-position handling

`ParsePredicate` SHALL be used for a lambda body and for the operands of `&&`, `||`, `&`, `|` and `!`,
and SHALL unwrap `Convert`, translate any parameter-free `bool` expression to `MatchAllQuery` /
`MatchNoneQuery`, and translate a bare `bool` member of the parameter to `TermQuery { Field, Value = true }`.
`ParseBinary` SHALL treat bitwise `&`/`|` on `bool` as logical AND/OR.

#### Scenario: Constant true predicate

- **Given** `x => true`
- **When** `ParsePredicate` evaluates the parameter-free bool
- **Then** a `MatchAllQuery` is returned

#### Scenario: Constant false predicate

- **Given** `x => false`, or a closure bool that evaluates to false
- **When** `ParsePredicate` runs
- **Then** a `MatchNoneQuery` is returned

#### Scenario: Bare boolean member

- **Given** `x => x.IsActive`
- **When** `ParsePredicate` recognises a direct `bool` member of the parameter
- **Then** a `TermQuery` on the camelCase field `isActive` with `Value = true` is returned

#### Scenario: Bitwise operators on booleans are logical

- **Given** `x => x.A & x.B`
- **When** `ParseBinary` matches `ExpressionType.And when binary.Type == typeof(bool)`
- **Then** a `BoolQuery` with both clauses in `Must` is produced

#### Scenario: AND produces Must, OR produces Should

- **Given** `x => x.A == 1 || x.B == 2`
- **When** `CombineBool(isOr: true)` runs
- **Then** a `BoolQuery` with both clauses in `Should` is returned

### Requirement: An ElasticSearch ordering comparison never emits a range it could not bound

`ParseComparison` SHALL first refuse an ordering of a widened `char` with `CharComparison.RefuseOrdering` (TASK-1025:
the widened number was the range bound over a text field), then route `>`, `>=`, `<`, `<=` through
`BuildRangeComparison`, which selects the query type from the **value** rather than forcing every value through
`double`:

- a `DateTime` (and a `DateTimeOffset`, normalised to its `UtcDateTime`) SHALL become a `DateRangeQuery`;
- a value `Convert.ToDouble` accepts SHALL become a `NumericRangeQuery`, unchanged;
- anything else SHALL return `null`, which `ParseFilterQuery` turns into a `NotSupportedException`.

It SHALL NOT emit a `NumericRangeQuery` whose bound is `null`. Such a query is an **unconstrained range**:
it matches every document that has the field.

A refusal alone would have been the wrong fix — it would make every `DateTime` comparison untranslatable,
and a date range is the most common filter this store serves. NEST offers the mechanism, so the defect is
removed and the capability gained rather than lost.

#### Scenario: A DateTime comparison is a bounded date range

- **Given** `x => x.Date > cutoff`
- **Then** the query is a `DateRangeQuery` carrying the bound. Before this it was
  `NumericRangeQuery(gt=NULL, gte=NULL, lt=NULL, lte=NULL)` — every bound null — and it survived both
  `ParseFilterQuery` and `ParseRequiredFilterQuery` untouched, so `DeleteByQuery(x => x.Date < cutoff)`
  targeted the whole index

#### Scenario: All four ordering operators carry their bound

- **Given** each of `>`, `>=`, `<`, `<=` against a `DateTime`
- **Then** each emits the corresponding bound — the defect was one `switch`, so a fix repairing three arms
  would leave an unconstrained range reachable through the fourth

#### Scenario: A numeric comparison is unchanged

- **Given** `x => x.Count > 5`
- **Then** the query is still a `NumericRangeQuery` with `GreaterThan = 5`

#### Scenario: A value with no expressible range is refused

- **Given** a `TimeSpan` member compared with `>`, for which `Convert.ToDouble` throws
- **Then** the translation returns `null` and the by-query paths throw. Before this it emitted an
  unconstrained numeric range

#### Scenario: No lexical range arm, deliberately

- **Given** a `string` value
- **Then** there is no `TermRangeQuery` arm, because `string` declares no ordering operators and such a
  comparison cannot be written in C# at all — an arm for it would be unreachable code advertising a
  capability nobody can call

### Requirement: ElasticSearch comparison translation

`ParseComparison` SHALL derive the field from whichever operand yielded an `ITermQuery` with a
non-null `Field` and the value from whichever yielded a non-null `Value`, and SHALL route
`>`/`>=`/`<`/`<=` through `BuildRangeComparison` (§ *An ElasticSearch ordering comparison never emits a range
it could not bound*), emit `TermQuery` for `==`, and a `BoolQuery.MustNot` wrapping a
`TermQuery` for `!=`. When the field is known and the value is null it SHALL emit
`BoolQuery.MustNot(ExistsQuery)` for `==` and `ExistsQuery` for `!=`, and `null` for any other
operator — which a lifted ordering against a null constant no longer reaches from a lambda, because `ParseLambda`
has folded it to `false` first (TASK-867) — but only when the non-field operand refers to no parameter (a `null` literal, or a closure or
expression evaluating to null). An operand that still refers to the parameter did not translate, and SHALL
yield `null` (TASK-644). It SHALL return `null` when either field or value is unavailable, and when BOTH operands yield a
field (`x.A == x.B`), since a term or range query compares a field with a value (SH-M126). When the field
comes from the right operand and the left yielded none, it SHALL mirror an ordering operator (`>` ↔ `<`,
`>=` ↔ `<=`) before building the query (SH-M124, TASK-153).

#### Scenario: Numeric greater-than becomes a range query

- **Given** `x => x.Age > 18`
- **When** the comparison is translated
- **Then** a `NumericRangeQuery { Field = "age", GreaterThan = 18 }` is produced

#### Scenario: Null equality becomes a negated exists

- **Given** `x => x.DeletedAt == null`
- **When** the field is resolved and the value is null
- **Then** a `BoolQuery` with `MustNot = [ExistsQuery { Field = "deletedAt" }]` is returned

#### Scenario: Null inequality becomes exists

- **Given** `x => x.DeletedAt != null`
- **When** the comparison is translated
- **Then** an `ExistsQuery` on `deletedAt` is returned

#### Scenario: Ordering comparison against null matches nothing

- **Given** `x => x.Age > (int?)null`
- **When** `ParseLambda` runs `NullOrderingFold.Fold` over the normalized body
- **Then** the body is the constant `false` and `ParseFilterQuery` returns a `MatchNoneQuery`, as C# matches no
  document; `x => !((int?)null <= x.Age)` is a `MatchAllQuery`, and inside `||` / `&&` the comparison drops out as C# has
  it (`tests/Birko.Data.ElasticSearch.Tests/Task867NullOrderingTranslationTests.cs`). Before TASK-867 the null-value
  branch returned `null`, which `ParseFilterQuery` converted into a `NotSupportedException`

#### Scenario: Constant on the left mirrors the operator

- **Given** `x => 18 > x.Age`
- **When** `ParseComparison` takes `field` from the right operand and `value` from the left, and mirrors `>` to `<`
- **Then** a `NumericRangeQuery { Field = "age", LessThan = 18 }` is produced, meaning `Age < 18` as in C#. Before TASK-153 the operator was not mirrored and the query meant `Age > 18`

#### Scenario: Two fields are refused rather than read as a null test

- **Given** `x => x.A == x.B`
- **When** both operands translate to a field
- **Then** `null` is returned and `ParseFilterQuery` throws. Before TASK-153 the missing value made it the
  null comparison, `MustNot(exists a)` — an unrelated set of documents

#### Scenario: An untranslatable operand beside a field is refused, not read as a null test

- **Given** `x => x.Text == x.Text.Trim()`, `x => x.Owner.Name == x.Text` or the mirrored forms, where one
  operand translates to a field and the other to `null` (a nested member, an unknown parameter-bound call)
- **When** `ParseComparison` reaches the null-comparison branch
- **Then** the non-field operand still refers to the parameter, so `null` is returned and `ParseFilterQuery`
  throws `NotSupportedException`; a `null` literal or a closure holding null on either side is still the
  existence test. Measured before TASK-644: each such comparison ran as `MustNot(exists text)` (or `exists` for
  `!=`), an unrelated set of documents, which also bypassed the nested-member refusal (SH-M142)

### Requirement: ElasticSearch field naming

`StoredFieldName` SHALL be the one producer of a member's field name: the `Name` its NEST mapping
attribute (`ElasticsearchPropertyAttributeBase`, else `PropertyNameAttribute`) declares, prefixed with
`{prefix}.` when a field prefix is in effect, and otherwise `FormatFieldName`, which SHALL lower-case the
first character of the property name and leave the rest unchanged, SHALL return `null` for a null/empty
name, and SHALL prefix the result with `{prefix}.` when a field prefix is in effect. An EXACT match (a term,
wildcard, prefix, doc-value script or sort) SHALL target `ExactFieldName`: for a `string` member with no
mapping attribute — dynamically mapped as `text` with a `keyword` sub-field — the stored name plus
`.keyword`; for a `[Keyword]` member the stored name itself, which has no sub-field; and for a string with
any other mapping (`[Text]`) a `NotSupportedException`, since it has no exact form (TASK-613). `ParseMember`
and `TryScriptFieldName` SHALL use `ExactFieldName`; a bare `bool` member and `HasValue` SHALL use
`StoredFieldName`. `ElasticSearch.Sorts(orderBy)` SHALL be the one producer of every store's sort clauses,
resolving each key through `ResolveMember` — a member name, then a stored field name, then a unique
case-insensitive member name, the one lookup the store aggregates also use (TASK-878) — naming the field through
`ExactFieldName`, and throwing `ArgumentException` for a key that resolves to no member (TASK-615). `IsDirectMemberOfParameter` SHALL accept a member accessed off the parameter, off a
`TypeAs`, or off a `Convert` of the parameter.

#### Scenario: camelCase conversion

- **Given** the property `OrderNumber`
- **When** `FormatFieldName` runs with no prefix
- **Then** the field name is `orderNumber`

#### Scenario: String field gets the keyword sub-field

- **Given** `x => x.Name == "abc"`
- **When** `ParseMember` resolves the `string` member
- **Then** the term query field is `name.keyword`

#### Scenario: A keyword-mapped string is matched on its own field

- **Given** `[Keyword] string Code` and `x => x.Code == "A1"`
- **Then** the term query field is `code`, with no `.keyword` suffix. Before TASK-613 every string was
  suffixed, the field did not exist, and ElasticSearch answered zero hits rather than an error — every
  lookup by such a member came back empty

#### Scenario: A declared field name is honoured

- **Given** a member mapped with `[Keyword(Name = "scope")]` or `[PropertyName("scope")]`
- **Then** the query names `scope`, not the camelCase of the CLR name

#### Scenario: An exact match on a text-mapped string is refused

- **Given** `[Text] string Body` and `x => x.Body == "a"`
- **Then** `NotSupportedException` is raised (and `ParseFilterQuery` rethrows it wrapped), naming the member
  and advising `[Keyword]`

#### Scenario: Sorting names the stored field

- **Given** `OrderBy<T>` on `UpdatedAt` and on a string member `Name`
- **When** a store builds its search request
- **Then** the sorts are on `updatedAt` and `name.keyword`. Before TASK-615 the CLR name was sent verbatim,
  and every `orderBy` was a 400 "No mapping found for [UpdatedAt]"; an unknown key now throws
  `ArgumentException` before any request

#### Scenario: Nested prefix from Any

- **Given** `x => x.Lines.Any(l => l.Sku == "A")`
- **When** `ParseAny` recurses with the outer field name as the prefix
- **Then** the inner field is `lines.sku.keyword` and the whole thing is wrapped in a `NestedQuery` with `Path = lines`

#### Scenario: Interface property through a Convert

- **Given** a member accessed as `((ITenanted)x).TenantGuid`, which the compiler emits as `Convert(param)` then member access
- **When** `IsDirectMemberOfParameter` runs
- **Then** it returns true and the field resolves normally

### Requirement: ElasticSearch substring matching uses a query type with no grammar

`ParseContains` SHALL translate `String.Contains(v)` to a `WildcardQuery` whose value is
`"*" + EscapeWildcardValue(v) + "*"`, and SHALL NOT build a `QueryStringQuery` from the caller's value.
`ParseEndsWith` SHALL escape on the same terms. `EscapeWildcardValue` is the single producer and escapes
`\`, `*` and `?` — the whole grammar of a wildcard value.

A `QueryStringQuery` parses its value as a Lucene **query expression**, so the caller's search term was
interpolated into a grammar: `secretField:*` addressed a field the predicate never mentioned, `* OR
Count:5` was read as a boolean query, and `unbalanced(` became a parse failure rather than a no-match.
The containment is a query type with no grammar rather than an escape of `query_string`'s much larger
metacharacter set — which also makes `Contains` mean what it is documented to mean, a substring match
mirroring SQL `LIKE '%x%'`, which `query_string` over a keyword field never did.

`ParseStartsWith` needs no escaping: a `PrefixQuery` takes a literal prefix and has no pattern syntax.

#### Scenario: A metacharacter payload stays literal

- **Given** `x => x.Text.Contains("secretField:*")`
- **Then** the query is a `WildcardQuery` with value `*secretField:\**` — the `*` is escaped and the colon
  is literal, because this query type never parses one. Before this it was
  `QueryStringQuery { Query = "secretField:*" }`

#### Scenario: Only the wildcard metacharacters are escaped

- **Given** the payloads `* OR Count:5`, `a AND b`, `unbalanced(`, `who?` and `back\slash`
- **Then** `*`, `?` and `\` are escaped and everything else — the colon, `AND`/`OR`, the parenthesis — is
  left literal, which is what makes the containment total rather than a blacklist

#### Scenario: EndsWith is escaped on the same terms

- **Given** `x => x.Text.EndsWith("a*b")`
- **Then** the wildcard value is `*a\*b`. Before this the `*` inside the caller's value was a
  metacharacter, so the query matched more than it named — narrower than the `Contains` defect (wildcards
  only, no field access) and the same one-line containment

#### Scenario: StartsWith is unchanged

- **Given** `x => x.Text.StartsWith("a*b")`
- **Then** the query is a `PrefixQuery` with the literal value `a*b` — adding escaping there would corrupt
  a legitimate prefix

### Requirement: ElasticSearch string and collection methods

`ParseMethodCall` SHALL translate `IsNullOrEmpty` to a `BoolQuery` whose `Should` holds
`MustNot(ExistsQuery)` and a verbatim `TermQuery` on `""`, with `MinimumShouldMatch = 1` — missing, or exactly
empty (SH-M141; `IsVerbatim` because NEST otherwise drops a term on `""` as conditionless),
`StartsWith` to `PrefixQuery`, `EndsWith` to `WildcardQuery` with value `"*" + EscapeWildcardValue(value)`,
`String.Contains` to `WildcardQuery` with value `"*" + EscapeWildcardValue(value) + "*"` on the field
(§ *ElasticSearch substring matching uses a query type with no grammar*), `MultiMatch` to `MultiMatchQuery`, `Any` to
`NestedQuery` — over `MatchAllQuery` when it has no predicate argument (SH-M143) — `Property(name)` to a field-only `TermQuery`, and `ToLower`/`ToLowerInvariant`/
`ToUpper`/`ToUpperInvariant` transparently to the wrapped expression. Any other method SHALL be
evaluated as a constant, yielding a value-only `TermQuery` or `null`.

#### Scenario: EndsWith uses a leading wildcard

- **Given** `x => x.Name.EndsWith("son")`
- **When** the call is translated
- **Then** a `WildcardQuery { Field = "name.keyword", Value = "*son" }` is produced

#### Scenario: IsNullOrEmpty matches an indexed empty string

- **Given** documents whose `Name` is missing, `""` and `"a"`, and `x => string.IsNullOrEmpty(x.Name)`
- **Then** the first two are returned. Before TASK-153 the query was `MustNot(wildcard "*")`, and because
  `*` matches zero characters the indexed `""` was excluded — the translation meant "missing"

#### Scenario: A parameterless Any is "has any nested document"

- **Given** `x => x.Lines.Any()`
- **Then** the query is `NestedQuery { Path = lines, Query = MatchAllQuery }`. Before TASK-153 the single
  argument served as both collection and predicate, giving a nested term query with no value

#### Scenario: Case normalisation is transparent

- **Given** `x => x.Name.ToLower() == "abc"`
- **When** `ParseMethodCall` sees `ToLower`
- **Then** it returns the translation of `call.Object`, so case-sensitivity is delegated to the field's analyzer

#### Scenario: Missing operand makes the method untranslatable

- **Given** `StartsWith` whose object does not resolve to a field, or whose argument has no value
- **When** `ParseStartsWith` runs
- **Then** `null` is returned

#### Scenario: An unknown parameter-bound method call is untranslatable

- **Given** `x => x.Name.Substring(2) == "ab"`
- **When** `ParseConstantCall` calls `EvaluateExpression`, which returns `null` for a parameter-bound expression
- **Then** `null` is returned and the surrounding comparison cannot resolve a value

### Requirement: ElasticSearch collection membership

`ParseContains` on a non-string `Contains` SHALL pick the parameter-bearing operand as the field and
the parameter-free operand as the value(s), handling both the instance form `collection.Contains(x.F)`
and the static form `Enumerable.Contains(source, item)`; SHALL return `null` when both or neither
operand references the parameter; SHALL emit `TermsQuery` for a non-empty collection value, a single
`TermQuery` for a scalar value, and `MatchNoneQuery` for BOTH a null value and an empty (or all-null)
collection. A non-null collection longer than the translation's terms limit SHALL
instead be one `BoolQuery { Should = [...], MinimumShouldMatch = 1 }` of `TermsQuery` parts on the same field, each
of at most that limit, keeping every term in order, in the same request, so it composes under `||` and `!`
like a single terms query (`TermsWithin`, TASK-835; measured before: 65,537 ids gave HTTP 400). The limit SHALL be
the `maxTermsCount` the translation was given — a store gives `IndexSettings.MaxTermsCount` of the index settings
entry for its type, declared rather than read from the index — and otherwise `ElasticSearch.MaxTermsCount` (a
process-wide default, `65_536`, Elasticsearch's `index.max_terms_count`; setting it below 1 throws
`ArgumentOutOfRangeException`). The limit SHALL be passed down the recursion, never written to shared state per
call (TASK-851).

#### Scenario: IN pattern

- **Given** `x => ids.Contains(x.Guid)` with three ids
- **When** the call is translated
- **Then** a `TermsQuery { Field = "guid", Terms = [3 ids] }` is produced

#### Scenario: A list past the terms limit is a should of terms queries

- **Given** `x => ids.Contains(x.Guid!.Value)` with 65,537 ids (or 131,072; 131,073)
- **When** the filter is translated with the default `MaxTermsCount`
- **Then** a `BoolQuery` with only `Should` clauses and `MinimumShouldMatch = 1` is produced, holding 2 (2; 3)
  `TermsQuery` parts on one field, each within the limit, whose terms concatenated equal `ids`; exactly 65,536 ids
  stay one `TermsQuery`

#### Scenario: Each store splits at its own index's limit

- **Given** a sync store whose `IndexSettings.MaxTermsCount` is 3 and an async store whose is 7, each counting
  `x => ids.Contains(x.Guid!.Value)` over 20 ids, 50 times in parallel
- **When** the request bodies are recorded
- **Then** every sync body holds terms parts of 3, 3, 3, 3, 3, 3 and 2 and every async body 7, 7 and 6; a store with
  no declaration splits 65,537 ids into 65,536 and 1; live, indexes created with `index.max_terms_count` 5 and 8 each
  answer at their own limit, and a store on the small index that does not declare it is refused by the server
  (`tests/Birko.Data.ElasticSearch.Tests/Task851PerIndexTermsLimitTests.cs`)

#### Scenario: The split keeps every term and the order

- **Given** ten terms and a limit of 3
- **When** `TermsWithin` runs
- **Then** the parts hold 3, 3, 3 and 1 terms in the original order; with a limit of 10 a single `TermsQuery` is
  returned

#### Scenario: A negated long list is must-not of the should

- **Given** `x => !ids.Contains(x.Guid!.Value)` with more ids than the limit
- **When** the filter is translated
- **Then** the outer `BoolQuery` has a single `MustNot` clause holding the should of terms queries, and live it
  returns exactly the stored documents not in `ids`; `ids.Contains(...) || x.Name == "d1"` counts the matches plus one

#### Scenario: Empty collection matches nothing and survives clause combination

- **Given** `x => ids.Contains(x.Guid) && x.Status == active` with an EMPTY `ids`
- **When** `ParseContains` returns `MatchNoneQuery`
- **Then** `CombineBool` keeps it as a `Must` clause, so the query matches nothing — it does not collapse to `x.Status == active`

#### Scenario: Null collection matches nothing

- **Given** `x => ids.Contains(x.Guid)` where `ids` is `null`
- **When** `EvaluateExpression` yields `null`
- **Then** a `MatchNoneQuery` is returned

#### Scenario: Negated empty membership matches everything

- **Given** `x => !ids.Contains(x.Guid)` with an empty `ids`
- **When** `ParseNot` wraps the `MatchNoneQuery` in `MustNot`
- **Then** the query is "must not match nothing", i.e. every document — the correct reading of an empty `NOT IN`

#### Scenario: Array membership with a scalar argument

- **Given** `x => x.Tags.Contains("red")`
- **When** the field is the parameter-bearing operand and the value is the scalar `"red"`
- **Then** a `TermQuery { Field = "tags.keyword", Value = "red" }` is produced

#### Scenario: Both operands parameter-bound is untranslatable

- **Given** `x => x.TagsA.Contains(x.TagB)`
- **When** neither branch of the field/value split matches
- **Then** `null` is returned

### Requirement: ElasticSearch nullable and negation handling

`ParseMember` SHALL translate `Nullable<T>.HasValue` on a direct member of the parameter into an
`ExistsQuery`, SHALL translate `Nullable<T>.Value` on a direct member of the parameter as that member's
field — a field-only `TermQuery` named by `ExactFieldName` of the underlying member, the same field the
member itself yields (TASK-703), except that in predicate position `ParsePredicate` SHALL read a bare
`x.Flag.Value` on a `bool?` direct member as `Flag == true`, a `TermQuery { Value = true }` on its
`StoredFieldName`, exactly as it reads a bare `bool` member (TASK-704) — SHALL evaluate a parameter-free member as a value-only `TermQuery` (or `null` when the
value is null), and SHALL return `null` for a parameter-bound member that is not a direct member of the
parameter (`x.Sub.Prop`), rather than recursing to the parent member (SH-M142, TASK-153).
`ParseUnary` SHALL make `Convert` transparent, wrap `Not` in `BoolQuery.MustNot`, and return `null` for
every other unary node type.

#### Scenario: HasValue becomes exists

- **Given** `x => x.ClosedAt.HasValue`
- **When** `ParseMember` matches the `HasValue` branch
- **Then** an `ExistsQuery { Field = "closedAt" }` is returned

#### Scenario: A list Contains of a nullable member's Value is a terms query on that member (TASK-703)

- **Given** `x => x.Guid != null && guids.Contains(x.Guid.Value)` — the shape `ModelsByGuid` and the localized
  filters on a translated field render
- **When** `ParseFilterQuery` translates it
- **Then** the result holds an `ExistsQuery` and a `TermsQuery`, both on `guid`, the terms being the listed guids —
  the same field `guids.Contains(x.Guid)` names. Before TASK-703 `x.Guid.Value` was refused as a non-direct
  member, so every filter on a translated field threw `NotSupportedException` on ElasticSearch

#### Scenario: An equality on a nullable member's Value is a term on that member

- **Given** `x => x.Guid!.Value == guid`
- **When** `ParseComparison` translates it
- **Then** a `TermQuery { Field = "guid", Value = guid }` is produced

#### Scenario: A bare nullable bool Value is a term on true, never a valueless term (TASK-704)

- **Given** `bool? Flag` and `x => x.Flag.Value`, `x => !x.Flag.Value`, or `x => x.Flag.Value && x.Status == active`
- **When** `ParsePredicate` meets `x.Flag.Value` in predicate position
- **Then** it yields `TermQuery { Field = "flag", Value = true }` (wrapped in `MustNot` when negated, kept as a
  `Must` clause inside `&&`). Between TASK-703 and TASK-704 it reached `ParseMember`'s nullable-`Value` branch and
  produced a term with no value, which NEST drops as conditionless, so the clause vanished and widened the query

#### Scenario: Value on a nested nullable member stays refused

- **Given** `x => x.Sub.ClosedAt.Value == instant`, where `x.Sub.ClosedAt` is not a direct member of the parameter
- **When** `ParseMember` checks the `Value` branch
- **Then** the branch does not match, the member falls through to the nested-member refusal, `null` is returned,
  and `ParseFilterQuery` throws

#### Scenario: A nested member is refused rather than read as its parent

- **Given** `x => x.Sub.Count == 1`
- **When** `ParseMember` finds `x.Sub.Count` is not a direct member of the parameter
- **Then** `null` is returned and `ParseFilterQuery` throws. Before TASK-153 it recursed to `x.Sub` and the
  comparison ran as `sub == 1`

#### Scenario: Negation wraps in MustNot

- **Given** `x => !x.IsActive`
- **When** `ParseNot` translates the operand via `ParsePredicate`
- **Then** a `BoolQuery { MustNot = [TermQuery isActive = true] }` is returned

#### Scenario: Negation of an untranslatable operand yields null

- **Given** `x => !(something untranslatable)`
- **When** `ParseNot` finds `operandQuery == null`
- **Then** `null` is returned and the guard turns it into a `NotSupportedException` if it reaches the top level

#### Scenario: Unsupported unary node type

- **Given** a `TypeAs`, `Negate` or `ArrayLength` unary node in predicate position
- **When** `ParseUnary` falls through its switch
- **Then** `null` is returned

### Requirement: ElasticSearch Painless script comparisons

When either operand of a comparison (after unwrapping `Convert`) is arithmetic, a `Coalesce` or a
`ConditionalExpression`, `BuildScriptComparison` SHALL emit a `ScriptQuery` whose Painless body is
`(left op right)`, SHALL prefix an existence guard `(doc['f'].size() > 0 && …) ? body : false` for every
field referenced OUTSIDE a coalesce, and SHALL throw `NotSupportedException` for an operator or operand
it cannot script. A field on the left of `??` SHALL be scripted as
`(doc['f'].size() == 0 ? fallback : doc['f'].value)` and SHALL NOT be added to the existence guard.

#### Scenario: Column arithmetic becomes a guarded script

- **Given** `x => x.A + x.B > 5`
- **When** `BuildScriptComparison` collects `a` and `b` as required fields
- **Then** the script is `(doc['a'].size() > 0 && doc['b'].size() > 0) ? ((doc['a'].value + doc['b'].value) > 5) : false`, so a missing field excludes the document exactly as C# null-propagation would

#### Scenario: Coalesce handles its own absence

- **Given** `x => (x.Score ?? 0) > 5`
- **When** the coalesce branch scripts the left field
- **Then** the emitted value is `(doc['score'].size() == 0 ? 0 : doc['score'].value)` and `score` is NOT added to the guard set

#### Scenario: Value ternary becomes a Painless ternary

- **Given** `x => (x.Vip ? x.Premium : x.Score) > 100`
- **When** `ScriptValue` handles the `ConditionalExpression`
- **Then** the body is `((doc['vip'].value ? doc['premium'].value : doc['score'].value) > 100)` with the boolean test rendered by `ScriptBool`, guarded on the existence of `vip`, `premium` and `score`

#### Scenario: Null check inside a script

- **Given** the ternary test `x.DeletedAt == null`
- **When** `ScriptBool` matches the null-constant branch
- **Then** it emits `(doc['deletedAt'].size() == 0)`

#### Scenario: Coalesce of something other than a field fails loud

- **Given** `x => ((x.A + x.B) ?? 0) > 5`, where the left of `??` is not a direct field and does reference the parameter
- **When** `ScriptValue` reaches the coalesce branch
- **Then** a `NotSupportedException` "ElasticSearch script coalescing supports only `field ?? value`" is thrown

#### Scenario: Non-scriptable constant fails loud

- **Given** a `DateTime` or `Guid` constant inside a script value
- **When** `ScriptConstant` runs
- **Then** a `NotSupportedException` is thrown rather than inlining an unusable literal

#### Scenario: String constants are escaped

- **Given** the string constant `it's\ok`
- **When** `ScriptConstant` renders it
- **Then** backslashes are doubled and single quotes are backslash-escaped before being wrapped in single quotes

### Requirement: ElasticSearch expression evaluation refuses parameter-bound trees

`ElasticSearch.EvaluateExpression` SHALL return `null` immediately for any expression that references a
lambda parameter, SHALL unwrap `op_Implicit`/`op_Explicit` special-name single-argument conversions by
evaluating their argument, and SHALL cache compiled fallback delegates in a `ConditionalWeakTable` keyed by
the expression OBJECT, as `DataBase` does — not by its `ToString()`, which two closures from one call site
share and which a static dictionary never released (SH-M151, TASK-153).

#### Scenario: Parameter-bound expression is never compiled

- **Given** an unrecognised method call containing the lambda parameter
- **When** `EvaluateExpression` is entered
- **Then** it returns `null` rather than compiling a lambda that would throw "variable 'x' referenced from scope"

#### Scenario: Span conversion is unwrapped

- **Given** the `int[] → ReadOnlySpan<int>` conversion .NET binds for `MemoryExtensions.Contains`
- **When** `EvaluateExpression` sees the special-name `op_Implicit` call
- **Then** it evaluates the array argument instead of invoking the ref-struct-returning conversion via reflection

#### Scenario: Two closures from one call site each bind their own value

- **Given** the same predicate built twice from one call site with different captured values
- **Then** each translation binds its own value — the normalizer folds every parameter-free subtree to a
  constant before the cache is reached, and the cache is keyed by object identity, so a textual collision
  can no longer hand one caller another caller's delegate

### Requirement: SQL expression evaluation and parameter detection

`DataBase.EvaluateExpression` SHALL read `ConstantExpression` values directly, read field/property
values reflectively (falling through to lambda compilation when a `TargetException` says the container
was null), invoke parameter-free method calls reflectively on evaluated operands, make `Convert` transparent,
materialise `NewArrayInit` into a typed array, and compile a cached parameterless lambda only when the
expression contains no parameter — returning `null` otherwise. `DataBase.ContainsParameter` SHALL be
memoized per expression instance via a `ConditionalWeakTable` and SHALL treat any
`LambdaExpression` with at least one parameter as containing a parameter. For any node kind its explicit
arms do not cover — `NewArray`, `New`, `Invocation`, `TypeIs`, `ListInit`, `Index`, … — it SHALL search the
subtree with an `ExpressionVisitor` for a `ParameterExpression`, rather than answering `false` (SH-M150,
TASK-153).

#### Scenario: Closure field access

- **Given** a captured local wrapped in the compiler's closure class
- **When** `EvaluateExpression` reads the `FieldInfo` off the evaluated container
- **Then** the captured value is returned without compiling anything

#### Scenario: Parameter member access yields null gracefully

- **Given** `x.Name` where `x` is the lambda parameter
- **When** `EvaluateExpression` evaluates the container (the parameter) to `null` and the property getter throws `TargetException`
- **Then** the exception is caught and `null` is ultimately returned

#### Scenario: Array initialiser is materialised with its element type

- **Given** `new[] { 1, 2, 3 }` as a collection operand
- **When** the `NewArrayInit` branch runs
- **Then** an `int[]` of length 3 is created via `Array.CreateInstance(elementType, count)`

#### Scenario: Inline array of an unknown element type yields null

- **Given** a `NewArrayExpression` whose `Type.GetElementType()` is `null`
- **When** the branch runs
- **Then** `null` is returned

#### Scenario: A parameter inside an array initialiser or invocation is found

- **Given** `new[] { x.A, 1 }`, `pred.Invoke(x)` or `x.Payload is string` as a subtree
- **When** `ContainsParameter` is asked
- **Then** it answers `true`, so the subtree is never compiled as a constant. Before TASK-153 these node
  kinds answered `false`, and the compile path threw "variable 'x' … is not defined"

#### Scenario: Compiled delegates are cached by expression identity

- **Given** the same `Expression` instance evaluated twice
- **When** `_expressionCache.GetOrAdd` is consulted
- **Then** the delegate is compiled once and reused, keyed by reference (not by `ToString()`) so the cache cannot leak across differently-shaped trees with identical text

### Requirement: SQL collection materialisation keeps an IN list whole

When the collection operand of an `In` condition (a constant or a parameter-free call) evaluates to an
`IEnumerable` other than `string`, the condition parser SHALL take its elements as the condition's values
whole, nulls included, without going through `InvokeExpression` (TASK-859); the nulls become the column's
`IS NULL` leg (§ *SQL null and HasValue translation*). Every other constant or parameter-free call operand —
a value under a non-`In` condition, or an `In` operand that evaluates to `null` or to no collection — SHALL
go through `DataBase.InvokeExpression`, which SHALL return `null` for a null evaluated value, a single-element array for
a `string`, the null-filtered elements for any other `IEnumerable`, and a single-element array
otherwise. The parser SHALL use its result as the values when it holds at least one element; otherwise an
`In` condition gets an empty value list and any other condition is compared with null (`ComparedWithNull`).

#### Scenario: String is not treated as a character collection

- **Given** an evaluated value `"abc"`
- **When** `InvokeExpression` runs
- **Then** it returns `new object[] { "abc" }`, not three characters

#### Scenario: An IN list keeps its nulls

- **Given** `x => ids.Contains(x.Guid)` with `ids = [g1, null, g2]`
- **When** the collection operand is parsed under the `In` condition
- **Then** the condition's values are `g1, null, g2`, and `MarkNullableIn` turns the null into the column's
  `IS NULL` leg rather than binding or dropping it

#### Scenario: InvokeExpression removes nulls

- **Given** an evaluated collection `[g1, null, g2]` reaching `InvokeExpression` — no longer the case for an `In` list
- **When** `InvokeExpression` runs
- **Then** only `g1` and `g2` survive, and an all-null collection materialises empty

### Requirement: A value compared with a SQL column is bound in the column's stored form

When `ParseConditionExpression` builds a comparison (`==`, `!=`, `<`, `<=`, `>`, `>=`) between a mapped property and
a value, each value SHALL pass through that property's field `ToStoredValue`. That holds whichever side the
property is on. A comparison therefore runs against the shape the column actually holds. (TASK-596: a
`[UtcField]` filter bound the raw `DateTime` against stored offset text, so `r.At == instant` matched no row an
entity had written.)

#### Scenario: An equality filter on a UTC column finds rows written either way

- **Given** two rows with the same `[UtcField]` instant, one created as an entity and one set by `PropertyUpdate`
- **When** filtering `r => r.At == instant`, or `r => instant == r.At`
- **Then** both rows are returned

#### Scenario: A range on a UTC column

- **Given** the same two rows
- **When** filtering `r => r.At > instant.AddMinutes(-1) && r.At < instant.AddMinutes(1)`
- **Then** both rows are returned, and `r => r.At > instant.AddMinutes(1)` returns none

#### Scenario: An IN list on a UTC column (TASK-606)

- **Given** the same two rows
- **When** filtering `r => instants.Contains(r.At)` (an array or a `List<DateTime>`), or its negation
- **Then** `IN` returns both rows and `NOT IN` returns neither; an empty list still matches nothing

### Requirement: A [JsonField] column is never compared by a filter

`DataBase.ParseConditionExpression` SHALL refuse with `NotSupportedException` naming the column, before any statement
runs, every predicate that reads a `[JsonField]` column (`Fields.JsonColumnField`) other than a null check of the bare
column, because each provider compares a JSON document differently (MySQL matched nothing for the exact text written,
PostgreSQL compares parsed documents and has no `lower(jsonb)`). A comparison (`==`, `!=`, `<`, `<=`, `>`, `>=`) any
operand of which reads such a column — against a value, another column, through a case fold, a coalesce or a member such
as `.Length` — SHALL be refused (`RefuseJsonComparison`, TASK-1095); only `x.Raw == null` / `x.Raw != null` (either side)
passes. A value or `IN` list bound against such a column SHALL be refused when any value is non-null
(`StoreColumnValues`, TASK-1094). A `string` method whose object or argument is such a column (`Contains`,
`StartsWith`, `EndsWith`, a case fold, `string.Equals`, `string.IsNullOrEmpty`) SHALL be refused (TASK-1095). A
document's content is queried with SQL of the caller's own.

#### Scenario: A null check of a JSON column passes

- **Given** an entity whose `Raw` property carries `[JsonField]`
- **When** filtering `x => x.Raw == null` or `x => x.Raw != null`
- **Then** the predicate translates to `IS NULL` / `IS NOT NULL` as for any column

#### Scenario: Comparing a JSON column by value is refused

- **Given** the same entity
- **When** filtering `x => x.Raw == "{\"a\":1}"`, `x => list.Contains(x.Raw)`, `x => x.Raw == x.Name`,
  `x => (x.Raw ?? x.Name) == null` or `x => x.Raw.ToLower() == "{}"`
- **Then** `NotSupportedException` naming `Raw` as a `[JsonField]` is thrown and nothing runs

#### Scenario: A string method over a JSON column is refused

- **Given** the same entity
- **When** filtering `x => x.Raw.Contains("a")`, `x => x.Raw.StartsWith("{")` or `x => string.IsNullOrEmpty(x.Raw)`
- **Then** `NotSupportedException` is thrown: the call reads the document as text, which PostgreSQL refuses on `jsonb`
  and the other providers answer by text

### Requirement: An expression node the SQL parser cannot claim is refused, not parsed into nothing

`DataBase.ParseConditionExpression` SHALL refuse an expression node for which it has no branch, throwing
`NotSupportedException` before any parsing is attempted, and SHALL NOT return an empty condition sequence
for it. It dispatches on `LambdaExpression`, `UnaryExpression`, `BinaryExpression`,
`MethodCallExpression`, `MemberExpression`, `ConstantExpression` and `ParameterExpression`; every other
node kind — `TypeBinaryExpression`, `InvocationExpression`, `NewExpression` — is refused
(`RequireTranslatableNode`).

The refusal SHALL be `NotSupportedException`, matching what `ElasticSearch.ParseFilterQuery` throws for
the same predicate, so one `catch` selects an untranslatable filter on either backend. The message SHALL
name the node kind and the escape route: a predicate the translator supports, or an explicit all-rows
request through `Read()` / `DeleteAll()`.

Because the guard runs at the **top of the recursion**, it covers a node in any position: at the root of
the predicate, and as an operand of `&&` / `||`. Those were two separate findings (SH-H026 and SH-H021)
with one root cause, and one guard closes both.

#### Scenario: A type test at the root is refused rather than selecting every row

- **Given** the predicate `x => x.Payload is string` (a `TypeBinaryExpression`) and a table of 3 rows
- **When** the read is issued
- **Then** `NotSupportedException` is thrown and no rows are returned — before this the parser returned
  `Array.Empty<Condition>()`, `ConditionDefinition` yielded an empty string, the emitted SQL carried no
  `WHERE`, and the read answered **3 of 3 rows**, indistinguishable from `_ => true`

#### Scenario: A type test as an OR operand is refused rather than erasing the whole clause

- **Given** `x => (x.Payload is string) || x.Amount == 10`
- **When** the read is issued
- **Then** `NotSupportedException` is thrown. Before this, the unhandled operand left a condition with no
  name, no values and no subconditions, which `IsConstantBoolCondition` reads as constant `true`; `true ||
  anything` short-circuits to `Array.Empty<Condition>()`, so the **whole** predicate rendered no `WHERE`
  and the read answered 3 of 3

#### Scenario: A type test as an AND operand is refused rather than silently dropped

- **Given** `x => (x.Payload is string) && x.Amount == 10`
- **When** the read is issued
- **Then** `NotSupportedException` is thrown. Before this the clause rendered as `WHERE Amount = @p` alone
  — the right row *count* for the wrong reason, since the `is string` conjunct was never applied to the
  rows returned

#### Scenario: An operand that genuinely reduces to every row is NOT refused

- **Given** `x => (x.Amount == 10 || true) && x.Amount >= 20`
- **When** the read is issued
- **Then** it succeeds and returns the rows matching `Amount >= 20`. This is why the guard is on the node
  and not on `IsConstantBoolCondition`: a nested operand that legitimately reduces to all-rows leaves the
  *same* "nothing was parsed" state an unhandled node leaves, and `true` is the correct reading there. The
  two cases are told apart at the point the ambiguity is created, not at the point it is read

#### Scenario: The destructive guard's other causes are unchanged

- **Given** a null filter, or a predicate that reduces to every row (an empty `NOT IN`)
- **When** either reaches a destructive statement
- **Then** `AddRequiredWhere` still refuses with `WholeTableWriteException`, and SH-H002's decision not to
  distinguish those causes is unaffected — only the *untranslatable* cause moved upstream, because it had
  to fire somewhere `AddRequiredWhere` does not run, namely a read

#### Scenario: The two backends now agree

- **Given** the same untranslatable predicate handed to `ElasticSearch.ParseFilterQuery`
- **Then** it also throws `NotSupportedException` — the backends no longer diverge, where SQL used to
  widen silently and ElasticSearch failed

### Requirement: An ElasticSearch boolean translates both operands or neither

`CombineBool` SHALL return `null` when **either** operand translates to `null`, so a `BoolQuery` it does
produce always carries both clauses. It SHALL NOT include only the non-null translations.

Dropping one operand is wrong in **opposite directions** and neither is tolerable: a dropped **conjunct
widens** the match, so `_delete_by_query` destroys documents the caller excluded; a dropped **disjunct
narrows** it, so a read silently misses rows. Returning `null` hands both to `ParseFilterQuery`, which
throws.

`null` from a sub-translation means *untranslatable* and nothing else. A predicate that legitimately
matches nothing is a `MatchNoneQuery`, which is non-null and composes normally — so refusing on `null`
cannot break an empty-collection filter.

#### Scenario: One untranslatable operand of an AND refuses instead of widening

- **Given** `x => x.Text.Trim() == "a" && x.Count == 5`, where `Trim()` is untranslatable
- **When** `CombineBool` sees `null` for the left operand and a `TermQuery` for the right
- **Then** it returns `null` and `ParseFilterQuery` / `ParseRequiredFilterQuery` throw
  `NotSupportedException`. Before this the result was `BoolQuery { Must = [TermQuery count] }` — the left
  clause gone — and because the top-level result was non-null the guard never fired

#### Scenario: One untranslatable operand of an OR refuses instead of narrowing

- **Given** the same predicate spelled with `||`
- **Then** it is refused too. Before this the result was `BoolQuery { Should = [TermQuery count] }`, which
  matches *fewer* documents than asked for rather than more

#### Scenario: Both operands untranslatable

- **Given** an AND whose two operands both translate to `null`
- **Then** `null` is returned and the top-level guard throws — unchanged

#### Scenario: A fully translatable boolean keeps both clauses

- **Given** `x => x.Count == 5 && x.IsTest`
- **Then** the `BoolQuery` carries two `Must` clauses

#### Scenario: An operand that legitimately matches nothing still composes

- **Given** `x => empty.Contains(x.Count) && x.IsTest` over an empty collection
- **Then** the result is a two-clause `BoolQuery` whose first clause is a `MatchNoneQuery` — not a
  refusal, because that translation succeeded

### Requirement: A refusal message shows the filter's shape, never its values

The system SHALL, wherever a refusal message renders an expression (the ElasticSearch untranslatable-filter guard on the
entity and view stores, the ElasticSearch and SQL operand and boolean sub-expression refusals, the char-ordering refusal,
and the computed-set refusals), render it through `ExpressionText.Redacted`. That keeps the shape (members, operators,
calls) and renders every non-null constant as `<value>`, so neither an inline literal nor a captured value that
normalization folded reaches the message (TASK-1172, the user's decision; a rendered tree carries both, TASK-448).

#### Scenario: An untranslatable ElasticSearch filter

- **Given** `x => x.Count > x.Other && x.Name.Trim() == "secret"`
- **When** `ParseFilterQuery` refuses it
- **Then** the `NotSupportedException` message, and every inner message, contain `x.Name.Trim()` and `<value>` and not
  `secret`

