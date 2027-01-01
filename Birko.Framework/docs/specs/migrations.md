---
area: migrations
generated-at: 43696c36c3c2bb8de19d9802ee116c7cc7b0263e
generated-on: 2026-12-29
sources:
  - ../Birko.Data.Migrations.CosmosDB/Context/CosmosDBDataMigrator.cs
  - ../Birko.Data.Migrations.CosmosDB/Context/CosmosDBMigrationContext.cs
  - ../Birko.Data.Migrations.CosmosDB/Context/CosmosDBSchemaBuilder.cs
  - ../Birko.Data.Migrations.CosmosDB/CosmosMigrationRunner.cs
  - ../Birko.Data.Migrations.CosmosDB/CosmosMigrationStore.cs
  - ../Birko.Data.Migrations.CosmosDB/Settings/CosmosMigrationSettings.cs
  - ../Birko.Data.Migrations.ElasticSearch/Context/ElasticSearchDataMigrator.cs
  - ../Birko.Data.Migrations.ElasticSearch/Context/ElasticSearchMigrationContext.cs
  - ../Birko.Data.Migrations.ElasticSearch/Context/ElasticSearchSchemaBuilder.cs
  - ../Birko.Data.Migrations.ElasticSearch/ElasticSearchMigrationRunner.cs
  - ../Birko.Data.Migrations.ElasticSearch/ElasticSearchMigrationStore.cs
  - ../Birko.Data.Migrations.ElasticSearch/Settings/ElasticSearchMigrationSettings.cs
  - ../Birko.Data.Migrations.InfluxDB/Context/InfluxBucketLookup.cs
  - ../Birko.Data.Migrations.InfluxDB/Context/InfluxSync.cs
  - ../Birko.Data.Migrations.InfluxDB/Context/InfluxDBDataMigrator.cs
  - ../Birko.Data.Migrations.InfluxDB/Context/InfluxDBMigrationContext.cs
  - ../Birko.Data.Migrations.InfluxDB/Context/InfluxDBSchemaBuilder.cs
  - ../Birko.Data.Migrations.InfluxDB/InfluxMigrationRunner.cs
  - ../Birko.Data.Migrations.InfluxDB/InfluxMigrationStore.cs
  - ../Birko.Data.Migrations.MongoDB/Context/MongoDataMigrator.cs
  - ../Birko.Data.Migrations.MongoDB/Context/MongoMigrationContext.cs
  - ../Birko.Data.Migrations.MongoDB/Context/MongoSchemaBuilder.cs
  - ../Birko.Data.Migrations.MongoDB/MongoMigrationRunner.cs
  - ../Birko.Data.Migrations.MongoDB/MongoMigrationStore.cs
  - ../Birko.Data.Migrations.MongoDB/Settings/MongoMigrationSettings.cs
  - ../Birko.Data.Migrations.RavenDB/Context/RavenDBDataMigrator.cs
  - ../Birko.Data.Migrations.RavenDB/Context/RavenDBMigrationContext.cs
  - ../Birko.Data.Migrations.RavenDB/Context/RavenDBSchemaBuilder.cs
  - ../Birko.Data.Migrations.RavenDB/RavenMigrationRunner.cs
  - ../Birko.Data.Migrations.RavenDB/RavenMigrationStore.cs
  - ../Birko.Data.Migrations.RavenDB/Settings/RavenMigrationSettings.cs
  - ../Birko.Data.Migrations.SQL/Context/SchemaField.cs
  - ../Birko.Data.Migrations.SQL/Context/SqlDataMigrator.cs
  - ../Birko.Data.Migrations.SQL/Context/SqlMigrationContext.cs
  - ../Birko.Data.Migrations.SQL/Context/SqlSchemaBuilder.cs
  - ../Birko.Data.Migrations.SQL/CreateTablesMigration.cs
  - ../Birko.Data.Migrations.SQL/Settings/SqlMigrationSettings.cs
  - ../Birko.Data.Migrations.SQL/SqlMigrationRunner.cs
  - ../Birko.Data.Migrations.SQL/SqlMigrationStore.cs
  - ../Birko.Data.Migrations.SQL/SqlScriptMigration.cs
  - ../Birko.Data.Migrations.TimescaleDB/Context/TimescaleDBMigrationContext.cs
  - ../Birko.Data.Migrations.TimescaleDB/ContinuousAggregateParts.cs
  - ../Birko.Data.Migrations.TimescaleDB/TimescaleDBMigration.cs
  - ../Birko.Data.Migrations.TimescaleDB/TimescaleDBMigrationRunner.cs
  - ../Birko.Data.Migrations/AbstractMigration.cs
  - ../Birko.Data.Migrations/AbstractMigrationRunner.cs
  - ../Birko.Data.Migrations/Context/IDataMigrator.cs
  - ../Birko.Data.Migrations/Context/IMigrationContext.cs
  - ../Birko.Data.Migrations/Context/MigrationFilter.cs
  - ../Birko.Data.Migrations/Context/MigrationFilterTerm.cs
  - ../Birko.Data.Migrations/Exceptions/MigrationException.cs
  - ../Birko.Data.Migrations/IMigration.cs
  - ../Birko.Data.Migrations/IMigrationRunner.cs
  - ../Birko.Data.Migrations/IMigrationStore.cs
  - ../Birko.Data.Migrations/MigrationDirection.cs
  - ../Birko.Data.Migrations/MigrationResult.cs
  - ../Birko.Data.SQL.View.Migrations/Migrations/ViewMigrationExtensions.cs
  - ../Birko.Data.SQL.View.Migrations/Migrations/ViewSqlGenerator.cs
# source-commits: omitted — every source is inside this repo, so `generated-at` covers them (regen step 5c).
shaped-by: [FEATURE-014]
# Evidence pass 2026-12-23 over 706 feature-linked tasks: 565 resolved, 141 did not (no reachable commit whose subject
# leads with the id, the state gate, or a collided id: TASK-554, 597 and 812 each named two tasks). A consumer's own id ("Symbio TASK-819") is not evidence. Earlier entries kept append-only.
shaped-by-derived: true
shaped-by-unresolved: 141
---
# Schema/data migration runner and backend contexts

## Purpose

This capability lets an application evolve its persistent store in version-tracked steps. A
consumer writes migrations — each a numbered `Up`/`Down` pair — registers them with a per-backend
runner, and calls `Migrate()` or `Rollback(version)`. The runner asks a *migration store* which
versions have already been applied, decides which migrations fall in the requested range, executes
them in order, and records each one it applied.

Migrations are written against a platform-neutral `IMigrationContext`, which exposes a schema
builder (create/drop collections, add/drop/rename fields, create/drop indexes), a data migrator
(update/delete/count/copy/bulk-insert documents using a small Mongo-style JSON filter dialect), a
provider name, and a `Raw()` escape hatch handing back the native client. Seven backends implement
the contract — SQL (with MSSql/MySQL/PostgreSQL/SQLite dialects through a connector), TimescaleDB
(a specialisation of SQL), MongoDB, ElasticSearch, RavenDB, CosmosDB and InfluxDB — and they do
**not** all honour the neutral contract to the same degree. The divergences are recorded explicitly
below because they are what a consumer actually has to plan around.

A small integration layer, `Birko.Data.SQL.View.Migrations`, adds `CreateView` / `DropView`
extension methods on `IMigrationContext` that render a SQL view from `Birko.Data.SQL.View` metadata and
execute it on the SQL migration's own connection and transaction.

## Requirements

### Requirement: Migration identity and metadata

The system SHALL identify each migration by a `long Version`, a `string Name`, a `string
Description` and a `DateTime CreatedAt`. `AbstractMigration` SHALL default `Description` to `Name`
and SHALL set `CreatedAt` to `DateTime.UtcNow` at construction time. `AbstractMigration.ToString()`
SHALL return `"Migration {Version}: {Name}"`.

#### Scenario: Description defaults to Name

- **Given** a class deriving from `AbstractMigration` that overrides only `Version` and `Name`
- **When** its `Description` property is read
- **Then** it returns the same string as `Name`

#### Scenario: CreatedAt is capture time, not authoring time

- **Given** a migration type deriving from `AbstractMigration`
- **When** two instances are constructed at different moments
- **Then** each instance's `CreatedAt` is the `DateTime.UtcNow` of its own construction, so the
  value recorded in the migration store reflects when the process created the object, not when the
  migration was written

#### Scenario: TimescaleDB migrations do not inherit the defaults

- **Given** `TimescaleDBMigration`, which implements `IMigration` directly rather than deriving from
  `AbstractMigration`
- **When** a subclass is written
- **Then** `Version`, `Name`, `Description`, `CreatedAt`, `Up` and `Down` are all `abstract` and must
  be supplied by the subclass — there is no `Description => Name` default and no `CreatedAt =
  DateTime.UtcNow`

### Requirement: Down is unimplemented unless overridden

The system SHALL have `AbstractMigration.Down(IMigrationContext)` throw
`NotImplementedException` with the message `"Down migration for '{Name}' (v{Version}) is not
implemented."` when a subclass does not override it.

#### Scenario: Rolling back a migration with no Down

- **Given** a registered `AbstractMigration` subclass that overrides `Up` only
- **When** `Rollback` selects it for execution
- **Then** `Down` throws `NotImplementedException`, which the runner wraps and rethrows as a
  `MigrationException`

#### Scenario: SqlScriptMigration with no DownSql

- **Given** a `SqlScriptMigration` subclass that supplies `UpSql` but leaves `DownSql` at its `null`
  default
- **When** `Down(context)` is called
- **Then** it delegates to `AbstractMigration.Down`, i.e. throws `NotImplementedException`

### Requirement: Migration registration rejects duplicate versions and keeps versions sorted

The system SHALL accept migrations via `RegisterMigrations(params IMigration[])` or
`RegisterMigrations(IEnumerable<IMigration>)`, SHALL ignore a null array/enumerable and null
elements, SHALL throw `InvalidOperationException` when a migration whose `Version` is already
registered, or repeated within the call, is added, checking the whole call before adding any of it, so a refused call
leaves the registrations as they were (TASK-178, SH-L179: the earlier elements stayed added and unsorted), and SHALL keep
the internal list sorted ascending by `Version` after every registration call.

#### Scenario: Duplicate version rejected

- **Given** a runner with a migration of `Version = 3` already registered
- **When** `RegisterMigrations(anotherMigrationWithVersion3)` is called
- **Then** `InvalidOperationException` is thrown with message `"A migration with version 3 is
  already registered."`

#### Scenario: Nulls are skipped, not rejected

- **Given** a runner
- **When** `RegisterMigrations(null)` is called, and separately `RegisterMigrations(new IMigration[]
  { null, migrationV1 })`
- **Then** the first call returns without effect and the second registers only `migrationV1`

#### Scenario: Out-of-order registration is normalised

- **Given** migrations registered in the order 5, 1, 3
- **When** `Migrations` is read
- **Then** it yields them ordered 1, 3, 5

### Requirement: LatestVersion is the maximum registered version

The system SHALL report `LatestVersion` as `Migrations.Max(m => m.Version)`, or `0` when no
migration is registered.

#### Scenario: No migrations registered

- **Given** a freshly constructed runner
- **When** `LatestVersion` is read
- **Then** it returns `0`

### Requirement: CurrentVersion is the maximum applied version

The system SHALL report `CurrentVersion` by delegating to `IMigrationStore.GetCurrentVersion()`, and
every migration store SHALL compute it as `GetAppliedVersions().Max()`, or `0` when the applied set
is empty.

#### Scenario: Nothing applied yet

- **Given** a migration store whose applied-version set is empty
- **When** `GetCurrentVersion()` is called
- **Then** it returns `0`

#### Scenario: Gaps in the applied set do not lower the current version

- **Given** applied versions `{1, 2, 5}`
- **When** `GetCurrentVersion()` is called
- **Then** it returns `5` — the store reports the maximum, not the highest contiguous version

### Requirement: The runner must be initialized before migrating

The system SHALL throw `InvalidOperationException` with the message `"Migration runner has not been
initialized. Call Initialize() first."` from `Migrate`, `MigrateAsync`, `Rollback`, `RollbackAsync`,
`GetPendingMigrations` and `GetAppliedMigrations` when neither `Initialize()` nor `InitializeAsync()`
has completed. Both initialize methods SHALL be idempotent (returning immediately once the flag is
set), `Initialize()` SHALL call `IMigrationStore.Initialize()`, and `InitializeAsync()` SHALL call
`IMigrationStore.InitializeAsync(cancellationToken)` — once, however many callers initialize at the same time (TASK-178,
SH-L178: the flag was tested and set with no lock, so concurrent calls each initialized the store).

#### Scenario: Migrating without initializing

- **Given** a runner with migrations registered but `Initialize()` never called
- **When** `Migrate()` is called
- **Then** `InvalidOperationException` is thrown and no migration runs

#### Scenario: MigrateAsync does not self-initialize

- **Given** a runner on which only the synchronous `Initialize()` was never called and
  `InitializeAsync()` was never awaited
- **When** `MigrateAsync()` is awaited
- **Then** the synchronous initialization guard throws `InvalidOperationException` — the async entry
  point does not initialize on demand

#### Scenario: CurrentVersion bypasses the guard

- **Given** an uninitialized runner
- **When** `CurrentVersion` is read
- **Then** it queries the store directly and returns a value without the initialization check

### Requirement: Migrate resolves its target and refuses downgrades

The system SHALL treat a null `targetVersion` as `LatestVersion`. When the target is **less** than the
current version it SHALL return a failed `MigrationResult` whose `ErrorMessage` is `"Target version
{target} is less than current version {current}. Use Rollback for downgrades."` and whose
`ToVersion` equals `FromVersion`. Otherwise, when the selection of migrations to run (see the selection
requirement below) is empty, it SHALL return a successful `MigrationResult` with `FromVersion =
current`, `ToVersion = target`, `Direction = Up` and an empty `ExecutedMigrations` — "nothing to run" is
decided by the selection, not by `target == current` (SH-M182, TASK-152). Otherwise it SHALL call
`ExecuteMigrations(current, target, Up)`, even when `target == current`.

#### Scenario: Already at latest

- **Given** applied versions `{1, 2}` and registered versions `{1, 2}`
- **When** `Migrate()` is called
- **Then** the result has `Success = true`, `FromVersion = 2`, `ToVersion = 2` and no executed
  migrations

#### Scenario: Migrate called with a lower target

- **Given** current version `5`
- **When** `Migrate(3)` is called
- **Then** the result has `Success = false`, `FromVersion = 5`, `ToVersion = 5`, `Direction = Up` and
  the "Use Rollback for downgrades" message; no migration is executed and no exception is thrown

