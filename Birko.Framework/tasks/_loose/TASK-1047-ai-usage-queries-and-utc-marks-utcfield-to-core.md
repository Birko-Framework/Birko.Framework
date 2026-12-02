---
id: TASK-1047
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-530, TASK-1037]
findings: []
pr: null
github-issue: null
jira-key: null
---

# AI usage queries for DraCode, UTC instants on the AI resilience models, and `[UtcField]` moved to Birko.Data.Models

## Context

Asked for by DraCode (its TASK-128, which adopts Birko.AI.Resilience.Data from TASK-530 and deletes its own
`SqlUsageRepository`); the user chose "Birko first" there and "file and build it now" here (2026-12-02).

1. Three queries DraCode's repository answers today and `StoreUsageRepository` did not: spend per project (all time),
   usage per provider and project in a window (the admin cost report), and one project's records (its Stats tab).
2. `UsageRecordModel` (`RecordedAt`, `CreatedAt`, `UpdatedAt`) and `CircuitBreakerStateModel` (`OpenedAt`,
   `LastFailureAt`, `UpdatedAt`) carried no UTC mark, so on SQL they read back `Unspecified`, which DraCode's TASK-235
   rule (`StoredTimesStayUtcTests`) forbids.
3. DraCode asked how to drop its old `usage_records` table (SQL) / `UsageRecordEntity` collection (MongoDB) through
   `IStoreFactory`.

## Decisions (2026-12-02, the user)

- The per-property mark: the only one was `Birko.Data.SQL.Attributes.UtcField`, and Birko.AI.Resilience.Data has no SQL
  dependency. Asked "why not use UtcField as the name": the only obstacle was a name clash with a second attribute, so
  **`[UtcField]` itself moved to Birko.Data.Models** (`UtcFieldAttribute`), same name and meaning. The SQL loader turns it
  into an internal `UtcInstantField` (renamed so `[UtcField]` is not ambiguous where both namespaces are imported).
  Fluent `IsUtc()` stays for models that cannot be annotated.
- Asked whether other attributes belong in Birko.Data.Models: no. `Table`, `NamedField`, `PrimaryField`,
  `RequiredField`, `MaxLengthField` and `IgnoreField` already have BCL equivalents the SQL mapper reads (`[Table]`,
  `[Column]`, `[Key]`, `[Required]`, `[MaxLength]`, `[NotMapped]`); `PrecisionField`, `ScaleField` and `IncrementField` are
  SQL storage details. `IndexedField` / `UniqueField` / `CompositeIndex` are the one candidate, as a backend-neutral index
  declaration feeding `IIndexingStoreFactory`; that is a feature, offered to the user as its own task.

## Acceptance criteria

- [x] `IUsageRepository.GetSpendByProjectAsync`, `GetUsageByProviderAndProjectAsync`, `GetProjectRecordsAsync`, with
      default bodies that refuse (`NotSupportedException`), implemented by `StoreUsageRepository` (database aggregates;
      the records are a filtered read)
- [x] The two models' times read back as UTC on SQL, tested red first
- [x] `[UtcField]` moved to Birko.Data.Models with no behaviour change, proven by the SQL suites
- [x] DraCode told, with the PlanRepair note and the table-drop answer

## Out of scope

- DraCode's TASK-132 requests (Git branch review queries, an after-merge hook): their own task.

## Human test plan

N/A — fully covered by automated tests; DraCode's own `StoredTimesStayUtcTests` exercise it in DraCode.

## Outcome (2026-12-02)

- **Birko.Data.Core:** `Models/UtcFieldAttribute.cs` (moved, docs carried).
- **Birko.Data.SQL:**
  - `Attributes.UtcField` became the internal marker `UtcInstantField`.
  - `DataBase.LoadField` adds it for a `[UtcField]` (matched by full name, so a split-aggregator copy counts), as it
    already did for `IsUtc()` and `[UtcTimestamps]`.
  - The foreign-attribute rebuild and `AbstractField` use the marker.
  - `DomainEventModel` names the new type.
- **Birko.AI.Resilience:** the three queries on `IUsageRepository`, and `ProviderProjectUsageSummary`.
- **Birko.AI.Resilience.Data:**
  - `StoreUsageRepository` implements them.
  - `UsageRecordModel.ToEntity`.
  - `[UtcTimestamps]` on both models, `[UtcField]` on `RecordedAt`, `OpenedAt`, `LastFailureAt`.
- **Tests:** `ResilienceStoreTests` +6 (InMemory and SQLite each), 36/36.
  - Without the marks, the two UTC tests fail on SQLite.
  - The foreign-attributes fixture now links the moved attribute, so the by-name match for a copy from another
    assembly is exercised.
- **PlanRepair:** an `AiUsageRecords` / `AiCircuitBreakerStates` table created before keeps its wall-clock type until
  `PlanRepair` changes it: `timestamptz` on PostgreSQL, `datetimeoffset` on SQL Server, none on SQLite / MySQL.
- **Dropping DraCode's old data** needs no new API. A one-off model, `[Table("usage_records")] class OldUsageRecord :
  AbstractModel { }` (`[Table("UsageRecordEntity")]` for MongoDB), and `factory.GetAsyncStore<OldUsageRecord>().DestroyAsync()`:
  SQL runs `DROP TABLE` for the type's table, MongoDB drops the collection.
- **Consumer impact of the move:**
  - `[UtcField]` in attribute position compiles wherever `Birko.Data.Models` is imported. DraCode's 7 entity files all
    import it.
  - Code naming the type writes `UtcFieldAttribute`. DraCode's `StoredTimesStayUtcTests` uses `GetCustomAttribute<UtcField>()`
    and needs that one-word change. Told.
  - Symbio does not use it.
- **Specs, scoped:**
  - `schema-index-and-ddl`: the rebuild list names `UtcInstantField`; `[UtcField]` is matched by full name.
  - `llm-provider-and-agents`: the three queries, the UTC marks and two scenarios.
  - The user accepted both diffs.
- **Regression, live** (PostgreSQL, SQL Server, MySQL, MongoDB, RavenDB, Elasticsearch, Cosmos DB):
  - SQL 1284, SqLite 3258, PostgreSQL 2660, MSSql 2714, MySQL 2678.
  - EventSourcing.SQL 37, Models.SQL 81, Models.Users.SQL 43.
  - AI.Resilience 24, AI.Resilience.Data 36, OAuth.Server.StoreFactory 282.
  - All pass. `CrossAssemblyFieldAttributeTests` now requires the moved `[UtcField]` instead of the loader's marker.
