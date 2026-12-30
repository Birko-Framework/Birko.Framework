---
area: views-and-aggregation
generated-at: 92db23fcbff8afa66f5941d255f7678526fa773a
generated-on: 2026-12-29
sources:
  - ../Birko.Data.CosmosDB.Views/CosmosViewManager.cs
  - ../Birko.Data.CosmosDB.Views/CosmosViewStore.cs
  - ../Birko.Data.CosmosDB/Aggregation/CosmosAggregatePlan.cs
  - ../Birko.Data.CosmosDB/Aggregation/CosmosAggregationHelper.cs
  - ../Birko.Data.ElasticSearch.Views/ElasticSearchViewIndexResolver.cs
  - ../Birko.Data.ElasticSearch.Views/ElasticSearchViewManager.cs
  - ../Birko.Data.ElasticSearch.Views/ElasticSearchViewStore.cs
  - ../Birko.Data.ElasticSearch/Aggregation/StoreAggregationHelper.cs
  - ../Birko.Data.MongoDB.Views/MongoViewManager.cs
  - ../Birko.Data.MongoDB.Views/MongoViewSerialization.cs
  - ../Birko.Data.MongoDB.Views/MongoViewStore.cs
  - ../Birko.Data.MongoDB.Views/MongoViewTranslator.cs
  - ../Birko.Data.MongoDB/Aggregation/AggregationPipelineBuilder.cs
  - ../Birko.Data.MongoDB/Aggregation/StoreAggregationHelper.cs
  - ../Birko.Data.RavenDB.Views/RavenViewManager.cs
  - ../Birko.Data.RavenDB.Views/RavenViewStore.cs
  - ../Birko.Data.RavenDB.Views/RavenViewTranslator.cs
  - ../Birko.Data.SQL.MSSql.View/Database/Connector/MSSqlConnector_View.cs
  - ../Birko.Data.SQL.MySQL.View/Database/Connectors/MySQLConnector_View.cs
  - ../Birko.Data.SQL.PostgreSQL.View/Database/Connectors/PostgreSQLConnector_View.cs
  - ../Birko.Data.SQL.SqLite.View/Database/Connectors/SqLiteConnector_View.cs
  - ../Birko.Data.SQL.View/Attributes/AggregateField.cs
  - ../Birko.Data.SQL.View/Attributes/AvgField.cs
  - ../Birko.Data.SQL.View/Attributes/CountField.cs
  - ../Birko.Data.SQL.View/Attributes/MaxField.cs
  - ../Birko.Data.SQL.View/Attributes/MinField.cs
  - ../Birko.Data.SQL.View/Attributes/SumField.cs
  - ../Birko.Data.SQL.View/Attributes/View.cs
  - ../Birko.Data.SQL.View/Attributes/ViewField.cs
  - ../Birko.Data.SQL.View/MaterializedViewType.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractAsyncConnector_CreateView.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractAsyncConnector_SelectView.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractAsyncConnector_SelectViewCount.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractConnectorBase_View.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractConnector_CreateSelectCommand.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractConnector_CreateView.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractConnector_SelectView.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractConnector_SelectViewCount.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/AbstractConnector_ViewInListChunking.cs
  - ../Birko.Data.SQL.View/SQL/Connectors/ViewSelectSqlBuilder.cs
  - ../Birko.Data.SQL.View/SQL/DataBase_View.cs
  - ../Birko.Data.SQL.View/SQL/DataBase_ViewConditions.cs
  - ../Birko.Data.SQL.View/SQL/DataBase_ViewOrderBy.cs
  - ../Birko.Data.SQL.View/SQL/Fields/BooleanFunction.cs
  - ../Birko.Data.SQL.View/SQL/Fields/CharFunction.cs
  - ../Birko.Data.SQL.View/SQL/Fields/DateTimeFunction.cs
  - ../Birko.Data.SQL.View/SQL/Fields/DecimalFunction.cs
  - ../Birko.Data.SQL.View/SQL/Fields/FunctionField.cs
  - ../Birko.Data.SQL.View/SQL/Fields/GuidFunction.cs
  - ../Birko.Data.SQL.View/SQL/Fields/IntegerFunction.cs
  - ../Birko.Data.SQL.View/SQL/Fields/StringFunction.cs
  - ../Birko.Data.SQL.View/SQL/Tables/View.cs
  - ../Birko.Data.SQL.View/ViewQueryMode.cs
  - ../Birko.Data.SQL.Views/SqlViewManager.cs
  - ../Birko.Data.SQL.Views/SqlViewStore.cs
  - ../Birko.Data.SQL.Views/SqlViewTranslator.cs
  - ../Birko.Data.SQL/SQL/Conditions/SqlValueFragmentDialect_Aggregate.cs
  - ../Birko.Data.SQL/SQL/Conditions/SqlValueFragmentDialect_View.cs
  - ../Birko.Data.SQL/SQL/Connectors/AbstractAsyncConnector_Aggregate.cs
  - ../Birko.Data.SQL/SQL/Connectors/AbstractConnector_Aggregate.cs
  - ../Birko.Data.Stores/AggregateHelper.cs
  - ../Birko.Data.Stores/AggregateMath.cs
  - ../Birko.Data.Stores/AggregateQuery.cs
  - ../Birko.Data.Stores/AggregateResult.cs
  - ../Birko.Data.Stores/IAggregatableStore.cs
  - ../Birko.Data.Stores/IAsyncAggregatableStore.cs
  - ../Birko.Data.Stores/OrderBy.cs
  - ../Birko.Data.Stores/OrderByHelper.cs
  - ../Birko.Data.Stores/TimeIntervalParser.cs
  - ../Birko.Data.Views/AggregateClause.cs
  - ../Birko.Data.Views/FieldSelector.cs
  - ../Birko.Data.Views/GroupByClause.cs
  - ../Birko.Data.Views/IViewManager.cs
  - ../Birko.Data.Views/IViewMapping.cs
  - ../Birko.Data.Views/IViewStore.cs
  - ../Birko.Data.Views/JoinClause.cs
  - ../Birko.Data.Views/JoinType.cs
  - ../Birko.Data.Views/ViewDefinition.cs
  - ../Birko.Data.Views/ViewDefinitionBuilder.cs
  - ../Birko.Data.Views/ViewMapRegistry.cs
  - ../Birko.Data.Views/ViewQueryMode.cs
  - ../Birko.Data.Views/ViewResult.cs
shaped-by: [FEATURE-014, FEATURE-026]
shaped-by-derived: true
shaped-by-unresolved: 141
---
---
# Fluent view definitions and aggregation queries

## Purpose

This capability lets an application declare a read-only *view* — a projection over one or
more entity types, optionally joined, grouped and aggregated — once, in a fluent,
platform-agnostic C# API, and then execute or materialize it on any of five persistence
backends: SQL, MongoDB, ElasticSearch, RavenDB and Azure Cosmos DB. A
`ViewDefinitionBuilder<TView>` produces an immutable `ViewDefinition`; a per-backend
*translator* converts that definition into the native query shape (SQL `SELECT`/`VIEW`, a
MongoDB aggregation pipeline, a RavenDB map/reduce index, NEST aggregations, Cosmos SQL);
a per-backend `IViewStore<TView>` executes it and a per-backend `IViewManager` manages the
persistent artifact's lifecycle.

Alongside the view layer sits a lower-level, store-facing aggregation contract:
`AggregateQuery<T>` / `AggregateResult` with the optional `IAggregatableStore<T>` and
`IAsyncAggregatableStore<T>` interfaces for backends with native aggregation, plus
`AggregateHelper` — a LINQ fallback that any store without native aggregation can use —
and the shared `OrderBy<T>`, `OrderByHelper` and `TimeIntervalParser` utilities that both
layers depend on.

Beneath the portable SQL backend sits `Birko.Data.SQL.View`, the SQL view engine both it and an
older, attribute-declared API (`[View]`, `[ViewField]`, `[SumField]` …) run on: the `Tables.View`
metadata, the view `SELECT` / `CREATE VIEW` builders, the connectors' view read, count and DDL
operations, the per-provider overrides (SQL Server, MySQL, PostgreSQL, SQLite) including SQL
Server indexed views and PostgreSQL materialized views, and the SQL connectors' native
`SelectAggregate` for `AggregateQuery<T>`.

The backends do **not** behave uniformly. Persistent-view support, on-the-fly support and
join support all differ per backend; where a backend cannot honour part of a definition it
refuses it with an exception rather than answering a differently-shaped result. Those
divergences are recorded explicitly below because they are the operational reality of this
capability.

## Regen provenance

Full regen at `242a2d7e` (TASK-1134, 2026-12-24): every one of the 82 sources re-read as of that commit, in five
slices, against the spec as of `22cd73f`, the last full harvest. It supersedes TASK-917's partial regen of 2026-11-15,
which re-read two requirements and was committed without a marker, so the area read fresh while 94 commits touching 46
of its sources went unharvested (TASK-851 to TASK-1036). 55 changes (38 changed, 15 added, 1 removed, 1 renamed), all
accepted as intended by the user; 11 suspected bugs filed as TASK-1137 to TASK-1147. One source dropped
(`Birko.Data.RavenDB/Aggregation/FacetAggregationHelper.cs`, deleted at TASK-877), three added.

Scoped regen at `22cd73f3` over the 16 sources changed since TASK-724's in-place edit (`c1a9d7a6`): TASK-833 (aggregate
IN-list refusal), TASK-837 (SQL view IN chunking; Cosmos collection `Contains` no longer a substring test), TASK-839 /
841 / 842 (Cosmos view `ARRAY_CONTAINS` and chunking), TASK-840 (Cosmos nested filter paths), TASK-843 (nested `Select`
paths on every provider), TASK-844 (quoted Cosmos aliases and paths), TASK-847 (`ViewMapRegistry` names the mapping),
TASK-848 (Cosmos grouped sort by an aggregate refused). One new source: `AbstractConnector_ViewInListChunking.cs`.

Regen at `50828c68` (TASK-696): the area now covers the whole of `Birko.Data.SQL.View`, so most of this run is new
requirements for files the map newly reaches. Two existing scenarios were amended rather than kept verbatim: the persistent
view's sort key is the view property for every field, unquoted (TASK-209, `728243ea`), which the old text contradicted.

Full regen at `a62ec94`. Supersedes a partial regen that carried its scope as prose in the `generated-at`
stamp itself, making it unparseable as a sha so the staleness check reported this area stale on format alone
(TASK-128 → `Birko.Data.SQL.View@576707c`).

Four of this area's 40 sources changed between the originating harvest and this regen —
`Birko.Data.SQL.View`'s `SQL/DataBase_ViewOrderBy.cs` and its two view-select connectors, plus a
documentation-only change to `Birko.Data.Stores/OrderBy.cs` — and all four were re-read here. The other 36,
spread across `Birko.Data.Views`, `Birko.Data.SQL.Views`, the Mongo / ElasticSearch / RavenDB / Cosmos view
projects and `Birko.Data.ElasticSearch`, have no commits since that harvest, so the requirements drawn from
them cannot have drifted.

Sibling-repo shas are recorded here rather than in the stamp because this repo cannot resolve them — every
source in this area lives in a sibling repo, so `generated-at` can only ever name this aggregator's HEAD.

Regen of 2026-10-21 widened the area to the whole of `Birko.Data.SQL.View`, the four provider
`*.View` connector partials and the SQL connectors' aggregate entry points (79 sources). Requirements
already present were kept verbatim where the code still satisfies them; the persistent sort-key form was
corrected to the TASK-209 code (view property for every column, no quoted alias), and requirements were
added for the attribute-declared view build, the `Tables.View` metadata, the view `SELECT` / count / DDL
builders, the connector view operations, the provider overrides and `SelectAggregate`.

## Requirements

### Requirement: Fluent view definition construction