#### Scenario: A lower target is refused even when a back-dated migration below it is pending

- **Given** applied versions `{1, 5}` and an unapplied registered migration of `Version = 3`
- **When** `Migrate(4)` is called
- **Then** the downgrade guard fires first (`4 < 5`) and the "Use Rollback for downgrades" failure is
  returned; migration 3 runs only through `Migrate()` or a target of at least `5`

#### Scenario: MigrateAsync reads the current version asynchronously

- **Given** an initialized runner
- **When** `MigrateAsync()` is awaited
- **Then** the current version comes from `await Store.GetCurrentVersionAsync(cancellationToken)`
  rather than the synchronous `CurrentVersion` property

### Requirement: Rollback refuses upgrades

The system SHALL return a successful, empty `MigrationResult` with `Direction = Down` when
`targetVersion` equals the current version, SHALL return a failed result with `ErrorMessage`
`"Target version {target} is greater than current version {current}. Use Migrate for upgrades."`
when `targetVersion` is greater, and otherwise SHALL call `ExecuteMigrations(current, targetVersion,
Down)`.

#### Scenario: Rollback to a higher version

- **Given** current version `2`
- **When** `Rollback(7)` is called
- **Then** the result has `Success = false`, `Direction = Down`, `FromVersion = ToVersion = 2` and
  the "Use Migrate for upgrades" message

#### Scenario: Rollback to zero

- **Given** current version `3` and registered migrations `{1, 2, 3}`
- **When** `Rollback(0)` is called
- **Then** migrations 3, 2, 1 are executed `Down` in that order

### Requirement: Migration selection is drawn from the applied set, bounded by the target

The system SHALL select migrations against `IMigrationStore.GetAppliedVersions()`, as
`GetPendingMigrations()` and `GetAppliedMigrations()` are (SH-M182 / SH-M183, TASK-152). `Up` SHALL select
every registered migration whose version is **not** in the applied set and is `<= toVersion`, ordered
ascending — `fromVersion` does not bound it. `Down` SHALL select every registered migration whose version
**is** in the applied set with `Version <= fromVersion && Version > toVersion`, ordered descending.
`GetPendingMigrations()` SHALL be every registered migration whose version is not in the applied set, and
`GetAppliedMigrations()` every registered migration whose version is in it.

#### Scenario: Up range excludes the current version and includes the target

- **Given** registered versions `{1, 2, 3, 4}` and current version `2`
- **When** `Migrate(4)` is called
- **Then** exactly migrations 3 and 4 are executed, in that order

#### Scenario: Down range includes the current version and excludes the target

- **Given** registered versions `{1, 2, 3}` and current version `3`
- **When** `Rollback(1)` is called
- **Then** migrations 3 and 2 are executed `Down`, and migration 1 is left applied

#### Scenario: A back-dated unapplied migration is migrated

- **Given** applied versions `{1, 5}` and a newly registered migration of `Version = 3`
- **When** `GetPendingMigrations()` is called and then `Migrate()` is called
- **Then** `GetPendingMigrations()` includes migration 3, and `Migrate()` computes `current = 5`,
  `target = 5`, selects migration 3 from the applied set and executes it; the result has
  `FromVersion = ToVersion = 5` with migration 3 in `ExecutedMigrations`

#### Scenario: A rollback never runs Down for a migration that was not applied

- **Given** registered versions `{1, 2, 3}`, applied versions `{1, 3}` (version 2 never applied)
- **When** `Rollback(0)` is called
- **Then** only migrations 3 and 1 are executed `Down`, in that order; migration 2's `Down` is not run,
  because its `Up` never made the changes it would undo

### Requirement: The asynchronous execution hook falls back to blocking synchronous execution

The system SHALL provide `AbstractMigrationRunner.ExecuteMigrationsAsync` whose default
implementation calls `cancellationToken.ThrowIfCancellationRequested()` and then returns
`Task.FromResult(ExecuteMigrations(...))`. No shipped backend runner overrides this hook — the SQL,
TimescaleDB, MongoDB, ElasticSearch, RavenDB, CosmosDB and InfluxDB runners all override only the
synchronous `ExecuteMigrations`.

#### Scenario: MigrateAsync performs synchronous I/O

- **Given** any of the seven shipped runners, initialized
- **When** `MigrateAsync()` is awaited
- **Then** the migration bodies and store writes execute on the calling thread through the
  synchronous `ExecuteMigrations` path

#### Scenario: Cancellation is observed only before execution begins

- **Given** a cancellation token that is already cancelled
- **When** `ExecuteMigrationsAsync` is invoked
- **Then** `OperationCanceledException` is thrown before any migration runs; a token cancelled *after
  the call starts* has no effect on the running batch

### Requirement: An execution failure raises MigrationException rather than a failed result

The system SHALL, for every backend runner, throw `MigrationException` when a migration body or a
store record write throws, or when a migration body leaves a schema builder chain without `Build()`, and SHALL NOT return a `MigrationResult` with `Success = false` for an
execution error. A non-successful `MigrationResult` is produced only by the target/direction guards
described above. `MigrationException` SHALL carry the offending `IMigration` in `Migration` and the
`MigrationDirection` in `Direction`, and the original exception as `InnerException`.

#### Scenario: A throwing migration surfaces as an exception

- **Given** a registered migration whose `Up` throws `InvalidOperationException`
- **When** `Migrate()` is called
- **Then** a `MigrationException` is thrown whose `InnerException` is the `InvalidOperationException`
  and whose `Migration` is that migration; the caller never receives a `MigrationResult`

#### Scenario: Per-backend failure messages

- **Given** the same failing migration on each backend
- **When** `Migrate()` is called
- **Then** the message is `"Migration failed. Changes have been rolled back."` (SQL, transactional),
  `"Migration failed. Database may be in an inconsistent state."` (SQL, non-transactional),
  `"Migration failed. Changes rolled back if session was used."` (MongoDB), `"Migration failed.
  ElasticSearch state may be inconsistent."`, `"Migration failed. RavenDB state may be
  inconsistent."`, `"Migration failed. Cosmos DB state may be inconsistent."`, or `"Migration
  failed. InfluxDB state may be inconsistent."`

#### Scenario: Blamed migration is derived from the executed count

- **Given** a batch of three migrations where the second one's `Up` throws
- **When** the runner builds the `MigrationException`
- **Then** it blames `migrations[executed.Count]` — index 1, the second migration — because one had
  already been appended to `executed`

#### Scenario: A failure after every migration ran blames none of them, on every runner

- **Given** a batch where every migration succeeded but the step after the loop throws — a SQL
  `transaction.Commit()` or a MongoDB `session.CommitTransaction()`
- **When** the exception is built by the shared `AbstractMigrationRunner.RunFailed`
- **Then** because `executed.Count == migrations.Count`, the message-only constructor is used with no
  `Migration` attached, and the message is the runner's own failure message followed by `" Every migration
  ran; the failure came after them ({ExceptionType}: {message})."` — instead of indexing past the end of
  the list and replacing the real failure with an `ArgumentOutOfRangeException` (SH-M172, TASK-152; only
  MongoDB guarded this before)

#### Scenario: A migration that leaves a schema chain unfinished fails and is not recorded

- **Given** a migration whose `Up` calls `context.Schema.CreateIndex("Invoice", "IX_Number").WithField("Number")`
  (or a `CreateCollection(...)` chain) and never calls `Build()`, on any of the seven runners
- **When** the runner executes it through `AbstractMigrationRunner.ApplyMigration`
- **Then** after `Up`/`Down` returns, the context's `Schema.PendingBuilds` is non-empty and a
  `MigrationException` is thrown naming each unfinished chain (`CreateIndex("Invoice", "IX_Number")`) and
  stating that the migration is not recorded; the runner's catch wraps it as the `InnerException` of its
  own failure `MigrationException`, before the version is recorded (TASK-627)
- **And** a collection chain counts as unfinished even on a backend that created the collection eagerly
  (MongoDB, ElasticSearch, InfluxDB), so a migration that passes on one provider passes on all

### Requirement: Empty selection short-circuits before any connection work

The system SHALL, in every backend `ExecuteMigrations`, return `MigrationResult.Successful(from, to,
direction, empty)` immediately when the computed migration list is empty — before opening a
connection, starting a transaction or constructing a context.

#### Scenario: Target inside a gap with no matching migrations

- **Given** registered versions `{1, 10}` and current version `1`
- **When** `Migrate(5)` is called
- **Then** no migration matches `1 < v <= 5`, and the result is successful with `FromVersion = 1`,
  `ToVersion = 5` and no executed migrations — even though the reported `ToVersion` does not
  correspond to any applied version

### Requirement: SQL migrations run in a single transaction by default, with version bookkeeping on the same connection

The system SHALL, when `SqlMigrationSettings.UseTransaction` is `true` (the default), open one
connection, begin one transaction, execute every selected migration and write each version row
inside that transaction, then commit. `SqlMigrationRunner` SHALL write the applied/removed version
row through the internal `SqlMigrationStore.RecordMigration(connection, transaction, migration)` /
`RemoveMigration(connection, transaction, migration)` overloads so that no second connection is
opened. On failure it SHALL attempt `transaction.Rollback()`, swallow any exception raised by the
rollback itself, and throw `MigrationException`. When `UseTransaction` is `false` it SHALL execute
each migration and version write on the shared open connection with no transaction.

#### Scenario: DDL and version row commit atomically

- **Given** `UseTransaction = true` and a migration that creates a table
- **When** `Migrate()` succeeds
- **Then** both the `CREATE TABLE` and the `INSERT` into the migrations table were issued on the same
  connection and transaction, and became visible together at commit

#### Scenario: Rollback failure does not mask the original error

- **Given** a failing migration whose subsequent `transaction.Rollback()` also throws
- **When** `Migrate()` is called
- **Then** the rollback exception is swallowed and the `MigrationException` still wraps the original
  migration failure

#### Scenario: Non-transactional mode leaves partial work applied

- **Given** `UseTransaction = false` and a two-migration batch where the second fails
- **When** `Migrate()` is called
- **Then** the first migration and its version row remain committed, and the thrown
  `MigrationException` message is `"Migration failed. Database may be in an inconsistent state."`

### Requirement: SQL migration statements reach the connector's OnExecute

The system SHALL announce every statement the SQL, TimescaleDB and view migration components execute on the
migration's own connection to the connector's `OnExecute`, through `AbstractConnector.AnnounceCommand(command)` called
just before the command executes (TASK-894): the `SqlMigrationStore` existence probe, `CREATE TABLE`, version read,
record and remove, sync and async; `SqlSchemaBuilder.CollectionExists` and `RenameField`; every `SqlDataMigrator`
statement; `SqlScriptMigration`'s script; the `TimescaleDBMigration` DDL helpers, `IsHypertable` and
`GetChunkInterval`; and the view migrations' `DROP VIEW` and `CREATE VIEW`. The announced text SHALL be the command
with its parameter values written in place (`DataBase.GetGeneratedQuery`), rendered only when a subscriber exists, and
a subscriber's exception SHALL NOT reach the migration: it is recorded on the connector's `SubscriberFailures` under
channel `OnExecute`. Statements a migration sends through `Raw(action)`, and the batch transaction's begin, commit and
rollback, are not announced.

#### Scenario: A subscriber sees a migration's statements

- **Given** a connector with an `OnExecute` subscriber, and a batch holding a `SqlScriptMigration` and a migration that
  calls `context.Data.UpdateDocuments`
- **When** `Migrate()` runs
- **Then** the subscriber receives the script, the `UPDATE` with its values written in place, and the tracking table's
  `INSERT`; before TASK-894 it received none of them

#### Scenario: A throwing subscriber does not fail the migration

- **Given** an `OnExecute` subscriber that throws
- **When** a migration runs
- **Then** every statement still executes and the version is recorded; the subscriber's failure is on
  `SubscriberFailures`

### Requirement: The SQL migration store provisions and reads its own tracking table

The system SHALL, on `Initialize()`/`InitializeAsync()`, probe for the migrations table and create it
when absent with the columns `Version` (`FieldType.Long`, `NOT NULL PRIMARY KEY`), `Name`
(`FieldType.String`, max length 255, `NOT NULL`), `Description` (`FieldType.String`), `CreatedAt`
(`FieldType.DateTime`, `NOT NULL`) and `AppliedAt` (`FieldType.DateTime`, `NOT NULL DEFAULT
{connector.CurrentTimestampDefault}`). Each column's type SHALL come from the connector's `ConvertType`
over a `SchemaField.For` descriptor — the same producer entity tables use — and each column name SHALL be
quoted through the connector's `QuoteIdentifier` (TASK-332). The `AppliedAt` default SHALL be the
connector's `CurrentTimestampDefault`, which is `CURRENT_TIMESTAMP(6)` on MySQL, whose `DATETIME(6)`
column refuses a bare `CURRENT_TIMESTAMP` (TASK-656). The sync and async paths SHALL render the
statement from the one internal `CreateMigrationsTableSql()`. The existence probe SHALL be
`SELECT 1 FROM {table} WHERE 1 = 0` executed as a non-query, SHALL treat a `DbException` as "table
absent", and SHALL let any non-`DbException` propagate. `GetAppliedVersions()` SHALL return an empty set
when the probe reports the table absent.

#### Scenario: The tracking table's DDL is rendered per provider

- **Given** a `SqlMigrationStore` built over a MySQL, SQL Server, PostgreSQL or SQLite connector
- **When** `CreateMigrationsTableSql()` renders the statement
- **Then** identifiers use that connector's delimiters (backticks on MySQL, brackets on SQL Server) and
  the column types are that dialect's (`DATETIME2` / `NVARCHAR(MAX)` on SQL Server rather than the
  `TIMESTAMP` that T-SQL reads as `ROWVERSION`), so the statement is valid on all four providers

#### Scenario: First run creates the tracking table

- **Given** a database with no `"__Migrations"` table
- **When** `Initialize()` is called
- **Then** the probe raises a `DbException`, which is caught, and the `CREATE TABLE` statement runs

#### Scenario: A closed connection is not mistaken for a missing table

- **Given** a connection that raises a non-`DbException` (e.g. `InvalidOperationException` for
  misuse)
- **When** the probe runs
- **Then** that exception propagates rather than being read as "no table"

#### Scenario: A transient lock is read as a missing table

- **Given** a probe that fails with a `DbException` because the database is momentarily locked
- **When** `Initialize()` runs
- **Then** the store concludes the table is absent and attempts `CREATE TABLE`

#### Scenario: Version rows are parameterised

- **Given** a migration whose `Name` contains a single quote
- **When** `RecordMigration` runs
- **Then** `Version`, `Name`, `Description` and `CreatedAt` are bound as `@Version`, `@Name`,
  `@Description`, `@CreatedAt` parameters, with `null` values converted to `DBNull.Value`

#### Scenario: Recording a version twice keeps one row

- **Given** a version already recorded
- **When** `RecordMigration` records it again
- **Then** its row is replaced (`DELETE` then `INSERT`, one command, in the caller's transaction), as the other backends'
  stores replace theirs. A plain `INSERT` failed on the primary key (TASK-178, SH-L194)

#### Scenario: Standalone store writes wrap themselves in a transaction

- **Given** the public `IMigrationStore.RecordMigration(migration)` (no connection argument)
- **When** it is called
- **Then** the store opens its own connection, begins a transaction, writes the row, commits — and
  on failure rolls back and rethrows

### Requirement: SQL migration table naming is configurable, and its rendering belongs to the connector

The system SHALL default `SqlMigrationSettings.MigrationsTable` to `"__Migrations"`, `Schema` to
`null` and `UseTransaction` to `true`; there is no `TransactionTimeout` (TASK-178, SH-L177: documented and never
applied, so removed; a migration body sets `CommandTimeout` on its own commands). `QualifiedTableName` SHALL be the
**unquoted** identity of the table: `MigrationsTable` alone when `Schema` is null or empty, and
`"{Schema}.{MigrationsTable}"` otherwise (TASK-332; it replaced the ANSI-quoting `FullTableName`, and the
settings class carries no quoting of its own). `SqlMigrationStore` SHALL require an `AbstractConnector`,
throwing `ArgumentNullException` (naming `store.Connector` as the one to pass) for a null one, and SHALL
render the table as `connector.QualifiedIdentifier(QualifiedTableName)` — each dot-separated part quoted
with the provider's delimiters — and every column through `connector.QuoteIdentifier`.
`SqlMigrationRunner` SHALL construct the store with the connector it holds.

#### Scenario: Schema-qualified table name

- **Given** `Schema = "audit"` and `MigrationsTable = "__Migrations"`
- **When** `QualifiedTableName` is read, and the store renders it on a PostgreSQL connector
- **Then** the property returns `audit.__Migrations`, and the statement names `"audit"."__Migrations"`,
  quoted per part rather than as one identifier containing a period

#### Scenario: A null connector is refused

- **Given** `new SqlMigrationStore(factory, null)`
- **When** the constructor runs
- **Then** `ArgumentNullException` with `paramName = "connector"` is thrown, its message stating that the
  ANSI defaults the store used to fall back on were rejected by MySQL and SQL Server

#### Scenario: Settings can be cloned off a RemoteSettings chain

- **Given** an existing `Birko.Configuration.RemoteSettings` instance
- **When** `new SqlMigrationStore(factory, connector, remoteSettings)` is constructed
- **Then** the whole inherited settings chain is copied via `settings.LoadFrom(remoteSettings)`
  rather than by hand-listing properties

#### Scenario: Tracking-table columns stay quoted while entity columns are bare

- **Given** an existing PostgreSQL or SQLite deployment whose tracking table has quoted PascalCase
  columns
- **When** the store reads or writes version rows
- **Then** it names `"Version"`, `"Name"`, `"Description"` and `"CreatedAt"` quoted with the connector's
  delimiters — the tracking table is deliberately exempt from the bare-column rule entity DDL follows, so
  PostgreSQL does not fold them to lower case

### Requirement: SqlScriptMigration executes raw scripts on the runner's connection

The system SHALL run `UpSql` on apply and `DownSql` on revert against the `SqlMigrationContext`'s
`Connection`, attaching `Transaction` when one is active, in a single `ExecuteNonQuery`. It SHALL
throw `ArgumentNullException` for a null context, `ArgumentException` (`"Migration SQL must not be
null or empty."`) for null/whitespace SQL, and `InvalidOperationException` when the supplied context
is not a `SqlMigrationContext`.

#### Scenario: Script migration under the wrong runner

- **Given** a `SqlScriptMigration` executed through a `MongoMigrationContext`
- **When** `Up(context)` runs
- **Then** `InvalidOperationException` is thrown stating a `SqlMigrationContext` is required and that
  the migration must be run through `SqlMigrationRunner`

#### Scenario: Whitespace-only UpSql

- **Given** a subclass whose `UpSql` returns `"   "`
- **When** `Up(context)` runs
- **Then** `ArgumentException` is thrown with `paramName = "sql"`

### Requirement: CreateTablesMigration provisions tables from registered model mappings

The system SHALL, on `Up`, call `AbstractConnector.CreateTable(Type[])` for the supplied model types
and, on `Down`, call `AbstractConnector.DropTable(Type[])`. It SHALL throw `ArgumentNullException`
for a null connector, a null `tables` enumerable or a null `name`. It SHALL default `version` to `1`
and `name` to `"CreateTables"`, and SHALL report `Description` as `"Create {count} table(s) from
their registered mappings."`. It SHALL run inside the runner's transaction: on a `SqlMigrationContext` it enters the
connector's ambient boundary on that context's connection and transaction, so the tables commit or roll back with the
version row (TASK-178, SH-L195: the connector opened its own connection, so a failed batch left the tables created and
unrecorded, and on SQLite the second connection waited on the runner's write lock).

#### Scenario: Default version and name

- **Given** `new CreateTablesMigration(connector, new[] { typeof(Foo), typeof(Bar) })`
- **When** its properties are read
- **Then** `Version == 1`, `Name == "CreateTables"` and `Description == "Create 2 table(s) from
  their registered mappings."`

#### Scenario: Connector-driven DDL under an outer transaction

- **Given** `UseTransaction = true` and a single-writer SQLite database
- **When** a batch of `CreateTablesMigration` alone runs, and separately one followed by a failing migration
- **Then** the first creates the tables and records the version; the second leaves neither the tables nor the version

#### Scenario: Null tables argument

- **Given** `new CreateTablesMigration(connector, null)`
- **When** the constructor runs
- **Then** `ArgumentNullException` with `paramName = "tables"` is thrown

### Requirement: TimescaleDB reuses the SQL runner with a TimescaleDB-flavoured context

The system SHALL have `TimescaleDBMigrationRunner` derive from `SqlMigrationRunner` and override
`ExecuteSingleMigration` to construct a `TimescaleDBMigrationContext(connection, transaction,
Connector)`, which is a `SqlMigrationContext` whose `ProviderName` is `"TimescaleDB"` and which
threads the PostgreSQL connector into its schema builder and data migrator.

#### Scenario: Provider name observed by a migration

- **Given** a migration run through `TimescaleDBMigrationRunner`
- **When** it reads `context.ProviderName`
- **Then** it sees `"TimescaleDB"`, whereas the same migration under `SqlMigrationRunner` sees
  `"SQL"`

### Requirement: TimescaleDB migration helpers emit hypertable and policy DDL

The system SHALL provide `TimescaleDBMigration` helpers that require a `SqlMigrationContext` —
throwing `InvalidOperationException` (`"Expected SqlMigrationContext but got {type}."`) otherwise —
and that render every name through the context's connector and run on the migration's connection and
transaction. They SHALL emit: `SELECT create_hypertable('{regclass table}', '{time column}'[,
chunk_time_interval => interval '…'])`; the space-partitioned form with a space column and partition
count; `ALTER TABLE {qualified table} SET (timescaledb.compress, timescaledb.compress_orderby =
'{orderByColumn}'[, timescaledb.compress_segmentby = '{segmentByColumn}'])` followed by
`add_compression_policy`; `add_retention_policy`; `remove_compression_policy`; `remove_retention_policy`;
a `CREATE MATERIALIZED VIEW … WITH (timescaledb.continuous) AS … WITH NO DATA` continuous aggregate;
`add_continuous_aggregate_policy`; and `CALL refresh_continuous_aggregate('{view}', NULL, NULL)`. A table
or view argument SHALL be rendered as the connector's `RegclassLiteral` (or `QualifiedIdentifier` in
DDL position), so a schema-qualified name reaches the real object; a hypertable column argument SHALL be
the connector's `CatalogueNameLiteral`; every interval, `orderByColumn` and `segmentByColumn` SHALL be a
string literal escaped by `SqlLiteral.EscapeLiteral`. `orderByColumn` SHALL be **required** (no default;
TASK-279) and `segmentByColumn` SHALL be omitted entirely when null or empty.

#### Scenario: Compression policy without a segment-by column

- **Given** `BuildCompressionPolicySql(connector, "readings", "7 days", "ts")`
- **When** the SQL is generated
- **Then** it sets `timescaledb.compress_orderby = 'ts'` and contains no
  `timescaledb.compress_segmentby` clause

#### Scenario: A quote in an interval cannot end the literal

- **Given** a chunk, compression or retention interval containing a single quote
- **When** the corresponding SQL is built
- **Then** the quote is escaped by `SqlLiteral.EscapeLiteral` and the value stays one literal

### Requirement: TimescaleDB continuous aggregates are declared, not written as raw SQL

The system SHALL build a continuous aggregate from `ContinuousAggregateProjection` and
`ContinuousAggregateGrouping` values rather than raw SELECT / GROUP BY text (TASK-260). A projection SHALL be
`Of(function, column, alias)` (a null column throwing `ArgumentNullException`), `OfAll(function, alias)` (rendering
`function(*)`), or `OfPair(function, column, secondColumn, alias)`, rendered `fn(args) AS alias`. A grouping SHALL be
`Of(column)` or `Expression(function, literalArgument, column, alias?)`, rendered `fn('literal', column)` with the
literal escaped; its `AS alias` SHALL appear in the SELECT list only, never in `GROUP BY`. Every function, column and
alias SHALL pass `DataBase.ValidateColumnIdentifier` and be emitted bare, and `timeColumn` likewise (TASK-255). A null
projection sequence SHALL throw `ArgumentNullException` and an empty one `ArgumentException`. The statement SHALL end
`WITH NO DATA`, so it performs no initial refresh inside the runner's transaction (TASK-281).

#### Scenario: Continuous aggregate with no grouping

- **Given** `BuildContinuousAggregateSql(connector, "v", "src", "1 hour", "ts", [Of("avg", "x", "avg_x")])`
- **When** the SQL is generated
- **Then** it selects `time_bucket('1 hour', ts) AS bucket, avg(x) AS avg_x` and groups `BY bucket`, with no
  dangling comma in either clause

#### Scenario: The bucket column is the one declared

- **Given** a source table whose timestamp column is `recorded_at`
- **When** `CreateContinuousAggregate(..., timeColumn: "recorded_at", ...)` is used
- **Then** the statement buckets `time_bucket('…', recorded_at)`; a `timeColumn` that is not a plain identifier throws
  `ArgumentException`

#### Scenario: Two aliased expression groupings do not collide

- **Given** two `Expression` groupings using the same function, each with its own alias
- **When** the SQL is generated
- **Then** the SELECT list carries `… AS alias1`, `… AS alias2` while `GROUP BY` carries the bare expressions

#### Scenario: Refreshing inside a transaction is refused

- **Given** a migration run with `UseTransaction = true`
- **When** it calls `RefreshContinuousAggregate(context, "v")`
- **Then** `InvalidOperationException` is thrown before any statement, naming SQLSTATE `25001` and the two ways out —
  `AddContinuousAggregatePolicy`, or running the migration with `UseTransaction = false`

#### Scenario: An empty start offset is not "from the beginning"

- **Given** `BuildContinuousAggregatePolicySql(connector, "v", "", "1 hour", "1 hour")`
- **When** the SQL is generated
- **Then** `start_offset => INTERVAL ''` is emitted, which PostgreSQL rejects like every other empty interval; only a
  `null` `startOffset` renders `start_offset => NULL` (TASK-284)

### Requirement: TimescaleDB hypertable introspection resolves the name as a relation

The system SHALL answer `IsHypertable(context, table)` with a `COUNT(*)` over
`timescaledb_information.hypertables`, and `GetChunkInterval(context, table)` with the first dimension's
`time_interval` or `integer_interval` text from `timescaledb_information.dimensions` (null when there is none),
matching rows by `(quote_ident(hypertable_schema) || '.' || quote_ident(hypertable_name))::regclass =
to_regclass(@table)` with `@table` bound to `connector.QualifiedIdentifier(table)`.

#### Scenario: A schema-qualified hypertable is found

- **Given** a hypertable `reporting.evts`
- **When** `IsHypertable(context, "reporting.evts")` runs
- **Then** `@table` is `"reporting"."evts"`, `to_regclass` resolves it, and the answer is `true`

#### Scenario: Hypertable introspection sees the migration's own transaction (TASK-722)

- **Given** a migration run with `UseTransaction = true` that created a hypertable earlier in the same transaction
- **When** `IsHypertable` or `GetChunkInterval` executes
- **Then** it finds the hypertable and its interval. The commands do not assign `command.Transaction`, unlike every DDL
  helper in the same class, and need not: Npgsql runs a command in its connection's open transaction (measured live;
  the harvest's suspicion did not reproduce, recorded)

### Requirement: MongoDB migrations join a session transaction on a replica set or a sharded cluster

The system SHALL start a client session and a transaction only when
`MongoMigrationSettings.UseSession` is `true` (the default) **and** the cluster type is `ClusterType.ReplicaSet` or
`ClusterType.Sharded` (TASK-178, SH-L186: a sharded cluster ran sessionless); otherwise it SHALL execute with a null
session. It SHALL construct a fresh `MongoMigrationContext(database, session)` per migration so the
session flows into the schema builder and data migrator, SHALL commit the session after the loop,
SHALL `AbortTransaction()` inside a swallowing `try/catch` on failure, and SHALL dispose the session
in a `finally` block. It SHALL also enter `MongoMigrationStore.EnterSession(session)` for the duration
of the batch, so the store's own version bookkeeping joins that transaction; the scope SHALL restore
the store's previous session on dispose rather than clearing it.

#### Scenario: Standalone MongoDB gets no transaction

- **Given** a standalone (non-replica-set) MongoDB deployment and `UseSession = true`
- **When** `Migrate()` is called
- **Then** no session is started, each operation commits immediately, and a mid-batch failure leaves
  earlier migrations applied

#### Scenario: Session threaded into every operation

- **Given** an active session
- **When** the migration calls `context.Schema.CreateCollection`, `context.Schema.DropIndex`,
  `context.Data.UpdateDocuments` or `context.Data.BulkInsert`
- **Then** each driver call is issued with the session overload, so it participates in the
  transaction

#### Scenario: Version bookkeeping joins the session

- **Given** an active session transaction
- **When** the runner calls `store.RecordMigration(migration)` after each migration
- **Then** the store's `ReplaceOne` is issued **with** the session, so the version row is part of the
  transaction and is discarded by a later `AbortTransaction()` along with the data it describes

#### Scenario: An aborted batch leaves no version row behind

- **Given** a batch whose second migration throws, on a replica set with `UseSession = true`
- **When** `AbortTransaction()` runs
- **Then** the first migration's data **and** its version row are both rolled back, so the migration is
  not left permanently marked applied with its changes gone

#### Scenario: Downgrade bookkeeping also joins the session

- **Given** an active session transaction and `MigrationDirection.Down`
- **When** the runner calls `store.RemoveMigration(migration)`
- **Then** the `DeleteOne` is issued with the session, so an aborted downgrade does not leave the
  version row deleted while the data it described is restored

### Requirement: The MongoDB migration store keeps one document per version, keyed by version

The system SHALL create the collection named by `MongoMigrationSettings.MigrationsCollection`
(default `"__migrations"`) when absent, and SHALL ensure a **unique ascending index** on `version` every time, so a
collection made without it gets it (TASK-178, SH-L184: the index was created only with the collection).
`RecordMigration` SHALL upsert a document whose `_id` is the version rendered as a string.
`RemoveMigration` SHALL `DeleteOne` by that `_id`. Every read/write SHALL lazily call `Initialize()`
when the collection handle is still null.

#### Scenario: Re-recording the same version overwrites rather than duplicating

- **Given** version `4` already recorded
- **When** `RecordMigration` runs for version `4` again
- **Then** the `ReplaceOne` with `IsUpsert = true` replaces the existing document and `AppliedAt` is
  refreshed to `DateTime.UtcNow`

#### Scenario: Reads self-initialize

- **Given** a store on which `Initialize()` was never called
- **When** `GetAppliedVersions()` is called
- **Then** `EnsureCollectionExists()` calls `Initialize()` first, creating the collection and index if
  needed

### Requirement: The ElasticSearch migration store refreshes on write and refuses to read a failure as "nothing applied"

The system SHALL create the migrations index when `Indices.Exists` reports it absent, using
`ElasticSearchMigrationSettings.NumberOfShards ?? 1` and `NumberOfReplicas ?? 0` (both settings
default to `1`, so the `?? 0` arm is reached only when a caller explicitly assigns `null` — a
default-configured migrations index therefore gets **one** replica, not zero), with `Version`
mapped as a `long` number (SH-M201, TASK-152; it was a keyword, which orders `"9"` above `"10"`) and
`Name`/`Description` as text and `CreatedAt`/`AppliedAt` as dates. `Initialize()` SHALL throw
`InvalidOperationException` when the existence check is invalid for any reason other than a 404, and
when the create response is invalid for any reason other than `resource_already_exists_exception`
(SH-M202). Index name
SHALL be `MigrationsIndex` (default `"__migrations"`), prefixed with `"{Settings.Name}_"` when
`Name` is non-empty, lower-cased. `RecordMigration` SHALL index the document with `Refresh.True` and
throw `InvalidOperationException` when the response is invalid. `RemoveMigration` SHALL delete by id
with `Refresh.True`, tolerating a 404. `GetAppliedVersions` SHALL return an **empty set** when the
index genuinely does not exist, and SHALL otherwise throw `InvalidOperationException` when **either**
the existence check or the search fails — an existence response that is invalid for any reason other
than a 404, or a search response that is invalid. It SHALL read up to 10 000 documents unsorted, with
the total hit count tracked, and SHALL throw `InvalidOperationException` when the total exceeds the
documents returned rather than return a partial set.

#### Scenario: Applied version immediately visible

- **Given** a just-recorded migration
- **When** `GetCurrentVersion()` is called in the same process
- **Then** the `Refresh.True` on the index call has already made the document searchable, so the new
  version is reported

#### Scenario: A failed search is reported rather than read as an empty set

- **Given** an ElasticSearch cluster that returns an invalid search response (e.g. auth failure or
  cluster red)
- **When** `GetAppliedVersions()` is called
- **Then** an `InvalidOperationException` is thrown naming the index and stating that an empty set
  would have replayed every registered migration — the read path therefore agrees with
  `RecordMigration`, which has always thrown on an invalid response

#### Scenario: An unreachable cluster is not read as an absent index

- **Given** a cluster that cannot be reached, so `Indices.Exists` reports `Exists == false` because its
  response carries no `200` status rather than because the index is missing
- **When** `GetAppliedVersions()` is called
- **Then** an `InvalidOperationException` is thrown, because an existence response that is invalid for
  any reason other than a genuine 404 is a failure to read and not an answer

#### Scenario: Delete of an already-absent record is tolerated

- **Given** a version whose document is not present
- **When** `RemoveMigration` runs
- **Then** the invalid response with `ServerError.Status == 404` is ignored and no exception is thrown

#### Scenario: More than 10 000 applied migrations are refused rather than truncated

- **Given** an index holding 10 500 migration documents
- **When** `GetAppliedVersions()` is called
- **Then** the search returns 10 000 documents with `Total = 10500`, and `InvalidOperationException` is
  thrown stating that a partial set would misreport the current version — no truncated set is returned
  (SH-M201; the descending sort it replaces was lexicographic on an index whose `Version` is a keyword)

#### Scenario: An initialisation against an unreachable cluster fails

- **Given** a cluster whose `Indices.Exists` response is invalid with no 404 (unreachable or unauthorized)
- **When** `Initialize()` runs
- **Then** `InvalidOperationException` (`"Cannot initialise migrations index '…': the existence check
  failed. …"`) is thrown instead of attempting a create and reporting success

### Requirement: ElasticSearch migrations have no transaction

The system SHALL execute each ElasticSearch migration against a fresh
`ElasticSearchMigrationContext(client)` and record its version immediately, with no batch-level
atomicity, and SHALL wrap any failure in a `MigrationException` stating the state may be
inconsistent.

#### Scenario: Mid-batch failure leaves earlier migrations recorded

- **Given** a three-migration batch whose third `Up` throws
- **When** `Migrate()` is called
- **Then** versions 1 and 2 are already recorded in the migrations index, and the exception blames
  migration 3

### Requirement: The RavenDB migration store keeps all applied versions in one configurable state document

The system SHALL store migration state as a single `MigrationsStateDocument` whose id is
`RavenMigrationSettings.MigrationsDocumentId` (default `"Migrations/State"`), holding a dictionary
keyed by the version's string form. `Initialize()` SHALL create the document when absent.
`RecordMigration` SHALL load-or-construct the document, set the record and `SaveChanges()`.
`RemoveMigration` SHALL remove the key and save only when the key was present. Both writes SHALL save
in a session with `UseOptimisticConcurrency = true` and, on a `ConcurrencyException`, SHALL reload the
document and reapply the change after a jittered pause, for up to 50 attempts, the last conflict
propagating (SH-M187, TASK-152). Reads SHALL open a fresh session each time and SHALL return an empty
set when the document or its dictionary is null.

#### Scenario: Two modules share one Raven database

- **Given** two runners configured with `MigrationsDocumentId = "Migrations/State/IoT"` and
  `"Migrations/State/Events"`
- **When** each records its own migrations
- **Then** the two state documents are independent and neither module sees the other's versions

#### Scenario: Concurrent recording keeps both versions

- **Given** two processes recording different versions at the same time
- **When** both load the state document, mutate it and `SaveChanges()`
- **Then** the second save fails its optimistic-concurrency check, that process reloads the document the
  first one saved, adds its own version to it and saves again — both versions are recorded, where the
  previous last-write-wins save lost one and the migration ran again

### Requirement: The CosmosDB migration store keeps one state item in a dedicated container

The system SHALL, on `Initialize()`, `CreateContainerIfNotExistsAsync` a container named
`CosmosMigrationSettings.MigrationsContainerName` (default `"Migrations"`) with the partition-key
path hard-coded to `"/partitionKey"`, then read the state item with id
`MigrationsDocumentId` (default `"Migrations-State"`) and partition key `MigrationsPartitionKey`
(default `"migrations"`), creating it when the read raises `CosmosException` with
`HttpStatusCode.NotFound`. `GetAppliedVersions` SHALL return an empty set on `NotFound`.
`RecordMigration` and `RemoveMigration` SHALL re-read the state item, mutate the dictionary and
`ReplaceItemAsync` with `IfMatchEtag` set to the ETag that was read; on `PreconditionFailed` (412) they
SHALL re-read and reapply after a jittered pause, for up to 50 attempts (SH-M186, TASK-152).
`RemoveMigration` SHALL replace nothing when the version was not recorded. All calls SHALL be made
synchronously via `.GetAwaiter().GetResult()`.

#### Scenario: First run creates container and state item

- **Given** an empty Cosmos database
- **When** `Initialize()` runs
- **Then** the container is created and the initial state item with an empty `AppliedMigrations`
  dictionary is inserted

#### Scenario: Concurrent recording on Cosmos keeps both versions

- **Given** two processes recording different versions against the same state item
- **When** both read it and replace it
- **Then** the second replace fails with 412 because the ETag moved, that process re-reads the item the
  first one wrote and replaces it with both versions present

#### Scenario: Async store members do not perform async I/O

- **Given** `RecordMigrationAsync(migration, token)`
- **When** it is awaited
- **Then** it observes the token once via `ThrowIfCancellationRequested()`, calls the synchronous
  `RecordMigration`, and returns `Task.CompletedTask`

### Requirement: The InfluxDB migration store tracks versions as points in a configurable bucket

The system SHALL keep bookkeeping in measurement `"migrations"` of the bucket named by the optional
`bucketName` argument of `InfluxMigrationStore` / `migrationsBucketName` of `InfluxMigrationRunner`,
defaulting to `InfluxMigrationStore.DefaultMigrationsBucketName = "birko_migrations"` (TASK-617; the old
`"_migrations"` is a name InfluxDB 2 refuses, so the bucket could never be created). A blank name or one
starting with `_` SHALL be refused with `ArgumentException` at construction. There is no settings class
for the InfluxDB migration backend, and the organization **name** is supplied to the runner
constructor. Every bucket lookup in this backend SHALL go through `InfluxBucketLookup.Find`: a
server-side filter on organization plus name, compared again with an **ordinal** (case-sensitive) match,
with a `NotFoundException` read as "absent" (TASK-612); a create SHALL resolve the organization name to
its id first, throwing `InvalidOperationException` when the organization does not exist.
`Initialize()` SHALL find the bucket or create it with a
**infinite** retention rule (`Expire` with a `0` second period) — migration bookkeeping must never
expire. `GetAppliedVersions()` SHALL run a Flux query over `range(start: 0)` (TASK-152; it was `-10y`)
filtered to the measurement and `_field == "version"`, `group()`ed, with `distinct`, parse each `_value` with
`long.TryParse`, and SHALL throw `InvalidOperationException` on an `InfluxException` rather than
returning whatever versions were collected.
`RecordMigration` SHALL write a point via the non-batching `GetWriteApiAsync()` with the migration
name **and the version** as tags (SH-M189), `version` and `description` as fields, and `CreatedAt` as the
millisecond timestamp. `RemoveMigration` SHALL query the points whose `version` field equals the
migration's version, delete each one over `[time, time + 1 ms]` with the predicate
`_measurement="migrations" AND "name"="{escaped name}"` (plus `AND "version"="{version}"` when the point
carries the version tag) — tag keys quoted, because `name` is a keyword of the delete grammar (TASK-618) —
**waiting** on each delete and letting its failure propagate, and SHALL then throw
`InvalidOperationException` when a point for that version is still present (SH-M188).
Every `*Async` member SHALL await the InfluxDB SDK with the caller's token (TASK-1176, CR-M108; they used to run the
synchronous members), through `InfluxBucketLookup.FindAsync` / `CreateAsync` for the bucket. The synchronous members SHALL
query through the SDK's sync query API (`GetQueryApiSync`) and block on the writes, deletes and bucket calls, which have no
sync API, only through `InfluxSync.Wait`; nothing else in the project blocks on the SDK.