The system SHALL let a caller build a `ViewDefinition` with no setters through chained calls on
`ViewDefinitionBuilder<TView>`, where every builder method returns the same builder
instance, `HasQueryMode` defaults to `ViewQueryMode.OnTheFly`, `LeftJoin` is a shorthand for
`Join(..., JoinType.LeftOuter)`, `Sum`/`Avg`/`Min`/`Max` are shorthands for
`Aggregate(AggregateFunction.X, ...)`, and `Hint` accumulates into a dictionary whose later
value for the same key replaces the earlier one. `HasName(null)` SHALL throw
`ArgumentNullException` (parameter `name`); an empty or whitespace name is accepted by
`HasName` and judged only at `Build()`. `Build()` SHALL copy the hint dictionary and the
field, join, aggregate and group-by lists, so a builder call made after `Build()` leaves the
already-built definition as it was (TASK-1137: the lists were `AsReadOnly()` wrappers over the
builder's own, so such a call changed the built definition, unvalidated).

#### Scenario: Minimal on-the-fly definition

- **Given** a fresh `ViewDefinitionBuilder<OrderSummary>`
- **When** `From<Order>().Select<Order,string>(o => o.Number, v => v.Number).Build()` is called
- **Then** the returned `ViewDefinition` has `QueryMode == ViewQueryMode.OnTheFly`, `Name == null`, `PrimarySource == typeof(Order)`, `ViewType == typeof(OrderSummary)`, one `FieldSelector`, and `HasJoins`, `HasAggregates`, `HasGroupBy` all false

#### Scenario: LeftJoin records a LeftOuter join clause

- **Given** a builder with `From<Order>()`
- **When** `LeftJoin<Order, Customer, Guid>(o => o.CustomerGuid, c => c.Guid)` is called
- **Then** the built definition contains one `JoinClause` with `LeftType == typeof(Order)`, `RightType == typeof(Customer)`, `LeftProperty == "CustomerGuid"`, `RightProperty == "Guid"` and `JoinType == JoinType.LeftOuter`, and `HasJoins` is true

#### Scenario: Hint keys are last-write-wins

- **Given** a builder with `From<Order>()`
- **When** `Hint("MaterializedViewType", "A")` then `Hint("MaterializedViewType", "B")` are called and the definition is built
- **Then** `Hints["MaterializedViewType"]` is `"B"` and `Hints` has one entry

#### Scenario: Hints are copied at build time

- **Given** a builder that has recorded one hint and been built
- **When** a further `Hint("extra", 1)` call is made on the builder
- **Then** the already-built `ViewDefinition.Hints` still has one entry (Build copies the hint dictionary)

#### Scenario: Field lists are copied at build time

- **Given** a builder with `From<Order>()` and one `Select` that has been built
- **When** a further `Select<Order,string>(o => o.Status, v => v.Status)` call is made on the builder
- **Then** the already-built `ViewDefinition.Fields` still has one entry; the same holds for `Joins`, `Aggregates` and
  `GroupBy` (TASK-1137: it had two, the list being a read-only wrapper over the builder's)

#### Scenario: A null view name is refused at once

- **Given** a fresh builder
- **When** `HasName(null!)` is called
- **Then** an `ArgumentNullException` with parameter name `name` is thrown; `HasName("  ")` is accepted, and `Build()` refuses it only for `Persistent` or `Auto`

### Requirement: Member-name extraction from selector expressions

The system SHALL extract a selector lambda's member path off its parameter (`GetMemberPath`, the one producer of a
view's source paths): conversions (`Convert` / `ConvertChecked`) around the whole path are looked through, and so is a
final `Nullable<T>.Value` (`c => c.Guid!.Value` is `["Guid"]`). It SHALL throw `ArgumentException` (parameter
`expression`) reading "Expression must be a member access on its parameter ('<TObj>'), such as x => x.Name or x =>
x.Sub.Name." when the body is not a member chain or the chain does not start at the parameter (a captured variable), and
`NotSupportedException` naming the member when a member is read off something that is not a stored object (a string's
`Length`, a collection's `Count`, a struct's member) — each of those used to be recorded as its last name (TASK-843).
Only `Select` SHALL record a nested path; every other builder call — join keys, `GroupBy` keys, an aggregate's source,
any view property — SHALL refuse a path of more than one segment with `NotSupportedException` reading "<role>
'<TObj>.<path>' is a nested member path; only a property of '<TObj>' itself is supported here. …". `OrderBy<T>` applies
its own rule with the message "Expression must be a property access expression.".

#### Scenario: A nested Select path is recorded whole

- **Given** a builder with `From<Order>()`
- **When** `Select<Order,string>(o => o.Shipping.City, v => v.City)` is built
- **Then** the `FieldSelector` has `SourcePath == ["Shipping", "City"]`, `IsNested == true` and `SourceProperty == "Shipping.City"`; a one-segment path keeps `SourceProperty` equal to the property name. It used to be recorded as `City`, and every provider read the document's top-level `City`

#### Scenario: A nested path outside Select is refused

- **Given** a builder with `From<Order>()`
- **When** `GroupBy<Order>(o => o.Shipping.City)`, a join key `o => o.Shipping.CustomerGuid`, or an aggregate source `o => o.Totals.Net` is passed
- **Then** a `NotSupportedException` names the role ("GroupBy key", "Join key", "Aggregate source") and the dotted path

#### Scenario: Boxed / converted member access is accepted

- **Given** a selector `Expression<Func<Order, object>> e = o => o.Total` (which the compiler wraps in a `Convert`)
- **When** it is passed to `Select`, `GroupBy`, `Aggregate` or `OrderBy<T>.By`
- **Then** the recorded property name is `"Total"`

#### Scenario: A non-member expression is rejected

- **Given** a selector `o => o.Total * 2`
- **When** it is passed to `ViewDefinitionBuilder.Select`
- **Then** an `ArgumentException` is thrown with parameter name `expression`

### Requirement: Build-time validation of the view definition

The system SHALL reject an invalid definition at `Build()` time with an
`InvalidOperationException`, in this order: (1) `From<TSource>()` was never called;
(2) `QueryMode` is `Persistent` or `Auto` while `Name` is null, empty or whitespace;
(3) aggregates are present, `GroupBy` is empty and at least one field is selected;
(4) aggregates are present, `GroupBy` is non-empty and some selected field's
`{SourceType.FullName}.{SourceProperty}` is absent from the set of grouped keys;
(5) some `GroupBy` clause has no field selector with the same `SourceType` and
`SourceProperty` — with or without aggregates — so every row carries the key it was grouped
by.

#### Scenario: Missing primary source

- **Given** a builder on which only `Select` was called
- **When** `Build()` runs
- **Then** an `InvalidOperationException` is thrown reading "From<TSource>() must be called to set the primary source entity."

#### Scenario: Persistent mode without a name

- **Given** a builder with `From<Order>()` and `HasQueryMode(ViewQueryMode.Persistent)` and no `HasName`
- **When** `Build()` runs
- **Then** an `InvalidOperationException` is thrown reading "HasName() is required for Persistent or Auto query modes."

#### Scenario: Aggregate with a selected field and no GroupBy

- **Given** a builder with `From<Order>()`, `Select<Order,string>(o => o.Status, v => v.Status)` and `Sum<Order,decimal>(o => o.Total, v => v.Total)`
- **When** `Build()` runs
- **Then** an `InvalidOperationException` is thrown telling the caller to `GroupBy()` each selected field or remove the `Select()` calls

#### Scenario: Aggregate with a selected field missing from GroupBy

- **Given** a builder with `From<Order>()`, `Select` of `Status` and `Currency`, `GroupBy<Order>(o => o.Status)` and a `Sum`
- **When** `Build()` runs
- **Then** an `InvalidOperationException` names the ungrouped field: "Field 'Currency' on 'Order' is selected but not in GroupBy."

#### Scenario: Aggregate-only view with no fields and no GroupBy is legal

- **Given** a builder with `From<Order>()` and only `Sum<Order,decimal>(o => o.Total, v => v.Total)`
- **When** `Build()` runs
- **Then** the definition builds successfully with `HasAggregates == true`, `HasGroupBy == false` and zero fields (a global aggregate)

#### Scenario: A GroupBy field that is not Selected is rejected

- **Given** a builder with `From<Order>()`, `GroupBy<Order>(o => o.Status)`, no `Select` calls, and a `Sum`
- **When** `Build()` runs
- **Then** an `InvalidOperationException` is thrown: "GroupBy field 'Status' on 'Order' is not selected. Select() it into a view property, so each row carries the key it was grouped by." — the builder checks grouped-field-implies-selected as well as selected-field-implies-grouped, so one portable meaning replaces the per-backend answers this shape used to get (the SQL translator's own check remains for a definition constructed directly)

### Requirement: Aggregate target-property validation

The system SHALL, for every aggregate clause including `Count`, require that the named view
property exists as a public property on `TView` and throw `InvalidOperationException`
otherwise, and SHALL additionally require that the view property's declared type is one of
the recognised numeric or nullable-numeric types (`byte`, `sbyte`, `short`, `ushort`, `int`,
`uint`, `long`, `ulong`, `float`, `double`, `decimal` and their `Nullable<>` forms) when the
function is `Sum` or `Avg`. `Count`, `Min` and `Max` may target any property type.

#### Scenario: Aggregate targets a missing view property

- **Given** `TView` has no property called `Total`
- **When** `Sum<Order,decimal>(o => o.Total, v => v.Total)` is built
- **Then** an `InvalidOperationException` is thrown: "View property 'Total' not found on '<TView>'."

#### Scenario: Two writers of one view property are refused

- **Given** `Sum(o => o.Total, v => v.Sum)` and `Sum(o => o.Net, v => v.Sum)`, or two selectors onto one view property
- **When** `Build()` runs
- **Then** an `InvalidOperationException` names the view property and how many times it is written (TASK-180, SH-L364: SQL
  kept the first, Elasticsearch threw, the others overwrote)

#### Scenario: Sum onto a non-numeric view property

- **Given** `TView.Label` is a `string`
- **When** an aggregate `Sum` targeting `Label` is built
- **Then** an `InvalidOperationException` is thrown: "Aggregate Sum on 'Label' requires a numeric property type, but found 'String'."

#### Scenario: Min onto a DateTime view property is allowed

- **Given** `TView.Earliest` is a `DateTime`
- **When** `Min<Order,DateTime>(o => o.Created, v => v.Earliest)` is built
- **Then** the definition builds successfully — the numeric constraint applies only to `Sum` and `Avg`

#### Scenario: Count records a null source property

- **Given** a builder with `From<Order>()` and `Count<Order>(v => v.Rows)` where `Rows` is `int`
- **When** the definition is built
- **Then** the single `AggregateClause` has `Function == AggregateFunction.Count`, `SourceProperty == null` and `ViewProperty == "Rows"`

### Requirement: View mapping registry

The system SHALL let `ViewMapRegistry` hold at most one `ViewDefinition` per view type,
keyed by `Type`, populated either by `Register<TView>(IViewMapping<TView>)` — which
constructs a builder, calls `Configure`, and stores `Build()`'s result — or by
`RegisterFromAssembly(Assembly)`, which reflects over the assembly's concrete, non-abstract,
non-interface types implementing `IViewMapping<>` and registers each. An exception from a scanned mapping's
constructor, its `Configure` or the builder's `Build` SHALL arrive as an `InvalidOperationException` reading "View
mapping '<mapping FullName>' failed in <its constructor | Configure | Build>: <original message>", the original as
`InnerException` with its type and stack (TASK-847); `Register<TView>` SHALL let the exception through as itself, and
mappings scanned before the failing one stay registered. A scanned mapping with no public parameterless constructor
SHALL arrive as an `InvalidOperationException` naming the mapping and saying so (TASK-180, SH-L354: a raw
`MissingMethodException` named nothing). The definitions SHALL be held in a `ConcurrentDictionary`, so a registry shared
through DI can be read while a late `Register` runs (SH-L353). Lookups
(`GetDefinition`, `HasDefinition`) SHALL return `null` / `false` for an unregistered type
rather than throwing.

#### Scenario: Registering the same view type twice keeps the last definition

- **Given** two `IViewMapping<OrderSummary>` implementations producing different definitions
- **When** both are passed to `Register`
- **Then** `GetDefinition<OrderSummary>()` returns the definition built from the second mapping

#### Scenario: Unregistered lookup returns null

- **Given** an empty registry
- **When** `GetDefinition<OrderSummary>()` and `HasDefinition(typeof(OrderSummary))` are called
- **Then** they return `null` and `false` respectively

#### Scenario: Assembly scan survives partially unloadable assemblies

- **Given** a type-enumeration delegate that throws `ReflectionTypeLoadException` carrying a `Types` array with some non-null entries
- **When** `ViewMapRegistry.GetLoadableTypes` invokes it
- **Then** the non-null entries are returned and the exception is not propagated

#### Scenario: A mapping whose Build throws propagates out of the scan

- **Given** an assembly containing an `IViewMapping<T>` whose `Configure` omits `From<TSource>()`
- **When** `RegisterFromAssembly` runs
- **Then** an `InvalidOperationException` naming the mapping type and "Build" surfaces, the builder's `InvalidOperationException` as its `InnerException` — the scan does not skip invalid mappings. It used to surface as a `TargetInvocationException` naming nothing

### Requirement: Query-mode semantics

The system SHALL interpret `ViewQueryMode` as: `OnTheFly` — generate the query at runtime
against the source data; `Persistent` — query a pre-created persistent artifact; `Auto` — try
the persistent artifact and fall back to on-the-fly. Every `IViewManager.EnsureAsync`
implementation except Cosmos DB's SHALL return without doing work when the mode is
`OnTheFly`, and `ElasticSearchViewManager.EnsureAsync` SHALL also return without work for
`Auto` — only a `Persistent` view has an index of its own there. `CosmosViewManager.EnsureAsync`
SHALL never create anything: it SHALL throw `ArgumentNullException` for a null definition,
`NotSupportedException` for a `Persistent` definition or one with joins, and otherwise return
`Task.CompletedTask`. RavenDB SHALL have no on-the-fly form (see *RavenDB view store
execution*).

#### Scenario: OnTheFly Ensure is a no-op on SQL, MongoDB, ElasticSearch and RavenDB

- **Given** a definition with `QueryMode == ViewQueryMode.OnTheFly`
- **When** `EnsureAsync` is called on `SqlViewManager`, `MongoViewManager`, `ElasticSearchViewManager` or `RavenViewManager`
- **Then** the method returns without issuing any DDL, index-put or index-create call

#### Scenario: Cosmos Ensure never creates anything

- **Given** a definition with `QueryMode == ViewQueryMode.OnTheFly` or `Auto` and no joins
- **When** `CosmosViewManager.EnsureAsync` is called
- **Then** it returns `Task.CompletedTask` without contacting the database — Cosmos DB has no native view support and its views are always computed on-the-fly

#### Scenario: Cosmos Ensure refuses a Persistent definition

- **Given** a definition with `QueryMode == ViewQueryMode.Persistent` and a name
- **When** `CosmosViewManager.EnsureAsync` is called
- **Then** a `NotSupportedException` is thrown reading that Cosmos DB has no stored views and the view cannot be Persistent — ensuring it used to report success and create nothing

#### Scenario: MongoDB Auto mode falls back when the view is absent

- **Given** a `MongoViewStore` whose definition is `Auto` with name `"order_summary"` and no such view exists
- **When** `QueryAsync` runs
- **Then** the store checks the collection-name listing for a collection named `"order_summary"` of `type: "view"`, finds nothing, and executes the base pipeline plus the query stages against the primary source collection instead of returning an empty result

#### Scenario: MongoDB Persistent mode uses the view, and a missing view is an error

- **Given** a `MongoViewStore` whose definition is `Persistent` with a name
- **When** `QueryAsync` runs
- **Then** the same view-only existence check runs; when the view exists the query stages are aggregated directly against it **without** prepending the base pipeline, and when it does not an `InvalidOperationException` reads "Persistent view '<name>' does not exist. Create it with IViewManager.EnsureAsync, or use Auto mode." — aggregating over a missing view used to answer an empty cursor, indistinguishable from an empty view

### Requirement: Persistent-view Ensure creates or replaces on SQL, MongoDB and RavenDB

The system SHALL, on `SqlViewManager`, drop an existing view of that name and then create it
from the current definition (`DropView`/`DropViewAsync` followed by `CreateView`/`CreateViewAsync`),
and create it outright when absent; on `MongoViewManager` it SHALL run a `collMod` command
carrying the definition's source collection (`viewOn`) and translated `pipeline` when a view of
that name exists, and the `create` command otherwise; on `RavenViewManager` it SHALL always send
the translated index definition, which replaces any existing index of that name. A changed
`ViewDefinition` therefore reaches the persistent artifact on every Ensure.

#### Scenario: SQL Ensure replaces an existing view

- **Given** a persistent SQL view named `"order_summary"` that already exists but was created from an older definition
- **When** `SqlViewManager.EnsureAsync` is called with the new definition
- **Then** `ViewExists`/`ViewExistsAsync` returns true, the view is dropped and `CREATE VIEW` is issued from the new definition — queries read the new columns rather than the stale view

#### Scenario: MongoDB Ensure modifies an existing view

- **Given** a MongoDB view named `"order_summary"` already listed among the database's collections with `type: "view"`
- **When** `MongoViewManager.EnsureAsync` is called
- **Then** a `collMod` command with `viewOn` set to the primary source collection and the newly translated `pipeline` is run, and the `create` command is not

#### Scenario: MongoDB Ensure over a same-named ordinary collection sends create

- **Given** an ordinary MongoDB collection (not a view) named `"order_summary"`
- **When** `MongoViewManager.EnsureAsync` is called for a definition of that name
- **Then** the views-only existence check finds nothing, so the `create` command is run, and the server's refusal of an existing namespace propagates from `RunCommandAsync` unwrapped — the collection is neither modified nor replaced

A RavenDB map-reduce view index SHALL index every view column whose view property is a `string` with
`FieldIndexing.Exact`, so an ORDER BY on it is the term's order (TASK-912: measured, the default analyzer ordered
`a apple Banana Zebra` where C#'s Ordinal gives `Banana Zebra a apple`). MongoDB, Elasticsearch and Cosmos DB views
already order a string group key as C#, NULL first ascending (measured).

#### Scenario: RavenDB Ensure replaces the index

- **Given** a RavenDB static index named `"order_summary"` built from an older definition
- **When** `RavenViewManager.EnsureAsync` is called with a new definition
- **Then** a `PutIndexesOperation` carrying the newly translated `Maps` (and `Reduce`, when the definition has aggregates) is sent, overwriting the existing index

#### Scenario: A RavenDB map-only index stores its view fields

- **Given** a definition without aggregates
- **When** `RavenViewManager.EnsureAsync` builds the index definition
- **Then** no `Reduce` is set and every field selector's `ViewProperty` gets `IndexFieldOptions { Storage = FieldStorage.Yes }`, so the store can project the view from the index — a map-only index otherwise answers with the source documents, and a renamed or joined field never reached the view

#### Scenario: RavenDB collections are named by the store's convention

- **Given** a `RavenViewManager` over a document store
- **When** the index is translated
- **Then** `RavenViewTranslator.TranslateToMapReduce(definition, documentStore.Conventions.GetCollectionName)` is used, so the map reads `docs.Orders` for `Order` under Raven's default convention rather than `docs.Order`, a collection no Birko-stored document is in

### Requirement: Persistent-view Ensure on ElasticSearch creates or replaces an empty destination index

The system SHALL, on `ElasticSearchViewManager.EnsureAsync` for a `Persistent` definition,
resolve the index through `ElasticSearchViewIndexResolver.Resolve(definition)` (the
lower-cased view name), delete it with `Indices.DeleteAsync` when `Indices.ExistsAsync` reports it exists
(`InvalidOperationException`, "Failed to replace view index '<index>': it could not be deleted…", when that fails), and
create it with `Indices.CreateAsync` and no mappings or settings (dynamic mapping), throwing
`InvalidOperationException` ("Failed to create view index '<index>'. DebugInfo: …", the NEST `OriginalException` as
inner exception) when the create response is invalid or carries an original exception. So Ensure replaces an existing
index, as the SQL, MongoDB and RavenDB managers replace their view, and whatever an external process (a transform, a
reindex or a background job) wrote into it is gone; it SHALL NOT populate the index (TASK-1138, the user's decision: an
existing index was left as it was, so a changed definition never reached it).

#### Scenario: ElasticSearch Ensure creates a missing view index

- **Given** a `Persistent` definition named `"Order_Summary"` and no index `"order_summary"`
- **When** `ElasticSearchViewManager.EnsureAsync` is called
- **Then** `Indices.CreateAsync("order_summary", c => c)` is issued and the new index holds no documents

#### Scenario: ElasticSearch Ensure replaces an existing index

- **Given** an index `"order_summary"` that already exists and holds documents an external process wrote
- **When** `ElasticSearchViewManager.EnsureAsync` is called with a definition of that name
- **Then** the index is deleted and created again, empty (TASK-1138: it was left untouched)

#### Scenario: A failed index create surfaces

- **Given** a cluster that rejects the index create
- **When** `ElasticSearchViewManager.EnsureAsync` is called for a missing `Persistent` view index
- **Then** an `InvalidOperationException` is thrown whose message names the index and includes the NEST `DebugInformation`

### Requirement: View manager name validation and idempotent teardown

The system SHALL, in every backend's `DropAsync` and `ExistsAsync`, throw `ArgumentException`
for a null, empty or whitespace view name; of the five `RefreshAsync` implementations only
`ElasticSearchViewManager`'s validates the name, the SQL, MongoDB, RavenDB and Cosmos DB
no-ops returning `Task.CompletedTask` without inspecting it. The system
SHALL throw `InvalidOperationException` with the message "View name is required for
persistent views." from `EnsureAsync` when a non-`OnTheFly` definition resolves to no name
(SQL, MongoDB, ElasticSearch, RavenDB). `DropAsync` SHALL treat a missing artifact as
success on ElasticSearch (HTTP 404) and MongoDB (no collection of that name is listed). On
MongoDB, `DropAsync` and `ExistsAsync` SHALL mean **views only**: `ExistsAsync` filters the
listing by `type: "view"`, and `DropAsync` of an ordinary collection SHALL throw
`InvalidOperationException` rather than drop it. On Cosmos DB, where no container is ever a
view, `DropAsync` SHALL do nothing and `ExistsAsync` SHALL always return `false`, neither
contacting the database once the name is validated. `EnsureAsync` SHALL throw
`ArgumentNullException` (parameter `definition`) for a null definition on every backend (TASK-1140: the SQL and
MongoDB managers read `definition.QueryMode` unchecked and failed with a `NullReferenceException`).

#### Scenario: A null definition is refused alike

- **Given** each of the five `IViewManager` implementations
- **When** `EnsureAsync(null!)` is called
- **Then** each throws `ArgumentNullException` with parameter name `definition` (TASK-1140: `SqlViewManager` and
  `MongoViewManager` threw `NullReferenceException`)

#### Scenario: Blank view name is rejected

- **Given** any of the five `IViewManager` implementations
- **When** `DropAsync("   ")` or `ExistsAsync("")` is called
- **Then** an `ArgumentException` is thrown with parameter name `viewName`

#### Scenario: Dropping a non-existent ElasticSearch view index succeeds

- **Given** no index named `"order_summary"` exists
- **When** `ElasticSearchViewManager.DropAsync("order_summary")` is called and the delete response carries `ServerError.Status == 404`
- **Then** the method returns normally instead of throwing

#### Scenario: Dropping a Cosmos view touches nothing

- **Given** any valid name, whether or not a container of that name exists
- **When** `CosmosViewManager.DropAsync("order_summary")` is called
- **Then** the method returns normally without calling `DeleteContainerAsync`, and `ExistsAsync("order_summary")` returns `false`

#### Scenario: Drop never deletes a same-named real collection or container

- **Given** a MongoDB collection (not a view) named `"Order"`, or a Cosmos container named `"Order"`
- **When** `MongoViewManager.DropAsync("Order")` or `CosmosViewManager.DropAsync("Order")` is called
- **Then** MongoDB throws `InvalidOperationException` ("'Order' is a collection, not a view; DropAsync drops only views.") and Cosmos DB does nothing — the data collection / container and its documents survive. The name derived for an unnamed view is the source collection's, so both used to delete data

### Requirement: Refresh is a no-op on every backend except ElasticSearch

The system SHALL implement `RefreshAsync` as an immediately-completed no-op on
`SqlViewManager`, `MongoViewManager`, `RavenViewManager` and `CosmosViewManager`, and on
`ElasticSearchViewManager` SHALL issue an index refresh against `viewName.ToLowerInvariant()`
and throw `InvalidOperationException` when the response is invalid or carries an original
exception.

#### Scenario: SQL refresh does nothing even for a materialized view

- **Given** a PostgreSQL materialized view backing a persistent definition
- **When** `SqlViewManager.RefreshAsync("order_summary")` is called
- **Then** `Task.CompletedTask` is returned and no `REFRESH MATERIALIZED VIEW` statement is executed; `SqlViewManager.RefreshAsync` is `virtual`, so a subclass that manages a materialized view overrides it, and a call through `IViewManager` or the base type reaches the override (TASK-1139: it was not `virtual`, so a subclass could only re-implement the interface method)

#### Scenario: ElasticSearch refresh lowercases the name and surfaces failure

- **Given** an ElasticSearch cluster that rejects a refresh of index `"order_summary"`
- **When** `ElasticSearchViewManager.RefreshAsync("Order_Summary")` is called
- **Then** the refresh targets `"order_summary"` and an `InvalidOperationException` is thrown whose message includes the NEST `DebugInformation`

### Requirement: Read-only view query contract

The system SHALL expose views through `IViewStore<TView>` only, offering
`QueryAsync(filter, orderBy, limit, offset, ct)`, `QueryFirstAsync(filter, ct)` returning
`null` when nothing matches, and `CountAsync(filter, ct)` returning a `long`; there SHALL be
no create, update or delete operation on a view store. A `null` filter SHALL mean
"no restriction" in every backend.

#### Scenario: No filter means all rows

- **Given** any `IViewStore<TView>` implementation
- **When** `QueryAsync()` is called with all arguments defaulted
- **Then** no predicate is applied: SQL passes `conditions == null`, MongoDB adds no `$match` stage, ElasticSearch uses `MatchAllQuery`, RavenDB omits the `Where` call and Cosmos DB appends no `WHERE` clause

#### Scenario: QueryFirstAsync on an empty result returns null

- **Given** a view whose filter matches nothing
- **When** `QueryFirstAsync(filter)` is called
- **Then** `null` is returned (SQL `FirstOrDefault`, MongoDB `results.FirstOrDefault()` guard, ElasticSearch `results.FirstOrDefault()`, Raven `FirstOrDefaultAsync` — or `null` at once when its rewritten filter matches nothing, and `FirstOrDefault()` over the filtered single row for an ungrouped aggregate view — Cosmos `FirstOrDefault()` over the collected rows)

#### Scenario: An ungrouped aggregate view is never empty

- **Given** an aggregate view with no `GroupBy` (for example only `Count` and `Sum`) over a source with no documents
- **When** `QueryAsync()`, `QueryFirstAsync()` or `CountAsync()` is called with no filter
- **Then** one row is answered — `QueryFirstAsync` returns it rather than `null` and `CountAsync` returns `1` — with `Count` and `Sum` `0` and every other aggregate `null` in a nullable view property and the type's default in a
  non-nullable one, on every backend (TASK-1144, the user's decision: MongoDB wrote BSON null, which a non-nullable
  property cannot take, and SQL refused it; MongoDB now drops such a null before reading the row): MongoDB runs the `$group` inside a `$facet` and replaces an empty result with that row (`$ifNull`), RavenDB substitutes the row when its map-reduce index has no result and then applies the filter in memory. MongoDB and RavenDB used to answer no row (TASK-886)
### Requirement: SQL view translation

The system SHALL translate a `ViewDefinition` into SQL `View` metadata by resolving each
referenced source type through `DataBase.TryLoadTable`, and SHALL fail fast with an exception
rather than silently dropping a column or a join, specifically: `ArgumentNullException` for a
null definition; `NotSupportedException` when a `GroupBy` field is not also `Select`ed, or
when a join's type is not `Inner`, `LeftOuter` or `Cross` (an unknown type used to map to
`Cross`, whose condition is not rendered), or when a field selects a nested member (`IsNested`, TASK-843: a table has
a column only for a top-level property, and the last name used to read the row's top-level column of that name);
`InvalidOperationException` for an unmapped source type, an unmapped source property, a
missing public instance view property, or a `Count(*)` whose base table has no primary-key or NOT NULL column
(TASK-887). A join whose two key columns both hold strings SHALL be marked to compare exactly
(`DataBase.MarkOrdinalJoin`, TASK-895), as a LINQ join compares.

#### Scenario: GroupBy without a matching Select is rejected

- **Given** a definition, constructed directly rather than through the builder (which now refuses this shape first), grouping by `Order.Status` where `Status` is not in `Fields`
- **When** `SqlViewTranslator.Translate` runs
- **Then** a `NotSupportedException` explains that the SQL view backend derives `GROUP BY` from the projected non-aggregate fields, so the group-by field must also be selected

#### Scenario: Unmapped source property is rejected

- **Given** a field selector referencing `Order.Nonexistent`
- **When** `SqlViewTranslator.Translate` runs
- **Then** an `InvalidOperationException` reads "View field '<view prop>' references unmapped source property 'Order.Nonexistent'."

#### Scenario: Count(*) counts by a column that is never NULL

- **Given** an aggregate clause with `Function == Count` and `SourceProperty == null` over table `Order`
- **When** the translation runs
- **Then** the table's first primary-key field, else its first NOT NULL field, is used as the base column for the `COUNT` function field, and an `InvalidOperationException` reads "View aggregate '<view prop>' counts the rows of '<table>', which has no primary key or NOT NULL column to count them by. (TASK-887)" when it has neither. It used to count the first entry of `table.Fields.Values`, so a group whose rows held NULL in that column counted 0 (TASK-887, measured on all four providers)

#### Scenario: Two aggregates of the same function both survive translation

- **Given** a definition with `Sum(Order.Total) → TView.TotalSpent` and `Sum(Order.Tax) → TView.TotalTax` — the same SQL function over one table
- **When** `SqlViewTranslator.Translate` runs
- **Then** both aggregates are added to `View.Tables[…].Fields` under their **view property** keys (`TotalSpent`, `TotalTax`), so `GetPersistentViewSelectFields()` exposes both. Keying by the SQL function name would collide on `"SUM"`, and the second aggregate would be dropped with no column, no exception and no log entry, its property reading back as `default(T)`

#### Scenario: Two view properties projecting one source column both survive translation

- **Given** a definition with `Select(Person.Name → TView.DisplayName)` and `Select(Person.Name → TView.SortName)` — two view properties over one source column, which `ViewDefinitionBuilder.Build` does not reject
- **When** `SqlViewTranslator.Translate` runs
- **Then** both fields are present, keyed by their **view property** (`DisplayName`, `SortName`). Keying a non-aggregate by its source column name would put both under `"Name"` and the second would never populate

#### Scenario: An aggregate whose view property matches a neighbouring column's source name survives

- **Given** a definition selecting `Order.Total → TView.OrderTotal` alongside `Sum(Order.Amount) → TView.Total` — the aggregate's view property coincides with the non-aggregate's source column name
- **When** `SqlViewTranslator.Translate` runs
- **Then** both fields are present in the view metadata and read back their own values on the persistent path (the `OnTheFly` path has its own PostgreSQL defect, TASK-211). A per-table dictionary keyed by view property for aggregates and by source column for non-aggregates puts two namespaces in one key space, and whichever field is added second is lost

#### Scenario: A persistent view's columns are its view properties, spelled the way the read spells them

- **Given** any persistent (or `Auto`) view, aggregate or not
- **When** its DDL is generated and later read back
- **Then** all four producers of a column identifier agree on one rule — **quote table identifiers, never quote column identifiers**: the DDL projection qualifies with a quoted table and a bare column (`"AvPersons".Name`), aliases **every** column bare by its view property (`AS OrderCount`, `AS PersonName`), the join `ON` clause quotes only its table half, the persistent read selects those bare names, and the persistent `ORDER BY` interpolates the same bare view-property key. `GetPersistentViewSelectFields()` returns the **view property** for every column, aggregate or not

#### Scenario: A persistent view round-trips on PostgreSQL

- **Given** a persistent view over PascalCase models on PostgreSQL — the only supported provider that case-folds an unquoted identifier
- **When** the view is created and queried
- **Then** it is created and returns its rows. Previously it could not be created at all: base-table DDL emits column definitions bare so every base column is folded, and the view DDL emitted an unquoted table qualifier (`missing FROM-clause entry for table "avpersons"`), a quoted join column (`column AvOrders.PersonId does not exist`) and a quoted read (`column "Name" does not exist`) — three failures in front of one another, so no SQLite-passing test could observe any of them

#### Scenario: Two view properties over one source column get distinct output columns

- **Given** `Select(Person.Name → DisplayName)` and `Select(Person.Name → SortName)` on a persistent view
- **When** its DDL is generated
- **Then** each column is aliased by its own view property, so the view has two distinct output names. Aliasing only aggregates left both under the source column name — one duplicated identifier, which the persistent read (selecting by name) bound twice to the first column, and which MSSql and PostgreSQL reject outright at `CREATE VIEW`

### Requirement: An attribute-declared SQL view is built from its attributes alone

The system SHALL build `DataBase.LoadView(viewType)` from the type's `[View]` and `[ViewField]` / aggregate attributes
alone, so concurrent first loads of one view type all build the same view. It SHALL NOT take a view field from the
field cache by source column name (TASK-666: a build that ran while a concurrent one had cached its fields took
`COUNT(Orders.Guid) AS OrderCount` as the first cached field named `Guid`, rendering `"Orders".Guid AS CustomerId`;
seen on CI after `ViewCacheConcurrencyTests`' 64 concurrent first loads).

#### Scenario: A rebuild while the fields are cached keeps the aggregate

- **Given** a view with `[ViewField(Customer, Guid)] CustomerId` and `[CountField(Order, Guid)] OrderCount`, loaded once (its fields are cached) and then dropped from the view cache
- **When** `LoadView` builds it again
- **Then** its select SQL contains `COUNT(` and `AS OrderCount`, never `"Orders".Guid AS CustomerId`

### Requirement: SQL view store execution

The system SHALL execute SQL view queries through the connector, preferring genuine async
I/O — `SelectAsync` / `SelectCountAsync` on an `AbstractAsyncConnector`, threading the
`CancellationToken` — and falling back to synchronous `Select` / `SelectCount` otherwise;
SHALL parse the filter with `DataBase.ParseConditionExpression` inside a per-call
`DataBase.ScopeFieldResolver` scope that resolves `TView`'s properties against this store's own
view fields, refusing a filter on an aggregate view property with `NotSupportedException`
(it would need `HAVING`); SHALL translate
`OrderBy<TView>` to a `Dictionary<string,bool>` (view property name → descending), returning
`null` when there are no sort fields — the connector resolves those keys against the view's
fields, so the store passes them through unvalidated on purpose (see *View sort keys are
resolved against the view's field metadata, per path*); SHALL check the token with `ThrowIfCancellationRequested`
before each operation; and SHALL materialize each row by reading reader columns
**positionally** against `View.GetTableFields()`.

#### Scenario: Async connector threads the cancellation token

- **Given** a `SqlViewStore` over an `AbstractAsyncConnector`
- **When** `QueryAsync(filter, orderBy, 10, 20, ct)` is called
- **Then** `SelectAsync(view, transform, conditions, orderFields, 10, 20, ct)` is enumerated and its items are collected

#### Scenario: QueryFirstAsync requests exactly one row and no ordering

- **Given** any `SqlViewStore`
- **When** `QueryFirstAsync(filter)` is called
- **Then** the select is issued with `orderBy == null`, `limit == 1`, `offset == null`

#### Scenario: Row materialization is positional

- **Given** a view whose `GetTableFields()` order differs from the reader's column order
- **When** the transform function runs
- **Then** field *i* reads reader column *i* for `i < min(tableFields.Length, reader.FieldCount)` — the mapping is by ordinal, not by column name, and surplus reader columns are ignored

#### Scenario: A non-TView row throws on both paths

- **Given** a select that yields an object that is not a `TView`
- **When** either path runs
- **Then** `InvalidCastException` is thrown. The async path skipped it while the sync path threw (TASK-180, SH-L362); the
  transform function makes a `TView`, so neither is expected

#### Scenario: A non-null filter is resolved against the view's own fields

- **Given** a `SqlViewStore<OrderSummary>` built from a portable definition and the filter `v => v.Status == 3`
- **When** `DataBase.ParseConditionExpression` resolves `Status` against the lambda's parameter type `OrderSummary`
- **Then** the scoped resolver — consulted ahead of `TryLoadTable(typeof(OrderSummary))` and the process-wide `ResolveFieldSelectName` hook — finds the view field whose `Property.Name` is `Status` and answers `field.GetSelectName(withTableName)`, so a plain portable view POCO with no SQL mapping attributes is filterable. The scope is an `AsyncLocal` disposed when parsing ends (the conditions are materialised inside it), so nothing is registered process-wide. A property no view field carries falls through to the default resolution. Previously every filtered query on a portable view failed with `InvalidOperationException("Condition name cannot be null or empty")`

#### Scenario: A filter on a Persistent or Auto view names the view's own columns

- **Given** a view renaming `Person.Name` to `TView.PersonName`, read Persistent (or Auto once the view exists), single-source or joined and grouped, through `SqlViewStore` or the attribute-declared `SelectView(Type, …)` / `SelectCountView`
- **When** it is queried or counted with `v => v.PersonName == "p2"`
- **Then** the conditions, parsed for the on-the-fly SELECT (`Persons.Name`), are resolved by `DataBase.ResolveViewConditions` in the connector's view funnels, beside `ResolveViewOrderFields` once `usePersistent` is known: each source name a view field knows (qualified or not, and the other column of a field-to-field comparison, inside groups too) becomes that field's persistent column, the view property. A name that is already a persistent column, or that no field knows, passes through; an unqualified source name two fields share with different columns is refused with `ArgumentException`; the caller's conditions are not modified; the on-the-fly path is untouched. Measured live on SQLite, PostgreSQL, MySQL and SQL Server (TASK-639): before, every filtered read and count of such a view failed ("no such column: Persons.Name", 42P01, "could not be bound")

#### Scenario: A computed filter runs on the fly and is refused by name on a persistent view

- **Given** a view filter that computes over a column (`v => v.Amount * 2 > 10`, `COALESCE`, `CASE`, `Math.Round`), on
  either side of the comparison
- **When** it is read or counted
- **Then** on the on-the-fly path it runs (TASK-858: since TASK-857 every such `SqlViewStore` filter threw "Cannot
  translate operand" on all four providers); on the Persistent or Auto-persistent path `ResolveViewConditions` refuses
  it before anything runs with `NotSupportedException` reading "View '<name>': the filter computes '<column>' over the
  view's source columns, which a persistent view does not have. …", since a computed fragment's columns cannot be
  renamed. A resolved condition is a `Condition.Copy` of the original (its comparison and nullability kept) with the
  value-fragment re-renders cleared. A case fold (`ToLower()` / `ToUpper()` and their invariant forms) of a plain column
  is the one fragment that is renamed: it folds the view's column through the provider's `CaseFold` (TASK-890); a fold
  of a computed value is still refused

#### Scenario: A filter on an aggregate view property is refused

- **Given** a view whose `Sum` of `Order.Total` targets `TView.Total`, and the filter `v => v.Total > 1000m`
- **When** the filter is parsed
- **Then** a `NotSupportedException` reads "A filter on aggregate view property '<TView>.Total' would need HAVING, which view filters do not emit." — the condition is never rendered as a `WHERE` on the pre-aggregation rows

#### Scenario: Order-by keys are resolved against the view's fields, per path

- **Given** an aggregate view whose `Sum` of `Order.Total` targets `TView.Total`, queried with `OrderBy<TView>.By(v => v.Total)`
- **When** the select command is built
- **Then** the key is resolved by `DataBase.ResolveViewOrderFields` before it reaches the clause, and the resolved form follows the path: on the on-the-fly path the aggregate as the connector's dialect renders it, `ORDER BY COALESCE(SUM(Order.Total), 0) ASC` (what that SELECT list projects, aliased `as Total` — the aggregate's view property, read off `AbstractField.Property`; TASK-892 passes `FragmentDialect` to both), and on the persistent path `ORDER BY Total ASC` — emitted bare, matching the bare `AS Total` alias the view DDL creates and the bare persistent SELECT list (TASK-209 brought all three into line). Before resolution existed the raw key was interpolated, so neither an aggregate nor a renamed view property matched an emitted column

### Requirement: View sort keys are resolved against the view's field metadata, per path

`OrderBy<TView>` carries **view property names** — `SqlViewStore.TranslateOrderBy` copies
`OrderByField.PropertyName` across, and `ByName` accepts an arbitrary caller string — while both view
`ORDER BY` emit sites interpolate their keys into `CommandText` unparameterised
(`CreatePersistentViewSelectCommand`, and the entity builder reached via
`CreateSelectCommand(DbCommand, Tables.View, …)`).

The system SHALL therefore resolve every view sort key through the view's field metadata before it reaches
either clause, in `Select(Tables.View, …)` / `SelectAsync(Tables.View, …)` — the one method every view read
passes through, and the only one that knows which path will run. It SHALL match on view property name first
— compared `Ordinal`, so case-sensitively — and then on source column name compared `OrdinalIgnoreCase`, and
SHALL throw `ArgumentException` naming the key and the view when neither matches. Because the emitted
identifier is always a name read out of that metadata, caller-supplied text cannot reach the clause. Unlike
the entity funnel's `ResolveOrderFields`, there is no third resolver hook: these two lookups are the whole
whitelist.

The system SHALL additionally throw `ArgumentException` naming every unresolved key when sort keys are
supplied but the view exposes no fields, rather than emitting them unresolved. A null or whitespace-only key
SHALL match nothing and raise the same unresolved-key error. Where two keys resolve to the same identifier —
a view property and its own source column are both accepted — the system SHALL collapse them into one clause
entry (last direction wins) rather than throwing.

The resolved form SHALL follow the path, because the two expose their columns under different names:
**on-the-fly** → `field.GetSelectName(true, dialect)`, the `Table.Column` form `View.GetSelectFields()` always
projects, an aggregate rendered by the connector's `FragmentDialect` as the SELECT renders it (TASK-892);
**persistent** → `field.Property != null ? field.Property.Name : field.Name` for **every** field,
aggregate or not, matching `GetPersistentViewSelectFields()` and the bare `AS <ViewProperty>` alias the view
DDL emits for every column (TASK-209). The `Property != null` arm is load-bearing rather than defensive:
`AbstractField.Property` is declared non-nullable but is assigned by the view builders, and a key matched on
`Name` alone can reach this point, so a field with no `Property` SHALL fall back to its source name instead of
raising `NullReferenceException` from a sort. The resolved identifier SHALL NOT be quoted on either path,
matching both the on-the-fly and the persistent SELECT lists ("quote tables, never quote columns").

On a view with aggregate fields, when a dialect is supplied (the connector funnels pass theirs), a key that resolves to
a string group key (a non-aggregate column whose view property is a `string`) or to a `MIN` / `MAX` of a string column
SHALL be replaced by the dialect's `OrdinalOrderTerms` of the resolved name — the Ordinal key, preceded by a NULL-first
`CASE WHEN … IS NULL THEN 0 ELSE 1 END` term on a provider that sorts NULL last — each carrying the key's direction, so
the rows come back in C#'s Ordinal order, as the store's `Aggregate` orders them (TASK-909); a provider with no Ordinal
key SHALL refuse with `NotSupportedException`. Any other key of an aggregating view that can be NULL (an aggregate other
than `COUNT`, a group key whose property is nullable) SHALL be preceded by the same NULL-first term
(`NullFirstOrderTerms`, TASK-912: measured, PostgreSQL put NULL last on the fly and persistent). A non-aggregating view's
string keys are emitted unchanged.

#### Scenario: Sorting by a renamed view property works

- **Given** a view projecting `Person.Name` as the view property `PersonName`, queried with `OrderBy<TView>.By(v => v.PersonName)`
- **When** the read is enumerated
- **Then** the on-the-fly clause is `ORDER BY Persons.Name ASC` and the persistent clause is `ORDER BY PersonName ASC` (the view's own column since TASK-209), and the rows come back sorted. Before resolution both raised `no such column: PersonName` — so sorting a view by one of its own properties did not work at all, and only `ByName("<source column>")` did

#### Scenario: An injection payload is rejected on both paths

- **Given** `OrderBy<TView>.ByName("Name; CREATE TABLE Pwned (x INTEGER); --")`
- **When** the read is enumerated, on either the on-the-fly or the persistent path
- **Then** `ArgumentException` is thrown, no command runs and no such table is created. Before resolution the text reached `CommandText` verbatim on **both** paths and **the table was created**; the trailing ` ASC` the builders append is neutralised by the comment

#### Scenario: The expression-keyed connector overloads pass the view property name

- **Given** `SelectView<TView,P>(…)` or `Select<TView,P>(Tables.View, …)` with an expression-keyed order dictionary
- **When** the keys are prepared
- **Then** `DataBase.GetViewOrderKey` yields the member's own name — the view property — and resolution happens once in the funnel. Pre-resolving at these overloads (as they did, via `GetViewField(...).GetSelectName(true)`) could only ever suit one of the two paths, and it emitted the qualified source column, which a persistent view does not have

#### Scenario: A source column the view does not project is not a legal sort key

- **Given** a view that joins `Order` but selects only `Order.Guid` and `Person.Name`, queried with `OrderBy<TView>.ByName("Amount")`
- **When** the read is enumerated
- **Then** `ArgumentException` is thrown — resolution is scoped to what the view exposes, not to every column its source tables have

#### Scenario: The two lookups disagree on case, deliberately

- **Given** a view whose property is `PersonName` over source column `Name`, queried with
  `OrderBy<TView>.ByName("personname")`
- **When** the key is resolved
- **Then** the property lookup compares `Ordinal` and misses, then the source-column lookup compares
  `OrdinalIgnoreCase` and also misses (`personname` ≠ `Name`), so `ArgumentException` is thrown — whereas
  `ByName("NAME")` resolves via the case-insensitive column lookup. A view property must be named exactly;
  a source column need not be

#### Scenario: A view exposing no fields rejects its sort keys

- **Given** a non-empty sort dictionary and a view whose `GetTableFields()` yields nothing (or is null)
- **When** `ResolveViewOrderFields` runs
- **Then** `ArgumentException` is thrown naming every supplied key and reporting that the view exposes no
  fields — the keys are never emitted unresolved, which is what stops this path becoming a hole around the
  whitelist

#### Scenario: A blank sort key is an unresolved key

- **Given** `OrderBy<TView>.ByName("")` or `ByName("   ")`
- **When** the key is resolved
- **Then** `MatchViewOrderField` returns null on the `IsNullOrWhiteSpace` check before examining any field,
  so the caller raises the same unresolved-key `ArgumentException`

#### Scenario: A view property and its source column collapse to one clause entry

- **Given** a sort naming both the view property `PersonName` and its source column `Name`, which resolve to
  the same identifier on the queried path
- **When** the keys are resolved
- **Then** the resolved dictionary is written with the indexer rather than `Add`, so one entry survives
  carrying the later direction; no duplicate-key `ArgumentException` is raised

#### Scenario: An aggregate field with no view property sorts by its source name

- **Given** a persistent-view query whose sort key matched an aggregate field on `Name` alone, that field's
  `Property` being unset
- **When** the resolved form is computed
- **Then** `field.Name` is emitted rather than dereferencing the null `Property` — the persistent branch tests
  `Property != null` before preferring the view property, so a sort cannot throw `NullReferenceException`

#### Scenario: A non-property sort expression is rejected at the key-extraction step

- **Given** an expression-keyed order dictionary whose selector is not a property access (for example
  `v => v.Compute()`), or a null expression
- **When** `DataBase.GetViewOrderKey` runs
- **Then** a null expression raises `ArgumentNullException` and a non-property selector raises
  `ArgumentException` naming the expression — the failure is at key extraction, before any resolution or
  command building

#### Scenario: An aggregating view sorted by a string group key is in Ordinal order (TASK-909)

- **Given** a view grouping by `Person.Name → TView.PersonName` with a `COUNT` field, queried on any provider with
  `OrderBy<TView>.By(v => v.PersonName)`
- **When** the key is resolved
- **Then** the clause orders by the provider's Ordinal key of the column (on the persistent path, of `PersonName`) rather
  than the column itself, so `"Banana"` sorts before `"apple"` and NULL first ascending, on every provider. Measured
  before: every provider ordered such a view in the column's collation, on the fly and persistent

### Requirement: Attribute-declared SQL view metadata

The system SHALL build `DataBase.LoadView(type)` from the type's `[View]` attributes
(`AllowMultiple`) and its public instance properties' `[ViewField]` / `[SumField]` / `[AvgField]` /
`[MinField]` / `[MaxField]` / `[CountField]` attributes, and cache the result per type. For each
`[View]` whose two model types load as tables, it SHALL add a join from `ModelLeft`'s table to
`ModelRight`'s: a field-to-field condition when both `ModelProperyLeft` and `ModelProperyRight` are
strings naming a mapped property, a field-to-constant condition when only one does (the other
argument is the value), and no join when neither does. The join type SHALL be `LeftOuter` for
`ViewConnect.Check` and `Inner` for `ViewConnect.CheckExisting` and the default `ViewConnect.None`
(TASK-626). A join condition whose column and other side (a column, or the constant's type) are both strings SHALL be
marked to compare exactly (`MarkOrdinalJoin`, TASK-895). A non-aggregate view field SHALL be the source
field(s) from `LoadField`, re-pointed at the view property; an aggregate one SHALL be a `FunctionField` keyed by
the view property. The view's
`QueryMode` SHALL come from the first `[View]` attribute (default `OnTheFly`), its `Name` from the
first attribute's non-empty `Name`, otherwise the distinct table names concatenated. A `[ViewField]`'s
own `name` argument SHALL have no effect on the built view. A type yielding no table — no `[View]`
attribute, or no field that resolves — SHALL make `LoadView` return `null` (uncached); the
`TableAttributeException("No view attributes in type")` branch is unreachable. `ReadView` SHALL throw
`TableAttributeException` when the data object's type has no view. The view field resolver SHALL be
registered as `DataBase.ResolveFieldSelectName` by a module initializer, idempotently, so the first
`ToConditions<TView>` in a process resolves view fields (TASK-111).

#### Scenario: Default ViewConnect is an inner join

- **Given** `[View(typeof(Customer), typeof(Order), "Guid", "CustomerGuid")]` with no `connect` argument
- **When** `LoadView` builds the view
- **Then** its single join is `JoinType.Inner` with condition `Customers.Guid = Orders.CustomerGuid` — it used to be `Cross`, whose condition was not rendered, answering the cartesian product

#### Scenario: Check is a left outer join

- **Given** the same attribute with `ViewConnect.Check`
- **When** `LoadView` builds the view
- **Then** the join is `JoinType.LeftOuter`

#### Scenario: Name defaults to the concatenated table names

- **Given** `[View]` attributes with no `Name` over tables `Customers` and `Orders`
- **When** `LoadView` builds the view
- **Then** `Name` is `"CustomersOrders"`; with `Name = "customer_orders"` on the first attribute it is `"customer_orders"`

#### Scenario: A type with no view attributes yields null

- **Given** a class with no `[View]` attribute
- **When** `LoadView` runs
- **Then** `null` is returned rather than an exception, so `SelectView` over it yields no rows and `SelectCountView` returns `0`

### Requirement: View field metadata is keyed by the view property

The system SHALL store each `Tables.View` field in its table's dictionary under the **view property**
it populates (`field.Property.Name`, falling back to `field.Name` when no property is attached), or
under an explicit `name` passed to `AddField`; a table is created on first use. Re-adding a field equal
by value (same type, `Name`, `IsAggregate`, property name and declaring type) SHALL be a no-op, and a
different field under a taken key SHALL throw `FieldAttributeException` naming both (TASK-207).
`AddJoin` SHALL merge the conditions of a join with the same `Left`, `Right` and `JoinType` into the
existing join, and append any other. The constructor SHALL derive `Name` from the table names only when
no name is supplied (CR-M147). `GetPersistentViewSelectFields()` SHALL return, by position, the view
property (else `Name`) of every field of every table; `HasAggregateFields()` SHALL be true when any
table has an aggregate field. The SELECT list (`GetSelectFields`), the persistent column list and the row reader's field
list (`GetTableFields`) SHALL walk one shared column order — each table's columns, in table order — so field *i* is
always column *i* (TASK-887: each walked the tables on its own).

#### Scenario: Two view properties over one source column are two fields

- **Given** `[ViewField(typeof(Person), "Name")] DisplayName` and `[ViewField(typeof(Person), "Name")] SortName`
- **When** both are added
- **Then** the table holds keys `DisplayName` and `SortName`, both with source `Name`

#### Scenario: A key collision is refused

- **Given** a view whose table already holds key `Total` for one field
- **When** `AddField` presents a different field under `Total` (an explicit `name`, or `AddTable` of source fields)
- **Then** `FieldAttributeException` is thrown — the second field is not dropped silently

#### Scenario: A repeated [View] attribute re-adds fields idempotently

- **Given** a view type with three `[View]` attributes, so `LoadView`'s per-property loop runs three times and presents fresh `AbstractField` instances
- **When** the fields are added
- **Then** each later add is recognised as the same field by value and nothing is thrown or duplicated

### Requirement: Aggregate view columns are typed by function and source

The system SHALL create an aggregate view column as a `FunctionField` whose single parameter is the
source column name and whose `IsAggregate` is true: `COUNT` as an integer function and `AVG` as a
decimal function, each nullable exactly when the source column is; `SUM`, `MIN` and `MAX` typed by the
source field — integer, decimal, date-time, boolean and Guid sources giving the same-typed function
(nullable when the source is), a char source a `CharFunction` of its length, and a string source a
`StringFunction`, both typed non-nullable regardless of the source; any other source (`long`, `short`, `double`,
`float`, …) SHALL give a plain `FunctionField` carrying the source's `DbType` and nullability (TASK-887: it was a
`StringFunction`, read as text). Attribute-declared and portable views SHALL share this one factory
(`FunctionField.CreateFunctionField`), and it SHALL refuse with `NotSupportedException`, naming the view property, a
`COUNT`, `SUM` or `AVG` whose view property is not numeric (an integer, `decimal`, `double`, `float`, an enum, or a
nullable of one) and a `SUM` or `AVG` whose source column is not numeric (TASK-887). An aggregate attribute other
than the five SHALL throw `NotSupportedException`.

Every aggregate SHALL be read by the one sealed `FunctionField.Read` (TASK-887), whatever its class: into a numeric
view property the server's value is converted exactly to the property's type (`AggregateValue.Convert`, the rule the
store's `Aggregate` reads by too, TASK-892; SQLite's decimal text is parsed invariantly), refusing a fraction into an
integral property with `InvalidCastException` and an out-of-range value with `OverflowException`; into any other view
property (a `MIN` / `MAX`) the source column's own reader writes into the view property. A `NULL` (an aggregate with no
value) SHALL leave a non-nullable value-type property at its type's default and any other property `null` (TASK-1144,
the user's decision: it was refused with `InvalidCastException`, TASK-887; the store's `Aggregate` keeps that rule). Measured before TASK-887: a `long` `SUM`,
any `double` aggregate and an `AVG` into anything but a `decimal` threw on every provider, because the getter was
picked by function and source class.

The aggregate's SQL SHALL be rendered by the connector's dialect (`SqlValueFragmentDialect.Aggregate`, TASK-892), the
producer the store's `Aggregate` renders by: `COUNT(col)`; `SUM` as `COALESCE(SUM(col), 0)`, so a group of only NULLs
sums to 0 as LINQ does (it answered NULL on all four providers; SQLite sums a decimal with its exact
`birko_decimal_sum`); an integral `AVG` as C#'s `Average` computes it, the exact sum as a `long` converted to a double
once and divided by the count (`(SUM(CAST(col AS BIGINT)) * 1.0E0 / NULLIF(COUNT(col), 0))`, PostgreSQL a `DOUBLE
PRECISION` cast; TASK-898: it was `AVG(col * 1.0E0)`, which rounded each partial sum, measured on PostgreSQL 2^53, 1, 1
averaging to 3.0023997515803305E15 where C# answers 3.0023997515803315E15); and a string `MIN` / `MAX` in Ordinal order through the provider's Ordinal key (TASK-907). An `AVG` of a
`decimal` column, or into a `decimal` view property, SHALL answer as C#'s `Average` on every provider (TASK-898, the
user's decision; it was refused on the three servers): SQLite uses its exact `birko_decimal_avg`; on PostgreSQL, MySQL
and SQL Server the column is the text `"sum|count"` (`SqlValueFragmentDialect.ExactAverageText`: the `SUM` and the
`COUNT` concatenated), which the view reader divides in C# decimal, a count of 0 reading as no value; an `ORDER BY` on it
orders by the server's division of the two (`ExactAverageOrderKey`), in a persistent view by its alias. The order key's
division is the server's, so two averages equal to the server's division scale may order apart from C#. Without a
dialect (the migration generator with no connector) the portable dialect SHALL render the same base forms but refuse
nothing: a plain `AVG(col)`, and a plain string `MIN` / `MAX`, which follows the column's collation; the generator
refuses those itself (see migrations).

#### Scenario: Average over an integer column is read into its view property's type

- **Given** `[AvgField(typeof(Order), "Quantity")]` over a non-null integer column, into a `double` view property
- **When** the view is built and read
- **Then** the field is a `DecimalFunction` named `AVG`, rendered as the exact `long` sum over the count as a double
  (PostgreSQL: a `DOUBLE PRECISION` cast; TASK-898), and the value is converted to `double`; into an `int` property a fractional average throws
  `InvalidCastException`, and into a `decimal` property it is the exact `"sum|count"` column on PostgreSQL, MySQL and
  SQL Server, read as the C# decimal average (TASK-898)

#### Scenario: A decimal average in a server view answers and orders as C# does (TASK-898)

- **Given** `[AvgField]` over a `decimal` column on PostgreSQL, MySQL or SQL Server, groups averaging
  `1234567890123.456789`, `0.000001` and `1` (non-terminating), `9.5` and `-20.125`, and a group of only NULLs
- **When** the view is read on the fly or persistent, unsorted and sorted by the average descending
- **Then** each group reads `sum / count` in C# decimal (`411522630041.48559666666666667`, `-5.3125`), the all-NULL group
  reads no value, and the sorted read orders by the value; it was refused with `NotSupportedException`

#### Scenario: A non-numeric target of COUNT, SUM or AVG is refused at build (TASK-887)

- **Given** `[SumField(typeof(Order), "Note")]` over a string column, or `[CountField(…)]` into a `string` view property
- **When** `LoadView` (or `SqlViewTranslator.Translate`) builds the view
- **Then** `NotSupportedException` is thrown naming the view property, before any row is read

#### Scenario: A SUM of only NULLs reads 0 (TASK-892)

- **Given** `[SumField(typeof(Order), "Discount")]` over a nullable decimal column, into a `decimal?` view property
- **When** a group whose every `Discount` is `NULL` is read on any provider
- **Then** the view property is `0`, not `null`

#### Scenario: A nullable source gives a nullable aggregate column

- **Given** `[MaxField(typeof(Order), "ShippedAt")]` over a nullable date-time column
- **When** a row whose maximum is `NULL` is read
- **Then** the field is a `NullableDateTimeFunction` and the view property is set to `null`

#### Scenario: A string aggregate of only NULLs reads null (TASK-724)

- **Given** `[MinField(typeof(Person), "Nickname")]` over a nullable string column
- **When** a group whose every `Nickname` is `NULL` is read
- **Then** the field is a `StringFunction` and the view property is `null` (`GetString` threw)

### Requirement: The view SELECT body has one builder

The system SHALL build the `SELECT` that defines a view's body — used by `CREATE VIEW`, PostgreSQL
materialized views and SQL Server indexed views — in `ViewSelectSqlBuilder.BuildViewSelectSql(view,
quoteIdentifier, qualifyTableName, boolLiteral, dialect)`, throwing `ArgumentNullException` for a null view or quoting
delegate, `InvalidOperationException("View has no source table to select from.")` when no table has a
name and `InvalidOperationException("View must have at least one field.")` when nothing is projected. A
view with no join SHALL select from its one table (TASK-151). Each column SHALL be the table-qualified
projection with the table quoted and the column bare, aliased `AS <ViewProperty>` bare when the field
has a property (TASK-209); aggregates SHALL be projected without their own alias so only one `AS`
appears (TASK-129). The `FROM` SHALL list the tables no join brings in, each followed by its joins
grouped by right table and join type, the keyword from `Join.Keyword` (which refuses a `Cross` join with
conditions and an `Inner`/`LeftOuter` join without), and `ON (…)` conditions joined by `AND`: a
field-to-field condition as `"Left".Column = "Right".Column`, a constant condition as `"Table".Column =
<literal>` — a bool through the caller's `boolLiteral` (default `TRUE`/`FALSE`; the connector passes its
`ViewBoolLiteral`, `1`/`0` on SQL Server, which refused `TRUE`, measured, TASK-717), an invariant-culture number, or
a single-quoted string with its quotes doubled — and a constant condition with a null value omitted. A condition
marked to compare exactly (string keys, TASK-895) SHALL render through the dialect's `OrdinalTextEquality`, as the
on-the-fly read renders it, so the persistent view pairs the rows a LINQ join pairs; without a dialect the portable
one renders the plain `=`, which follows the collation. Aggregates SHALL be rendered by `dialect` (previous
requirement; TASK-892), the connector passing its `FragmentDialect`. An aggregate view SHALL end with
`GROUP BY` over its non-aggregate projections (`View.GetGroupByFields`, the one producer for the on-the-fly SELECT, its
count and this body), each text-typed one (its view property a `string` or a `char`, TASK-913) followed by the dialect's exact form of the
column (`OrdinalGroupTerms`), so the groups are C#'s Ordinal groups whatever the collation merges (TASK-911: SQL Server
made 13 groups of 20 distinct keys and MySQL 14, measured); without a dialect, or on a dialect with no exact form, the
column alone. `qualifyTableName` SHALL change only the `FROM`/`JOIN`
table token; the connector passes `ViewRelation`, which renders a schema-placed table as its relation
aliased by the quoted logical name (TASK-272).

#### Scenario: A grouped join view body

- **Given** a view joining `Customers` to `Orders` inner on `Guid = CustomerGuid`, selecting `Customers.Name → CustomerName` and `COUNT(Orders.Guid) → OrderCount`
- **When** the body is built with double-quote quoting and no dialect
- **Then** it reads `SELECT "Customers".Name AS CustomerName, COUNT("Orders".Guid) AS OrderCount FROM "Customers" INNER JOIN "Orders" ON ("Customers".Guid = "Orders".CustomerGuid) GROUP BY "Customers".Name` — one alias per column, tables quoted, columns bare

#### Scenario: A constant join condition is rendered as a literal

- **Given** a `[View]` whose right property is the string constant `"O'Brien"` rather than a mapped property
- **When** the body is built without a dialect
- **Then** the condition is `"Table".Column = 'O''Brien'`; a `true` constant renders `TRUE` (`1` on SQL Server) and `1.5` renders `1.5` under any culture. With a provider's dialect and a string column, the same literal is compared through that provider's `OrdinalTextEquality` (TASK-895)

#### Scenario: A string group key also groups by its exact form (TASK-911)

- **Given** an aggregate view grouping by `Customers.Name → CustomerName` (a `string`), built by a SQL Server or MySQL
  connector
- **When** the body (or the on-the-fly SELECT, or its count) is built
- **Then** its `GROUP BY` lists `"Customers".Name` followed by the provider's exact form of it, so `"a"` and `"A"`, or
  `ß` and `ss`, are two groups each answering its own text, as C# groups them

#### Scenario: A view with no table is refused

- **Given** a `Tables.View` with no named table
- **When** `BuildViewSelectSql` runs
- **Then** `InvalidOperationException("View has no source table to select from.")` is thrown

### Requirement: On-the-fly view read and count commands

The system SHALL build the on-the-fly view read through the entity `CreateSelectCommand` with the view's
`FROM` tables (`ViewFromTables`: the tables no join's right side names, or every table when there is no
join), `GetSelectFields()` with the aggregates rendered by the connector's `FragmentDialect` (TASK-892), the view's
joins, the conditions, the non-aggregate projections as `GROUP BY` (`GetGroupByFields`, with a string column's exact
form, TASK-911) when the view aggregates, and the resolved order, limit and offset; a null view SHALL throw
`ArgumentNullException`. A read whose source table is missing SHALL throw the database's error rather than yield no
rows (TASK-891: the view read paths pass `missingTableIsEmpty: false`; the table reader's empty answer is for a table a
store creates lazily, and nothing creates a view's source on a read). The on-the-fly count SHALL be
`SELECT COUNT(*) FROM (<inner>) birko_view_count`,
where the inner select projects the constant `1 AS birko_one` grouped as the view is (the same `GetGroupByFields`) —
or `COUNT(*) AS birko_one` with no grouping for an aggregate view with no non-aggregate field — so it counts the rows a
query returns (TASK-151).

#### Scenario: A grouped view counts its groups

- **Given** a view grouping 1 000 000 orders into 12 statuses
- **When** `SelectCount(view)` runs on-the-fly
- **Then** the inner select is grouped by the status column and the count is `12` — it used to count the joined source rows

#### Scenario: A whole-table aggregate counts one row

- **Given** a view whose only field is `SUM(Orders.Amount)`
- **When** it is counted on-the-fly
- **Then** the inner select is `SELECT COUNT(*) AS birko_one …` with no `GROUP BY`, and the count is `1`

### Requirement: Persistent-path selection and the view-existence cache

The system SHALL decide per read and per count whether to query the persistent view:
`OnTheFly` never, `Persistent` always, and `Auto` only when the view has a name and the existence check
answers true. The read and the count SHALL follow that decision alike: the count's extra "and the view has a name" test,
which fell back to counting on-the-fly with conditions already resolved to the persistent view's columns, is removed —
a view's name comes from its tables when none is given, so it could not be reached (TASK-724, rule 53). In `Auto` it
SHALL cache only a positive answer, per connector instance and view name, so a
`false` (absent) is re-checked on the next query (CR-M149); a failed probe throws rather than answering `false`
(TASK-901). A persistent read or count of an `Auto` view that fails with a missing-relation error naming that view (or
whose missing name the provider's wording does not reveal) SHALL forget the cached `true`
(`ForgetViewIfReportedMissing`, an exception filter that never catches), so the error still propagates and the next
read probes again (TASK-901); a missing source table, or a `Persistent` view, touches nothing.
`CreateView`, `DropView`, `CreateIndexedView` and `DropIndexedView` SHALL invalidate the name's cache
entry; `ClearViewExistsCache` and `InvalidateViewExistsCache` SHALL be public. The sync read and count funnels
SHALL use `ViewExists` for this check and the async ones `ViewExistsAsync` with the caller's token (TASK-717: the
async funnels called the sync check, measured). A null view SHALL
make the read yield nothing and the count return `0`.

#### Scenario: Auto falls back while the view is absent, then uses it

- **Given** an `Auto` view named `"order_summary"` that does not yet exist
- **When** it is read, the view is created through `CreateView`, and it is read again
- **Then** the first read runs on-the-fly, the existence check runs again on the second read (the `false` was not cached) and the second read queries the view

#### Scenario: Persistent never checks existence

- **Given** a `Persistent` view
- **When** it is read
- **Then** no existence check runs and the persistent command is issued — a missing view surfaces as the database's error

#### Scenario: A read over a missing view throws, and Auto probes again (TASK-891, TASK-901)

- **Given** an `Auto` view seen to exist (its `true` cached) and then dropped outside the connector, or a `Persistent`
  view never created
- **When** it is read (any of the read paths) or counted
- **Then** the database's missing-relation error propagates; it is never answered as zero rows (TASK-891: the reads
  answered 0 rows on all four providers while `CountAsync` threw, measured). For the `Auto` view the cached `true` is
  forgotten, so the next read probes, finds no view and runs on-the-fly (before TASK-901 every later read failed until
  `InvalidateViewExistsCache`, measured)

### Requirement: Persistent view read and count commands

The system SHALL read a persistent view as `SELECT <persistent columns, bare> FROM <QuoteIdentifier(name)>`,
with the resolved conditions, the resolved `ORDER BY` when sort keys are given, otherwise
`ORDER BY <PagingPlaceholderOrderBy>` when paging on a provider whose `RequiresOrderByForPaging` is set
(SQL Server, TASK-278), and the provider's limit/offset clause whenever either is set (TASK-151). It
SHALL throw `InvalidOperationException` for an empty view name or a view with no fields. Rows SHALL be
transformed with `GetPersistentViewSelectFields()` on this path and `GetSelectFields()` on the
on-the-fly path. A persistent count SHALL be `SELECT COUNT(*) FROM <quoted name>` with the resolved
conditions, run against the view's name with no on-the-fly fallback (TASK-724).

#### Scenario: Offset alone pages on SQL Server

- **Given** a persistent view on SQL Server and a read with `offset: 20`, no limit and no order
- **When** the command is built
- **Then** it carries the placeholder `ORDER BY` followed by the provider's offset clause

#### Scenario: Persistent count

- **Given** a persistent view `"order_summary"` and a filter on `PersonName`
- **When** `SelectCount` runs
- **Then** the command is `SELECT COUNT(*) FROM "order_summary"` followed by a `WHERE` on `PersonName` (the condition already resolved to the view's column)

### Requirement: A persistent view refuses a column name its provider reads as a reserved word

The system SHALL refuse, before any SQL is sent, a persistent read or count (sync or async, `Persistent`, or `Auto` once
the view is found) and every `CreateView` of a view whose own column names — its view properties, as
`GetPersistentViewSelectFields()` lists them — include a name in the provider's `ColumnNameRefusals`, with
`NotSupportedException` reading "Column \"<name>\" of view \"<view>\" is a reserved word on <provider>, which rejects it
as a column name, because Birko emits view column names unquoted. Rename the view property." (TASK-872). The check is
the public, non-virtual `RequireUsableViewColumnNames`, run where every persistent read decides its path and at the
start of the connector's `BuildViewSelectSql` (which PostgreSQL's materialized views build through too) and of SQL
Server's SCHEMABINDING body for `CreateIndexedView(Async)` (TASK-1141: it called `ViewSelectSqlBuilder` directly and was
not checked, so SQL Server answered "Incorrect syntax near the keyword 'Key'", measured). The
on-the-fly path, whose columns are table-qualified, and the source tables (checked where Birko builds them) SHALL NOT
be checked here.

#### Scenario: A view property named like a server function is refused

- **Given** a view whose property `User` (PostgreSQL, SQL Server), `CURRENT_USER` (MySQL) or `CURRENT_DATE` (SQLite) is
  read Persistent, or created with `CreateView`
- **When** the read, count or DDL is about to run
- **Then** `NotSupportedException` names the column and the view, and nothing is sent. Measured before: PostgreSQL and
  SQLite created the view and read back the session user or the current date in place of the column (a filter on it
  matched 2 of 2 rows C# matched none of); MySQL and SQL Server rejected the DDL

### Requirement: A view read or count splits a long IN list as a table read does

The system SHALL plan every SQL view read and count (`SelectView` / `SelectViewAsync`, `SelectCountView` /
`SelectCountViewAsync`, both paths) through the connector's `PlanInListChunks` — the planner table reads use (TASK-833)
— once the conditions are resolved for the chosen path, with a probe that builds the command the read will run (the
persistent `SELECT` / count, or the on-the-fly one), so a view has no chunking rules of its own (TASK-837; the four view
funnels used to run no planner). An `ids.Contains(x.Col)` list past `PreferredInListChunkSize` (1000) that is a plain
`AND` conjunct of non-string values, or of strings compared exactly (every list the expression parser builds; TASK-895,
the resolved persistent condition keeping its comparison) or `OrdinalIgnoreCase` (TASK-1017), SHALL run as one
statement per chunk: read rows streamed chunk after chunk, counts summed. A list that cannot be split — a string list
built by hand (compared by the column's collation), a `char` list, `NOT IN`, under `OR`, a sorted or paged read, or an
on-the-fly view with aggregate fields (filtered before its `GROUP BY`, so a group could span chunks) — SHALL stay one
statement while
it is within the provider's `MaxCommandParameters`, and past it SHALL be refused with `NotSupportedException` naming
the operation ("view read" / "view count") and the reason, before anything runs. A grouped **persistent** view filters
its own output rows and SHALL split like any other read.

#### Scenario: A long id list over a view is read in chunks

- **Given** a view read with `v => ids.Contains(v.PersonId)` where `ids` holds 2 500 Guids, no sort and no paging
- **When** `SelectView` runs on either path
- **Then** three statements run, each with a slice of at most 1000 values, and their rows are yielded in order; `SelectCountView` with the same filter returns the sum of three counts

#### Scenario: An on-the-fly aggregate view past the limit is refused

- **Given** an on-the-fly view with a `SUM` field, filtered by an id list longer than the provider's parameter maximum
- **When** it is read or counted
- **Then** a `NotSupportedException` explains that the view is an aggregate filtered before its `GROUP BY`, whose groups would span chunks; below the maximum the same read runs as one statement

### Requirement: Connector view DDL operations

The system SHALL offer on both connector families: `CreateView(Async)` from a view type (throwing
`InvalidOperationException` when `LoadView` yields no tables) or from `Tables.View` (throwing
`ArgumentNullException` for null and `InvalidOperationException` when neither the `viewName` argument nor
`View.Name` is non-blank), issuing `BuildCreateViewSql(name, BuildViewSelectSql(view))` as DDL in its own
transaction — the statement the connector's dialect renders (`CreateOrReplaceViewSql`, next requirement), so an
existing definition is replaced on every provider, with or without the provider View package; `CreateViews(Async)`
over a list (a null list a
no-op); `DropView(Async)` by type or name as `DROP VIEW IF EXISTS <quoted>` (a blank name
`ArgumentException`, an unnamed type `InvalidOperationException`); `DropViews(Async)` skipping null, empty and
whitespace names before dropping anything (TASK-1142: a whitespace one reached `DropView`'s `ArgumentException`
after the earlier views were dropped); `RecreateView(Async)` as drop then create;
and `CreateViewIfNotExists(Async)`, creating only when
`ViewExists(Async)` answers false. `ViewExists(Async)` SHALL throw `ArgumentException` for a blank name and run the
dialect's catalogue query (`ViewExistsSql`, next requirement) with the name bound as `@viewName`: a row means a VIEW
of that name exists, no row means none, and any failure, a cancelled token among them, propagates. A missing view is
an answer, not a failure: no `OnException` subscriber is told and `OnInit` is not raised (TASK-901). Before
(TASK-917, measured on all four providers), the probe selected from the name and swallowed the missing-relation
error: it answered `true` for a TABLE of that name, and inside an ambient PostgreSQL transaction the swallowed error
aborted it, so the next statement failed with `25P02`.

#### Scenario: CREATE VIEW replaces without the View package (TASK-917)

- **Given** any of the four SQL providers, composed without its View package (as every consumer runs)
- **When** `CreateView(typeof(CustomerOrders))` runs, and runs again
- **Then** the view is created, then replaced; the name's existence-cache entry is removed each time (before:
  SQLite failed `near "OR"` and SQL Server `Incorrect syntax near 'REPLACE'`, measured)

#### Scenario: The existence check fails loudly (TASK-717)

- **Given** a cancelled token, or a lost connection
- **When** `ViewExistsAsync("order_summary", token)` runs
- **Then** the cancellation (or the connection's failure) propagates; `false` means only that no such view exists

#### Scenario: Probing inside a transaction leaves it usable (TASK-917)

- **Given** an ambient transaction on PostgreSQL and no view named `"order_summary"`
- **When** `ViewExists("order_summary")` answers `false` and the caller then inserts a row in the same transaction
- **Then** the insert succeeds (before: `25P02 current transaction is aborted`, measured)

### Requirement: Provider view DDL and existence

The system SHALL render view DDL and the existence query per provider through the connector's dialect
(`SqlValueFragmentDialect.CreateOrReplaceViewSql` / `ViewExistsSql`, overridden in each provider's base package —
TASK-917; they were View-package overrides, which no consumer compiles in): **SQL Server** creates with
`CREATE OR ALTER VIEW` and checks `sys.views WHERE name = @viewName`; **SQLite** creates with
`DROP VIEW IF EXISTS <quoted>; CREATE VIEW <quoted> AS …` in the command's own transaction, so an existing view is
replaced (TASK-717: it was `CREATE VIEW IF NOT EXISTS`, which kept the old definition with no error, measured), and
checks `sqlite_master WHERE type = 'view'`; **MySQL** keeps `CREATE OR REPLACE VIEW` and checks
`information_schema.VIEWS` in `DATABASE()`; **PostgreSQL** keeps `CREATE OR REPLACE VIEW` — which refuses a
definition whose columns differ (`42P16`, measured), so such a change goes through `RecreateView` — and checks
`information_schema.views` in `current_schema()` (CR-L191). The sync and async probes share one command
(`PrepareViewExistsCommand`): the name bound as `@viewName`, `ArgumentException` for a blank name, and a database
error propagated rather than answered as `false`. The provider View packages no longer override `BuildCreateViewSql`
or `ViewExists(Async)`; they keep only provider features (SQL Server indexed views, PostgreSQL materialized views).

#### Scenario: SQLite replaces an existing view (TASK-717)

- **Given** a SQLite view `"order_summary"` created from an older definition
- **When** `CreateView` is called with a new definition
- **Then** the new definition is in place (it used to keep the old one with no error)

#### Scenario: A same-named table is not a view, on every provider

- **Given** a table, not a view, named `"order_summary"`, and no View package
- **When** `ViewExists("order_summary")` or `ViewExistsAsync` runs
- **Then** SQLite, MySQL, PostgreSQL and SQL Server answer `false` from their catalogue queries (before TASK-917,
  without the View package, all four answered `true`, measured)

### Requirement: SQL Server indexed views

The system SHALL let `MSSqlConnector.CreateIndexedView(Async)(viewType, viewName)` create a
`WITH SCHEMABINDING` view with `CREATE OR ALTER VIEW`, its body built by the shared builder with two-part
table names (the table's own schema, else `GetSchemaName()`, default `dbo`; TASK-272) and the connector's dialect
(TASK-892), and then
`CREATE UNIQUE CLUSTERED INDEX "IX_<name>" ON <quoted name> (<key columns>)`, invalidating the name's
existence-cache entry (CR-H090). It SHALL refuse an aggregate view with `NotSupportedException`
(SCHEMABINDING aggregates need `COUNT_BIG(*)`, which the builder does not emit), and throw
`InvalidOperationException` for a type with no view tables, an empty name, or no field to index. The key
columns SHALL be the primary-key fields of the first table that has any, else the unique fields of the
first table that has any, else the first table's first field, each rendered as the view's own column — the field's
view property, as the view's DDL aliases it — quoted (TASK-717: a table-qualified `"Table"."Column"`, which SQL
Server refused, measured). `DropIndexedView(Async)` SHALL issue `DROP VIEW IF EXISTS` and invalidate the cache;
`IndexedViewExists(Async)` SHALL answer whether a non-shipped view of that name has a clustered index. The
async forms SHALL use the connector's async primitives with the token (CR-M139).

#### Scenario: An aggregate indexed view is refused

- **Given** a view type with a `[CountField]`
- **When** `CreateIndexedView` runs
- **Then** `NotSupportedException` is thrown before any DDL

#### Scenario: Index key columns come from the primary key

- **Given** a non-aggregate view over `Orders` whose primary key is `Guid`
- **When** `CreateIndexedView(typeof(OrderView), "order_view")` runs
- **Then** the index statement is `CREATE UNIQUE CLUSTERED INDEX [IX_order_view] ON [order_view] ([OrderId])` when the view exposes `Orders.Guid` as `OrderId`
### Requirement: PostgreSQL materialized views

The system SHALL let `PostgreSQLConnector` create a materialized view from a view type with
`CREATE MATERIALIZED VIEW IF NOT EXISTS <quoted> AS <body>` (an existing one is kept), refresh it with
`REFRESH MATERIALIZED VIEW [CONCURRENTLY] <quoted>`, drop it with `DROP MATERIALIZED VIEW IF EXISTS`, and
check it in `pg_matviews` for `current_schema()`, throwing `ArgumentException` for a blank name and
`InvalidOperationException` for a type with no view tables or no name. The async forms SHALL run the
synchronous operation on `Task.Run`, observing the token only before the work starts. Materialized views
SHALL NOT be reached by `ViewExists`, the existence cache, or `SqlViewManager.RefreshAsync`;
`MaterializedViewType` SHALL be an unreferenced enum.

#### Scenario: Concurrent refresh

- **Given** a materialized view `"order_summary"`
- **When** `RefreshMaterializedView("order_summary", concurrently: true)` runs
- **Then** `REFRESH MATERIALIZED VIEW CONCURRENTLY "order_summary"` is executed

#### Scenario: Auto mode does not see a materialized view

- **Given** an `Auto` view whose name exists only as a materialized view
- **When** it is read
- **Then** `ViewExists` (over `information_schema.views`) answers `false` and the read runs on-the-fly

### Requirement: MongoDB pipeline translation

The system SHALL translate a `ViewDefinition` into an ordered list of BSON aggregation
stages: one `$lookup` per join into the field `_joined_{RightTypeName}` followed by an
`$unwind` that sets `preserveNullAndEmptyArrays: true` only for `JoinType.LeftOuter`, a
`JoinType.Cross` join being refused with `NotSupportedException`; when aggregates are present,
a `$group` stage keyed by the group-by paths (each also carried forward with `$first`) if the
definition groups, and otherwise (TASK-886) the same group run inside `$facet: { rows: [ … ] }`
followed by a `$replaceRoot` whose new root is the first row or, when there is none, a row holding
`0` for each Count and Sum and `null` for every other aggregate; and a final `$project` that always sets
`_id: 0`, maps each field selector to its view property, and includes each aggregate view
property as `1`. The `$project` stage SHALL be omitted entirely when it would contain nothing
but `_id: 0`. A property named `Guid` SHALL be translated to the Mongo field `_id`, and a
collection name SHALL be `StorageName.Of(type)` — the type's own BCL `[Table]` name (`schema.name` when
it names a schema), else its class name, the name the stores write under (TASK-1024) — while the joined
field keeps the class name. `$match` SHALL never be part of the
translated pipeline — it is added at query time. A null definition SHALL raise
`ArgumentNullException`. A `Min` / `Max` of a string source member SHALL add to the group (and to the
`$project`) two hidden flags, `__birko907_v_{ViewProperty}_bmp` and `…_astral`, each a `$max` of whether a
value holds a character in U+E000–U+FFFF or above U+FFFF (TASK-907); a `Min` / `Max` of an enum stored as
text SHALL be refused with `NotSupportedException` at translation, since a view's `$min` would order it by
name.

#### Scenario: Inner join does not preserve empty arrays

- **Given** a join with `JoinType.Inner` from `Order` to `Customer`
- **When** the pipeline is translated
- **Then** stages are `$lookup` (`from: "Customer"`, `as: "_joined_Customer"`) followed by `$unwind { path: "$_joined_Customer" }` with no `preserveNullAndEmptyArrays` key

#### Scenario: Collections are named as the stores name them

- **Given** a primary source carrying `[Table("orders", Schema = "sales")]` and a joined `Customer` with no `[Table]`
- **When** the pipeline is translated and the view is read on the fly
- **Then** the source collection is `sales.orders`, the `$lookup` reads `from: "Customer"` into `_joined_Customer` — the lookup field is named from the class, so two joined types sharing a `[Table]` name never share a field (TASK-1024). The collection name used to be the class name whatever the type was stored under

#### Scenario: Cross join is refused

- **Given** a join with `JoinType.Cross`
- **When** the pipeline is translated
- **Then** a `NotSupportedException` explains that a Cross join cannot be a MongoDB view because `$lookup` joins on keys, and to use Inner or LeftOuter — it used to be rendered as an equality join, a different row set from SQL's

#### Scenario: An ungrouped aggregate answers one row over no documents

- **Given** an aggregate-only definition (`Count` and `Sum`, no `GroupBy`) over an empty collection
- **When** the pipeline runs, on the fly or as a persistent view
- **Then** the `$facet` / `$replaceRoot` stages answer one row with the count and the sum `0` (any `Avg`, `Min` or `Max` `null`); a bare `$group` answered no document over no input (TASK-886)

#### Scenario: A string Min or Max carries its order checks

- **Given** a `Max` of `Order.Name` (a string) into `TView.MaxName`
- **When** the pipeline is translated
- **Then** the group holds `MaxName: { $max: "$Name" }` plus `__birko907_v_MaxName_bmp` and `__birko907_v_MaxName_astral`, and the `$project` includes all three; `MongoViewStore` reads and removes the flags (see *MongoDB view store execution*)

#### Scenario: An enum stored as text is refused as a view extreme

- **Given** a `Min` of an enum member whose class map stores it with `[BsonRepresentation(BsonType.String)]`
- **When** the pipeline is translated
- **Then** a `NotSupportedException` says a MongoDB view would order the enum by name where C# orders it by value, and to store it as a number or use the store's `Aggregate` (TASK-907)

#### Scenario: Joined-source field paths are prefixed

- **Given** a field selector reading `Customer.Name` where `Customer` is not the primary source
- **When** the non-aggregate `$project` is built
- **Then** the projected value is `"$_joined_Customer.Name"`

#### Scenario: A nested source is projected down its whole path

- **Given** a field selector whose `SourcePath` is `["Shipping", "City"]` (TASK-843)
- **When** the `$project` is built
- **Then** the first segment resolves as any field path (prefix, `Guid` → `_id`) and each deeper segment is named as the driver stores it — by the class map of the declaring type (registered, or auto-mapped without registering), its `[BsonElement]` name or `_id` for an id member — giving `"$Shipping.City"`; a member the class map does not store, or a missing public member, is refused with `NotSupportedException` naming it. It used to read `"$City"`, the document's top-level field

#### Scenario: Guid maps to _id

- **Given** a field selector or join key named `Guid`
- **When** the field path is resolved
- **Then** the Mongo field name used is `_id` — which agrees with storage, because `MongoSerialization` maps the canonical `AbstractModel.Guid` to be the document's `_id`

### Requirement: A view type is class-mapped to mirror its projection

The system SHALL, on construction of a `MongoViewStore<TView>`, register a driver class map for
`TView` via `MongoViewSerialization.EnsureRegistered<TView>` that matches the projection
`MongoViewTranslator` emits for the same definition: a view property carrying an entity's canonical
`Guid` SHALL be string-represented, `TView` SHALL have no id member, and every element name SHALL
equal its property name. Registration SHALL use `TryRegisterClassMap`, so a consumer that mapped the
view type first keeps its own map, and SHALL raise `ArgumentNullException` for a null definition.

This exists because `MongoViewStore` renders its query-time `$match` through this same class map. A
map that disagrees with the projection therefore produces a filter that **matches nothing** rather
than an error — a silently wrong answer, not a failure.

#### Scenario: A filter on the canonical id matches the entity

- **Given** an entity stored through a Birko store and a view selecting its `Guid` into a `Guid?` view property
- **When** the view is queried with a filter comparing that property to the entity's `Guid`
- **Then** the entity is returned, because the rendered `$match` carries the id as a BSON string — the representation the projected `_id` actually holds

#### Scenario: A view property named Id is not treated as the document id

- **Given** a view type whose canonical-id property is named `Id`
- **When** a view row is deserialized
- **Then** it binds from the element `Id`, not `_id`, because the registered map clears the id member and pins element names to property names — the projection emits `_id: 0` and never produces an `_id` to bind

#### Scenario: Aggregate views project grouped fields from the root

- **Given** a definition with aggregates and a field selector for `Order.Status`
- **When** the `$project` is built
- **Then** the projection is `Status → "$Status"` (the *source* property at root level after `$group`), not a joined path

### Requirement: MongoDB view store execution

The system SHALL build the base pipeline once at construction and apply query-time stages —
`$match` from the rendered `Builders<TView>.Filter.Where(filter)`, `$sort` from
`OrderBy<TView>`, `$skip` and `$limit` — over the *view's* field shape, prepending the base
pipeline only on the on-the-fly path. A negative limit or offset SHALL be refused and a limit of 0 SHALL answer no rows
without a query (TASK-180, SH-L358: 0 returned every document); `$skip` is emitted for a positive offset and `$limit` for a
positive limit. `CountAsync`
SHALL append `$count: "count"` and return `0` when the pipeline yields no document.
The filter SHALL first pass `NullOrderingFold.Rewrite`, so an ordering against `null` is false as in C#
(TASK-867: MongoDB's `$gte: null` matched the null rows). Before a row is deserialized, each string
`Min` / `Max` aggregate's hidden flags SHALL be read and removed, and a row whose flags are both set
(a group holding a character above U+FFFF and one in U+E000–U+FFFF, which MongoDB's code-point order and
Ordinal take differently) SHALL be refused with `AggregateMath.MixedAstralNotSupported`'s
`NotSupportedException` (TASK-907). The view's pipelines SHALL run with no collation option, so a
collection created with a default collation still governs the view's `$match`, `$group`, `$min` / `$max`
and `$sort` (the store's `Aggregate` runs with the simple collation; TASK-909, the view half open as
TASK-912).

#### Scenario: A limit of zero is no rows

- **Given** `QueryAsync(filter, null, limit: 0, offset: 0)`
- **When** it runs
- **Then** no rows are returned and no pipeline runs; it returned every matching document (TASK-180, SH-L358)

#### Scenario: A negative offset is refused

- **Given** `QueryAsync(filter, null, null, offset: -5)`
- **When** it runs
- **Then** `ArgumentOutOfRangeException` names `offset`; it was dropped

#### Scenario: Count over an empty result

- **Given** a filter matching no documents
- **When** `CountAsync(filter)` runs
- **Then** the `$count` stage yields no document and the method returns `0`

#### Scenario: Base pipeline is not re-applied to a persistent view

- **Given** a `Persistent` definition with joins and aggregates
- **When** `QueryAsync` runs
- **Then** only `$match`/`$sort`/`$skip`/`$limit` are aggregated against the named view — re-running `$lookup`/`$group`/`$project` over already-projected documents would produce wrong or empty results

#### Scenario: An ordering against null matches nothing

- **Given** a view filter `v => v.Total > null` over a nullable view property
- **When** `QueryAsync` runs
- **Then** no row is returned, as C# answers; the unfolded `$gt: null` would have matched rows (TASK-867)

#### Scenario: A mixed-plane string extreme is refused, a sound one is answered clean

- **Given** a view `Max` of a string member, one group holding `"\uFF5E"` and `"\U0001F600"` and another holding only ASCII
- **When** `QueryAsync` reads the rows
- **Then** the first group's row throws `NotSupportedException` naming the view and `Order.Name`; a row of the second group deserializes without the hidden `__birko907_…` elements

### Requirement: MongoDB store aggregation pipeline

The system SHALL translate a store's `AggregateQuery<T>` for MongoDB with
`StoreAggregationHelper.BuildGroupStage<T>` into a `$group` and a `$project`: it SHALL refuse a query with
nothing to aggregate (`ThrowIfNothingToAggregate`, `ArgumentException`) and a non-Ordinal string `Min` / `Max`
(`ThrowIfStringOrderNotOrdinal`); key each group-by field as `_id.k{i}` and project it back under the field
name as given; key a time bucket as `_id.bucket`, projected as `bucket_time`; and put each aggregate under its
`ResolvedAlias` (`Count` as `{ $sum: 1 }`), with `_id: 0` projected. Every group-by field, aggregate source and
time column SHALL be resolved as the in-memory aggregation resolves it — a public instance property of `T`,
case-insensitively, else `ArgumentException` — and read at the element the driver stores it under (`_id` for
the class map's id member); a property the class map does not store SHALL be refused with
`NotSupportedException` (TASK-906). A time bucket SHALL need both `TimeBucketInterval` and `TimeColumn`
(`ArgumentException`) and a positive interval (`ArgumentException`), and SHALL be refused with
`NotSupportedException` unless the column is a `DateTime` stored by Birko's DateTime serializer or the
driver's UTC `DateTime` default as a BSON date, the interval is whole milliseconds, and it divides the time
from 0001-01-01 to 1970-01-01; the bucket SHALL be the stored time floored to the interval
(`t - ((t mod ms) + ms) mod ms` in milliseconds since 1970, as a date), a row whose time is not a date
falling into the `null` bucket (TASK-906, TASK-1045). A string `Min` / `Max` SHALL carry the same two hidden
flags as a view's (`__birko907_a{i}_…`); a `Min` / `Max` of an enum stored as text SHALL be taken over the
enum's value (a stored name looked up among the enum's names, a stored number taken as it is) with a hidden
flag for a name the enum does not have, and a `[Flags]` or `ulong` enum stored as text SHALL be refused with
`NotSupportedException` (TASK-907).

The results SHALL be read by `StoreAggregationHelper.ReadResults<T>`: an ungrouped query (no group-by
field and no time bucket) over no documents SHALL answer `AggregateHelper.LinqAggregate` over no rows — one
row, Count 0, Sum 0, the others null (TASK-886); each row's hidden flags SHALL be checked and removed,
refusing a mixed-plane string group with `NotSupportedException` and an unknown enum name with
`InvalidOperationException`; a `Count` SHALL be read as an `int`, a `Sum` / `Avg` as the type
`AggregateMath.ResultType` names (a `Decimal128` read as `decimal`), and a group key, time bucket and
`Min` / `Max` with their member's serializer, as a read of that member returns it; other elements SHALL be
mapped by `BsonTypeMapper`, a value it cannot map read as its string. The query's `OrderBy`, `Offset` and
`Limit` SHALL then be applied in memory by `AggregateHelper.ApplyOrderingAndPaging` under the query's
`StringComparison` (TASK-906, TASK-909); they are not sent to the server.

#### Scenario: A differently-cased name and the identity are resolved to their elements

- **Given** an `AggregateQuery<Order>` grouping by `"status"` and by `"Guid"`, with a `Count`
- **When** the `$group` is built
- **Then** the keys read `"$Status"` (`_id.k0`) and `"$_id"` (`_id.k1`), and the result rows are keyed `"status"` and `"Guid"`; a name read raw used to group every row as null (TASK-906)

#### Scenario: An hourly time bucket

- **Given** `TimeColumn = "Created"` (a `DateTime` stored as a BSON date) and `TimeBucketInterval = "1h"`
- **When** the store aggregates
- **Then** each row carries `bucket_time`, the `Created` floored to the hour as a `DateTime`; a time bucket used to be ignored, one row per kind where C# has one per hour (TASK-906)

#### Scenario: A time bucket MongoDB cannot answer as memory does is refused

- **Given** a time column of type `DateTimeOffset`, or an interval of `"7d"` (which does not divide the time from 0001-01-01 to 1970-01-01), or one finer than a millisecond
- **When** the `$group` is built
- **Then** a `NotSupportedException` names the column or interval, before any request

#### Scenario: An enum stored as text is taken by value

- **Given** an enum `Level { Zero, Low = 10, High = 30 }` stored as its name, with documents holding `Zero` and `High`
- **When** the store takes `Min` of it
- **Then** the answer is `Level.Zero`; MongoDB's `$min` over the names answered `High` (TASK-907)

#### Scenario: An ungrouped aggregate over no documents

- **Given** an empty collection and a query with a `Count` and a `Sum`, no group-by and no time bucket
- **When** the store aggregates
- **Then** one row is returned with the count and sum `0` (as `int` and the sum's result type), although `$group` answers no document

#### Scenario: Rows are ordered and paged in memory

- **Given** a grouped query with `OrderBy == { ["Name"] = false }`, `Offset == 1`, `Limit == 2`
- **When** the store aggregates
- **Then** the server's groups are ordered by `Name` in Ordinal order and paged here; ordering and paging used to be ignored (every group, in the server's order)

### Requirement: MongoDB aggregation pipeline builder

The system SHALL offer `AggregationPipelineBuilder<T>` (from a MongoDB store's `Aggregate()`, which throws
`InvalidOperationException` when the store has no collection) as a fluent builder of `$match`, `$group`,
`$sort`, `$project`, `$limit`, `$skip`, `$unwind`, `$lookup`, `$count` and `$addFields` stages, run with
`ToList` / `ToListAsync` / `FirstOrDefault` / `FirstOrDefaultAsync`. A null or empty argument SHALL add no stage
(`Limit` and `Skip` always add theirs), and `Unwind` SHALL prefix a field name with `$` when it has none. A
predicate given to `Match` SHALL first pass `NullOrderingFold.Rewrite` (TASK-868). `WithCollation(collation)`
SHALL run the pipeline under that collation, `null` keeping the collection's default (TASK-909); the store's
`Aggregate` / `AggregateAsync` pass `Collation.Simple`, and so does an on-the-fly `MongoViewStore` query (TASK-912:
measured, `zebra` and `Zebra` made one group over a collated collection); a persistent view is queried without one, since
a MongoDB view has the simple collation unless created with another and refuses a different one per query.

#### Scenario: A predicate ordering against null is folded

- **Given** `store.Aggregate().Match(x => x.Score >= null)`
- **When** the pipeline runs
- **Then** no document matches, as C# answers; `$gte: null` matched the null rows (TASK-868)

#### Scenario: The store's aggregate ignores a collection's default collation

- **Given** a collection created with an `en` collation at strength 2, holding `zebra` and `Zebra`
- **When** the store groups by that field
- **Then** two groups are answered, because the pipeline runs with `Collation.Simple`; under the collection's collation they merged (TASK-909)

### Requirement: RavenDB map/reduce translation

The system SHALL translate a `ViewDefinition` into a `(map, reduce)` string pair where `map`
is always produced and `reduce` is `null` unless the definition has aggregates. Collection names
SHALL come from a supplied `Func<Type, string>` (the document store's
`Conventions.GetCollectionName`), or from `DocumentConventions.DefaultGetCollectionName` when
none is given (the one-argument overload), and SHALL be refused with `NotSupportedException`
unless they are identifiers (a letter or `_` followed by letters, digits or `_`). The map SHALL
read `from entity in docs.{collection(PrimarySource)}`, emit one
`let joined[N] = LoadDocument("{right}/" + {leftAlias}.{LeftProperty}, "{right}")` per join
(aliases `joined`, `joined2`, `joined3`, …; `{right}` the right type's collection, `{leftAlias}`
the alias of the join's `LeftType`), followed by `where joined[N] != null` for an `Inner` join,
and select each field as `{ViewProperty} = {alias}.{SourceProperty}` — for a nested source (TASK-843) the whole
path, null-guarded per object on the way: `({alias}.Sub == null ? null : {alias}.Sub.X)`. A join whose
`RightProperty` is not `Guid`, or whose type is neither `Inner` nor `LeftOuter`, SHALL be
refused with `NotSupportedException`. For aggregates the map SHALL emit `1` for
`Count`, the raw source value for `Sum`/`Min`/`Max`, and for an `Avg` with a source property both the raw
value and a `{ViewProperty}_Sum` plus a `{ViewProperty}_Count = ({alias}.{SourceProperty} != null ? 1 : 0)`
helper, counting the non-null values only (TASK-906). The reduce SHALL sum `Count` and `Sum`, take `Min` /
`Max` over the non-null values only (`null` when there is none; TASK-906) — for a string source member by
`string.CompareOrdinal`, Ordinal order (TASK-907) — and answer an `Avg` of `null` when its summed `_Count` is
`0`. A null definition SHALL raise `ArgumentNullException`.

#### Scenario: A join loads the related document by its id

- **Given** a `LeftJoin<Order, Customer, Guid>(o => o.CustomerGuid, c => c.Guid)` under Raven's default collection convention
- **When** the map is built
- **Then** it emits `from entity in docs.Orders` and `let joined = LoadDocument("Customers/" + entity.CustomerGuid, "Customers")` with no `where` line — a document's id is `{collection}/{guid}`. The old `LoadDocument<Customer>(entity.CustomerGuid)` form did not compile on the server, which knows no CLR model types

#### Scenario: An Inner join drops parents that loaded nothing

- **Given** an `Inner` join from `Order` to `Customer`
- **When** the map is built
- **Then** the `let joined = …` line is followed by `where joined != null`

#### Scenario: A join on anything but the right side's identity is refused

- **Given** a join whose `RightProperty` is `Code`, or whose `JoinType` is `Cross`
- **When** the map is built
- **Then** a `NotSupportedException` is thrown — an index loads a related document by id only, and Raven has no cross join

#### Scenario: A source type not found among join right-hand types falls back to entity

- **Given** a field selector whose `SourceType` is neither the primary source nor any join's `RightType`
- **When** `GetSourceAlias` resolves it
- **Then** `"entity"` is returned, so the map reads the property off the primary-source document

#### Scenario: A nested source is read through explicit null guards

- **Given** a field selector `Order.Shipping.City → TView.City`
- **When** the map is built
- **Then** it selects `City = (entity.Shipping == null ? null : entity.Shipping.City)`; a two-level path guards each prefix joined by `||`. Without the guard a missing object yields an implicit null the index does not store, and the projection fell back to the document's same-named top-level field (measured on RavenDB 6)

#### Scenario: Average is re-reduce safe

- **Given** an `Avg` aggregate on `Order.Total` targeting `TView.AvgTotal`
- **When** map and reduce are built
- **Then** the map emits `AvgTotal`, `AvgTotal_Sum` and `AvgTotal_Count = (entity.Total != null ? 1 : 0)`, and the reduce emits `AvgTotal_Sum = g.Sum(x => x.AvgTotal_Sum)`, `AvgTotal_Count = g.Sum(x => x.AvgTotal_Count)` and `AvgTotal = g.Sum(x => x.AvgTotal_Count) == 0 ? (double?)null : (double)g.Sum(x => x.AvgTotal_Sum) / (double)g.Sum(x => x.AvgTotal_Count)` so incremental re-reduce cannot double-average, and an integer column does not average by integer division (10 and 15 to 12)

#### Scenario: Average, Min and Max skip nulls

- **Given** a group whose `Total` values are `3` and `null`
- **When** the index reduces `Avg`, `Min` and `Max` of `Total`
- **Then** the average is `3` and the minimum and maximum `3`, as LINQ answers; the index answered an average of 1.5 and a minimum of `null`, and a group mixing nulls with numbers could fail to reduce (TASK-906)

#### Scenario: A string Min or Max is Ordinal

- **Given** a `Min` of a string member `Order.Name`
- **When** the reduce is built
- **Then** it emits `g.Any(x => x.MinName != null) ? g.Where(x => x.MinName != null).Select(x => (string)x.MinName).Aggregate((a, b) => string.CompareOrdinal(a, b) <= 0 ? a : b) : null` (`>=` for `Max`); the index's own `Min` compares UTF-8 bytes, which puts U+FF5E below U+1F600 where Ordinal puts the surrogate pair first (TASK-907)

#### Scenario: Global aggregate groups by a constant

- **Given** an aggregate-only definition with no `GroupBy` clauses and no field selectors
- **When** the reduce is built
- **Then** it emits `group result by 1 into g` rather than the invalid `group result by new {  }` an empty composite key would produce

#### Scenario: No GroupBy but fields present groups by every projected field

- **Given** an aggregate definition with field selectors and no `GroupBy` clauses (only reachable when constructed outside the builder's validation)
- **When** the reduce is built
- **Then** every `field.ViewProperty` becomes part of the group key

#### Scenario: A GroupBy field with no matching selector is refused

- **Given** `GroupBy<Order>(o => o.Status)` where no field selector maps `Order.Status` (only reachable when constructed outside the builder, which refuses an unselected GroupBy)
- **When** `FindViewPropertyForGroupBy` resolves it
- **Then** an `InvalidOperationException` names the field. It fell back to the raw property name, a reduce key the map never
  emitted (TASK-180, SH-L360, rule 53); a Sum, Min or Max with no source property is refused the same way (SH-L361)

### Requirement: RavenDB view store execution

The system SHALL choose the Raven query source from the mode: `OnTheFly` — refused with
`NotSupportedException`, a RavenDB view being a static index; `Auto` — the static index by
name, throwing `InvalidOperationException` when no name is set or a `GetIndexOperation` for it
answers `null`; `Persistent` — the static index by name, throwing `InvalidOperationException`
when no name is set. It SHALL apply the filter with `Where`, ordering with
`OrderByHelper.ApplyTo`, then `Skip`/`Take`, and SHALL throw `InvalidOperationException` if the
resulting queryable is not an `IRavenQueryable<TView>`. For a definition without aggregates,
`QueryAsync` and `QueryFirstAsync` SHALL project the rows with `ProjectInto<TView>()` from the
index's stored fields; a map-reduce index already answers with its reduce results.
Each call SHALL open and dispose its own async session.
The filter SHALL first pass `RavenFilterRewriter.Rewrite`, so an ordering against `null` is false as in C#
(TASK-867), and a filter that folds to match nothing SHALL answer an empty result, `null` or `0` without a
query — after the mode and index checks. An aggregate definition with no `GroupBy` SHALL answer exactly one
row (TASK-886): the index's rows are read whole, a missing row is replaced by a new `TView` whose `Count` and
`Sum` properties are `0` and every other member its default, the filter is applied in memory by the compiled
predicate, `offset` / `limit` are applied to that row with `Skip` / `Take`, and `orderBy` is ignored.

#### Scenario: OnTheFly is refused

- **Given** an `OnTheFly` definition
- **When** `QueryAsync`, `QueryFirstAsync` or `CountAsync` runs
- **Then** a `NotSupportedException` explains that a RavenDB view is a static index and OnTheFly cannot evaluate it, directing the caller to Persistent or Auto and `IViewManager.EnsureAsync`. It used to issue `session.Query<TView>()`, a dynamic query over the collection named after the view type, which ignored the definition and answered empty

#### Scenario: Auto reports a missing index

- **Given** an `Auto` definition whose named index does not exist
- **When** `QueryAsync` runs
- **Then** an `InvalidOperationException` reads "View index '<name>' does not exist, and RavenDB has no on-the-fly view to fall back to. Create it with IViewManager.EnsureAsync." — before any query is issued

#### Scenario: A map-only view is projected from its stored fields

- **Given** a `Persistent` definition with a renamed field selector and no aggregates
- **When** `QueryAsync` runs
- **Then** the query is `ProjectInto<TView>()`-projected, so the renamed view property carries the index's stored value rather than the source document's (absent) property

#### Scenario: Persistent without a name is rejected

- **Given** a `Persistent` definition whose `Name` is null (constructed directly, bypassing the builder)
- **When** `QueryAsync` runs
- **Then** `InvalidOperationException` is thrown: "View name (index name) is required for Persistent query mode."

#### Scenario: Count with a filter uses the server-side overload

- **Given** a filter expression
- **When** `CountAsync(filter)` is called
- **Then** `query.CountAsync(filter, ct)` is used rather than materializing results

#### Scenario: An ungrouped aggregate view over no documents answers one row

- **Given** a `Persistent` view with a `Count` and a `Sum` and no `GroupBy`, whose index has no documents
- **When** `QueryAsync`, `QueryFirstAsync` or `CountAsync` runs with no filter
- **Then** one row with the count and sum `0` is returned (`CountAsync` answers `1`); the map-reduce index has no result over no documents, and the view answered no row (TASK-886)

#### Scenario: A filter that folds to nothing sends no query

- **Given** a `Persistent` map-only view and a filter `v => v.Total > null`
- **When** `QueryAsync` runs
- **Then** an empty result is returned without querying the index, since RavenDB refuses a constant predicate; RQL used to match every non-null row (TASK-867)
### Requirement: ElasticSearch view index resolution

The system SHALL resolve the ElasticSearch index for a view to
`definition.Name.ToLowerInvariant()` only when the mode is `Persistent` **and** the name is
non-empty, and otherwise to the primary source's index: `settings.IndexNameFor(definition.PrimarySource)` when the
settings of the store that writes it are given (TASK-1036: the store's own producer, `{Name}_{IndexSettings name, else
StorageName.Of(type)}`, sanitized), and without them `StorageName.Of(definition.PrimarySource).ToLowerInvariant()`
(TASK-1024: the BCL `[Table]` name, `schema.name` with a schema, else the type name), and the store
and the manager SHALL both use this one resolver so they cannot target different indices. The manager passes no
settings; it resolves only a `Persistent` view.

#### Scenario: Persistent named view resolves to its own index

- **Given** a `Persistent` definition named `"Order_Summary"`
- **When** `ElasticSearchViewIndexResolver.Resolve` runs
- **Then** `"order_summary"` is returned

#### Scenario: Auto mode resolves to the primary source index

- **Given** an `Auto` definition named `"order_summary"` over primary source `Order`
- **When** the resolver runs
- **Then** `"order"` is returned, and `ElasticSearchViewManager.EnsureAsync` for that definition returns without creating anything — it used to create the `"order"` source index with dynamic mapping, while `DropAsync("order_summary")` targeted another index

#### Scenario: An on-the-fly view reads the index its store writes

- **Given** an `OnTheFly` or `Auto` definition over `Order`, and the `Settings` of the Elasticsearch store that writes `Order` (a `Name` prefix, possibly an `IndexSettings` entry for `Order`)
- **When** the view store is constructed with `ElasticSearchViewStore(connector, definition, sourceSettings)`
- **Then** it reads `sourceSettings.IndexNameFor(typeof(Order))`, the store's prefixed, `IndexSettings`-named and sanitized index; the obsolete two-argument constructor reads the unprefixed storage name, which only an index written outside a Birko store has. A `Persistent` named view keeps its own index either way (TASK-1036)

#### Scenario: A [Table] name names the source index

- **Given** an `Auto` definition over a type carrying `[Table("orders", Schema = "sales")]`, and no source settings
- **When** the resolver runs
- **Then** `"sales.orders"` is returned, not the lowercased CLR type name (TASK-1024)

### Requirement: ElasticSearch view store execution

The system SHALL route a view query with aggregates **or** group-by clauses through an
aggregation search (`Size = 0`) and any other view query through a document search with
`_source` include-filtering, and SHALL throw `InvalidOperationException` including the NEST
`DebugInformation` whenever a response is invalid or carries an `OriginalException`.
A definition with joins SHALL be refused at construction with `NotSupportedException`.
The documents read SHALL be of the primary source's type, or of `TView` for a `Persistent`
view with a name (view-shaped documents in the view's own index). Every name a caller uses is a
**view** property and SHALL be mapped to the stored field of the document property it selects —
through `ElasticSearch.StoredFieldName` for `_source` includes and `ElasticSearch.ExactFieldName`
for sorts, group keys and metric fields — and each returned document SHALL be projected into a
`TView` field by field. A nested source (TASK-843) SHALL be named segment by segment under its parent's stored name
(`sub.x`, the last segment exact where an exact field is asked for) and projected down its whole path, a null object on
the way reading as null; a **filter** on a view property that selects a nested member SHALL be refused with
`NotSupportedException` naming the path, because the entity store's translator does not translate a member below the
document. The effective page size SHALL be clamped so `From + Size` never exceeds
10000.

The store SHALL be constructed with the settings of the store whose documents it reads,
`ElasticSearchViewStore(connector, definition, sourceSettings)` (a null `sourceSettings` throws
`ArgumentNullException`); the two-argument constructor SHALL remain, marked `[Obsolete]`, and resolve the index without
settings (TASK-1036). Its `MaxTermsCount` (init-only, `null` by default) SHALL be passed to the filter translation as the
index's `index.max_terms_count`, a `null` using the process-wide `ElasticSearch.MaxTermsCount`, and a value below 1 SHALL
throw `ArgumentOutOfRangeException` (TASK-851).

A grouping view SHALL be read as a `CompositeAggregation("group_by")` with one
`TermsCompositeAggregationSource` per group key named `k0`, `k1`, … (`MissingBucket = true`) and
metrics named `m0`, `m1`, … by position, paged with `After` in pages of `GroupPageSize` (default
1000) until a page is short or has no `AfterKey`; each key SHALL be written to the view property
that selects it. Its rows SHALL then be ordered with `OrderByHelper.ApplyTo`, skipped by a
positive `offset` and taken by `limit` in memory, and `CountAsync` SHALL count those rows. An
aggregate with no group-by SHALL yield exactly one row, read with `TrackTotalHits = true`.
The rows SHALL be compared with `AggregateMath.ValueComparer(StringComparison.Ordinal)`, so a string key is ordered
ordinally, as store aggregates order since TASK-909 (TASK-1145: the default comparer ordered it by the current culture,
`"apple"` before `"Banana"`).

A `Count` with no source member SHALL be no aggregation but the number of rows: the bucket's `doc_count`, or for an
aggregate with no group-by the hit total (TASK-886: it was a `value_count` on `_id`, which Elasticsearch 8 refuses by
default). A `Min` or `Max` of a string member of the document SHALL be answered in ordinal order through
`StoreAggregationHelper.AddStringExtreme` / `ReadStringExtreme` over the member's exact field, with the skipped-value
check when that field is a `.keyword` sub-field (TASK-907: a `min` aggregation over a keyword was a 400).

#### Scenario: Aggregate query reads every group, then orders and pages them

- **Given** an aggregate view and `QueryAsync(filter, OrderBy<TView>.ByDescending(v => v.Total), limit: 50, offset: 100)`
- **When** the query executes
- **Then** each search request carries `Size = 0`, the filter query and the composite aggregation only; every composite page is read, and the resulting rows are sorted by `Total` descending, the first 100 skipped and 50 returned. `orderBy` and `offset` used to have no effect, `limit` became the bucket `size`, and only the first page of groups was ever read

#### Scenario: Two aggregates of one function over one field both survive

- **Given** `Sum(Order.Total) → TView.A` and `Sum(Order.Total) → TView.B`
- **When** the metric aggregations are built
- **Then** they are named `m0` and `m1`, so neither replaces the other — the old `{fn}_{field}` name collided

#### Scenario: Window clamping

- **Given** `ClampWindowSize` is called
- **When** the arguments are `(from: 0, limit: null)`, `(from: 9500, limit: 1000)` and `(from: 10000, limit: 100)`
- **Then** the results are `10000`, `500` and `0` respectively; a negative `from` is treated as `0` for the clamp calculation

#### Scenario: A page at or past the result window is refused

- **Given** `QueryAsync(offset: 10000)` on a non-aggregate view
- **When** the query runs
- **Then** `InvalidOperationException` names `max_result_window`, before any request. It asked for 0 rows and returned an
  empty page, read as the end of the data (TASK-180, SH-L355)

#### Scenario: Negative paging is refused before any request

- **Given** `QueryAsync(offset: -5)` or `QueryAsync(limit: -1)` on any view store
- **When** the query runs
- **Then** `ArgumentOutOfRangeException` names the argument (`ViewPaging.Require`). Elasticsearch received `from: -5` and
  MongoDB dropped it (TASK-180, SH-L356, SH-L358)

#### Scenario: An untranslatable filter is not widened to match-all

- **Given** a filter expression `ElasticSearch.ParseExpression` cannot translate
- **When** `BuildFilterQuery` runs
- **Then** a `NotSupportedException` is thrown — a parser failure of any other type is wrapped in one, and a null translation raises one — so the query never silently becomes a full-result set; a null filter, by contrast, deliberately yields `MatchAllQuery`

#### Scenario: A filter on a view property tests the stored field it selects

- **Given** a field selector mapping `Order.StatusCode` → `TView.Status` and the filter `v => v.Status == 3`
- **When** `BuildFilterQuery` runs
- **Then** the lambda is rewritten onto the document type (`o => o.StatusCode == 3`, with a `Convert` where the types differ) and translated by the entity store's parser, so it tests the stored field of `StatusCode`; a view property that selects no field is used as-is when the document type has such a property, and refused with `NotSupportedException` otherwise. A filter on an aggregate view property is refused with `NotSupportedException` (it would need `HAVING`), and a filter reading the view row itself rather than a property of it is refused

#### Scenario: A sort names the stored field

- **Given** a non-grouping view and `OrderBy<TView>.By(v => v.Status)` where `Status` selects `Order.StatusCode`
- **When** the search request is built
- **Then** its `FieldSort.Field` is the exact (sortable) stored field of `StatusCode` — it used to be the CLR view-property name, which ElasticSearch rejected

#### Scenario: A nested source is read down its path, and not filtered

- **Given** a non-grouping view selecting `Order.Shipping.City` into `TView.City`
- **When** it is queried, then queried with `v => v.City == "Bratislava"`
- **Then** the first query includes the stored field `shipping.city` (as the entity store names it) and each row's `City` reads `document.Shipping.City`, or null when `Shipping` is null — it used to read the top-level `City`; the filtered query throws `NotSupportedException` naming `Order.Shipping.City` before any request

#### Scenario: Count of a grouping view counts its rows

- **Given** an aggregate view grouping 1 000 000 orders into 12 status buckets
- **When** `CountAsync()` is called
- **Then** every group is read and `12` is returned; an aggregate view with no group-by counts `1`, and only a non-grouping view sends a `CountRequest` for the raw document count

#### Scenario: Group keys land in the view property that selects them

- **Given** a view grouping by `Order.StatusCode` selected into `TView.Status`, and by `Order.Currency` selected into `TView.Currency`
- **When** a composite page is read
- **Then** each bucket's `k0` value is written to `Status` and `k1` to `Currency` — a grouped view used to look its keys up by source-property name and returned rows with no keys

#### Scenario: Enum and Guid view properties round-trip

- **Given** a view property of an enum type receiving the string `"Active"`, and a `Guid` property receiving a string GUID
- **When** `ConvertValue` runs
- **Then** `Enum.Parse(..., ignoreCase: true)` and `Guid.Parse` are used; a value whose shape does not match the target type causes `ConvertValue` to return `false` (catching only `FormatException`, `InvalidCastException`, `OverflowException` and `ArgumentException`), and `SetPropertyValue` then throws `InvalidOperationException` naming the value, the view property and its type — the property is no longer left at its default with no error

#### Scenario: Null values are skipped, a missing property is refused

- **Given** an aggregation or key that returned no value, or a view property that does not exist or is get-only
- **When** `SetPropertyValue` runs
- **Then** a null value returns without assigning, while a missing or non-writable property throws `NotSupportedException`; a value already of the property's type is assigned as-is

#### Scenario: A row count is the document count

- **Given** a view with a `Count` aggregate of no source member, grouped by `Status` and, separately, ungrouped
- **When** it is queried on a cluster with `indices.id_field_data.enabled: false`
- **Then** each group's count is its bucket's `doc_count` and the ungrouped row's count is the hit total; no `value_count` on `_id` is sent, so the query is not refused. An ungrouped view over no documents answers one row, its count `0` (TASK-886)

#### Scenario: A string Min/Max is ordinal

- **Given** a view with `Min` and `Max` of a string member, grouped and ungrouped
- **When** it is queried
- **Then** each is the first bucket of a `terms` aggregation of size 1 over the member's exact field, ordered by key ascending (Min) or descending (Max), so a null is skipped and the order is code-point order; a group holding both a character above U+FFFF and one in U+E000–U+FFFF throws `NotSupportedException` by name, and a `.keyword` sub-field that skipped a value past `ignore_above` throws `InvalidOperationException` advising `[Keyword]` (TASK-907)

#### Scenario: A view's terms limit is its own

- **Given** two view stores over indices with different `index.max_terms_count`, each with its `MaxTermsCount` set, and a third with none
- **When** each translates a filter with a long collection `Contains`
- **Then** each splits the list at its own limit, the third at the process-wide default; setting `MaxTermsCount` below 1 throws `ArgumentOutOfRangeException` (TASK-851)

### Requirement: ElasticSearch aggregation building and parsing

The system SHALL build one NEST metric aggregation under the name it is given
(`BuildSingleMetricAggregation(function, name, fieldName)`), mapping `Sum`→`SumAggregation`, `Avg`→`AverageAggregation`,
`Min`→`MinAggregation`, `Max`→`MaxAggregation` and `Count`→`ValueCountAggregation` over the
source field, and SHALL throw `NotSupportedException` for
any other function value. A `Count` with no field SHALL be refused with `ArgumentException`: a count of the rows is a
bucket's `doc_count` or the hit total, never a metric aggregation (TASK-886: it was a `value_count` on `"_id"`, which
Elasticsearch 8 refuses by default). Extracted metric values SHALL always be surfaced as `double?`.

The `Min` or `Max` of a string SHALL be added by `AddStringExtreme` as a `TermsAggregation` of `Size = 1` over the
keyword, ordered by key ascending for a `Min` and descending for a `Max`, beside two `FilterAggregation`s (`{name}b`,
`{name}a`) whose `regexp` queries count values holding a character in U+E000–U+FFFF and one above U+FFFF, and, when a
text field is given (the keyword is its `.keyword` sub-field), a third (`{name}s`) counting documents that have the text
field and not the keyword. `ReadStringExtreme` SHALL answer the first bucket's key, or null over no value, and SHALL throw
`NotSupportedException` (`AggregateMath.MixedAstralNotSupported`) when both character checks count a document, and
`InvalidOperationException` advising `[Keyword]` when the skipped check counts one (TASK-907). A keyword orders by its
UTF-8 bytes, which is C#'s `Ordinal` but for that mixed case.

These members SHALL be the one producer for the view store and the entity stores' `StoreAggregatePlan`; the terms /
composite group-by builder, the grouped-response parser and `ParseToTime` are no longer in this class (TASK-878 replaced
them with `StoreAggregatePlan`, which reads its composite aggregation page by page and is not a source of this spec).

#### Scenario: A Count without a source field is refused

- **Given** `BuildSingleMetricAggregation(AggregateFunction.Count, "m0", fieldName: null)`
- **When** it runs
- **Then** an `ArgumentException` on `fieldName` says a count of the rows is the document count, not a metric aggregation — it used to produce a `ValueCountAggregation` over `"_id"`; a `Count` of a named field is still a `ValueCountAggregation` over it, counting its non-null values

#### Scenario: A string extreme is read from its first terms bucket

- **Given** `AddStringExtreme(aggregations, AggregateFunction.Max, "m1", "name.keyword", "name")`
- **When** the response is read with `ReadStringExtreme(source, "m1", checksSkipped: true, …)`
- **Then** `m1` is a terms aggregation of size 1 ordered by key descending and its first bucket's key is returned (null when no document has a value); a non-zero `m1s` count throws `InvalidOperationException`, and non-zero `m1b` and `m1a` counts together throw `NotSupportedException`

#### Scenario: Min/Max on a date field is converted from epoch milliseconds

- **Given** the aggregate `Min<Order,DateTime>(o => o.Created, v => v.Earliest)` — a shape `ViewDefinitionBuilder` permits — and a `min` aggregation whose value NEST reports as epoch milliseconds
- **When** `ExtractMetricValues` returns it as a `double?` and `ElasticSearchViewStore.SetPropertyValue` assigns it
- **Then** `ConvertValue` reads the number as Unix milliseconds and `TView.Earliest` is the UTC instant (a `DateTimeOffset` target gets the offset form; a string is parsed invariantly assuming UTC; an unspecified-kind `DateTime` is taken as UTC). It used to be left at `default(DateTime)` with no error

### Requirement: Cosmos DB view store execution

The system SHALL take the hand-built grouping Cosmos SQL path in `QueryAsync`,
`QueryFirstAsync` and `CountAsync` alike whenever the definition has aggregates **or** group-by
clauses, and otherwise a hand-built projection —
`SELECT c["{Source}"]["{Nested}"…] AS "{ViewProperty}", … FROM c` (or `SELECT VALUE c` when there are
no field selectors) for queries, `SELECT VALUE COUNT(1) FROM c` (results summed) for a count.
A nested source SHALL be selected by its whole bracket-quoted path (`CosmosAggregationHelper.PathRef`, TASK-843), and
every SELECT alias — projection, group key and aggregate, in the view store and in store-level aggregation alike —
SHALL be a quoted, escaped string through `CosmosAggregationHelper.Alias` (TASK-844: a bare alias named like a keyword,
`AS Inner` / `AS Value`, failed every query with a 400).
Both paths SHALL map view property names back to source field names in the `WHERE` clause,
order group keys and other fields by their bracket-quoted source path `c["{source}"]`, refuse an `ORDER BY` on an
aggregate view property with `NotSupportedException` before any request (TASK-848: Cosmos DB refuses every form of it —
bare alias SC2001, quoted alias or the aggregate expression 2206, also as a second key — and a grouped read pages on the
server, so it is not sorted in memory either), and SHALL
emit `OFFSET {offset ?? 0} LIMIT {limit ?? int.MaxValue}` whenever either paging argument is
present. A grouping view's `CountAsync` SHALL run the view's own grouping query and return the
number of groups it yields. Every call SHALL first rewrite a span-bound `Contains` (`SpanContains.Rewrite`). A
non-grouped read or count whose filter carries a long `Contains` list SHALL be planned by `CosmosInListChunking`
(`InListChunkSize` 1000, `MaxQueryTextLength` 524 288 characters counted over the query text plus each parameter value
serialized as JSON): a list that is a plain `AND` conjunct runs as one query per chunk of distinct values — strings
included, Cosmos DB comparing them exactly (TASK-841), chunks cut by serialized length as well as count (TASK-842) — rows
concatenated and counts summed; a list that cannot be split (under `NOT` or `OR`, a sort, limit or offset,
`QueryFirstAsync`) stays one query while it fits and past the limit is refused with `NotSupportedException` before any
request. A grouped view's query SHALL never be split, and past the limit SHALL be refused naming the length and the
limit, a group being able to span chunks (TASK-839). A definition with joins SHALL be refused at construction with
`NotSupportedException`, and every call on a `Persistent` definition SHALL throw
`NotSupportedException`, Cosmos DB having no stored views; `OnTheFly` and `Auto` are computed
on the fly.

The grouping path SHALL build each aggregate through the shared `CosmosAggregationHelper` (as the Cosmos DB store
aggregate requirement describes): over the source field's non-null values only (TASK-885), a `MIN` / `MAX` of a
`DateTime` over its wall-clock key (TASK-897), and a `SUM` / `AVG` of a non-numeric member or a `MIN` / `MAX` of a type
Cosmos DB does not order as C# refused before any request with the store aggregate's exception (`ResultType`, TASK-897).
A decimal `AVG` SHALL be refused with `NotSupportedException` before any request, Cosmos DB averaging in double
(TASK-899), and a decimal `SUM` read into a decimal view property SHALL be rounded to the double's 15 significant digits,
`(decimal)(double)x`, as the store aggregate converts it (TASK-899). A `DateTime` group key SHALL be grouped on its wall
clock and selected as the group's least stored value, and an `ORDER BY` on it SHALL be refused with
`NotSupportedException` before any request, Cosmos DB sorting only by a document path (TASK-899). A string `MIN` / `MAX`
SHALL be `Ordinal`, Cosmos DB's code-point order: the statement also selects two check columns per such aggregate
(`__birko907b_{ViewProperty}`, `__birko907a_{ViewProperty}`), which the view type does not read, read from the same
response (the statement runs once, each page deserialized twice through the client's serializer, TASK-1146: it ran a
second time to read them, twice the request charge and not one snapshot), and a group holding both a character above U+FFFF and one in U+E000–U+FFFF SHALL be
refused with `NotSupportedException` by name (TASK-907). On the projection path a sort by a `DateTime` view property SHALL
be corrected to C#'s order by `CosmosDateTimeOrder` — rows sharing the earlier keys and the DateTime's second re-sorted in
memory, a run straddling the page read whole by a second query (TASK-902) — and a sort by a `DateTimeOffset` or
`TimeSpan` view property SHALL be refused with `NotSupportedException` before any request (TASK-902, TASK-905).

#### Scenario: Group-by-only view is routed consistently

- **Given** a definition with `HasGroupBy == true` and `HasAggregates == false`
- **When** `QueryAsync`, `QueryFirstAsync` or `CountAsync` is called
- **Then** each takes the grouping SQL path: `QueryFirstAsync` answers the first group and `CountAsync` the number of groups — they used to take the LINQ path and return a raw ungrouped document / the raw document count

#### Scenario: A plain view is projected under its view names

- **Given** a definition without aggregates or group-by, selecting `Order.StatusCode` into `TView.Status`
- **When** `QueryAsync(v => v.Status == 3)` runs
- **Then** the statement is `SELECT c["StatusCode"] AS "Status" FROM c WHERE c["StatusCode"] = @p0` with `3` bound — the old LINQ path deserialised raw documents into the view, so a renamed field stayed default and a filter or sort on a view name tested a field that does not exist

#### Scenario: A Persistent definition or a join is refused

- **Given** a `Persistent` definition, or one that joins `Customer`
- **When** a `CosmosViewStore` is constructed over the join, or any query or count is called on the Persistent one
- **Then** a `NotSupportedException` is thrown — a join explains that a Cosmos DB view reads one container and to denormalise the joined fields; joins used to be accepted and never read, every joined property staying default

#### Scenario: A filter on an aggregate view property is refused

- **Given** an aggregate view whose `Sum` targets `TView.Total`, and the filter `v => v.Total > 100`
- **When** the `WHERE` clause is built
- **Then** `MapViewPropertyToSource` throws `NotSupportedException` — a `WHERE` runs on the documents before grouping, and an aggregate would need `HAVING`

#### Scenario: WHERE clause is translated to source field names

- **Given** a field selector mapping `Order.StatusCode` → `TView.Status` and the filter `v => v.Status == 3`
- **When** the aggregate SQL is built
- **Then** the emitted predicate is `c["StatusCode"] = @p0`, because the query runs `FROM c` over raw documents

#### Scenario: Order key resolution distinguishes aggregates from group keys

- **Given** an aggregate view with `TView.Total` produced by a `Sum` and `TView.Status` mapped from `Order.StatusCode`
- **When** ordering by `Status` descending, and separately by `Total` (alone or after `Status`)
- **Then** the first clause is `ORDER BY c["StatusCode"] DESC`; the second throws `NotSupportedException` ("Cosmos DB cannot sort a grouped view by an aggregate: '<TView>.Total' is one. …") before any request — it used to send `ORDER BY Total ASC` and get a 400

#### Scenario: A view property named like a keyword is aliased as a quoted string

- **Given** a view selecting `Order.Sub` into `TView.Inner` and `Order.Amount` into `TView.Value`
- **When** it is queried, filtered or sorted on those properties
- **Then** the projection reads `c["Sub"] AS "Inner", c["Amount"] AS "Value"`, filter and sort paths are `c["Amount"]`, and a quote or backslash in an alias is escaped — the bare `AS Inner` / dotted `c.Value` forms were 400 syntax errors (SC1001)

#### Scenario: A nested source is selected by its whole path

- **Given** a plain view selecting `Order.Shipping.City` into `TView.City`
- **When** it is queried, filtered or sorted on `City`
- **Then** the projection is `c["Shipping"]["City"] AS "City"`, and the filter and sort read `c["Shipping"]["City"]` too — it used to select `c["City"]`, the document's top-level field

#### Scenario: A long id list is read in chunks, a grouped one is refused

- **Given** a plain view filtered by `v => ids.Contains(v.Key)` with 2 500 distinct values, and an aggregate view with a list whose query would pass 524 288 characters
- **When** each is queried and counted
- **Then** the plain view runs one query per chunk of at most 1000 values, rows concatenated and counts summed; the aggregate view throws `NotSupportedException` explaining that a grouped view cannot be split because a group can span chunks

#### Scenario: Only offset supplied still emits a LIMIT

- **Given** `QueryAsync(filter, null, limit: null, offset: 20)` on an aggregate view
- **When** the SQL is built
- **Then** it ends with `OFFSET 20 LIMIT 2147483647`

#### Scenario: A grouped view skips nulls, and an ungrouped one over no rows answers one row

- **Given** a grouped and an ungrouped view with `Sum`, `Avg`, `Min` and `Max` over a member some documents hold as null, and an ungrouped view whose filter matches nothing
- **When** they are queried
- **Then** each aggregate is computed over the non-null values only, as C# computes it (each reads `FUNC(IS_NULL(f) ? undefined : f)`; `SUM` and `AVG` over a null used to answer undefined and `MIN` the null), and the empty ungrouped view answers one row (TASK-885, TASK-886)

#### Scenario: A decimal aggregate answers as C# or is refused

- **Given** a view with a `Sum` of a decimal member over `0.1` and `0.2`, and another with an `Avg` of a decimal member
- **When** they are queried
- **Then** the `Sum` reads `0.3`, not `0.30000000000000004`; the `Avg` throws `NotSupportedException` advising a `Sum` and a `Count` divided in the caller, and no request is sent (TASK-899)

#### Scenario: A DateTime group is its wall clock, and cannot be sorted

- **Given** a view grouped by a `DateTime` member holding a UTC, a local and an unspecified value of one wall-clock time
- **When** it is queried, then queried with `OrderBy` on that group key
- **Then** the three are one group, keyed by the group's least stored value; the sorted query throws `NotSupportedException` ("Cosmos DB cannot sort a grouped view by a DateTime group key: …") before any request (TASK-899)

#### Scenario: A string MIN/MAX is Ordinal, a mixed astral group is refused

- **Given** a grouped view with `Min` and `Max` of a string member
- **When** it is queried
- **Then** each group answers in code-point order (`"Banana"` below `"apple"`); a group holding both a character above U+FFFF and one in U+E000–U+FFFF throws `NotSupportedException` by name after its check columns are read (TASK-907)

#### Scenario: A DateTime sort is corrected, a DateTimeOffset or TimeSpan sort refused

- **Given** a plain view sorted by a `DateTime` property whose values differ inside one second, with and without paging, and the same view sorted by a `DateTimeOffset` or a `TimeSpan` property
- **When** each is queried
- **Then** the `DateTime` sort returns C#'s order (`"…00Z"` before `"…00.5Z"`), each page the rows C# would page; the other two throw `NotSupportedException` before any request (TASK-902, TASK-905)

### Requirement: Cosmos DB filter translation refuses what it cannot express

The system SHALL translate a filter expression into a Cosmos SQL `WHERE` fragment supporting
`AndAlso`, `OrElse`, `Not`, the six binary comparisons, a string's `Contains` (a substring test,
`CONTAINS(field, @p)`), a collection `Contains`, a
boolean constant, and the nodes the pre-pass below produces, and SHALL throw `NotSupportedException` whenever any part
of the expression cannot be translated.

Every filter SHALL first take the store's own pre-pass, `CosmosFilterRewrite.Prepare` (TASK-896), so a view and a store
answer one filter alike: `SpanContains`, the char narrowing (TASK-1025), `DateTruncation`, the null-ordering fold
(TASK-867: an ordering against null is `false`, and the boolean constants that leaves are reduced), the TimeSpan shapes
and keys (TASK-905), the null semantics (TASK-896: `HasValue`, `== null`, `!=`, a negated comparison and a list holding
null answer a stored null and a missing member as C# does; a missing non-nullable member reads as its default, TASK-899;
a comparison with the document on the right is mirrored; `string.IsNullOrEmpty` and an ordinal string comparison
translate, a culture comparison and `IsNullOrWhiteSpace` are refused by name) and the DateTime keys (TASK-902: a
`DateTime` comparison is a text range on the property plus its wall-clock key; a `DateTimeOffset` or a member of a
`DateTime` such as `Year` is refused by name). The translator SHALL render what the pre-pass produces:
`IS_DEFINED(<path>)` and `IS_NULL(<path>)`, a predicate compared with a boolean constant (`NOT (…)` where it is compared
with the other value), and a produced comparison whose operands may be computed from the property with `SUBSTRING`,
`REPLACE`, `INDEX_OF`, `CONCAT` and a conditional — the key's own positions and characters written into the statement,
every other value bound — and SHALL refuse any other operand of such a comparison.

A field SHALL be a view property or a member path under one (`v.Inner.X`), rendered in full and bracket-quoted
(`c["Src"]["X"]`) with only its first segment mapped to the source field — itself a dotted path for a nested source,
split into segments (TASK-840, TASK-843, TASK-844; it used to render `c.X` and read the wrong field). Only a conversion is
looked through, and `Nullable<T>.Value` is the value itself; a member that is not a field of the stored document (a
string's `Length`, a collection's `Count`, a struct's member) or a chain that does not start at the view's
parameter (a captured variable) SHALL be refused by name before any request.

A collection `Contains` SHALL be `ARRAY_CONTAINS`, an exact comparison, in two shapes only (TASK-839): a caller's list
tested against a view property, `ids.Contains(v.Key)` → `ARRAY_CONTAINS(@p, <path>)` with the whole list bound as one
array parameter (enum values as their integral value), and a view array property tested for a caller's value,
`v.Tags.Contains(x)` → `ARRAY_CONTAINS(<path>, @p)`. An empty list SHALL render `false` (it matches nothing). A comparer
overload, a nested-collection element type, a computed operand, a list that evaluates to null or no sequence, both sides
reading the view, or neither side reading it SHALL be refused with `NotSupportedException` naming the shape, never the
values. Before TASK-837 a collection `Contains` took the string path and rendered `CONTAINS()` over an array, which
matched nothing.

An empty return SHALL mean exactly one thing — the predicate, after the pre-pass, is the constant `true`,
which constrains nothing. It SHALL NOT mean that translation failed: both callers append the
`WHERE` only when the clause is non-empty, so a swallowed failure ran the aggregate over every
document and a tenant-scoped query returned other tenants' rows (SH-H055). This is the same
invariant the ElasticSearch view store holds under CR-H047.

A boolean constant SHALL render as the SQL literal `true` or `false` wherever it appears inside
the expression, so that a constant nested in a conjunction produces valid SQL rather than an
empty fragment joined between its neighbours' separators.

Every value the filter compares against SHALL be **bound as a query parameter** named `@p0`, `@p1`,
… in the order encountered, and SHALL NOT be rendered into the statement text. TASK-447: values used
to be inlined as literals with only the quote escaped, and Cosmos NoSQL uses **backslash** as its
escape character — so a value containing a backslash consumed that escape, ended its own literal
early, and the remainder was parsed as SQL. On an aggregate view the predicate is the only thing
scoping the query, so a caller-supplied value could widen it to every document. Parameters are used
rather than stricter escaping because a bound value has no grammar to break out of.

A parameter's value SHALL be the operand's CLR value, with one exception: an operand that arrives as
a boxed `Enum` SHALL be converted to its underlying integral value, because Birko's own Cosmos store
writes enums in numeric form. An ordinary enum comparison never reaches that conversion — C# builds
`v.State == Status.Published` as `Convert(…, Int32) == Convert(…, Int32)`, so the operand is already
an `Int32`. A `DateTime` or `TimeSpan` comparison binds the text of the keys the pre-pass computed from the
caller's value (TASK-902, TASK-905), not the CLR value. `OFFSET` and `LIMIT` SHALL remain interpolated, being `int?`
values from the store's own API with no caller text in them.

#### Scenario: An untranslatable predicate is refused

- **Given** the filter `v => v.Tags.Any(t => t == "x")` on an aggregate Cosmos view
- **When** `CosmosFilterTranslator.Translate` runs
- **Then** the `NotSupportedException` propagates to the caller, and no query is built — rather than a query with no `WHERE` that aggregates every document

#### Scenario: The count path refuses it too

- **Given** the same untranslatable filter
- **When** `CountAsync` runs, on a grouping or a plain view
- **Then** it refuses identically; every statement — grouping, projection and count — appends its `WHERE` through the one `Where` helper, and a grouping view's count runs `BuildAggregateSql` itself

#### Scenario: An operand that cannot be evaluated is reported as a translation failure

- **Given** a comparison whose value operand reads the view's parameter, so `EvaluateValue` compiles it and `Compile()` throws because the lambda parameter is not in scope
- **When** the value is bound
- **Then** a `NotSupportedException` naming the operand's node type is thrown with the original exception as its inner — one exception type selects every "this filter cannot be translated" case, and the message carries the node's shape rather than the rendered expression. A column-vs-column filter over two non-nullable members, such as `v => v.TenantGuid == v.OwnerGuid`, no longer gets that far: the pre-pass reads each side as its default where it is missing (TASK-899), and the left operand, now a conditional, is refused by `TranslateFieldAccess` ("Cannot translate field access expression.", no inner exception)

#### Scenario: A constant on the left of a comparison is mirrored

- **Given** the filter `v => 100 < v.Total` on a plain view
- **When** the binary expression is translated
- **Then** the pre-pass mirrors it to `v.Total > 100`, so it renders as that comparison does, `<path> > @p0` with `100` bound — `TranslateFieldAccess` used to throw on the constant left operand (TASK-896)

#### Scenario: An explicit always-true predicate constrains nothing

- **Given** the filter `v => true`
- **When** `Translate` runs
- **Then** an empty clause is returned and no `WHERE` is appended — the caller asked for every document. The check is on the expression body after the pre-pass, and accepts a single `ConstantExpression` node only; a filter the null-ordering fold reduces to the constant `true` (`v => !(v.Score > nul)` with `nul` null) is answered the same way (TASK-867)

#### Scenario: An explicit always-false predicate matches nothing

- **Given** the filter `v => false`
- **When** `Translate` runs
- **Then** `WHERE false` is emitted. Before SH-H055 this took the same swallow as an untranslatable node and therefore matched **every** document — the opposite of what it asks for

#### Scenario: A boolean constant nested in a conjunction renders as a literal

- **Given** the filter `v => v.Total > 0 && true`
- **When** the conjunction is translated
- **Then** the emitted clause is `(c["Amount"] > @p0 AND true)` — a constant is rendered wherever it appears, because an empty fragment would be joined between the `AND` separators into invalid SQL

#### Scenario: Enum and DateTime values reach the parameter, not the statement

- **Given** the filters `v => v.Status == OrderStatus.Active` and `v => v.Created > new DateTime(2026, 1, 1)`
- **When** the values are translated
- **Then** each clause carries `@pN` placeholders and no value appears in the statement. The enum's value is bound and the SDK serializes it with the same serializer that wrote the documents, so no hand-written literal format is involved (CR-M086 fixed that format twice while it existed); the `DateTime` comparison renders as a text range on the field and its wall-clock key, `(c["T"] >= @p0 AND CONCAT(SUBSTRING(c["T"], …`, with the key texts computed from the value bound (`"2026-01-01T10:00:00"` …) rather than the CLR value (TASK-902)

#### Scenario: Values are parameterized, not inlined

- **Given** a string filter value containing a single quote, a backslash, or both
- **When** it is translated
- **Then** the statement carries `@p0` and the value is attached to the `QueryDefinition` unchanged; no caller-supplied text appears in the query text at all, and nothing is escaped because nothing needs to be

#### Scenario: A payload cannot widen the predicate

- **Given** a filter value crafted to close the literal and append `OR 1=1 --`
- **When** the aggregate and count statements are built
- **Then** both emit `WHERE c["Category"] = @p0`, neither contains `OR` or `--`, and the value reaches the parameter verbatim

#### Scenario: Several values bind in order

- **Given** the filter `v => v.CategoryName == "books" && v.Total > 10`
- **When** it is translated
- **Then** the clause references `@p0` and `@p1`, bound to `"books"` and `10` respectively

#### Scenario: A filter that restricts nothing binds nothing

- **Given** a `null` filter, or the explicit constant `v => true`
- **When** the statement is built
- **Then** no `WHERE` is appended and the `QueryDefinition` carries no parameters

#### Scenario: A caller's list is one array parameter

- **Given** the filters `v => ids.Contains(v.Key)`, `v => !ids.Contains(v.Key)` and `v => v.Tags.Contains("x")`
- **When** they are translated
- **Then** they render `ARRAY_CONTAINS(@p0, c["Key"])` with the whole list bound to `@p0`, `NOT (ARRAY_CONTAINS(@p0, c["Key"]))`, and `ARRAY_CONTAINS(c["Tags"], @p0)`; with an empty `ids` the first renders `false`

#### Scenario: An unsupported Contains shape is refused by name

- **Given** `v => ids.Contains(v.Key, comparer)`, `v => v.Tags.Contains(v.Key)` or `v => ids.Contains(v.Key.ToString())`
- **When** they are translated
- **Then** each throws `NotSupportedException` explaining the two supported shapes and the reason (a comparer, both sides reading the view, a computed operand); no query is sent

#### Scenario: A nested filter path is rendered in full

- **Given** a view property `Inner` selecting `Order.Src`, and the filters `v => v.Inner.X == 5` and `v => v.Name.Length > 3`
- **When** they are translated
- **Then** the first renders `c["Src"]["X"] = @p0` — it used to be `c.X`, a same-named top-level field, with no error; the second throws `NotSupportedException` because `Length` of `String` is not a field of the stored document

#### Scenario: Null and missing members answer as C#

- **Given** a view property `Points` selecting the nullable `Score`, a non-nullable `Amount` selecting `A`, and the filters `v => v.Points.HasValue`, `v => v.Points == null`, `v => v.Amount == 0`, `v => v.Amount > 3` and `v => !(v.Amount > 3)`
- **When** they are translated
- **Then** they render `(IS_DEFINED(c["Score"]) AND NOT (IS_NULL(c["Score"])))`, `(NOT (IS_DEFINED(c["Score"])) OR IS_NULL(c["Score"]))`, `(NOT (IS_DEFINED(c["A"])) OR c["A"] = @p0)` (a missing member reads as `0`), `c["A"] > @p0` (a test the default fails keeps its rendering) and `NOT ((IS_DEFINED(c["A"]) AND c["A"] > @p0))` (TASK-896, TASK-899)

#### Scenario: A null ordering is folded before rendering

- **Given** a null `int?` captured as `nul`, and the filters `v => !(v.Points > nul) && v.A > 4` and `v => v.Points > nul`
- **When** they are translated
- **Then** the first renders `c["A"] > @p0` and the second `false`: an ordering against null is `false` in C#, where Cosmos DB's is undefined and so is its `NOT` (TASK-867)

#### Scenario: A culture string comparison is refused by name

- **Given** the filter `v => string.Compare(v.S, "b") > 0`
- **When** it is translated
- **Then** a `NotSupportedException` naming TASK-896 is thrown: Cosmos DB compares strings ordinally by code point, and `string.CompareOrdinal` or `StringComparison.Ordinal` compared with `0` translates

### Requirement: Cosmos DB store aggregates answer in the in-memory aggregation's names and types

The system SHALL build a Cosmos DB store's aggregate with `CosmosAggregationHelper.BuildAggregateQuery`,
`SELECT … FROM root [WHERE …] [GROUP BY …]`, and read each answered row with `CosmosAggregatePlan.Read` into an
`AggregateResult` shaped as `AggregateHelper.LinqAggregate` shapes it. Before building, it SHALL refuse a query with
nothing to aggregate (TASK-886: it was a 400) and a string `Min` / `Max` asked in a comparison other than `Ordinal`
(TASK-907). Every name — group-by field, time column, aggregate source — SHALL be resolved as the in-memory aggregation
resolves it (a public instance property, in any case, else `ArgumentException`), and each result SHALL be keyed by the
name as the caller wrote it (TASK-897). The `WHERE` SHALL be the store's own rendering of the rewritten filter: the
predicate of `SELECT VALUE root FROM root WHERE <predicate>`, with every parameter it carries; a rendering of any other
shape SHALL be refused with `NotSupportedException`, never dropped (TASK-876: the filter was dropped and the whole
container aggregated).

Each aggregate SHALL be `COUNT(1)` for a `Count`, and otherwise `FUNC(IS_NULL(f) ? undefined : f)`, over the field's
non-null values (TASK-885: Cosmos DB's `SUM` / `AVG` over a null answered undefined and its `MIN` the null; shared with the
view store through `BuildFunctionSql` and `BuildAggregateSqlParts`, whose public overloads take no member types). Its
type SHALL be the in-memory one (`ResultType`, TASK-897): a `SUM` or `AVG` of a non-numeric member is refused with LINQ's
own exception and message; a `MIN` / `MAX` is answered for a number, an enum, a bool, a `Guid`, a `DateTime` (compared on
`WallClockKey`, the stored text with its fraction padded to seven digits and its stored suffix) and a string (`Ordinal`,
Cosmos DB's code-point order, TASK-907), and refused with `NotSupportedException` for any other type. A group-by member
SHALL be a scalar (`GroupKeyType`, else `NotSupportedException`), a `DateTime` grouped on its wall clock and keyed by the
group's least stored value. A decimal `AVG` SHALL be a hidden `SUM` and non-null count divided in decimal. A string
`MIN` / `MAX` SHALL select two hidden check columns (`StringOrderChecks`: `RegexMatch` counts of values holding a character
in U+E000–U+FFFF and one above U+FFFF, the pattern written as its characters, TASK-919), and a group where both count SHALL
be refused with `NotSupportedException` by name when read. Hidden columns are named `__birko_n{N}`, clear of every caller
name, and are not in the result.

A row SHALL be read as follows: a group key and a `MIN` / `MAX` deserialized as their member is read; a `COUNT` an `int`;
a `SUM` or `AVG` converted, checked, to its result type (an `int` `SUM` past `int.MaxValue` throws `OverflowException`;
a decimal `SUM` is the double to 15 significant digits); a `SUM` over no value `0` (`AggregateMath.SumOfNoValues`,
TASK-886); an `AVG`, `MIN` or `MAX` over no value, and a group key of a missing field, null.

A time bucket SHALL need both `TimeColumn` and `TimeBucketInterval` and a positive interval (else `ArgumentException`), a
`DateTime` column, a whole number of seconds and an interval dividing the time from 0001-01-01 to 1970-01-01 (each else
`NotSupportedException`). It SHALL be grouped on `FLOOR(DateTimeToTimestamp(LEFT(t, 19)) / ms) * ms` under `bucket_time`
and returned as a `DateTimeKind.Unspecified` `DateTime`; a bucket holding a non-null time Cosmos DB cannot bucket (before
1601-01-01, or text that is not ISO 8601) SHALL be refused with `NotSupportedException` (TASK-885: the bucket was ignored).
`ParseJsonResult` SHALL map a JSON row to .NET values: an integral number as `long`, another number as `double`, a string,
a bool, null, anything else as its JSON text.

#### Scenario: A filtered aggregate keeps its filter

- **Given** an `AggregateQuery<T>` whose filter the store renders as `SELECT VALUE root FROM root WHERE root["A"] > @p0`
- **When** `BuildAggregateQuery` runs
- **Then** the query is `SELECT … FROM root WHERE root["A"] > @p0 …` with `@p0` carried over; a rendering of another shape throws `NotSupportedException` (TASK-876)

#### Scenario: Results come back in LINQ's types

- **Given** a grouped aggregate with a `Count`, an `int` `Sum`, a `Guid` group key and a `DateTime` `Max`
- **When** a row is read
- **Then** the count is an `int`, the sum an `int` (checked), the key a `Guid` and the max a `DateTime` — each used to be a `long`, a `double` or text (TASK-897)

#### Scenario: A decimal average is exact

- **Given** an `Avg` of a decimal member over `1`, `0` and `0`
- **When** the aggregate runs
- **Then** it answers the decimal `SUM` divided by the count in decimal, not Cosmos DB's double `0.3333333333333333` (TASK-897)

#### Scenario: A time bucket that Cosmos DB cannot match is refused

- **Given** a time bucket of `"1.5 seconds"`, of `"7 days"`, or over a `DateTimeOffset` column
- **When** `BuildAggregateQuery` runs
- **Then** each throws `NotSupportedException` before any request: not whole seconds, not a divisor of the time from 0001-01-01 to 1970-01-01, not a `DateTime` column (TASK-885)
### Requirement: Store-agnostic aggregation query specification

The system SHALL describe a store-level aggregation with `AggregateQuery<T>` (where
`T : AbstractModel`) carrying an optional pre-aggregation `Filter`, `GroupByFields` (property
names), `Aggregates`, an optional `TimeBucketInterval` plus `TimeColumn`, an optional
`OrderBy` map of field → descending, `Limit`/`Offset`, and a `StringComparison` (default
`StringComparison.Ordinal`, TASK-907/TASK-909), with `GroupByFields` and
`Aggregates` defaulting to empty. Each `AggregateField` SHALL resolve its output key as its
explicit `Alias`, or `"{function-lowercase}_{SourcePropertyName}"` when no alias is given.
Server-side aggregation SHALL be offered as the *optional* interfaces
`IAggregatableStore<T>.Aggregate` and `IAsyncAggregatableStore<T>.AggregateAsync`.
`WithFilter(filter)` SHALL return a new query identical in every other member, with `filter`
in place of `Filter` (what a scoping decorator uses to narrow a caller's query).
`IsGrouped` SHALL be true when the query has a group-by field, a `TimeBucketInterval` or a `TimeColumn` (an ungrouped
query answers one row, also over no rows; a grouped one a row per group). `ThrowIfNothingToAggregate()` SHALL throw
`ArgumentException` (parameter `query`) naming the type and "Read the rows with Read instead. (TASK-886)" when the query
has no aggregate and is not grouped; the in-memory aggregation and the SQL connectors call it before anything runs
(TASK-886: such a query used to answer the raw rows in memory and a syntax error or column-less rows on SQL).

#### Scenario: Default alias derivation

- **Given** `new AggregateField(AggregateFunction.Sum, "Total")`
- **When** `ResolvedAlias` is read
- **Then** it is `"sum_Total"`

#### Scenario: Explicit alias wins

- **Given** `new AggregateField(AggregateFunction.Count, "Guid", "row_count")`
- **When** `ResolvedAlias` is read
- **Then** it is `"row_count"`

#### Scenario: A default query aggregates nothing

- **Given** `new AggregateQuery<Order>()`
- **When** its collections are inspected
- **Then** `GroupByFields` and `Aggregates` are empty and every optional member is `null`

#### Scenario: A query with nothing to aggregate is refused

- **Given** `new AggregateQuery<Order>()`, or one with only a filter, ordering or paging
- **When** `ThrowIfNothingToAggregate()` is called
- **Then** an `ArgumentException` reads "The aggregate query of Order has nothing to aggregate: it names no aggregate, no group-by field and no time bucket. Read the rows with Read instead. (TASK-886)"; a query with one aggregate, one group-by field or a time bucket passes

#### Scenario: WithFilter replaces only the filter

- **Given** a query with a filter, group-by fields, aggregates, a time bucket, ordering, paging and a `StringComparison`
- **When** `WithFilter(other)` is called
- **Then** a new `AggregateQuery<T>` is returned whose `Filter` is `other` and whose every other member is the original's; the original is unchanged

### Requirement: LINQ aggregation fallback

The system SHALL provide `AggregateHelper.LinqAggregateAsync` as the aggregation
implementation for stores without native support: it SHALL compile and apply `Filter`, and
SHALL resolve every group-by field, aggregate source property and time column
case-insensitively against `T`'s public instance properties, throwing `ArgumentException`
("Aggregate {role} '{name}' is not a property of {T}.") for a name that resolves to nothing.
A cancelled token SHALL be observed before the source is read (TASK-180, SH-L348), and `ApplyOrderingAndPaging` SHALL
refuse a negative offset or limit, a limit of 0 being no rows (SH-L350).
A query with nothing to aggregate SHALL be refused by `ThrowIfNothingToAggregate` before the source is read (TASK-886;
it used to answer one `AggregateResult` per source item). An ungrouped query (`IsGrouped` false) SHALL be one group of
every filtered row, so over no rows it still answers one row with no key columns (Count 0, Sum 0, Avg / Min / Max
`null`) as SQL does (TASK-886; it used to answer no row). Otherwise it SHALL group by the key tuple of
the group-by values (plus the bucket time when bucketing), compared element by element with
`object.Equals`, compute each aggregate per group, and apply ordering, offset and limit.
Each aggregate SHALL be computed with the query's `StringComparison`, and the rows SHALL be ordered by
`AggregateMath.ValueComparer(query.StringComparison)`: two strings in that comparison's order (Ordinal by default), any
other value by `Comparer<object>.Default`, `null` below every value, ties keeping the order the groups first occur in
(TASK-909; strings used to be ordered in the current culture). The in-memory aggregation honours every comparison.
Grouping SHALL NOT mutate the source entities.
`LinqAggregate` SHALL be a blocking wrapper (`GetAwaiter().GetResult()`) over the async form.

#### Scenario: No aggregates and no grouping is refused

- **Given** three `Order` instances and `new AggregateQuery<Order>()`, with or without `OrderBy`, `Offset` or `Limit`
- **When** `LinqAggregateAsync` runs
- **Then** an `ArgumentException` from `ThrowIfNothingToAggregate` is thrown and nothing is read — it used to return one raw row per entity, keyed by the entity's public property names

#### Scenario: An ungrouped query over no rows answers one row

- **Given** an empty source and a query with `Count` of `Guid`, `Sum` of `Total`, `Avg` of `Total` and `Max` of `Total`, no group-by field and no time bucket
- **When** `LinqAggregateAsync` runs
- **Then** one row is returned, with no group key, holding `count_Guid == 0`, `sum_Total == 0` in the Sum's result type, and `null` for the average and the maximum; a grouped query over the same empty source answers no row

#### Scenario: Group keys are compared as tuples, not joined strings

- **Given** orders grouped by two string fields with values `("a|b", "c")` and `("a", "b|c")`, or one field holding `null` on one order and `""` on another
- **When** the helper groups them
- **Then** each falls into its own group — the old `"|"`-joined key put both pairs (and `null` with `""`) in one group

#### Scenario: Count uses the group size, other functions read the property

- **Given** orders grouped by `Status` with aggregates `Count` and `Sum` of `Total`
- **When** the helper runs
- **Then** each row carries the group key under its group-by field name, `count_<x>` set to `group.Count()` as an `int`, and `sum_Total` computed by `AggregateMath`

#### Scenario: An unresolvable aggregate source property is refused

- **Given** an `AggregateField(Sum, "Nonexistent")`
- **When** the helper runs
- **Then** an `ArgumentException` reads "Aggregate aggregate source 'Nonexistent' is not a property of Order." — the aggregate used to be skipped and its column was simply absent

#### Scenario: Time bucketing does not mutate the source entities

- **Given** an InMemory store's live `Order` instances, `TimeBucketInterval == "1 hour"` and `TimeColumn == "Created"`
- **When** the helper groups and builds rows
- **Then** each row gains a `bucket_time` computed by `AggregateMath.TruncateToBucket`, and every source entity's `Created` value is unchanged

#### Scenario: An unparseable or zero interval is refused

- **Given** `TimeBucketInterval == "fortnightly"`, or a `TimeColumn` that does not resolve to a property, or only one of `TimeBucketInterval` / `TimeColumn` set
- **When** the helper runs
- **Then** an `ArgumentException` is thrown — "Time bucket interval 'fortnightly' could not be read as a positive interval." followed by the readable forms (TASK-913), the unresolved-property message, or "Time bucketing needs both TimeBucketInterval and TimeColumn." respectively. Bucketing used to be skipped silently with no `bucket_time` key in any row

#### Scenario: An unresolvable group-by field is refused

- **Given** `GroupByFields == ["Bogus", "Status"]` where `Bogus` is not a property of `T`
- **When** the helper runs
- **Then** an `ArgumentException` reads "Aggregate group-by field 'Bogus' is not a property of <T>." — the field used to be filtered out of the key array, so the `Status` value was written under the key `"Bogus"`

#### Scenario: Ordering and paging are applied after aggregation

- **Given** aggregate results and `OrderBy == { ["sum_Total"] = true }`, `Offset == 2`, `Limit == 3`
- **When** `ApplyOrderingAndPaging` runs
- **Then** the rows are sorted descending by the boxed value of `sum_Total`, the first two are skipped and at most three are returned; multiple order entries chain via `ThenBy`/`ThenByDescending` in the dictionary's enumeration order

#### Scenario: Rows ordered by a string key are in Ordinal order by default

- **Given** groups keyed by `Name` values `"apple"`, `"Banana"` and `null`, and `OrderBy == { ["Name"] = false }` with the default `StringComparison`
- **When** `ApplyOrderingAndPaging` runs (on any machine culture)
- **Then** the order is `null`, `"Banana"`, `"apple"`; with `StringComparison.OrdinalIgnoreCase` (or a culture comparison) the strings are ordered in that comparison instead, `null` still first

### Requirement: SQL native aggregation

The system SHALL let a SQL connector answer an `AggregateQuery<T>` with one `GROUP BY` statement
through `SelectAggregate<T>(type, query)` (sync) and `SelectAggregateAsync<T>(type, query, ct)`
(async, streaming). The table SHALL be resolved through `LoadUsableTable(type)`, which never answers null: a type that
maps to no table throws `TableAttributeException` (from `DataBase.LoadTable`), and a table with a column name the
provider rejects throws `NotSupportedException` before any SQL (TASK-872, TASK-891; a null table used to yield nothing).
A query with nothing to aggregate SHALL be refused by `ThrowIfNothingToAggregate` (TASK-886). The statement
SHALL select from the type's one table with no joins; each group-by field SHALL be both selected
and grouped by; each aggregate SHALL be selected as `{FragmentDialect.Aggregate(function, column, source, result,
query.StringComparison)} AS {QuoteIdentifier(ResolvedAlias)}`, where `result` is `AggregateMath.ResultType(function,
source)` (TASK-892), a `Count` always as `COUNT(*)` whatever its source property; the filter SHALL be parsed with
`DataBase.ParseConditionExpression`; `Limit` and `Offset` SHALL be passed to the entity `CreateSelectCommand`.
The dialect SHALL render a `Sum` as `COALESCE({Sum(column)}, {ZeroSum})`, so a SUM over no rows or only NULLs is 0
(TASK-886); an `Avg` of an integral column over a double operand (`AVG(column * 1.0E0)`, PostgreSQL its own cast), so
it is C#'s double average (TASK-892); a `Min` / `Max` of a non-string column as `MIN(column)` / `MAX(column)`; and a
`Min` / `Max` of a string column as the provider's `OrdinalStringExtreme` (UTF-16 code-unit order, no padding), refusing
with `NotSupportedException` (`AggregateMath.StringOrderNotSupported`, "SQL aggregate refused: …") a `StringComparison`
other than `Ordinal`, or a provider with no ordinal form (TASK-907). An `Avg` the dialect cannot compute as C# does in
one column (`HasExactAverage` false: a `decimal` source or result on a server) SHALL instead select `Sum(column)` and
`COUNT(column)`, read as the SUM divided by the COUNT in C# `decimal` (`null` when the COUNT is 0), and be ordered by the
server's `AVG(column)` (TASK-892). A string or `char` group-by field SHALL be grouped by `FragmentDialect.OrdinalGroupTerms(column)`
— the column and its exact form (`OrdinalText`), or the column alone where the dialect has no exact form — so the groups
are exactly C#'s whatever the column's collation merges (case twins, trailing spaces, `ß`/`ss`), each answering its own
text (TASK-911), and ordered ordinally (TASK-909). A `char` key is stored as text too (TASK-913: measured, SQL Server and
MySQL made one group `(a, 7)` of `'a'`, `'A'`, `'a'`, where C# makes `(A, 2)`, `(a, 5)`). An unreadable time bucket interval
SHALL be refused through `TimeIntervalParser.Refusal`, naming the forms the parser reads (TASK-913).
Every property name — group-by field, time column, aggregate source — SHALL be resolved to its SQL column by
`ResolveSqlName`, which matches the type's field metadata case-insensitively on property name, then on column name,
and **throws `ArgumentException` naming the role and the name** when neither matches (TASK-706: the name used to be
interpolated as written). Every `query.OrderBy` key SHALL be resolved before it reaches `CreateSelectCommand`: a
group-by field (property or column name) to its column, an aggregate alias to the quoted alias, `bucket_time` to
`bucket_time`; any other key SHALL throw `ArgumentException`. A key that is a string group-by field or a string
`Min` / `Max` alias SHALL be rendered as `FragmentDialect.OrdinalOrderTerms(operand, role)` — the provider's
`OrdinalOrderKey`, after a `CASE WHEN … IS NULL THEN 0 ELSE 1 END` term on a provider that puts NULL last ascending
(PostgreSQL) — each term taking the key's direction, so the server orders and pages the rows in Ordinal order, NULL
first; every other key that can be NULL (a nullable group key, a `Sum` / `Avg` / `Min` / `Max` alias) SHALL be rendered
as `FragmentDialect.NullFirstOrderTerms(sql, operand)`, the same NULL-first term (over the aggregate, which PostgreSQL
does not accept by alias inside an expression) before the key (TASK-912: measured, PostgreSQL and TimescaleDB put a NULL
int key and a NULL `Min` last ascending); a `StringComparison` other than `Ordinal` with such a key, or a provider with no ordinal key, SHALL throw
`NotSupportedException` (`AggregateMath.StringRowOrderNotSupported`) before a request (TASK-909). A time bucket SHALL need both `TimeBucketInterval` and
`TimeColumn` (one alone throws `ArgumentException`), an interval `TimeIntervalParser.Parse` reads as a positive
`TimeSpan` (otherwise `ArgumentException`), and is selected as the connector's `TimeBucketExpression(interval, column)
AS bucket_time`, grouped by `bucket_time`: the base connector throws `NotSupportedException`, and TimescaleDB renders
`time_bucket(INTERVAL '<seconds> seconds', column)` from the parsed `TimeSpan`, so no caller text reaches the SQL.
Each row SHALL become an `AggregateResult` keyed by each group-by field as the query names it, `bucket_time` and each
aggregate's `ResolvedAlias` (TASK-892: it used to be keyed by the reader's column names, which PostgreSQL folded, so
`GetValue("Kind")` found nothing), `DBNull` read as `null`: a group key and a non-numeric `Min` / `Max` read by the
column's own reader into the property's type (SQLite's text dates and Guids, an enum, a UTC column's kind), `bucket_time`
as the reader's raw value, and a `Count` or numeric aggregate converted exactly by `Fields.AggregateValue.Convert` into
`ResultType` (a `Count` an `int`, the others nullable), which throws `InvalidCastException` for a fraction read into an
integral type and `OverflowException` for a value out of range (TASK-892).
An aggregate SHALL never be split by IN-list chunking (its groups would span chunks): it is planned through
`PlanInListChunks("aggregate", …)` with that reason, so a filter whose `IN` list is within the provider's
`MaxCommandParameters` runs as one statement and one past it is refused with `NotSupportedException` before the reader
runs, rather than failing in the driver (TASK-833).

#### Scenario: A grouped sum is one GROUP BY statement

- **Given** `AggregateQuery<Order>` with `GroupByFields == ["Status"]` and `Sum` of `Total`
- **When** `SelectAggregate` builds the command
- **Then** it selects `Status` and `COALESCE(SUM(Total), 0) AS <quoted "sum_Total">` (SQLite sums a `decimal` through its exact `SqLiteDecimal.SumAggregate`) from the order table, grouped by `Status` (and its exact form when `Status` is a string), and each row's result is keyed `Status` and `sum_Total`, the sum in the type `AggregateMath.ResultType(Sum, typeof(decimal))` names

#### Scenario: An ungrouped SUM over no rows is 0

- **Given** an empty table and an ungrouped query with `Count` and `Sum` of an `int` property
- **When** `SelectAggregate` runs
- **Then** one row is returned with the count `0` (an `int`) and the sum `0` (an `int`), not `NULL` — TASK-886 removed the `sumOfNoValuesIsZero` flag that kept the store's SUM `NULL`

#### Scenario: A string group key and a string MIN are Ordinal

- **Given** rows whose `Name` holds `"a"`, `"A"` and `"a "` on SQL Server or MySQL, `GroupByFields == ["Name"]`, `Min` of `Name` and `OrderBy == { ["Name"] = false }`
- **When** the statement runs with the default `StringComparison`
- **Then** three groups come back, each with its own key text, ordered as C#'s Ordinal orders them, and the MIN of a group is its Ordinal minimum; the same query with `StringComparison.OrdinalIgnoreCase` throws `NotSupportedException` naming the comparison before anything is sent

#### Scenario: A decimal average on a server is divided in C#

- **Given** `Avg` of a `decimal` property on SQL Server, MySQL or PostgreSQL
- **When** the select list is built and read
- **Then** it selects `SUM(column)` and `COUNT(column)` instead of `AVG`, and the row's value is their `decimal` quotient (`null` over no values); ordering by that alias orders by `AVG(column)`

#### Scenario: Count ignores its source property

- **Given** an `AggregateField(Count, "Guid", "n")`
- **When** the select list is built
- **Then** the column is `COUNT(*) AS <quoted "n">` — the source property is not consulted

#### Scenario: An unknown property name is refused before the database sees it

- **Given** a group-by field, time column or aggregate source naming no property or column of the type (e.g. `length(Name)`)
- **When** the select list is built
- **Then** `ArgumentException` is thrown naming the role ("group-by field", "time column", "source") and the name; nothing is sent

#### Scenario: An ORDER BY key must name a group, an alias or the bucket

- **Given** `OrderBy == { "total": true }` with an aggregate aliased `total`, or `{ "Name": false }` with `Name` grouped
- **When** the statement is built
- **Then** it orders by the quoted alias, or by `Name`'s column; a key such as `random()` throws `ArgumentException` instead

#### Scenario: A time bucket only on a provider that has one

- **Given** `TimeBucketInterval == "1 hour"` and `TimeColumn == "Created"`
- **When** the select list is built
- **Then** on TimescaleDB it contains `time_bucket(INTERVAL '3600 seconds', Created) AS bucket_time` and `bucket_time` is a GROUP BY key; on any other SQL provider `NotSupportedException` is thrown; an interval that does not parse (`"soon"`, or text carrying SQL) throws `ArgumentException` on every provider

### Requirement: Pure aggregate computation

The system SHALL compute aggregates over boxed values in `AggregateMath`:
`TruncateToBucket` floors a `DateTime` to a multiple of `bucketTicks` preserving its `Kind`, and refuses a `bucketTicks` of
0 or less with `ArgumentOutOfRangeException` (TASK-180, SH-L349: a DivideByZeroException);
`ComputeSum` and `ComputeAvg` throw `NotSupportedException` for a non-numeric underlying
(non-nullable) property type — checked before the values, so even for an empty list —
`ComputeSum` returns 0 in its result type for an empty value list (TASK-886, the user's decision: it used to be `null`),
`ComputeAvg` returns `null` for an empty value list, and both dispatch across `decimal`, `double`, `float`, `int` and
`long` natively, summing `short`, `byte`, `sbyte`, `ushort` and `uint` as `long` and `ulong` as
`decimal`, and averaging every one of those integral types as `double`; `SumOfNoValues(propertyType)` SHALL answer that
0 (the one producer a native store answers a SUM over no values with); `ComputeAggregate` returns the supplied
`groupCount` for `Count` without inspecting the values, strips nulls before `Sum`/`Avg`, and
returns `Min`/`Max` via `ValueComparer(stringComparison)` (its optional last parameter, default `Ordinal`) or `null` when
nothing non-null remains (TASK-907: a string extreme used the default comparer, the current culture's order).
`ResultType(function, propertyType)` SHALL name the CLR type `ComputeAggregate` answers in: `Count` an `int`; `Sum` the
property's `int`, `long`, `decimal`, `double` or `float`, a smaller integer as `long`, a `ulong` as `decimal`; `Avg` a
`decimal`, `double` or `float` as itself and any integer as `double`; `Min` / `Max` the property's own (non-nullable)
type; a `Sum` / `Avg` of a non-numeric type throws `NotSupportedException` as `ComputeSum` does (TASK-892).

#### Scenario: Sum over a small integral type is a long

- **Given** a property of type `short` (or `byte`, `sbyte`, `ushort`, `uint`) holding non-null values, and one of type `ulong`
- **When** `ComputeSum` runs
- **Then** the `short`-like sums are returned as `long` and the `ulong` sum as `decimal` (which holds any `ulong` sum) — these used to answer `null` where SQL `SUM` and ES `sum` answer a number

#### Scenario: Sum over a non-numeric type is refused

- **Given** a property of type `string` (or `DateTime`)
- **When** `ComputeSum` or `ComputeAvg` runs
- **Then** a `NotSupportedException` reads "Sum is not defined for String." (or "Avg …"), never `null`

#### Scenario: Count ignores the value list

- **Given** `ComputeAggregate(AggregateFunction.Count, values: [], propertyType: typeof(int), groupCount: 7)`
- **When** it runs
- **Then** `7` is returned

#### Scenario: All-null group yields 0 for Sum and null for Avg, Min and Max

- **Given** a group whose aggregated `int?` property is null on every item
- **When** `ComputeAggregate` runs for `Sum`, `Avg`, `Min` and `Max`
- **Then** `Sum` returns `0` (an `int`, as `SumOfNoValues(typeof(int?))` does) and `Avg`, `Min` and `Max` return `null` — the Sum used to be `null` too

#### Scenario: Result types follow the function and the property

- **Given** `ResultType` for `Count` of a `string`, `Sum` of a `short`, `Sum` of a `ulong`, `Avg` of an `int?`, `Avg` of a `decimal` and `Max` of a `DateTime?`
- **When** each is read
- **Then** they are `int`, `long`, `decimal`, `double`, `decimal` and `DateTime`; `ResultType(Sum, typeof(string))` throws `NotSupportedException`

#### Scenario: Bucket truncation preserves DateTimeKind

- **Given** `dt = 2026-07-30T13:47:12Z` (`Kind == Utc`) and `bucketTicks == TimeSpan.FromHours(1).Ticks`
- **When** `TruncateToBucket` runs
- **Then** `2026-07-30T13:00:00` with `Kind == Utc` is returned

### Requirement: Aggregate string order is Ordinal unless the query asks otherwise

The system SHALL take a string `Min` / `Max`, and order result rows by a string group key or string `Min` / `Max`, in
`AggregateQuery<T>.StringComparison` (default `StringComparison.Ordinal`, so `"Banana"` is below `"apple"` in every
culture; TASK-907, TASK-909, the user's decisions). `AggregateMath.ValueComparer(comparison)` SHALL compare two strings
by `StringComparer.FromComparison(comparison)` and any other pair by `Comparer<object>.Default`; it never orders a
non-string value differently. `ThrowIfStringOrderNotOrdinal(provider)` SHALL throw, before anything is read,
`AggregateMath.StringOrderNotSupported(provider, function, "{T}.{Member}", comparison)` for the first `Min` / `Max`
whose source property (resolved case-insensitively) is a `string` when the comparison is not `Ordinal`, and pass
otherwise; the native MongoDB and Cosmos DB stores call it first. The refusal texts SHALL have one producer each:
`StringOrderNotSupported` ("{provider} refused: {function} of the string {member} in {comparison} order. … (TASK-907)",
naming the order the provider does take, or that it takes none exactly when `supported` is null),
`StringRowOrderNotSupported` ("{provider} refused: the result rows ordered by the string {key} in {comparison} order. …
(TASK-909)"), and `MixedAstralNotSupported` (a code-point-ordering provider's refusal of a group holding both a
character above U+FFFF and one in U+E000–U+FFFF, the one case where code-point order and UTF-16 Ordinal disagree), all
`NotSupportedException`. `HighBmpCharacters` and `AstralCharacters` SHALL be the regular-expression classes of those two
ranges, written with the characters themselves.

#### Scenario: Ordinal by default, culture-independent

- **Given** a group whose `Name` values are `"apple"` and `"Banana"`, under the `sk-SK` culture
- **When** `ComputeAggregate(Min, values, typeof(string), 2)` runs with the default comparison
- **Then** `"Banana"` is returned; with `StringComparison.OrdinalIgnoreCase` `"apple"` is returned

#### Scenario: A provider taking only Ordinal refuses another order before reading

- **Given** an `AggregateQuery<Order>` with `Min` of `Name` (a `string`) and `StringComparison == CurrentCulture`
- **When** `ThrowIfStringOrderNotOrdinal("MongoDB aggregate of Order")` is called
- **Then** a `NotSupportedException` starting "MongoDB aggregate of Order refused: Min of the string Order.Name in CurrentCulture order." is thrown; with `Ordinal`, or a `Min` of a non-string property, nothing is thrown

### Requirement: Aggregate result access

The system SHALL expose an aggregation row as a read-only dictionary plus a typed
`GetValue<TVal>(alias)` accessor that returns the value directly when it is already of type
`TVal`, otherwise attempts `Convert.ChangeType`, and returns `default` when the key is
missing, the value is `null`, or the conversion throws.

#### Scenario: Numeric widening via conversion

- **Given** a row whose `"sum_Total"` value is the boxed `int` 42
- **When** `GetValue<decimal>("sum_Total")` is called
- **Then** `42m` is returned

#### Scenario: Failed conversion is swallowed

- **Given** a row whose `"label"` value is the string `"abc"`
- **When** `GetValue<int>("label")` is called
- **Then** `0` is returned and no exception escapes

#### Scenario: Missing bucket_time yields null

- **Given** a row produced by an un-bucketed aggregation, so no `bucket_time` key exists
- **When** `GetBucketTime()` is called
- **Then** `null` is returned. It read `GetValue<DateTime>`, so `DateTime.MinValue` (TASK-180, SH-L347)

### Requirement: Expression-based sort specification

The system SHALL build an `OrderBy<T>` only through the static factories
`By`, `ByDescending` and `ByName` — the constructor is private — each starting a fresh
single-field specification, with `ThenBy` / `ThenByDescending` appending further fields in
call order, and `ThenByName(propertyName, descending = false)` appending a field by name with
no property check, as `ByName` starts one. `ToDictionary()` SHALL project the fields to property-name → descending in
order, a repeated property keeping its FIRST direction: a later sort on it only orders rows the first left tied, which are
equal on it (TASK-180, SH-L352: the last one won, so `By(Total).ThenByDescending(Total)` sorted descending).

#### Scenario: Multi-level sort preserves order

- **Given** `OrderBy<Order>.ByDescending(o => o.Created).ThenBy(o => o.Number)`
- **When** `Fields` is read
- **Then** it contains `OrderByField("Created", true)` followed by `OrderByField("Number", false)`

#### Scenario: ByName accepts an arbitrary string

- **Given** `OrderBy<Order>.ByName("bucket_time", descending: true)`
- **When** `Fields` is read
- **Then** it contains a single `OrderByField("bucket_time", true)` with no compile-time or runtime property check

#### Scenario: ThenByName appends a named key

- **Given** `OrderBy<Order>.ByName("Created", descending: true).ThenByName("Guid")`
- **When** `Fields` is read
- **Then** it contains `OrderByField("Created", true)` followed by `OrderByField("Guid", false)`, and `ThenByName` returns the same instance

#### Scenario: A repeated property keeps its first direction

- **Given** `OrderBy<Order>.By(o => o.Total).ThenByDescending(o => o.Total)`
- **When** `ToDictionary()` is called
- **Then** the result has one entry, `["Total"] = false`

### Requirement: Shared sort application

The system SHALL apply an `OrderBy<T>` to an `IQueryable<T>` by building
`OrderBy`/`OrderByDescending`/`ThenBy`/`ThenByDescending` calls reflectively against
`Queryable` (preserving the provider, so RavenDB / Cosmos / EF translate the sort
server-side), and to an `IEnumerable<T>` by compiling each key selector to
`Func<T, object>` and chaining LINQ-to-Objects sorts, with the default comparer or, through the overload taking one, the
caller's `IComparer<object?>` (TASK-1145). A null `orderBy`, a null `Fields` or an
empty `Fields` SHALL return the input sequence unchanged.

#### Scenario: Null or empty ordering is a pass-through

- **Given** a queryable or enumerable and `orderBy == null`
- **When** `OrderByHelper.ApplyTo` is called
- **Then** the same instance is returned without any sort call

#### Scenario: Queryable ordering keeps the provider

- **Given** a Raven `IRavenQueryable<TView>` and a two-field `OrderBy<TView>`
- **When** `ApplyTo` runs
- **Then** the returned queryable is still a Raven queryable (this is what lets `RavenViewStore` cast to `IRavenQueryable<TView>` afterwards)

#### Scenario: An unknown property name throws

- **Given** `OrderBy<Order>.ByName("Nonexistent")`
- **When** `OrderByHelper.ApplyTo` builds `Expression.Property`
- **Then** an `ArgumentException` is thrown by the expression factory

### Requirement: Time-interval parsing

The system SHALL parse an interval string culture-invariantly, by first attempting
`TimeSpan.TryParse` with `CultureInfo.InvariantCulture`, then falling back to a two-token
`"{number} {unit}"` form (split on spaces with empty entries removed, the number parsed with
`NumberStyles.Float` invariantly) recognising second(s)/s,
minute(s)/m/min/mins, hour(s)/h/hr/hrs and day(s)/d case-insensitively, and SHALL return
`TimeSpan.Zero` — never throw — for a null, whitespace, unrecognised-unit or otherwise
unparseable input. `ToSqlInterval` SHALL render a parsed non-zero span as the largest whole
unit among days, hours, minutes, seconds, and SHALL refuse input that parses to zero with `Refusal`'s
`ArgumentException` (TASK-180, SH-L351: the original string was returned for a caller to put into SQL; rule 34).

#### Scenario: Human-readable and TimeSpan forms both parse

- **Given** the inputs `"5 minutes"`, `"30 s"`, `"1 hr"` and `"00:15:00"`
- **When** `TimeIntervalParser.Parse` runs
- **Then** the results are 5 minutes, 30 seconds, 1 hour and 15 minutes

#### Scenario: Parsing does not depend on the process culture

- **Given** the current culture is `sk-SK` (comma decimal separator) and the inputs `"1.5 hours"` and `"2  minutes"` (two spaces)
- **When** `Parse` runs
- **Then** 90 minutes and 2 minutes are returned — the first used to come back as `TimeSpan.Zero` under a comma-decimal culture, so one query bucketed differently by process locale

#### Scenario: A bare number is interpreted as days

- **Given** the input `"5"`
- **When** `Parse` runs
- **Then** `TimeSpan.TryParse` succeeds and 5 **days** is returned

#### Scenario: Unrecognised unit yields zero

- **Given** the inputs `"3 fortnights"`, `"abc"`, `""` and `null`
- **When** `Parse` runs
- **Then** `TimeSpan.Zero` is returned in each case with no exception

#### Scenario: SQL formatting truncates to the largest whole unit

- **Given** the inputs `"90 minutes"` and `"1.5 days"`
- **When** `ToSqlInterval` runs
- **Then** `"1 hours"` and `"1 days"` are returned — the remainder is discarded

#### Scenario: Unparseable input is refused

- **Given** the input `"1 week"`, or text carrying SQL
- **When** `ToSqlInterval` runs
- **Then** `ArgumentException` names `interval`; the text was returned unchanged for a caller to embed

### Requirement: Paged view result container

The system SHALL provide `ViewResult<TView>` as an immutable pair of `Items` and an optional
`TotalCount`, with a shared `Empty` instance holding no items and a total of `0`. No
`IViewStore<TView>` member returns it — the query contract returns `IEnumerable<TView>` plus a
separate `long` count — and no backend in this capability constructs one, so the type is
unreferenced outside its own declaration.

#### Scenario: Empty singleton

- **Given** `ViewResult<OrderSummary>.Empty`
- **When** it is inspected
- **Then** `Items` is empty and `TotalCount` is `0`, and the same instance is returned on every access

#### Scenario: Total count is optional

- **Given** `new ViewResult<OrderSummary>(items)` with no second argument
- **When** `TotalCount` is read
- **Then** it is `null`