#### Scenario: A query failure is reported rather than read as an empty bucket

- **Given** an InfluxDB server that rejects the version query with an `InfluxException` (e.g. bad
  token, wrong organization)
- **When** `GetAppliedVersions()` is called
- **Then** an `InvalidOperationException` is thrown naming the bucket and stating that an empty set
  would have replayed every registered migration against an already-migrated database

#### Scenario: Bookkeeping written before today survives indefinitely

- **Given** a migration whose `CreatedAt` is more than a year in the past, and a `birko_migrations` bucket
  this store created
- **When** `RecordMigration` writes its point, timestamped with that `CreatedAt`
- **Then** the point is retained, because the bucket carries no expiry — under the previous 365-day
  rule such a point fell outside the retention window at the moment it was written, so the migration
  was never durably recorded at all

#### Scenario: Flux string values are escaped

- **Given** a migration whose `Name` is `he said "hi"\`
- **When** `RemoveMigration` builds its predicate
- **Then** `EscapeFluxString` backslash-escapes the backslashes first and then the double quotes, so
  the predicate remains a valid Flux string literal

#### Scenario: Non-Influx exceptions propagate

- **Given** a programming error inside the version query loop that raises `NullReferenceException`
- **When** `GetAppliedVersions()` runs
- **Then** the exception propagates rather than being read as "no applied versions"

#### Scenario: A rollback in a later process deletes the version it recorded

- **Given** version `4` recorded days ago, and a rollback run in a new process, where the migration
  object's `CreatedAt` is the moment it was constructed
- **When** `RemoveMigration` runs
- **Then** the point is found by its `version` field rather than by a window around `CreatedAt`, deleted
  at its own timestamp, and confirmed gone; a migration sharing the same name but another version is not
  touched

#### Scenario: A reserved bookkeeping bucket name is refused

- **Given** `new InfluxMigrationRunner(client, "org", "_migrations")`
- **When** the store is constructed
- **Then** `ArgumentException` is thrown stating that the name must not start with `_`, which InfluxDB 2
  reserves for system buckets

#### Scenario: Bucket names are matched exactly, within the organization

- **Given** buckets `metrics` and `Metrics` in the organization, and a `Metrics` bucket in another one
- **When** a migration component looks up `"Metrics"`
- **Then** only this organization's `Metrics` is found — not `metrics`, and not the other organization's

### Requirement: A migration context exposes schema, data, provider name and a raw escape hatch

The system SHALL give every migration an `IMigrationContext` with a non-null `Schema`
(`ISchemaBuilder`), a non-null `Data` (`IDataMigrator`), a `ProviderName` string, and `Raw(Action<object>)`
which invokes the supplied action with the backend's native handle. Constructors SHALL throw
`ArgumentNullException` for a null handle.

#### Scenario: Raw hands back the native client per backend

- **Given** a migration calling `context.Raw(o => …)`
- **When** each backend's context is used
- **Then** the action receives a `DbConnection` (SQL and TimescaleDB), an `IMongoDatabase`, a Nest
  `ElasticClient`, a RavenDB `IDocumentStore`, a Cosmos `Database`, or an `InfluxDBClient`

#### Scenario: Provider names

- **Given** each backend context
- **When** `ProviderName` is read
- **Then** it returns `"SQL"`, `"TimescaleDB"`, `"MongoDB"`, `"ElasticSearch"`, `"RavenDB"`,
  `"CosmosDB"` or `"InfluxDB"` respectively

### Requirement: Collection and index builders are terminal-operation based, and every unfinished chain is refused

The system SHALL define `ICollectionBuilder.Build()` and `IIndexBuilder.Build()` as default no-op
interface methods that a migration must call to finish a `CreateCollection(...).WithField(...)` or
`CreateIndex(...).WithField(...)` chain. Every backend's schema builder SHALL hand out its chains through
a `SchemaBuildLedger` and expose the never-built ones as `ISchemaBuilder.PendingBuilds`, which the runner
reads after each migration (TASK-627). The SQL and CosmosDB builders override **both** terminals; the
MongoDB and RavenDB index builders override `IIndexBuilder.Build()` to create the index; the
ElasticSearch and InfluxDB index builders override it to **refuse** with `NotSupportedException`; the
MongoDB/ElasticSearch/RavenDB/InfluxDB collection builders do **not** override `Build()`.

`IIndexBuilder.Sparse()` and `WithProperty(key, value)` SHALL be honoured or refused, never silently
dropped (TASK-274): SQL honours `Sparse()` as a partial index whose `WhereNotNull` predicate covers the one
declared column and refuses it with `NotSupportedException` on a composite index; MongoDB sets
`CreateIndexOptions.Sparse`; ElasticSearch, RavenDB and CosmosDB refuse `Sparse()` at the call. Every backend
except InfluxDB refuses `WithProperty` with `NotSupportedException`; InfluxDB's chain methods are all no-ops
because its `Build()` refuses the whole declaration.

#### Scenario: SQL collection chain must be terminated

- **Given** a SQL migration calling `context.Schema.CreateCollection("Foo").WithField("Id",
  FieldType.Guid, isPrimary: true)` and never calling `Build()`
- **When** the migration completes
- **Then** no `CREATE TABLE` is emitted, and the runner fails the migration with a `MigrationException`
  naming `CreateCollection("Foo")` instead of recording it as applied

#### Scenario: SQL Build is idempotent

- **Given** a `SqlCollectionBuilder` or `SqlIndexBuilder` whose `Build()` has already run
- **When** `Build()` is called again
- **Then** the `_built` flag short-circuits and no second statement is executed

#### Scenario: SQL index with no fields

- **Given** `context.Schema.CreateIndex("Foo", "IX_Foo")` with no `WithField` call
- **When** `Build()` is called
- **Then** `InvalidOperationException` (`"Index must have at least one field."`) is thrown

#### Scenario: A sparse SQL index is a partial index over its one column

- **Given** `CreateIndex("Users", "ux_email").WithField("Email").Unique().Sparse().Build()`
- **When** the index is created
- **Then** the connector receives an `IndexDefinition` carrying a `WhereNotNull` predicate on `Email`, so rows with a
  null `Email` are not held to the uniqueness; the same chain with two `WithField` calls throws
  `NotSupportedException`, because a Mongo sparse compound index (any key present) and a SQL partial index (all keys
  present) mean different things

#### Scenario: An index option a backend cannot express is refused

- **Given** `CreateIndex("things", "ix").WithProperty("fillfactor", 80)` on SQL, MongoDB, ElasticSearch, RavenDB or
  CosmosDB, or `.Sparse()` on ElasticSearch, RavenDB or CosmosDB
- **When** the chain method is called
- **Then** `NotSupportedException` is thrown naming the backend and the option, instead of an index built without it

#### Scenario: ElasticSearch and InfluxDB CreateIndex refuse at Build

- **Given** a migration calling `context.Schema.CreateIndex("things", "byName").WithField("name").Build()`
  on ElasticSearch or InfluxDB
- **When** `Build()` runs
- **Then** `NotSupportedException` is thrown (ElasticSearch: not implemented, use `Raw()` for a mapping,
  template or alias; InfluxDB: no custom indexes exist) and no index is created; ElasticSearch's
  `Unique()` is recorded only in an `internal bool IsUnique`, while InfluxDB's chain methods are no-ops

#### Scenario: RavenDB and CosmosDB CreateIndex create the index through their index manager

- **Given** `context.Schema.CreateIndex("things", "byName").WithField("name").Build()` on RavenDB or
  CosmosDB
- **When** `Build()` runs
- **Then** an `IndexDefinition` named `byName` with the declared fields, field types and `Unique` flag is
  passed to `RavenDBIndexManager.CreateAsync` / `CosmosDBIndexManager.CreateAsync` for collection
  `things`, which creates it or refuses what the backend cannot express — `Unique` is refused by both
  (SH-M200, TASK-152)
- **And** a declaration with no field throws `InvalidOperationException`, and on RavenDB a descending
  field throws `NotSupportedException` (a Raven index field has no direction)

#### Scenario: MongoDB index is created on Build

- **Given** `context.Schema.CreateIndex("things", "byName").WithField("name").Unique().Build()`
- **When** the migration runs
- **Then** a `CreateIndexModel` with `Name = "byName"` and `Unique = true` is created (using the
  session when one is active); with zero fields, `Build()` returns without creating anything
- **And** the keys come from `MongoDBIndexManager.KeysFor`, so a field declared with a text, hashed or
  geo `IndexFieldType` builds that kind of key rather than a plain ascending one (SH-M203, TASK-152)

### Requirement: The SQL schema builder requires a connector and has no raw-SQL fallback

The system SHALL require a non-null `AbstractConnector` in `SqlSchemaBuilder` and `SqlMigrationContext`,
throwing `ArgumentNullException` otherwise (`SqlDataMigrator` does not check its own argument; the context
checks before constructing it), and SHALL route `DropCollection`, `DropIndex`, `AddField`, `DropField`,
`CreateCollection(...).Build()` and `CreateIndex(...).Build()` through that connector inside an
`AmbientSqlTransaction.Enter(connector.Settings.GetId(), connection, transaction)` scope that is left when
the operation ends (TASK-259; it replaced `SetExternalTransaction`, which left one migration's disposed
connection on the process-wide cached connector). When the migration has **no** transaction the scope
SHALL NOT be entered, so the connector runs those statements on its own connection. `RenameField` SHALL execute the connector's
`RenameColumnSql(collection, from, to, quoteColumns: false)` (TASK-272, TASK-637), so the table is named in
its schema and SQL Server uses `sp_rename`; both column names SHALL be emitted **bare** — the old name
resolved by `DataBase.MigrationColumn` (the stored column of a loaded entity's property of that name,
else a validated plain identifier), the new name validated by `DataBase.ValidateColumnIdentifier`.
`CollectionExists` SHALL run the connector's `TableExistsSql` with `@tableName` bound to
`connector.TableExistsArgument(name)`, and SHALL throw `NotSupportedException` when the connector has no
such query (SH-M181, TASK-152). A column name the connector's provider rejects (its `RejectedColumnNames`: the reserved
words that break or change a bare column, compared case-insensitively) SHALL be refused with `NotSupportedException`
before any statement is sent (TASK-862): `CreateCollection(...).Build()` checks every non-ignored column through
`RequireUsableColumnNames`, `RenameField` checks the new name through `RequireUsableColumnName`, and `AddField` is
refused by the connector's own `AlterTableAdd`.

#### Scenario: A null connector is refused, and the message names the alternative

- **Given** `new SqlSchemaBuilder(connection, transaction, null)`
- **When** the constructor runs
- **Then** `ArgumentNullException` is thrown, and its message states that the removed raw-SQL fallback
  was wrong on MySQL and PostgreSQL and that `SqlMigrationRunner` already holds a connector
- **And** `SqlMigrationContext`'s `connector` parameter is required at compile time, so the optional
  argument that was the only door to the fallbacks no longer exists

#### Scenario: A migration's connection does not outlive it on the shared connector

- **Given** a migration run with `UseTransaction = true` that calls `context.Schema.AddField(...)`
- **When** the migration finishes and a store later uses the same (cached) connector for that database
- **Then** the connector's commands ran on the migration's connection and transaction only while the
  `AddField` scope was open, and the later store's lazy schema-ensure uses its own connection rather than
  the disposed one

#### Scenario: A collection declaration honours ignored fields, column names and lengths

- **Given** `CreateCollection("Docs")` with a descriptor marked `IsIgnored`, one with `ColumnName = "doc_title"`,
  and a `FieldType.String` / `FieldType.Json` field declaring `maxLength: 80` (or, lacking it, a `precision`)
- **When** `Build()` runs
- **Then** the ignored field gets no column, the renamed field's column is `doc_title`, and the string field is built
  as a `CharField` so the connector emits its bounded type (TASK-264)

#### Scenario: Every schema operation delegates to the provider's own emitter

- **Given** a connector-backed builder
- **When** `DropCollection` / `AddField` / `DropField` / `CreateCollection(...).Build()` /
  `CreateIndex(...).Build()` / `DropIndex` run
- **Then** each calls `connector.DropTable` / `AlterTableAdd` / `AlterTableDrop` /
  `FieldDefinition`+`CreateTable` / `CreateIndexes` / `DropIndexes` respectively — there is no
  branch on whether a connector was supplied, so index and column DDL has one producer per dialect

#### Scenario: A composite primary key is not expressible through this builder

- **Given** `CreateCollection(...)` with two fields marked primary
- **When** `Build()` runs
- **Then** `AbstractConnector.CreateTable` renders `PRIMARY KEY` per column from each field's flag; no
  composite `PRIMARY KEY (a, b)` clause is emitted. The deleted fallback did emit one from
  `_primaryKeyFields`, so this is a capability the removal dropped deliberately — nothing in the
  repository or any consumer declares one this way

#### Scenario: Existence check is the connector's own, scoped query

- **Given** a connector-backed builder
- **When** `CollectionExists("Foo")` is called
- **Then** SQLite runs `SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @tableName`,
  MySQL scopes `information_schema.TABLES` to `TABLE_SCHEMA = DATABASE()`, PostgreSQL resolves
  `to_regclass(@tableName)` in `pg_class`, and SQL Server tests `OBJECT_ID(@tableName, N'U')` — no longer an
  unscoped `INFORMATION_SCHEMA.TABLES` lookup by name that answered for a table in any schema or database

#### Scenario: A renamed column is found on PostgreSQL by its model property name

- **Given** a PostgreSQL table created by the framework for an entity with property `Name` (stored bare,
  so folded to `name`)
- **When** a migration calls `context.Schema.RenameField("Docs", "Name", "Title")`
- **Then** the statement names the columns bare, so PostgreSQL folds them as it folded the `CREATE TABLE`;
  a quoted `"Name"` would have failed with 42703. A `[NamedField]` property resolves to its stored column,
  and a new name that is not a plain identifier throws `ArgumentException`

#### Scenario: A reserved word as a column name is refused by name (TASK-862)

- **Given** `CreateCollection("Docs").WithField("Order", FieldType.String).Build()`, or
  `RenameField("Docs", "Title", "Order")`, on any of the four providers (likewise `User` on PostgreSQL or SQL Server,
  `Rank` on MySQL)
- **When** the call runs
- **Then** `NotSupportedException` is thrown naming the column, the table and the provider, and stating that Birko emits
  column names unquoted; no `CREATE TABLE` or rename is sent, so the migration fails rather than leaving a column that
  breaks the DDL or reads back as a function's value

#### Scenario: Column types come from the provider, not a portable table

- **Given** a connector-backed `AddField` or `CreateCollection(...).Build()`
- **When** the DDL is emitted
- **Then** the column type comes from the connector's `FieldDefinition` / `ConvertType` for that
  dialect. The builder carries no type table of its own: `FieldTypeToSql`, `FormatValue` and
  `FormatColumn` were deleted with the fallback that was their only caller, so a provider-specific
  mapping (for example MySQL bounding an indexed string to `VARCHAR(255)`) applies here too rather
  than being approximated

#### Scenario: A decimal declaring only one of precision and scale keeps the half it declared

- **Given** a connector-backed `AddField` or `CreateCollection(...).Build()` over a `FieldType.Decimal`
  descriptor that sets `Precision` or `Scale` but not both
- **When** the column is built through `SchemaField.For`
- **Then** it becomes a `SchemaDecimalField` carrying the declared half — either half is enough (TASK-512;
  both used to be required, so a lone declared precision was dropped and the column built as an
  unbounded `SchemaField`)
- **And** on MySQL and SQL Server the connector's `BoundedDecimalType` fills the missing half with the
  canonical `22` / `6`, so `Precision = 10` alone emits `DECIMAL(10,6)` and a declaration with neither half
  emits `DECIMAL(22,6)`; a resulting scale greater than the precision (for example `Precision = 4` alone)
  throws `FieldAttributeException`
- **And** on PostgreSQL a lone half still emits a bare `NUMERIC`, because that connector bounds the column
  only when both halves are present

#### Scenario: DropField discards the real field type

- **Given** a connector-backed `DropField(collection, "Age")`
- **When** the `SchemaField` is constructed for the connector call
- **Then** it is built from `new FieldDescriptor { Name = fieldName, Type = FieldType.String }`
  regardless of the column's actual type

#### Scenario: DropIndex is per-dialect, and the non-portable fallback is gone

- **Given** a connector-backed `DropIndex("Foo", "IX_Foo")`
- **When** it runs
- **Then** the statement comes from that connector's `DropIndexSql` — `DROP INDEX "IX_Foo"` with an
  `IF EXISTS` where the dialect supports it, and ``DROP INDEX `IX_Foo` ON `Foo` `` on MySQL, which
  accepts no `IF EXISTS` but requires the `ON` clause
- **And** the deleted fallback emitted `DROP INDEX IF EXISTS "IX_Foo" ON "Foo"`, a single form that is
  invalid on MySQL (for the `IF EXISTS`) and on PostgreSQL (for the `ON`) — wrong on both in opposite
  directions, which is why the connector-free path was removed rather than repaired

#### Scenario: A migration's index column name is validated before it reaches the statement

- **Given** `CreateIndex("Docs", "ix").WithField("Rank); CREATE TABLE Pwned (x INTEGER); --")`
- **When** `WithField` runs
- **Then** `ArgumentException` is thrown by `DataBase.ValidateIndexFieldIdentifier`, because index
  columns are interpolated **bare** into `CREATE INDEX` and this name arrives from the caller. The
  check is validated at the declaration site so it covers the whole builder, and it rejects a
  `Table.Column` qualifier too, which is invalid in an index column list

#### Scenario: A declared unique index is actually unique

- **Given** `CreateIndex("Orders", "ux").WithField("TenantGuid").WithField("Number").Unique().Build()`
- **When** the index is created
- **Then** the emitted statement carries `UNIQUE` and the engine enforces it. `Build()` copies
  `_unique` onto the `Tables.IndexDefinition` it hands the connector; before that copy existed the
  declared constraint was silently absent on every provider

### Requirement: An index declared on a field descriptor is built on SQL and refused elsewhere

The system SHALL, when a `FieldDescriptor` with a non-empty `Indexes` list is handed to a migration collection builder's
`WithField(FieldDescriptor)`, never accept the declaration and drop it (TASK-299; it used to be dropped on every backend).
`SqlSchemaBuilder` SHALL build each declared index with the table, in the same boundary. Each index's columns SHALL be ordered
by `FieldIndex.Order` and then by declaration order, `UNIQUE` when its members declare it so. Every column that belongs to an
index SHALL be marked as indexed before the `CREATE TABLE`, so an unlengthed string is bounded on SQL Server and MySQL exactly
as the attribute path bounds it. An index declared unique by some members and not by others SHALL be refused with
`InvalidOperationException` naming it, and an ignored field that declares an index SHALL be refused too. The MongoDB,
Elasticsearch, RavenDB, Cosmos DB and InfluxDB collection builders SHALL refuse such a descriptor with `NotSupportedException`
naming the index and `CreateIndex(...)`, through the one producer `InlineIndexes.Refuse`.

#### Scenario: Columns in declared order

- **Given** `Region` in `ix_rows_code` with order 2 and `Code` in it with order 1, declared in that order
- **When** the SQL collection is built
- **Then** `ix_rows_code` exists over `(Code, Region)`

#### Scenario: An unlengthed indexed string on SQL Server and MySQL

- **Given** a string field with no `MaxLength` and an inline index
- **When** the collection is built on SQL Server or MySQL
- **Then** the table and the index both exist (unmarked, the column was `NVARCHAR(MAX)` / `LONGTEXT` and the index failed)

#### Scenario: A document backend

- **Given** the same descriptor handed to the MongoDB collection builder
- **When** `WithField` is called
- **Then** it throws `NotSupportedException` naming the index and `CreateIndex(...)`

### Requirement: Document backends drop what a migration asks to drop, or refuse

The system SHALL implement `AddField` as a **no-op** for MongoDB, ElasticSearch, RavenDB and InfluxDB: on a
schema-less store a new field can be written at once, so nothing is left undone. For CosmosDB, `AddField` SHALL add
`/{field}/?` to the container's indexing-policy included paths, replacing the container only when the path is not
already present.

`DropField` and `DropIndex` SHALL either remove what they name or throw, so a migration never records a drop that did
not happen (rule 22; TASK-642 for InfluxDB, TASK-655 for the rest: every one below was a no-op, measured live, and
the runner recorded the migration as applied):

| Backend | `DropField` | `DropIndex` |
|---|---|---|
| MongoDB | `UpdateMany` `$unset` over the documents where the field exists, in the migration's session | drops the named index |
| RavenDB | `PatchByQueryOperation` `FROM '<collection>' UPDATE { delete this.<field>; }`, waited for; names held to `RqlCollection` / `RqlField` (TASK-640) | `DeleteIndexOperation` |
| CosmosDB | queries the documents where `IS_DEFINED(c["<field>"])` and point-patches each with `Remove /<field>` in its partition; then removes `/{field}/?` from the included and excluded paths | drops the index by its name through `CosmosDBIndexManager`, the door `CreateIndex` creates it through (TASK-628) |
| ElasticSearch | `_update_by_query` over the documents where the field exists, with `Refresh` and `ctx._source.remove(params.field)`, checked like `RenameField`; the mapping keeps the field's entry until a reindex, since Elasticsearch cannot remove a mapped field | refused with `NotSupportedException`: the builder creates no index (TASK-274), so there is none to drop |
| InfluxDB | refused with `NotSupportedException` (points are immutable) | refused with `NotSupportedException`, as `CreateIndex` is: InfluxDB has no custom indexes |

#### Scenario: A dropped field is gone from every document

- **Given** documents of which some carry the field, one with a null value, and some do not (measured live on
  MongoDB, RavenDB, CosmosDB and ElasticSearch)
- **When** `context.Schema.DropField(collection, field)` runs
- **Then** no document carries the field afterwards, every other field is unchanged, and on RavenDB another
  collection's documents keep it. Before TASK-655 every document kept the field and the migration was recorded

#### Scenario: A refused drop fails the migration

- **Given** an ElasticSearch migration whose `Up` calls `DropIndex` (InfluxDB refuses it the same way)
- **When** the runner migrates
- **Then** the migration fails with `MigrationException` and `CurrentVersion` stays 0 (before TASK-655 it succeeded
  and was recorded with nothing dropped)

#### Scenario: CosmosDB migration steps do not depend on the caller's serializer

- **Given** a `Database` from a `CosmosClient` with the SDK's default (Newtonsoft) serializer, or with Birko's
  `CosmosGuidIdSerializer` (System.Text.Json), and documents carrying a nested object, an array and a decimal
- **When** `DropField`, `RenameField`, `UpdateDocuments`, `DeleteDocuments` or `CopyData` runs (measured live with both)
- **Then** each acts on exactly the matching documents, `RenameField` moves the nested value unchanged, and `CopyData`
  writes byte-for-byte the source's JSON. They read through `CosmosDBDataMigrator.QueryDocuments`, a stream parsed by
  System.Text.Json. `CopyData` upserts each document's raw JSON as a stream and refuses on a non-success status.
  `RenameField` patches the value as plain values (`ToPlain`), which both serializers write identically. Before
  TASK-659 every one of them typed its results `JsonElement`, and on a Newtonsoft client the first read threw

#### Scenario: Renaming a field is emulated per backend

- **Given** `context.Schema.RenameField("things", "old", "new")`
- **When** each backend runs it
- **Then** SQL emits the connector's `RenameColumnSql` (`ALTER TABLE … RENAME COLUMN`, `sp_rename` on SQL
  Server); MongoDB issues `UpdateMany` with
  `$rename` over an empty filter; ElasticSearch issues `_update_by_query` over the documents where `old`
  **exists**, with `Refresh`, the Painless source
  `ctx._source[params.newName] = ctx._source.remove(params.oldName)` and both names as script params; RavenDB issues a `PatchByQueryOperation` with `FROM
  'things' UPDATE { this.new = this.old; delete this.old; }`, the collection an escaped literal and both names held to
  `RqlField` (TASK-640); CosmosDB queries every document where
  `IS_DEFINED(c["old"])` and point-patches each with `Set /new` + `Remove /old`; InfluxDB refuses with
  `NotSupportedException` (points are immutable)

#### Scenario: CosmosDB rename tolerates only absent-field and absent-document errors

- **Given** a Cosmos patch that fails with `HttpStatusCode.BadRequest` or `NotFound`
- **When** `RenameField` processes that document
- **Then** the failure is swallowed so the rename stays idempotent; a 429 (throttling), 401/403
  (auth) or 503 propagates

#### Scenario: CosmosDB rename patches on the real partition key

- **Given** a container whose partition-key path is `/tenantId`
- **When** `RenameField` runs
- **Then** the projection additionally selects `c.tenantId` and the point patch uses a partition key
  built from that value via `CosmosDBDataMigrator.BuildPartitionKey`, not from the document id

#### Scenario: ElasticSearch rename result is validated

- **Given** an `_update_by_query` that the cluster rejects, or that reports version conflicts or
  per-document failures
- **When** `ElasticSearchSchemaBuilder.RenameField` runs
- **Then** the response goes through `ElasticSearchDataMigrator.EnsureValid` and an
  `InvalidOperationException` is thrown, so the migration is not recorded as applied (SH-M199,
  TASK-152); a document without the old field is not touched, where it used to gain the new field as null

### Requirement: Collection creation and dropping differ sharply across backends

The system SHALL implement `CreateCollection`/`DropCollection` as follows. SQL: `CreateCollection`
returns a builder that emits `CREATE TABLE` on `Build()`; `DropCollection` calls
`connector.DropTable`. MongoDB: `CreateCollection`
eagerly calls `database.CreateCollection` before returning the builder; `DropCollection` drops the
collection. ElasticSearch: `CreateCollection` creates the index with 1 shard / 0 replicas when
absent; `DropCollection` deletes it when present. The existence check SHALL read only a 404 as absent and
SHALL throw `InvalidOperationException` for any other failed answer, in `CreateCollection`, `DropCollection` and
`CollectionExists`, and the create and delete responses SHALL go through `ElasticSearchDataMigrator.EnsureValid`
(TASK-643, the SH-M202 rule the migration store keeps: an unreachable or read-only cluster created nothing, dropped
nothing, and the migration was recorded). RavenDB: `CreateCollection` creates nothing (Raven
collections are implicit) and `DropCollection` issues a `DeleteByQueryOperation` for `FROM
'{name}'`, waiting for completion. CosmosDB: `CreateCollection` creates nothing until `Build()`,
which calls `CreateContainerIfNotExistsAsync` with the partition-key path `"/id"` (SH-M174, TASK-152);
`WithField` SHALL throw `NotSupportedException` for a primary field other than `id` / `Guid`
(case-insensitive) and for a unique non-primary field; `DropCollection` deletes the container.
InfluxDB: `CreateCollection` creates a bucket with no retention rule when the exact-name lookup finds
none, and `DropCollection` deletes the bucket the exact-name lookup finds.

#### Scenario: RavenDB DropCollection empties rather than removes

- **Given** a Raven collection `Orders` with documents
- **When** `DropCollection("Orders")` runs
- **Then** all documents matching `FROM 'Orders'` are deleted and the operation is awaited; the
  collection name simply stops appearing once it holds no documents

#### Scenario: CosmosDB refuses a partition key it would ignore

- **Given** `context.Schema.CreateCollection("Orders").WithField("tenantId", FieldType.String,
  isPrimary: true)`
- **When** the chain runs
- **Then** `WithField` throws `NotSupportedException` stating the container is partitioned on `/id`, and
  no container is created; `CreateCollection("Orders").WithField("id", FieldType.String, isPrimary:
  true).Build()` creates `Orders` partitioned on `/id`
- **And** `WithField("code", FieldType.String, isUnique: true)` is refused too, because a unique key holds
  per logical partition and on `/id` rejects nothing (TASK-628)

#### Scenario: RavenDB CollectionExists means "holds at least one document"

- **Given** an existing Raven collection that currently has zero documents
- **When** `CollectionExists(name)` is called
- **Then** it returns `false`, because it reads `GetCollectionStatisticsOperation` and requires
  `count > 0`. RavenDB has no empty collection: a collection is the documents that name it (TASK-178, SH-L190, documented)

#### Scenario: RavenDB DropIndex refuses an index over another collection

- **Given** an index `ByName` created over `Customers`
- **When** `DropIndex("Orders", "ByName")` is called, then `DropIndex("Customers", "ByName")`
- **Then** the first throws `InvalidOperationException` and leaves the index; the second deletes it. Index names are
  database-wide, and the collection name was ignored (TASK-178, SH-L189)

#### Scenario: ElasticSearch collection settings ignore the migration settings

- **Given** `ElasticSearchMigrationSettings.NumberOfShards = 5`
- **When** a migration calls `context.Schema.CreateCollection("things")`
- **Then** the index is still created with `NumberOfShards(1)` and `NumberOfReplicas(0)` — the settings name the
  migrations index, as their documentation says. Applying them to data indices was declined: a consumer passing the
  defaults (replicas 1) would get yellow indices on a single node (TASK-178, SH-L182). `UseAliases`, which nothing read,
  is removed (SH-L183)

### Requirement: The data migrator's filter argument is a Mongo-style JSON object translated per backend

The system SHALL accept `filterJson` as a JSON object whose properties are field names, read by one
shared reader, `MigrationFilterTerms.Parse`, for the SQL, ElasticSearch, RavenDB and CosmosDB migrators
(TASK-152). A scalar value SHALL mean equality. An object value SHALL be read operator-by-operator,
honouring `$eq`, `$ne`, `$gt`, `$gte`, `$lt` and `$lte`, and SHALL **refuse any other operator** with
`NotSupportedException` naming the supported ones (SH-M175; it used to become equality). Values SHALL be
extracted as string / `long` (falling back to `double`) / `bool` / `null`; an array or object value SHALL
be refused with `NotSupportedException`, as SHALL an ordering operator compared with `null`, and a root
that is not a JSON object SHALL throw `ArgumentException`. Multiple conditions SHALL be combined with AND.
A null, whitespace or `"{}"` filter SHALL mean "no restriction" — that is the **only** way to mean it.

Null SHALL take the filter dialect's (MongoDB's) meaning on every backend (SH-M176): `{"x": null}` matches
a document whose `x` is null **or absent**, `{"x": {"$ne": null}}` one whose `x` has a value, and
`{"x": {"$ne": v}}` also matches a document with no `x`. SQL renders `x IS NULL` / `x IS NOT NULL` and
`(x <> @pN OR x IS NULL)`; CosmosDB `(NOT IS_DEFINED(f) OR IS_NULL(f))`, `(IS_DEFINED(f) AND NOT
IS_NULL(f))` and `(NOT IS_DEFINED(f) OR f != @pN)`; RavenDB `(x = null or (true and not exists(x)))` and
`(exists(x) and x != null)`; ElasticSearch a `must_not exists` and an `exists` query.

On SQL, the table SHALL be named through `connector.TableIdentifier` (schema included, TASK-272) and each
filter column SHALL be emitted **bare**, resolved by `DataBase.MigrationColumn(collection, name)`: the
stored column of the loaded entity's property (or column) of that name, case-insensitively — so a
`[NamedField]` remap is honoured — else the name itself, validated as a plain unqualified identifier
(`ArgumentException` otherwise) (TASK-637). On RavenDB, a filter field name SHALL be a plain, optionally
dotted identifier path and anything else SHALL be refused with `NotSupportedException`, because it is
interpolated into RQL.

A filter that was supplied yet yields **no terms** — `{"status":{}}`, where the object branch is taken
and the operator loop adds nothing — SHALL be refused with
`Birko.Data.Exceptions.WholeTableWriteException` rather than degrading to "no restriction". The guard
SHALL apply on **every** verb that takes a filter — `UpdateDocuments`, `DeleteDocuments` and
`CountDocuments` — so a count cannot answer for the whole collection while a delete built from the
identical filter is refused. It SHALL read the outcome of the backend's own translator rather than
re-parsing the JSON, and SHALL be stated once in `Birko.Data.Migrations.Context.MigrationFilter` and
consulted by the SQL, ElasticSearch, RavenDB and CosmosDB migrators. MongoDB and InfluxDB SHALL be
unaffected: MongoDB hands the parsed document to the driver, where `{"status":{}}` is an exact match
on an empty subdocument rather than a match-all, and InfluxDB refuses a JSON filter outright (CR-M111).

On CosmosDB, every compared **value** SHALL be bound as an `@pN` query parameter and SHALL NOT be
rendered into the statement. TASK-450: values were formatted as SQL literals with a quote escaped by
**doubling** it — the SQL-standard rule, which Cosmos NoSQL does not use — so a quote produced two
adjacent literals (a syntax error) while a **backslash was never escaped at all** and closed the
literal early, letting the remainder of the value be parsed as SQL. A field **name** is an identifier
and cannot be parameterised, so it SHALL remain bracket-quoted with its backslashes escaped first and
then its double quotes (`c["my field"]`), and every Cosmos emitter — the data migrator and the schema
builder's `RenameField` — SHALL use the same producer for it.

#### Scenario: Range and equality combined

- **Given** `filterJson = {"status":"active","age":{"$gte":18,"$lt":65}}`
- **When** it is translated
- **Then** SQL yields `status = @p0 AND age >= @p1 AND age < @p2` (bare columns, or the mapped stored
  columns of a loaded entity); CosmosDB yields
  `c["status"] = @p0 AND c["age"] >= @p1 AND c["age"] < @p2` with the three values bound; RavenDB yields `status = $p0 AND age
  >= $p1 AND age < $p2` with RQL query parameters; ElasticSearch yields a `bool.must` of a `TermQuery`
  and two `NumericRangeQuery` clauses; MongoDB passes the document through to the driver unchanged

#### Scenario: An unsupported operator is refused

- **Given** `filterJson = {"tags":{"$in":["a","b"]}}`, or `$exists`, `$regex` or `$not`
- **When** it is translated by the SQL, ElasticSearch, RavenDB or CosmosDB migrator
- **Then** `NotSupportedException` is thrown naming the operator, the field and the supported operators,
  before any statement is issued — it no longer becomes an equality against the operand's JSON text

#### Scenario: An array or document value is refused

- **Given** `filterJson = {"tags":["a","b"]}`
- **When** it is translated by any of those four migrators
- **Then** `NotSupportedException` is thrown stating that only a string, number, boolean or null can be
  compared

#### Scenario: Null matches an absent field, as in MongoDB

- **Given** `filterJson = {"deletedAt":null}` and a document or row with no `deletedAt` value
- **When** `DeleteDocuments` runs on SQL, CosmosDB, RavenDB or ElasticSearch
- **Then** that document is deleted along with any whose `deletedAt` is null; and `{"status":{"$ne":"x"}}`
  also matches a document that has no `status`

#### Scenario: A Cosmos filter value cannot reach the statement

- **Given** a filter value containing a quote, a backslash, or both — for example `a' OR 1=1 --`
- **When** the CosmosDB migrator translates it
- **Then** the clause is `c["name"] = @p0`, the value is attached to the `QueryDefinition` verbatim, and no part of it appears in the query text; nothing is escaped because nothing needs to be

#### Scenario: A Cosmos field name is escaped rather than bound

- **Given** a field name containing a double quote or a backslash
- **When** either the data migrator or the schema builder's `RenameField` emits it
- **Then** both produce `c["…"]` through the same producer, with backslashes escaped before quotes — an identifier cannot be a query parameter, so escaping is the only containment available

#### Scenario: Empty filter means every document

- **Given** `filterJson` null, `""` or `"{}"`
- **When** `DeleteDocuments` is called
- **Then** SQL emits `DELETE FROM {table}` with no `WHERE`; MongoDB uses `Filter.Empty`;
  ElasticSearch uses `MatchAll`; CosmosDB emits no `WHERE`; RavenDB emits `FROM '{collection}'` with
  no `WHERE` — every backend deletes the whole collection

#### Scenario: A filter whose every term is dropped is refused, not widened

- **Given** `filterJson = {"status":{}}` on the SQL, ElasticSearch, RavenDB or CosmosDB migrator
- **When** `DeleteDocuments`, `UpdateDocuments` or `CountDocuments` is called
- **Then** `WholeTableWriteException` is thrown before any statement is issued, naming the collection
  and pointing at the empty filter as the deliberate match-everything door; no row is deleted, no row
  is rewritten, and no count is returned

#### Scenario: ElasticSearch's empty bool.must is caught by term count, not by null-ness

- **Given** the same `{"status":{}}` on ElasticSearch
- **When** it is translated
- **Then** the refusal is driven by the translator reporting **zero** must-clauses, because the query
  object itself is non-null and well-formed — an empty `bool.must` is match-all in Elasticsearch, so a
  null check would not have seen it

#### Scenario: A range bound of null is refused by the shared reader

- **Given** `filterJson = {"age":{"$gt":null}}`
- **When** the SQL, ElasticSearch, RavenDB or CosmosDB migrator translates it
- **Then** `MigrationFilterTerms.Parse` throws `NotSupportedException` (`"Migration filter operator '$gt'
  on field 'age' compares with null, which orders nothing."`) before ElasticSearch's `ToRangeBound` is
  reached, instead of silently becoming `> 0`

#### Scenario: ElasticSearch range operators are always numeric

- **Given** `filterJson = {"createdAt":{"$gt":"2026-01-01"}}`
- **When** the ElasticSearch migrator translates it
- **Then** `ToRangeBound` attempts `Convert.ToDouble("2026-01-01")` and throws `ArgumentException`
  — date ranges are not expressible through this dialect

#### Scenario: SQL $ne against null is IS NOT NULL

- **Given** `filterJson = {"deletedAt":{"$ne":null}}`
- **When** the SQL migrator translates it
- **Then** it emits `deletedAt IS NOT NULL` with no parameter, rather than `"deletedAt" <> @p0` bound to
  `DBNull.Value`, which was never true in SQL

#### Scenario: InfluxDB refuses JSON filters outright

- **Given** any `filterJson` beginning with `{` other than `{}`
- **When** `InfluxDBDataMigrator.DeleteDocuments` translates it
- **Then** `NotSupportedException` is thrown telling the caller to pass a Flux delete predicate
  string; a non-`{`-prefixed string is passed through to Influx verbatim

### Requirement: Update and delete of documents are parameterised or explicitly unsupported

The system SHALL return without doing anything when `updates` is null or empty (except on InfluxDB,
which refuses first). SQL SHALL emit a single `UPDATE {TableIdentifier} SET col = @pN` statement whose
columns are bare and resolved by `DataBase.MigrationColumn` (TASK-637). MongoDB SHALL issue one
`UpdateMany` with `$set`. ElasticSearch SHALL issue `_update_by_query` with a Painless script that
assigns each value from a script parameter, the field name being a script parameter too
(`ctx._source[params.fN] = params.pN`), and SHALL throw when the response is invalid **or** reports any
version conflict or per-document failure (SH-M198, TASK-152); `_delete_by_query` SHALL be checked the same
way. RavenDB SHALL issue a `PatchByQueryOperation` with `$uN` query parameters and
wait for completion; each update key SHALL pass `RqlField` (a plain dotted identifier path, else
`NotSupportedException`) and the collection SHALL reach `FROM` as `RqlCollection`'s escaped literal (TASK-640). CosmosDB SHALL query matching ids (plus the partition-key field), then issue one
`PatchItemAsync` per document; every CosmosDB patch path (`DropField`, `RenameField`, `UpdateDocuments`) SHALL come from
`CosmosDBDataMigrator.PatchPath`, which refuses a field name holding `/` or `~` with `NotSupportedException` before
anything is read or written (TASK-722: unescaped, `a/b` was the nested path a → b, so a rename copied the field and an
update was refused; escaped as a JSON pointer, the emulator stored `a~1b` literally — both measured, the service not). InfluxDB `UpdateDocuments` SHALL throw `NotSupportedException` — points
are immutable (SH-M191; it was a silent no-op). InfluxDB `DeleteDocuments` SHALL throw
`InvalidOperationException` when the bucket is not found by exact name (SH-M193), and SHALL wait on the
delete so that a refused predicate propagates (TASK-619). The InfluxDB delete SHALL cover every time InfluxDB can
store, 1677-09-22 to 2262-04-11 UTC (TASK-722: it covered `[UtcNow - 100 years, UtcNow]`, so a future-dated or pre-1926
point survived, measured).

#### Scenario: An InfluxDB delete reaches future-dated and old points (TASK-722)

- **Given** a bucket holding points stamped an hour ago, a month ahead and in 1900
- **When** `DeleteDocuments(bucket, "")` runs
- **Then** none remains (the month-ahead and 1900 points used to)

#### Scenario: RavenDB names cannot change what the RQL means

- **Given** a RavenDB migration whose update key is `Role = 'admin'; this.Note`, whose `RenameField` new name is
  `Role = 'admin'; this.Label`, or whose collection is `Accounts' WHERE Name = 'b`
- **When** `UpdateDocuments`, `DeleteDocuments`, `RenameField` or `DropCollection` runs
- **Then** a field name that is not a plain dotted identifier path is refused with `NotSupportedException` before
  anything is sent, and a collection name becomes one RQL string literal with `\` and `'` escaped, so
  `O'Brien\Co` is addressed exactly and the injected name matches no collection. Measured live (TASK-640): the update
  key wrote `Role` too, and `DropCollection("Accounts' WHERE Name = 'b")` deleted only `b` from `Accounts`

#### Scenario: InfluxDB update is refused

- **Given** `context.Data.UpdateDocuments("readings", "{}", new Dictionary<string, object> { ["x"] = 1 })`
- **When** the migration runs on InfluxDB
- **Then** `NotSupportedException` is thrown stating that points are immutable, so the migration fails
  instead of being recorded as applied with nothing changed

#### Scenario: InfluxDB delete from a misspelt bucket fails

- **Given** `context.Data.DeleteDocuments("readngs", "")` where no bucket of that exact name exists in the
  organization
- **When** the migration runs
- **Then** `InvalidOperationException` is thrown naming the bucket and organization, instead of deleting
  nothing and reporting success

#### Scenario: ElasticSearch update values and field names survive quoting

- **Given** `updates = { ["note"] = "he said \"hi\"", ["flag"] = true }`
- **When** `BuildPainlessSource` runs
- **Then** the script source is `ctx._source[params.f0] = params.p0; ctx._source[params.f1] = params.p1`
  with `f0 = "note"` and `f1 = "flag"`, and the values are carried as serialised script params, so
  quotes/backslashes/bools/dates — and a field name with a quote, dot or space — are not broken by
  string formatting

#### Scenario: A partly applied ElasticSearch by-query step fails

- **Given** an `_update_by_query` or `_delete_by_query` whose response is valid but reports version
  conflicts or failures
- **When** `UpdateDocuments` or `DeleteDocuments` runs
- **Then** `InvalidOperationException` (`"ElasticSearch migration step was only partly applied: …"`) is
  thrown with the conflict and failure counts, so the migration is not recorded

#### Scenario: CosmosDB update is per-document, not server-side

- **Given** a filter matching 10 000 Cosmos documents
- **When** `UpdateDocuments` runs
- **Then** 10 000 individual `PatchItemAsync` calls are issued sequentially and awaited one at a time

#### Scenario: ElasticSearch delete failure is not swallowed

- **Given** a `_delete_by_query` that returns an invalid response
- **When** `DeleteDocuments` runs
- **Then** `EnsureValid` throws `InvalidOperationException` including the operation description and
  `DebugInformation`, so the migration is not recorded as applied

### Requirement: CopyData behaviour diverges by backend, from honoured transform to hard refusal

The system SHALL implement `CopyData(source, target, transformJson)` as follows. **MongoDB** SHALL
build an aggregation pipeline of the caller's transform stage(s) followed by `$merge` into the target,
accepting either a single stage object or a JSON array of stages and treating null/empty/`"{}"` as a
straight copy. **ElasticSearch** SHALL throw `NotSupportedException` when `transformJson` is
anything but null, blank or `"{}"` (`MigrationFilter.IsExplicitMatchAll`, as for every other backend; TASK-651), and otherwise `ReindexOnServer` with `WaitForCompletion(true)` followed by a refresh of
the target, failing the step when the reindex response is invalid **or incomplete** — timed out or cancelled, judged by
`ReindexHelper.IncompleteReason` (a partial copy that `IsValid` passes — SH-H038, [[TASK-319]]). **RavenDB** SHALL **always** throw `NotSupportedException` — the operation is
unimplemented. **SQL**, **CosmosDB** and **InfluxDB** SHALL refuse a transform through
`MigrationFilter.RefuseTransform` — `NotSupportedException` for any `transformJson` other than null, blank
or `"{}"`, before anything is copied (SH-M196, TASK-152; each used to accept it and never read it).
Without one, **SQL** SHALL emit `INSERT INTO {target} SELECT * FROM {source}` with both tables named
through `connector.TableIdentifier`; **CosmosDB** SHALL page every source document and upsert it into the
target container; **InfluxDB** SHALL query the source bucket over `range(start: 0)` and rebuild each Flux
record as one point of the record's measurement, carrying its non-underscore columns (other than
`result` and `table`) as tags and its `_field` / `_value` as a field of the value's runtime type,
preserving the original timestamp, and write the points to the target bucket (SH-M194; it used to copy
`_field` / `_value` as a tag and a field of those names and add an `_original_bucket` tag).

#### Scenario: MongoDB honours an array of transform stages

- **Given** `transformJson = "[{\"$match\":{\"active\":true}},{\"$project\":{\"name\":1}}]"`
- **When** `BuildCopyPipeline("target", transformJson)` runs
- **Then** the returned pipeline is the two supplied stages followed by `{"$merge":{"into":"target"}}`

#### Scenario: RavenDB copy always fails fast

- **Given** any call to `RavenDBDataMigrator.CopyData`
- **When** it executes
- **Then** `NotSupportedException` is thrown explaining that a cross-collection copy must re-key
  documents into the target collection

#### Scenario: SQL copy refuses a requested transform

- **Given** `context.Data.CopyData("Old", "New", "{\"$set\":{\"x\":1}}")` on SQL (or CosmosDB, or
  InfluxDB)
- **When** the migration runs
- **Then** `NotSupportedException` is thrown stating the copy would be untransformed, and no `INSERT`
  is executed; `CopyData("Old", "New")` or a `"{}"` transform executes `INSERT INTO "New" SELECT * FROM
  "Old"`

#### Scenario: ElasticSearch copy rejects a transform instead of dropping it

- **Given** the same call on ElasticSearch
- **When** the migration runs
- **Then** `NotSupportedException` is thrown before any reindex is attempted

### Requirement: Document counting honours the collection and filter, and InfluxDB refuses a filter

The system SHALL count documents as follows. SQL: `SELECT COUNT(*) FROM {TableIdentifier}` plus the translated
`WHERE`. MongoDB: `CountDocuments(filter)` (session-aware). ElasticSearch: a `Count` request with the
translated query, returning `response.Count` only after `EnsureValid` (SH-M197, TASK-152). RavenDB: the
collection-scoped `DocumentQuery` — opened with `collectionName:`, not as an index name — with the filter
applied, executed with `Take(0)` and read from `QueryStatistics.TotalResults`. CosmosDB: `SELECT VALUE
COUNT(1) FROM c` plus the translated `WHERE`, **summing every page** of the result (SH-M184).
InfluxDB: the number of **points** (TASK-1176, CR-M109): a Flux query over the whole storable range (1677-09-22 to
2262-04-11) that pivots the fields into one row per point and counts the rows. It was `count()`/`group()`/`sum()` over
`range(start: 0)`, which counted a point once per field and left out points in the future or before 1970 (measured live).
Any filter other than null, blank or `"{}"` SHALL be refused with `NotSupportedException` (SH-M192).

#### Scenario: InfluxDB count refuses a filter

- **Given** `context.Data.CountDocuments("readings", "{\"host\":\"a\"}")`
- **When** it runs
- **Then** `NotSupportedException` is thrown, rather than the total number of records in the bucket being
  returned as if it answered the filter; without a filter the whole bucket is counted

#### Scenario: ElasticSearch count of a missing index fails

- **Given** an index that does not exist
- **When** `CountDocuments` runs
- **Then** the invalid response is rejected by `EnsureValid` with `InvalidOperationException`, so a
  migration guarded by `if (Count == 0)` does not proceed as though the collection were empty

#### Scenario: RavenDB count is scoped to the collection

- **Given** a database with documents in several collections
- **When** `CountDocuments("Orders")` runs
- **Then** the count comes from the `Orders`-scoped `DocumentQuery`'s statistics, not from a
  database-wide query — and not from an index named `Orders`, which used to throw
  `IndexDoesNotExistException` on every count

#### Scenario: A Cosmos cross-partition count reads every page

- **Given** a cross-partition `COUNT` whose first page is empty while the pipeline drains partitions
- **When** `CountDocuments` runs
- **Then** all pages are read and their values summed, rather than answering `0` from the first page

### Requirement: Bulk insert places documents in the requested collection

The system SHALL skip null and empty documents in every backend. SQL SHALL issue one parameterised
`INSERT INTO {TableIdentifier} (cols) VALUES (@p0, …)` per document, its columns bare and resolved by
`DataBase.MigrationColumn` (TASK-637). MongoDB SHALL `InsertMany` the converted
`BsonDocument`s (session-aware) only when at least one survives filtering. ElasticSearch SHALL
build one `BulkDescriptor`, validate the response, throw `InvalidOperationException` when
`bulkResponse.Errors` is set (reporting the first item error), and refresh the index. RavenDB SHALL
force the target collection by setting the `@collection` metadata on each document in a
`BulkInsert` operation. CosmosDB SHALL derive each item's id from an `"id"` key or a new `Guid`, build
the partition key from the container's real partition-key property (falling back to the id), and issue
all `CreateItemAsync` calls concurrently via `Task.WhenAll`, reporting every failure: one failure is rethrown as itself,
several as an `AggregateException` holding all of them (TASK-178, SH-L180: only the first surfaced). InfluxDB SHALL derive the measurement
from a `_measurement` key (default `"migration_data"`), skip keys starting with `_` and the key
`"time"`, and honour a `DateTime` `_time`/`time` value as the point timestamp; a document that yields
no field (only string values, which become tags) SHALL be refused with `NotSupportedException` rather
than dropped by the client (SH-M195, TASK-152).

#### Scenario: RavenDB bulk insert lands in the named collection

- **Given** `BulkInsert("Orders", documents)` where each document is a raw `IDictionary<string, object>`
- **When** the insert runs
- **Then** each document is stored with `@collection = "Orders"` metadata rather than a collection
  derived from the CLR dictionary type

#### Scenario: ElasticSearch partial bulk failure is surfaced

- **Given** a bulk request where the response is valid but `Errors` is true
- **When** `BulkInsert` runs
- **Then** `InvalidOperationException` is thrown quoting the first item error's `Reason`

#### Scenario: InfluxDB value typing is preserved

- **Given** a document with a string, a bool, an `int`, a `decimal` and a `DateTime` value
- **When** `ApplyValue` maps each
- **Then** the string becomes a **tag**, the bool / integral / floating-point values become typed
  fields, `null` is skipped, and anything else (including `DateTime` and `byte[]`) is written as its
  `ToString()` representation

#### Scenario: An InfluxDB document of strings only is refused

- **Given** `BulkInsert("readings", [ { ["host"] = "a" } ])`
- **When** the insert runs on InfluxDB
- **Then** `NotSupportedException` is thrown, because the point would have tags but no field and would
  not be written

#### Scenario: A SQL bulk insert names a mapped entity's stored columns

- **Given** a loaded entity mapped to table `Docs` whose property `Title` carries `[NamedField("doc_title")]`
- **When** `BulkInsert("Docs", [ { ["Title"] = "x" } ])` runs
- **Then** the statement is `INSERT INTO "Docs" (doc_title) VALUES (@p0)` — the table quoted by the
  connector's `TableIdentifier`, the column bare — and a key that is neither a mapped property nor a plain identifier throws `ArgumentException`

#### Scenario: All backends skip empty documents

- **Given** a sequence containing `null` and an empty dictionary alongside two real documents
- **When** `BulkInsert` runs on any backend
- **Then** only the two real documents are written, and a fully empty sequence results in no write at
  all

### Requirement: MigrationResult records the transition and the executed set

The system SHALL expose `Success`, `FromVersion`, `ToVersion`, `Direction`, `ExecutedMigrations`
(defaulting to an empty array), `ErrorMessage` and `Exception` on `MigrationResult`.
`Successful(from, to, direction, executed)` SHALL set `Success = true` and leave `ErrorMessage` /
`Exception` null. `Failed(from, direction, message, exception)` SHALL set `Success = false` and
`ToVersion = FromVersion`. Each `ExecutedMigration` SHALL carry the `IMigration`, the `Direction` and
an `ExecutedAt` stamped `DateTime.UtcNow` at construction.

#### Scenario: A failed guard reports no movement

- **Given** `MigrationResult.Failed(5, MigrationDirection.Up, "…")`
- **When** the result is inspected
- **Then** `FromVersion == ToVersion == 5` and `ExecutedMigrations` is empty

#### Scenario: ToVersion reflects the request, not the highest applied version

- **Given** registered versions `{1, 10}`, current version `1`, and `Migrate(7)`
- **When** the successful result is inspected
- **Then** `ToVersion == 7` although the highest actually applied version is still `1`

### Requirement: MigrationException carries migration context

The system SHALL provide `MigrationException` constructors for a bare instance, a message, a
message plus inner exception, an `(IMigration, MigrationDirection, string, Exception?)` form, and an
`(IMigration, MigrationDirection, Exception)` form whose message is `"Migration {Version} ({Name})
failed during {Direction}."`. `Migration` SHALL be null when a message-only constructor is used, and
`Direction` SHALL then default to `MigrationDirection.Up`.

#### Scenario: Auto-generated message

- **Given** `new MigrationException(migrationV7NamedAddIndex, MigrationDirection.Down, inner)`
- **When** `Message` is read
- **Then** it is `"Migration 7 (AddIndex) failed during Down."`

#### Scenario: Message-only construction loses attribution

- **Given** `new MigrationException("Migration transaction failed to commit. …", inner)`
- **When** the exception is inspected
- **Then** `Migration` is null and `Direction` is the enum default `Up`, even if the failing batch was
  a rollback

### Requirement: A migration can create and drop a SQL view from view-type metadata

The system SHALL provide `CreateView(viewType, viewName?, quoteChar)`, `DropView(viewType, viewName?, quoteChar)`
and `DropView(viewName, quoteChar)` extension methods on `IMigrationContext`, each with an `…Async` twin taking a
`CancellationToken`. They SHALL throw `ArgumentNullException` for a null context or view type and `ArgumentException`
for a null or whitespace view name, SHALL throw `InvalidOperationException` (`"Expected SqlMigrationContext but got
{type}."`) on a non-SQL context, and SHALL execute the generated statements as non-queries on the context's
`Connection` with its `Transaction`: a drop is one, a create is `DROP VIEW IF EXISTS` then `CREATE VIEW` — two
commands, as SQL Server takes `CREATE VIEW` only as a batch of its own — so it replaces a view on every provider.
`ViewSqlGenerator.GenerateCreateViewSql(viewType, viewName?, quoteChar, connector?)` SHALL load the view through
`DataBase.LoadView`, throw `InvalidOperationException` when the type has no tables, and return
`CREATE VIEW {quoted name} AS {select}`, the SELECT rendered by the shared `ViewSelectSqlBuilder` (TASK-717: it was
`CREATE OR REPLACE VIEW`, which SQLite and SQL Server refuse; measured on SQLite, `near "OR": syntax error`). The
extension methods SHALL always pass the migration's connector, reading the context before generating the create
statement. With a connector, the generator SHALL refuse with `NotSupportedException` a view whose own column is a name
that provider rejects (`RequireUsableViewColumnNames`, TASK-891), and SHALL render aggregates, string join keys and
string group keys in the connector's dialect, so a string `MIN` / `MAX` is ordinal (TASK-907) and a string `GROUP BY`
makes the groups C# makes (TASK-911), and a decimal `AVG` on a server is the exact `"sum|count"` column the view reader
divides in C# decimal (TASK-898). Without a connector, a string `MIN` / `MAX`, an aggregating view grouped by a string
column, and a decimal `SUM` / `AVG` / `MIN` / `MAX` (or an `AVG` into a `decimal`) SHALL be refused with
`NotSupportedException` naming the view property (TASK-898: a plain `AVG` answered in the server's scale, and SQLite
holds a decimal as text). A bool join constant SHALL be written as the connector
writes a bool (`DefaultValueLiteral`: `1` / `0` on SQL Server, MySQL and SQLite, `TRUE` / `FALSE` on PostgreSQL), and
`TRUE` / `FALSE` without a connector (TASK-1128: it was `TRUE` / `FALSE` always, which SQL Server refuses).
`GenerateDropViewSql` SHALL return `DROP VIEW IF EXISTS {quoted name}`. The view name SHALL be `viewName` when given,
else the first `ViewAttribute.Name`, else the distinct table names concatenated, else the type name. Identifiers SHALL
be quoted with the single `quoteChar` (default `"`) on both sides, an embedded `quoteChar` doubled; the connector is
never consulted for quoting, so bracket quoting is not expressible.

#### Scenario: A view is dropped by name with a provider's quote

- **Given** `context.DropView("order_totals", '`')` in a SQL migration
- **When** it runs
- **Then** `` DROP VIEW IF EXISTS `order_totals` `` is executed on the migration's connection and transaction

#### Scenario: A view over a schema-scoped table is refused

- **Given** a view type whose fields or joins read a table declared with `[Table(Schema = "reporting")]`
- **When** `CreateView` runs
- **Then** `NotSupportedException` is thrown naming the table and pointing at the connector's `CreateView`, because
  the generator writes a view's tables under their bare names and does not render a schema, with or without a connector
  (TASK-272; TASK-1129: the message said it had no connector); nothing is executed

#### Scenario: A view column named like a reserved word is refused (TASK-891)

- **Given** a view type with a property `User` (PostgreSQL) or `CURRENT_DATE` (SQLite), created in a SQL migration
- **When** `CreateView` runs
- **Then** `NotSupportedException` is thrown naming the column, the view and the provider before any statement is
  executed; before, PostgreSQL and SQLite created the view and every read of that column returned the function's value
  (measured)

#### Scenario: A string extreme or a string group key needs a connector (TASK-907, TASK-911)

- **Given** `ViewSqlGenerator.GenerateCreateViewSql(viewType)` called with no connector, for a view taking `MIN` or
  `MAX` of a string column, or aggregating while grouped by a string column
- **When** it runs
- **Then** `NotSupportedException` is thrown naming the view and the property; the same view through
  `context.CreateView` is rendered in the migration connector's dialect, ordinal and grouped exactly

#### Scenario: A bool join constant is written in the connector's dialect (TASK-1128)

- **Given** a view type whose join requires `Active = true` (a `[View]` naming a constant in place of a property), and the
  migration's SQL Server connector
- **When** the migration creates the view
- **Then** the constant is written `1`, the view is created and keeps only the active rows. Before, it was written `TRUE`,
  and SQL Server refused the view ("Invalid column name 'TRUE'", measured on SQL Server 2022)

#### Scenario: A view migration under a non-SQL runner fails

- **Given** a migration calling `context.CreateView(typeof(OrderTotals))` through a `MongoMigrationContext`
- **When** it runs
- **Then** `InvalidOperationException` is thrown before the create statement is generated, since the context is read
  first for its connector (TASK-891), and nothing is executed

#### Scenario: A view migration runs on SQLite and replaces when run again (TASK-717)

- **Given** `CreateView(typeof(OrderTotals))` and then `CreateView` of a wider definition under the same name, in one
  SQLite migration
- **When** it runs
- **Then** the view has the wider definition's columns (the first `CREATE OR REPLACE VIEW` failed, measured)
