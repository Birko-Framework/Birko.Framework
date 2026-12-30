---
area: settings-configuration-chain
generated-at: 4e16bdb988494bc708c06bebb172e4fbc6fafc65
generated-on: 2026-12-15
sources:
  - ../Birko.Configuration/Settings.cs
  - ../Birko.Data.CosmosDB/Stores/Settings.cs
  - ../Birko.Data.ElasticSearch/Stores/Settings.cs
  - ../Birko.Data.InfluxDB/Stores/Settings.cs
  - ../Birko.Data.MongoDB/Stores/Settings.cs
  - ../Birko.Data.RavenDB/Stores/Settings.cs
  - ../Birko.Data.SQL.MSSql/Stores/MSSqlSettings.cs
  - ../Birko.Data.SQL.MySQL/Stores/MySqlSettings.cs
  - ../Birko.Data.SQL.PostgreSQL/Stores/PostgreSqlSettings.cs
  - ../Birko.Data.SQL.SqLite/Stores/SqLiteSettings.cs
  - ../Birko.Data.SQL/Stores/ISqlSchemaSettings.cs
  - ../Birko.Data.SQL/Stores/SqlSettings.cs
  - ../Birko.Data.TimescaleDB/Stores/Settings.cs
  - ../Birko.Redis/RedisSettings.cs
# source-commits: omitted — every source is inside this repo, so `generated-at` covers them (regen step 5c).
shaped-by: [FEATURE-014]
# Evidence pass ran 2026-10-21 (TASK-696) over 376 feature-linked tasks: 117 resolved, 259 did not —
# polyrepo-era `pr:` shas the history import rewrote, or no reachable commit whose subject leads with the
# task id; 1 commit leads with the id of a task the state gate refuses. Earlier entries kept append-only.
shaped-by-derived: true
shaped-by-unresolved: 259
---
# Settings inheritance chain and connection-string contract

## Purpose

Every Birko store, migration runner, job queue and cache backend is configured by a *settings*
object. All of them descend from one small class in `Birko.Configuration` — `Settings` (a directory
`Location` plus a `Name`) — which is progressively extended: `PasswordSettings` adds a secret,
`RemoteSettings` adds a username, a port and a "use TLS" flag, and each backend then adds its own
dialect-specific knobs. Two things are asked of every settings object: it must be able to produce a
stable **identity string** (`GetId()`), which the store locators use as a cache key so that two
requests for the same configuration share one store instance; and it must be able to **copy itself
from another settings instance** (`LoadFrom`), which is how configuration read from one place is
folded into a pre-existing instance. Provider subclasses additionally know how to turn their fields
into whatever their driver needs — a connection string, a `CosmosClientOptions`, or a fully
initialized RavenDB `DocumentStore`.

This document records what the settings classes in the family (fourteen source files, including the
`ISqlSchemaSettings` interface) actually do. They do not all do the same thing: the identity format
changes shape three times down the chain, connection-string escaping is done on the SQL providers through
their drivers' builders, on MongoDB by percent-encoding each value, and on Redis by connecting through
`ConfigurationOptions` rather than a string (TASK-707), and three
classes never override the copy hook at all, so their own fields are silently dropped when copied
through a base-typed reference.

## Requirements

### Requirement: Settings identity is a colon-joined projection of the connection-defining fields

The system SHALL expose `ISettings.GetId()` on every settings class, returning a string built by
joining the fields that identify a connection with `:`. `Birko.Configuration.Settings.GetId()` SHALL
return `"{Location}:{Name}"`. `RemoteSettings.GetId()` SHALL return `base.GetId()` with `UserName`
and `Port` appended, i.e. `"{Location}:{Name}:{UserName}:{Port}"`.

#### Scenario: Base settings identity

- **Given** a `Birko.Configuration.Settings` with `Location = "C:\\data"` and `Name = "items.json"`
- **When** `GetId()` is called
- **Then** it returns `"C:\data:items.json"`

#### Scenario: Remote settings identity appends credentials slot and port

- **Given** a `RemoteSettings` constructed as `new RemoteSettings("srv", "db", "sa", "pw", 1433)`
- **When** `GetId()` is called
- **Then** it returns `"srv:db:sa:1433"`

#### Scenario: Identity of a default-constructed remote settings with unassigned fields

- **Given** a `RemoteSettings` created with the parameterless constructor, leaving `Location`, `Name` and `UserName` at their
  empty defaults (TASK-183, SH-L257: they were `null!`) and `Port` at `0`
- **When** `GetId()` is called
- **Then** it returns `":::0"` and no exception is thrown

### Requirement: The identity format is re-defined, not extended, at three points in the chain

The system SHALL allow descendants to override `GetId()` without calling `base.GetId()`, and the
concrete backends SHALL do so with mutually incompatible field orders and field sets:
`SqlSettings.GetId()` returns `"{Location}:{Port}:{Name}:{UserName}"` (with `:{Schema}` appended when
`Schema` is non-empty), `TimescaleDBSettings.GetId()` returns that followed by `:{TimeColumn}:{ChunkTimeInterval}`
(TASK-1155: they decide what the cached connector creates; measured, a store on a connector cached for another time
column kept the Guid key and made a plain table), `SqLiteSettings.GetId()` returns `base.GetId()` (with `:{Schema}` appended when
`Schema` is non-empty), `MongoDB.Stores.Settings.GetId()` returns
`"{Location}:{Port}:{Name}:{UserName}:{AuthDatabase}:{ReplicaSet}:{UseSecure}:{raw}"`, where `{raw}` is the first 8
bytes of the HMAC-SHA256 of `RawConnectionString` under a key random per process (hex; empty when unset), `CosmosDB.Stores.Settings.GetId()` returns
`"{Location}:{Name}:{UserName}:{effective PartitionKeyPath}:{ConnectionMode}:{AllowBulkExecution}:{RequestTimeout ticks}"`
(no port; an empty partition key path is `/id`),
`RavenDB.Stores.Settings.GetId()` returns `"{Location}:{Name}"` (no username, no port),
`InfluxDB.Stores.Settings.GetId()` returns `"{Location}:{Organization}:{Bucket}"`,
`ElasticSearch.Stores.Settings.GetId()` returns the base `"{Location}:{Name}"` followed, when `IndexSettings` is set,
by `:` and its entries as `{TypeName}={Name}/{MaxResultWindow}/{MaxTermsCount}` sorted ordinally and comma-joined, and
`RedisSettings.GetId()` returns `base.GetId()` (the `RemoteSettings` form) with `Database`, `KeyPrefix` and the first
8 bytes of the HMAC-SHA256 of `RawConnectionString` under a key random per process (hex; empty when it is unset) appended — so an id agrees with another only within one process.

#### Scenario: SqlSettings reorders the remote identity fields

- **Given** a `SqlSettings` with `Location = "srv"`, `Name = "db"`, `UserName = "sa"`, `Port = 1433`
- **When** `GetId()` is called
- **Then** it returns `"srv:1433:db:sa"` — not the `"srv:db:sa:1433"` its `RemoteSettings` base would have produced

#### Scenario: Three SQL providers share the SqlSettings identity format; TimescaleDB extends it

- **Given** an `MSSqlSettings`, a `MySqlSettings`, a `PostgreSqlSettings` and a `TimescaleDBSettings` (`TimeColumn = "Ts"`, `ChunkTimeInterval = "1 day"`), each with `Location = "srv"`, `Name = "db"`, `UserName = "u"` and `Port = 1`
- **When** `GetId()` is called on each
- **Then** the first three return `"srv:1:db:u"`, because none of them overrides `GetId()`, and `TimescaleDBSettings` returns `"srv:1:db:u:Ts:1 day"` (TASK-1155)

#### Scenario: RavenDB identity ignores credentials

- **Given** two `RavenDB.Stores.Settings` instances, both `new Settings("http://srv:8080", "db", ...)`, differing only in `username`/`password`
- **When** `GetId()` is called on each
- **Then** both return `"http://srv:8080:db"` — the two configurations are indistinguishable by identity

#### Scenario: CosmosDB identity carries the container in the username slot

- **Given** a `CosmosDB.Stores.Settings` constructed as `new Settings("https://acct.documents.azure.com", "db", "key", "orders")`, which assigns `containerName` to the inherited `UserName`
- **When** `GetId()` is called
- **Then** it returns `"https://acct.documents.azure.com:db:orders:/id:Direct:True:300000000"` — the default partition key path, connection mode, bulk execution and 30-second request timeout

#### Scenario: Redis identity appends the database index to the remote form

- **Given** a `RedisSettings` constructed as `new RedisSettings("srv", 6380, "pw", 3, true)`, which passes `string.Empty` for both `Name` and `UserName`
- **When** `GetId()` is called
- **Then** it returns `"srv:::6380:3::"` — no key prefix, no raw connection string

#### Scenario: InfluxDB identity is organization-scoped

- **Given** an `InfluxDB.Stores.Settings` constructed as `new Settings("http://localhost:8086", "metrics", "tok", "acme")`
- **When** `GetId()` is called
- **Then** it returns `"http://localhost:8086:acme:metrics"` — `Bucket` reads through to the base `Name`

#### Scenario: SQLite without a schema and ElasticSearch without index settings share the two-field base identity

- **Given** a `SqLiteSettings("C:\\data", "app.db", "secret")` with `Schema` unset and an `ElasticSearch.Stores.Settings` with `Location = "C:\\data"`, `Name = "app.db"` and no `IndexSettings`
- **When** `GetId()` is called on each
- **Then** both return `"C:\data:app.db"` — the ElasticSearch override adds the index mapping only when one is set, and the SQLite override returns `base.GetId()` unchanged when `Schema` is null or empty

#### Scenario: The Redis raw connection string is in the identity as a hash

- **Given** a `RedisSettings { RawConnectionString = "other:6379,password=secret" }`
- **When** `GetId()` is called
- **Then** it differs from a plain `RedisSettings`'s and does not contain `secret`

#### Scenario: A default schema extends the SQL and SQLite identities

- **Given** a `SqlSettings` with `Location = "srv"`, `Name = "db"`, `UserName = "sa"`, `Port = 1433`, `Schema = "sales"` and a `SqLiteSettings("C:\\data", "app.db")` with `Schema = "sales"`
- **When** `GetId()` is called on each
- **Then** they return `"srv:1433:db:sa:sales"` and `"C:\data:app.db:sales"` — two settings differing only by schema do not share an identity

### Requirement: No secret is ever part of a settings identity

The system SHALL exclude `PasswordSettings.Password`, `InfluxDB` `Token`, and `RedisSettings.KeyPrefix`
/ `RawConnectionString` from every `GetId()` implementation in the chain.

#### Scenario: Two settings differing only by password share an identity

- **Given** two `SqLiteSettings` instances, both `("C:\\data", "app.db")`, one with `Password = "a"` and one with `Password = "b"`
- **When** `GetId()` is called on each
- **Then** both return `"C:\data:app.db"` — the password does not participate in identity, so a store cache keyed on `GetId()` cannot distinguish them

#### Scenario: The InfluxDB token is not part of the identity

- **Given** two `InfluxDB.Stores.Settings`, identical except `Token`
- **When** `GetId()` is called on each
- **Then** both return the same `"{Location}:{Organization}:{Bucket}"` string

### Requirement: The identity string is the store-cache key, and a cache hit whose settings differ outside it is refused

The system SHALL key the `StoreLocator.GetStore<TStore, TSettings>` cache on `settings.GetId()` plus
the store type, and SHALL call `SetSettings` only on the branch that constructs the store — never on
a cache hit. Every field a `GetId()` implementation leaves out SHALL be incapable of distinguishing two
configurations by identity: `SqlSettings` and all four SQL providers
leave out both timeouts and every provider-specific field; and `SqLiteSettings` leaves out `CommandTimeout` and
`JournalMode`. The fields that change what a store reads and writes — the ElasticSearch index mapping and terms limits,
the Cosmos partition key path and client options, the Mongo auth database, replica set, TLS and raw connection string,
the Redis key prefix and raw connection string — are part of their identities (TASK-164). On a cache hit with a non-empty identity, the system SHALL compare the cached and the
requested settings — same runtime type, and equal values for every public readable instance property
of a value-like type (primitives, enums, strings, `decimal`, `TimeSpan`, `DateTime`, `DateTimeOffset`,
`Guid` and their nullable forms) — and SHALL throw `InvalidOperationException` when they differ, rather
than hand back a store configured with the first caller's values. Properties of any other type are not
compared.

The same refusal SHALL apply to the SQL connector cache: `DataBase.GetConnector<T>` and `GetAsyncConnector<T>` key their
process-wide cache on the settings id, and a hit whose settings differ in a value-like property SHALL throw
`InvalidOperationException` rather than return the connector built from the first settings (TASK-183, SH-L250: a second
store with the same id ran on the first one's password, timeouts and TLS, silently). Equal values in a fresh instance
still share the connector.

#### Scenario: A connector for one id with other values is refused

- **Given** a connector obtained through `DataBase.GetConnector<SqLiteConnector>` for `SqLiteSettings(dir, "a.db") { CommandTimeout = 30 }`
- **When** it is requested again with a fresh settings of equal values, and then with `CommandTimeout = 99`
- **Then** the first request returns the same connector and the second throws `InvalidOperationException`

#### Scenario: A second request with equal identity and equal values receives the first store

- **Given** a store already constructed through `StoreLocator.GetStore<TStore, TSettings>` for a settings object whose `GetId()` is `"srv:0:db:u"`
- **When** `GetStore` is called again for the same store type with a different settings instance whose `GetId()` is also `"srv:0:db:u"` and whose value-like properties are all equal
- **Then** the cached instance is returned and `SetSettings` is not called

#### Scenario: A second request with equal identity but a different password is refused

- **Given** a store already constructed through `StoreLocator.GetStore<TStore, TSettings>` for a settings object whose `GetId()` is `"srv:0:db:u"` and whose `Password` is `"a"`
- **When** `GetStore` is called again for the same store type with a settings instance of the same type whose `GetId()` is also `"srv:0:db:u"` but whose `Password` is `"b"`
- **Then** an `InvalidOperationException` is thrown naming the store type and the settings id, and no store is returned

#### Scenario: Two ElasticSearch index mappings get two stores

- **Given** two `ElasticSearch.Stores.Settings` of equal `Location` and `Name` whose `IndexSettings` map a type to different index names
- **When** `GetId()` is called on each
- **Then** the ids differ, so `StoreLocator` builds a store for each; the collection itself is still not compared on a hit

#### Scenario: Two Cosmos settings differing only in partition key path are two identities

- **Given** two `CosmosDB.Stores.Settings` identical except `PartitionKeyPath = "/id"` on one and `PartitionKeyPath = "/tenantId"` on the other
- **When** `GetId()` is called on each
- **Then** the ids differ

#### Scenario: A replica-set, TLS Mongo configuration is a different identity from a direct plaintext one

- **Given** two `MongoDB.Stores.Settings` with the same `Location`, `Port`, `Name` and `UserName`, one with `ReplicaSet = "rs0"` and `UseSecure = true` and one with neither
- **When** `GetId()` is called on each
- **Then** the ids differ

### Requirement: A settings object copies from another via a virtual LoadFrom(Settings) hook

The system SHALL declare `Settings.LoadFrom(Settings data)` as `virtual`, SHALL make it a no-op when
`data` is `null`, and SHALL otherwise assign `Location` and `Name` from the source — a copy, not a merge: a null or
empty source value replaces the target's (SH-M283, refuted at TASK-164 by the user's decision). Each override in
the chain SHALL first delegate to its base so the base fields are copied unconditionally, and SHALL
then copy its own fields only when the source is type-compatible.

#### Scenario: Base fields are copied

- **Given** a target `Settings` and a source `Settings { Location = "L", Name = "N" }`
- **When** `target.LoadFrom(source)` is called
- **Then** `target.Location == "L"` and `target.Name == "N"`

#### Scenario: A null source leaves the target untouched

- **Given** a target `Settings { Location = "L", Name = "N" }`
- **When** `LoadFrom((Settings)null)` is called
- **Then** no exception is thrown and both properties keep their values

#### Scenario: PasswordSettings copies base fields even when the source has no password

- **Given** a target `PasswordSettings { Password = "keep" }` and a source that is a plain `Settings { Location = "L", Name = "N" }`
- **When** `target.LoadFrom(source)` is dispatched through the virtual `LoadFrom(Settings)` override
- **Then** `Location` and `Name` are copied and `Password` remains `"keep"` — the base fields are not lost to the type guard

#### Scenario: RemoteSettings copies base fields even when the source is not remote

- **Given** a target `RemoteSettings { UserName = "u", Port = 1, UseSecure = true }` and a source `PasswordSettings { Location = "L", Name = "N", Password = "p" }`
- **When** `target.LoadFrom(source)` is called through `LoadFrom(Settings)`
- **Then** `Location`, `Name` and `Password` are copied while `UserName`, `Port` and `UseSecure` are unchanged

#### Scenario: A provider source narrower than the target copies only as far as it can

- **Given** a target `MSSqlSettings { MultipleActiveResultSets = true }` and a source `SqlSettings { Location = "L", Name = "N", CommandTimeout = 99 }`
- **When** `target.LoadFrom((Birko.Configuration.Settings)source)` is called
- **Then** the `SqlSettings`-level fields including `CommandTimeout = 99` are copied and `MultipleActiveResultSets` stays `true`

### Requirement: LoadFrom(ISettings) bridges into the virtual chain and refuses foreign implementations

The system SHALL implement `Settings.LoadFrom(ISettings data)` as a non-virtual method that calls the
**virtual** `LoadFrom(Settings)` when `data is Settings`, does nothing for a null `data`, and SHALL throw
`ArgumentException` naming the source type otherwise (TASK-183, SH-L256: it returned without copying and without
saying so).

#### Scenario: An ISettings-typed source reaches the most-derived override

- **Given** a `MySqlSettings` target and an `ISettings` reference holding a `MySqlSettings { BulkInsertBatchSize = 5000 }`
- **When** `target.LoadFrom(iSettingsReference)` is called
- **Then** virtual dispatch reaches `MySqlSettings.LoadFrom(Settings)` and `BulkInsertBatchSize` becomes `5000`

#### Scenario: An ISettings implementation outside the Settings hierarchy is discarded

- **Given** a custom class implementing `ISettings` but not deriving from `Birko.Configuration.Settings`
- **When** `settings.LoadFrom(thatInstance)` is called
- **Then** `ArgumentException` names the source type, and nothing is copied

### Requirement: RedisSettings copies the base fields from a non-Redis source

The system SHALL, in `RedisSettings.LoadFrom(Settings data)`, copy the whole chain when `data is RedisSettings` and
otherwise delegate to its base, as every other override in the family does.

#### Scenario: Loading a RedisSettings from a plain RemoteSettings copies the base fields

- **Given** a target `RedisSettings { Location = "old", Port = 6379 }` and a source `RemoteSettings { Location = "new", Name = "n", UserName = "u", Port = 7000 }`
- **When** `target.LoadFrom((Birko.Configuration.Settings)source)` is called
- **Then** `Location` becomes `"new"` and the other `RemoteSettings` fields are copied; `Database`, `KeyPrefix` and `RawConnectionString` keep the target's values

#### Scenario: Loading a RedisSettings from a RedisSettings copies the whole chain

- **Given** a target `RedisSettings` and a source `RedisSettings { Location = "srv", Port = 7000, Database = 3, KeyPrefix = "app:", RawConnectionString = "raw" }`
- **When** `target.LoadFrom(source)` is called
- **Then** all inherited fields plus `Database`, `KeyPrefix` and `RawConnectionString` are copied

### Requirement: Every settings class copies its own fields through a base-typed call

The system SHALL dispatch `LoadFrom(Settings)` virtually, and `TimescaleDBSettings`, `InfluxDB.Stores.Settings` and
`ElasticSearch.Stores.Settings` SHALL each override it, so their own fields are copied whenever the copy is made through
a `Birko.Configuration.Settings`-typed reference: `TimeColumn` and `ChunkTimeInterval`, `Token`, `Organization`,
`RequestTimeout` and `RetryPolicy` (TASK-914: it was dropped), and `IndexSettings` respectively (the collection and policy
references are copied).

#### Scenario: TimescaleDB hypertable fields are copied through the base hook

- **Given** a target `TimescaleDBSettings { TimeColumn = "ts", ChunkTimeInterval = "1 day" }` and a source `TimescaleDBSettings { TimeColumn = "created", ChunkTimeInterval = "30 days", Location = "srv" }`
- **When** `target.LoadFrom((Birko.Configuration.Settings)source)` is called
- **Then** `TimeColumn` becomes `"created"`, `ChunkTimeInterval` becomes `"30 days"`, and `Location` is copied

#### Scenario: InfluxDB token and organization are copied through the base hook

- **Given** a target `InfluxDB.Stores.Settings { Token = "old", Organization = "old-org" }` and a source `InfluxDB.Stores.Settings { Token = "new", Organization = "new-org", Location = "http://srv" }`
- **When** `target.LoadFrom((Birko.Configuration.Settings)source)` is called
- **Then** `Token` and `Organization` become the source's

#### Scenario: ElasticSearch index settings are copied

- **Given** a target `ElasticSearch.Stores.Settings` and a source with a populated `IndexSettings` collection
- **When** `target.LoadFrom(source)` is called
- **Then** `Location`, `Name` and `IndexSettings` are copied

### Requirement: The non-provider SqlSettings base refuses to produce a connection string

The system SHALL implement `SqlSettings.GetConnectionString()` as a `virtual` method whose base body
throws `NotSupportedException`, with a message naming the runtime type via `GetType().Name` and
listing the provider subclasses that can answer.

#### Scenario: Calling GetConnectionString on a bare SqlSettings throws

- **Given** an instance of `SqlSettings` itself (for example a `SqlMigrationSettings` that only carries connection fields)
- **When** `GetConnectionString()` is called
- **Then** a `NotSupportedException` is thrown whose message begins with the runtime type name and states it "is not a provider-specific SqlSettings subclass"

#### Scenario: A provider subclass answers instead of throwing

- **Given** a `PostgreSqlSettings`
- **When** `GetConnectionString()` is called
- **Then** the override runs and a connection string is returned; no exception is thrown

### Requirement: Connection-string production is not a single polymorphic contract across backends

The system SHALL declare connection-string production separately per backend rather than on a shared
interface: `SqlSettings` declares `virtual GetConnectionString()` (overridden by `MSSqlSettings`,
`MySqlSettings`, `PostgreSqlSettings`, `TimescaleDBSettings`); `SqLiteSettings`,
`MongoDB.Stores.Settings` and `InfluxDB.Stores.Settings` each declare their own unrelated
`virtual GetConnectionString()`; `RedisSettings` declares its own `virtual GetConnectionString()` (TASK-183, SH-L262:
it was the one non-virtual); and
`CosmosDB.Stores.Settings`, `RavenDB.Stores.Settings` and `ElasticSearch.Stores.Settings` declare no
connection-string method at all.

#### Scenario: SQLite is outside the SqlSettings polymorphism

- **Given** `SqLiteSettings` derives from `PasswordSettings`, not from `SqlSettings`
- **When** code holding a `SqlSettings` reference calls `GetConnectionString()`
- **Then** a `SqLiteSettings` cannot be supplied at all — it is not a `SqlSettings`, and its own `GetConnectionString()` is a distinct method that does not override the `SqlSettings` one

#### Scenario: Cosmos and Raven expose driver objects instead of strings

- **Given** a `CosmosDB.Stores.Settings` and a `RavenDB.Stores.Settings`
- **When** a caller needs to reach the backend
- **Then** it must call `GetCosmosClientOptions()` and `CreateDocumentStore()` respectively; neither type has a `GetConnectionString()`

#### Scenario: ElasticSearch settings carry no connection information at all

- **Given** an `ElasticSearch.Stores.Settings`
- **When** its members are enumerated
- **Then** it exposes only the inherited `Location` / `Name` plus an `IndexSettings` collection — no connection-string method, no `GetId` override, no `LoadFrom` override

### Requirement: Every SQL connection string is composed by its driver's builder, with one producer per provider

The system SHALL compose each SQL provider's connection string with the driver's own connection-string builder,
so a value containing `;`, `=`, `'` or `"` is quoted and stays a value (TASK-653, SH-M279, SH-M280). Each provider
SHALL have one producer, used by its settings type **and** by its connector's plain-`RemoteSettings` path:

| Provider | Producer | Builder |
|---|---|---|
| SQL Server | `MSSqlSettings.GetConnectionString()`; `MSSqlConnector` derives an `MSSqlSettings` from `RemoteSettings` (CR-M136) | `SqlConnectionStringBuilder` |
| MySQL | `MySqlSettings.ComposeConnectionString(...)` | `MySqlConnectionStringBuilder` |
| PostgreSQL, TimescaleDB | `PostgreSqlSettings.ComposeConnectionString(...)`, also used by `TimescaleDBSettings` | `NpgsqlConnectionStringBuilder` |
| SQLite | `SqLiteConnector.ComposeConnectionString(path, password, defaultTimeout)` | `SqliteConnectionStringBuilder` |

The `RemoteSettings` paths SHALL keep their key set: no timeouts, the provider's default port when `Port <= 0`,
and the secure mode when `UseSecure`. `Settings.GetId()`, the connector cache key, is not affected.
The SQL Server and MySQL producers SHALL leave a key out when its source field (`Name`, `UserName`, `Password`,
and for MySQL `Location`) is `null`, rather than assigning the null to the builder; the MySQL and PostgreSQL
producers SHALL leave a timeout key out when the timeout argument is `null`.

#### Scenario: A credential with separators and quotes reaches the server unchanged

- **Given** a user name, password and database name each containing `;`, `=`, `'` and `"` (measured live on SQL
  Server, MySQL, PostgreSQL and TimescaleDB)
- **When** a connection is opened through the provider settings, and through the connector given plain
  `RemoteSettings`
- **Then** the server reports that user and that database on both paths. Before TASK-653 every interpolating sink
  failed to parse (`Format of the initialization string does not conform to specification`)

#### Scenario: A keyword inside a credential has no effect

- **Given** a password such as `x;Encrypt=False;TrustServerCertificate=True;Server=evil` (SQL Server),
  `x;SslMode=None;Server=evil` (MySQL) or `x;SSL Mode=Disable;Host=evil` (PostgreSQL, TimescaleDB), with `UseSecure`
- **When** the composed string is read back through the driver's builder
- **Then** the host, the encryption mode and the password are the ones the settings set. Before TASK-653 the
  interpolated string **moved the connection to the host named in the password** and dropped TLS

#### Scenario: Default SQL Server connection string

- **Given** `new MSSqlSettings("srv", "db", "sa", "pw")`, which defaults `port = 1433` and `useSecure = true`
- **When** `GetConnectionString()` is called
- **Then** it returns `Data Source=tcp:srv,1433;Initial Catalog=db;Persist Security Info=False;User ID=sa;Password=pw;Multiple Active Result Sets=False;Connect Timeout=15;Encrypt=True;Trust Server Certificate=False;Command Timeout=30`,
  the last key being `CommandTimeout` (TASK-183, SH-L251: it was carried and never emitted)

#### Scenario: Default and secure MySQL connection strings

- **Given** `new MySqlSettings("srv", "db", "root", "pw")`, which defaults `port = 3306` and `useSecure = false`
- **When** `GetConnectionString()` is called, then again with `UseSecure = true`
- **Then** it returns `Server=srv;Port=3306;User ID=root;Password=pw;Database=db;Connection Timeout=15;Default Command Timeout=30`
  (the last key is `CommandTimeout`, TASK-183, SH-L251), and with `UseSecure` the builder adds `SSL Mode=Required`. `BulkInsertBatchSize` (default 1000) never reaches the string

#### Scenario: Empty credentials are left out

- **Given** an `MSSqlSettings`, `MySqlSettings` or `PostgreSqlSettings` whose `UserName` and `Password` are empty
- **When** `GetConnectionString()` is called
- **Then** neither the user key nor the password key appears; they were written as `User ID=;Password=;` (TASK-183,
  SH-L264), which the drivers read as a blank user

#### Scenario: A parameterless SQL settings has its provider's default port

- **Given** `new MSSqlSettings()`, `new MySqlSettings()`, `new PostgreSqlSettings()` or `new TimescaleDBSettings()`, as
  configuration binding creates them
- **When** `Port` is read
- **Then** it is 1433, 3306, 5432 and 5432; it was 0, so a section without a port produced `tcp:host,0` (TASK-183, SH-L255)

#### Scenario: PostgreSQL and TimescaleDB connection strings

- **Given** `new PostgreSqlSettings("srv", "db", "u", "p")` or `new TimescaleDBSettings("srv", "db", "u", "p", 5432)`
- **When** `GetConnectionString()` is called
- **Then** it returns `Host=srv;Port=5432;Username=u;Password=p;Database=db;Timeout=15;Command Timeout=30`, and
  `SSL Mode=Require` with `UseSecure`. The builder emits these keys at their Npgsql defaults too, measured on
  TASK-653 (an earlier note said they were omitted). `UseBinaryImport`, `TimeColumn` and `ChunkTimeInterval` never
  reach the string. `new TimescaleDBSettings(..., useSecure: true)` sets `UseSecure` from the constructor (TASK-183,
  SH-L253: it had no parameter for it)

#### Scenario: UseBinaryImport = false bulk-inserts without COPY

- **Given** a `PostgreSqlSettings { UseBinaryImport = false }`
- **When** `PostgreSQLConnector.BulkInsert` or `BulkInsertAsync` runs
- **Then** the rows are written through the INSERT path and no `COPY` statement is sent; with the default `true`, COPY
  runs as before (TASK-183, SH-L252: the flag was carried and never read)

#### Scenario: A default-constructed SQL Server settings composes without the unset keys

- **Given** `new MSSqlSettings()`, whose `Name` and `UserName` are left at their empty defaults
- **When** `GetConnectionString()` is called
- **Then** no exception is thrown and the string carries no `Initial Catalog` and no `User ID` key, because the
  producer assigns those builder properties only when the field is non-empty

#### Scenario: A null timeout leaves its key out

- **Given** `MySqlSettings.ComposeConnectionString("srv", 3306, "u", "p", "db", null, false)` and
  `PostgreSqlSettings.ComposeConnectionString("srv", 5432, "u", "p", "db", null, null, false)`
- **When** the composed strings are read
- **Then** the MySQL builder's `ConnectionTimeout` and the PostgreSQL builder's `Timeout` and `CommandTimeout` are
  never assigned — the `RemoteSettings` fallback paths rely on this to keep their timeout-free key set

### Requirement: SqLiteSettings derives its file path from Location and Name, and refuses a connection string without a Name

The system SHALL expose `SqLiteSettings.Path` as a computed property returning `null` when `Name` is empty, `Name`
alone when `Location` is empty (a relative file, or `:memory:`), and `System.IO.Path.Combine(Location, Name)`
otherwise. `GetConnectionString()` SHALL throw `InvalidOperationException` when `Path` is null, and otherwise compose
`Data Source = Path`, `Password` (only when non-empty) and `Default Timeout = CommandTimeout` through
`SqLiteConnector.ComposeConnectionString` (TASK-183, SH-L265: a partial configuration composed no data source, which
opens a temporary database).

#### Scenario: Path and connection string for a fully configured SQLite settings

- **Given** `new SqLiteSettings("C:\\data", "app.db")`
- **When** `Path` and `GetConnectionString()` are read
- **Then** `Path == "C:\data\app.db"` and the connection string is `Data Source=C:\data\app.db;Default Timeout=30`

#### Scenario: A password is embedded when present

- **Given** `new SqLiteSettings("C:\\data", "app.db", "secret")`
- **When** `GetConnectionString()` is called
- **Then** it returns `Data Source=C:\data\app.db;Password=secret;Default Timeout=30`

#### Scenario: A path or password containing a separator stays a value

- **Given** a `Name` of `a;Mode=Memory;b.db` and a password `x;Data Source=other.db;'"`
- **When** the connection string is read back through `SqliteConnectionStringBuilder`
- **Then** `DataSource` is the whole path, `Mode` is the default `ReadWriteCreate`, and the password is exact.
  Before TASK-653 the interpolated string did not parse (`keyword 'b.db;password' is not supported`)

#### Scenario: A Name alone is a relative file, and no Name is refused

- **Given** a `SqLiteSettings` with `Location = ""` and `Name = "app.db"`, and one with a `Location` and no `Name`
- **When** `Path` and `GetConnectionString()` are read
- **Then** the first is `app.db` with `Data Source=app.db`; the second's `Path` is null and `GetConnectionString()`
  throws `InvalidOperationException` naming `Name`

#### Scenario: SQLite carries no connection timeout

- **Given** a `SqLiteSettings`, which extends `PasswordSettings` rather than `SqlSettings`
- **When** its members are enumerated
- **Then** it has `CommandTimeout` (default 30) but no `ConnectionTimeout`, no `Port`, no `UserName` and no `UseSecure`

### Requirement: SqLiteSettings carries a journal mode defaulting to WAL, outside the connection string and the identity

The system SHALL expose `SqLiteSettings.JournalMode` as a nullable string defaulting to `"WAL"`, SHALL
copy it (together with `CommandTimeout`) in `LoadFrom`, and SHALL include it in neither
`GetConnectionString()` nor `GetId()`. A `SqLiteConnector` built from plain `PasswordSettings` SHALL apply
`SqLiteSettings.DefaultJournalMode` (`"WAL"`), so the default does not depend on the caller passing `SqLiteSettings`
(TASK-941).

#### Scenario: Plain PasswordSettings get the default journal mode

- **Given** a store given plain `PasswordSettings(location, name)` for a new SQLite file
- **When** the store creates an entity
- **Then** the file reports `journal_mode` `wal`, and the connector's `JournalModeInEffect` is `"wal"`

#### Scenario: Default journal mode

- **Given** a default-constructed `SqLiteSettings`
- **When** `JournalMode` is read
- **Then** it is `"WAL"`, and the connection string contains no journal-mode keyword

#### Scenario: The journal mode is copied by LoadFrom

- **Given** a target `SqLiteSettings` and a source `SqLiteSettings { JournalMode = "DELETE", CommandTimeout = 60 }`
- **When** `target.LoadFrom((Birko.Configuration.Settings)source)` is called
- **Then** `target.JournalMode == "DELETE"` and `target.CommandTimeout == 60`

#### Scenario: Two SQLite settings differing only in journal mode share an identity

- **Given** two `SqLiteSettings("C:\\data", "app.db")`, one with `JournalMode = "WAL"` and one with `JournalMode = "DELETE"`
- **When** `GetId()` is called on each
- **Then** both return `"C:\data:app.db"`

### Requirement: SQL and SQLite settings carry a connection-wide default schema, in the identity but not the connection string

The system SHALL implement `Birko.Data.SQL.Stores.ISqlSchemaSettings` (a single nullable `Schema`
getter) on `SqlSettings` — and so on all four SQL providers, none of which redeclares it — and on
`SqLiteSettings`, each exposing `Schema` as a settable nullable string defaulting to `null`. Each SHALL
copy `Schema` in its same-type `LoadFrom`, SHALL append it to `GetId()` only when it is non-empty, and
SHALL NOT include it in `GetConnectionString()`.

#### Scenario: Schema defaults to null and leaves the identity unchanged

- **Given** a default-constructed `SqlSettings` and a default-constructed `SqLiteSettings`
- **When** `Schema` and `GetId()` are read
- **Then** `Schema` is `null` on both and each `GetId()` is the same string it was before the property existed

#### Scenario: The schema is copied by LoadFrom

- **Given** a target `PostgreSqlSettings` and a source `PostgreSqlSettings { Schema = "sales" }`, and a target `SqLiteSettings` and a source `SqLiteSettings { Schema = "sales" }`
- **When** `target.LoadFrom((Birko.Configuration.Settings)source)` is called on each pair
- **Then** both targets have `Schema == "sales"`

#### Scenario: The schema is not part of any connection string

- **Given** an `MSSqlSettings` and a `SqLiteSettings`, each with `Schema = "sales"`
- **When** `GetConnectionString()` is called on each
- **Then** neither returned string contains the schema — it is applied by the connector to table identifiers, not by the driver

### Requirement: MongoDB prefers an explicit raw connection string and otherwise composes a mongodb:// URI

The system SHALL return `RawConnectionString` verbatim from `GetConnectionString()` whenever it is
non-empty, bypassing composition entirely, and SHALL carry it through `LoadFrom`.

This is the **escape hatch** for any driver option the composed URI cannot express. Composition is a
closed set — credentials, host, port, database, `authSource`, `replicaSet`, `tls`, `retryWrites`,
`retryReads` — so without this a consumer needing any other option (a `mongodb+srv://` seed list, a
read preference, a compressor, an alternate auth mechanism) had no way to set it at all. The shape is
deliberately identical to `RedisSettings.RawConnectionString`, so the two backends' escape hatches are
learned once rather than per provider.

When `RawConnectionString` is empty the system SHALL build the connection string starting from
`mongodb://`, SHALL prepend
`{UserName}:{Password}@` only when **both** `UserName` and `Password` are non-empty — a user name alone would be sent
as a password credential with no password, and a password-less mechanism (X.509) is expressed through
`RawConnectionString` (SH-M281's second half, refuted at TASK-164), SHALL append
`{Location}:{Port}`, SHALL append `/{Name}` when `Name` is non-empty, and SHALL append a query string
composed of `authSource={AuthDatabase}` (when non-empty), `replicaSet={ReplicaSet}` (when non-empty),
`tls=true` (when `UseSecure`), and unconditionally `retryWrites=true` and `retryReads=true`.
`UserName`, `Password`, `Name`, `AuthDatabase` and `ReplicaSet` SHALL each be percent-encoded
(`Uri.EscapeDataString`), so the driver reads back exactly the value set (TASK-707); `Location` SHALL
be written as is, since it may hold a host list.

#### Scenario: A raw connection string wins over every composed field

- **Given** settings carrying both a populated `RawConnectionString` and a full set of composable fields
  (`UserName`, `Password`, `Location`, `Port`, `Name`, `ReplicaSet`)
- **When** `GetConnectionString()` is called
- **Then** the raw string is returned exactly as given and none of the composed fields appear — the
  escape hatch is a replacement, not an overlay

#### Scenario: Fully configured MongoDB connection string

- **Given** `new MongoDB.Stores.Settings("h", "db", "u", "p")`, whose `port` defaults to 27017 (TASK-183, SH-L254: the
  constructor now takes `port` and `useSecure`; it fixed the port and had no TLS parameter) and whose `AuthDatabase` is `"admin"`
- **When** `GetConnectionString()` is called
- **Then** it returns `mongodb://u:p@h:27017/db?authSource=admin&retryWrites=true&retryReads=true`

#### Scenario: A username without a password is left out

- **Given** a `MongoDB.Stores.Settings` with `UserName = "u"` and `Password = ""`
- **When** `GetConnectionString()` is called
- **Then** the credential segment is omitted and the URI connects anonymously, as a server with auth off expects

#### Scenario: Default-constructed MongoDB settings still yield a syntactically shaped URI

- **Given** `new MongoDB.Stores.Settings()`, which sets `Port = 27017` and leaves `Location`, `Name` and `UserName` empty
- **When** `GetConnectionString()` is called
- **Then** it returns `mongodb://:27017?authSource=admin&retryWrites=true&retryReads=true`

#### Scenario: Credentials and names are percent-encoded

- **Given** a `MongoDB.Stores.Settings` with `UserName = "s:vc"`, `Password = "p@ss/w?rd"` and `AuthDatabase = "admin&directConnection=true"`
- **When** the driver parses `GetConnectionString()`
- **Then** it reads that user name, password and auth source whole, the server stays `Location:Port`, and `directConnection` stays off

#### Scenario: Replica set and TLS are added when configured

- **Given** a `MongoDB.Stores.Settings` with `ReplicaSet = "rs0"` and `UseSecure = true`
- **When** `GetConnectionString()` is called
- **Then** the query string contains `replicaSet=rs0` and `tls=true` alongside `authSource` and the two retry flags

### Requirement: RedisSettings prefers an explicit raw connection string and otherwise falls back to localhost:6379

The system SHALL return `RawConnectionString` verbatim from `GetConnectionString()` when it is
non-null and non-empty, and SHALL otherwise compose `{Location}:{Port}` — substituting `"localhost"`
for a blank `Location` (TASK-183, SH-L263: an empty one gave `:6379`) and `6379` for a `Port` that is not greater than
zero — followed by
`,password=` (when `Password` is non-empty), `,user=` (when `UserName` is non-empty),
`,ssl=True,sslHost={Location}` (when `UseSecure`), `,defaultDatabase=` (when `Database != 0`), and
`,name=` (when `Name` is non-empty). `Database` SHALL refuse a negative index with `ArgumentOutOfRangeException`; a
server's `databases` setting decides the upper bound, so none is checked (TASK-183, SH-L267). A connection string has
no escape for `,`, so `GetConnectionString()`
SHALL throw `ArgumentException` when `Password`, `UserName` or `Name` contains one (TASK-707).

`GetConfigurationOptions()` SHALL build the same settings as a StackExchange.Redis `ConfigurationOptions`
(`ConfigurationOptions.Parse(RawConnectionString)` when that is set), each value set as a property, so a
comma in a credential reaches the server whole; `RedisConnectionManager(RedisSettings)` SHALL connect with it.

#### Scenario: A set raw connection string wins

- **Given** a `RedisSettings` with `RawConnectionString = "a:1,b:2,abortConnect=false"` and `Location = "ignored"`
- **When** `GetConnectionString()` is called
- **Then** it returns `"a:1,b:2,abortConnect=false"` unchanged

#### Scenario: An empty raw connection string falls through to property-based building

- **Given** a `RedisSettings` with `RawConnectionString = ""` and `Location = "srv"`, `Port = 6380`
- **When** `GetConnectionString()` is called
- **Then** it returns `"srv:6380"` rather than the empty string

#### Scenario: Zero and negative ports fall back to 6379

- **Given** a `RedisSettings` with `Location = "srv"` and `Port = 0`
- **When** `GetConnectionString()` is called
- **Then** it returns `"srv:6379"`

#### Scenario: Database index 0 is omitted

- **Given** a `RedisSettings` with `Database = 0`
- **When** `GetConnectionString()` is called
- **Then** no `defaultDatabase=` fragment is present, because the check is `Database != 0`

#### Scenario: Full option composition

- **Given** a `RedisSettings` with `Location = "srv"`, `Port = 6380`, `Password = "pw"`, `UserName = "acl"`, `UseSecure = true`, `Database = 3`, `Name = "client1"`
- **When** `GetConnectionString()` is called
- **Then** it returns `srv:6380,password=pw,user=acl,ssl=True,sslHost=srv,defaultDatabase=3,name=client1`

#### Scenario: A comma in a Redis credential is carried by the options, refused by the string

- **Given** a `RedisSettings` with `Password = "x,allowAdmin=true"`
- **When** `GetConfigurationOptions()` and `GetConnectionString()` are called
- **Then** the options carry that password whole with `AllowAdmin` false, and the string form throws `ArgumentException`
  rather than emit `password=x,allowAdmin=true`, which the driver reads as a second option

#### Scenario: Default-constructed Redis settings target localhost

- **Given** `new RedisSettings()`
- **When** `Location` and `Port` are read
- **Then** they are `"localhost"` and `6379`

### Requirement: InfluxDB settings model a token/organization/bucket connection with the URL as Location

The system SHALL implement `InfluxDB.Stores.Settings` as a direct descendant of
`Birko.Configuration.Settings` (not `RemoteSettings`), SHALL alias `Bucket` onto the inherited `Name`
property in both directions, and SHALL return the raw `Location` from `GetConnectionString()`.

#### Scenario: The connection string is just the server URL

- **Given** `new InfluxDB.Stores.Settings("http://localhost:8086", "metrics", "tok", "acme")`
- **When** `GetConnectionString()` is called
- **Then** it returns `"http://localhost:8086"` with no credential material

#### Scenario: Bucket and Name are the same storage slot

- **Given** an `InfluxDB.Stores.Settings`
- **When** `Bucket = "other"` is assigned
- **Then** `Name == "other"`, and conversely assigning `Name` changes `Bucket`

#### Scenario: Null token and organization are coerced to empty

- **Given** `new InfluxDB.Stores.Settings("http://srv", "bucket")` with both optional arguments omitted
- **When** `Token` and `Organization` are read
- **Then** both are `string.Empty`, not `null`

#### Scenario: There are no credential slots to misuse

- **Given** the `InfluxDB.Stores.Settings` type
- **When** its inheritance is inspected
- **Then** it has no `UserName`, `Password`, `Port` or `UseSecure`, because it does not descend from `PasswordSettings`/`RemoteSettings`

### Requirement: InfluxDB settings classify transient failures, defaulting to no retries

The system SHALL default `InfluxDB.Stores.Settings.RetryPolicy` to `RetryPolicy.None`, and SHALL
implement `IsTransientException(Exception ex)` to return true for `TimeoutException`, for
`HttpRequestException`, for a `TaskCanceledException` whose `InnerException` is a `TimeoutException`,
and for an `InfluxException` whose `Status` is 429 or 503; otherwise it SHALL return false (TASK-724: it matched the
substrings `"429"`, `"503"` and `"unavailable"` in any message, measured).

#### Scenario: A timeout is transient

- **Given** a `new TimeoutException()`
- **When** `IsTransientException` is called
- **Then** it returns `true`

#### Scenario: A cancellation without a timeout inner exception is not transient

- **Given** a `TaskCanceledException` with a null `InnerException`
- **When** `IsTransientException` is called
- **Then** it returns `false`

#### Scenario: A message that names a status is not transient (TASK-724)

- **Given** an `InvalidOperationException("record 503 could not be parsed")`, or an `HttpException` with status 404
- **When** `IsTransientException` is called
- **Then** it returns `false`; an `HttpException` with status 503 returns `true`

#### Scenario: Retries are off unless configured

- **Given** a default-constructed `InfluxDB.Stores.Settings`
- **When** `RetryPolicy` is read
- **Then** it is `RetryPolicy.None` — the classifier has no effect until a caller assigns a policy

### Requirement: CosmosDB settings produce CosmosClientOptions carrying a Guid-id serializer and a selectable connection mode

The system SHALL implement `CosmosDB.Stores.Settings.GetCosmosClientOptions()` to return a
`CosmosClientOptions` with `RequestTimeout`, `AllowBulkExecution` and `ConnectionMode` taken from the
settings and `Serializer` set to a new `Serialization.CosmosGuidIdSerializer`, and SHALL NOT include
`PartitionKeyPath` in the client options.

`ConnectionMode` SHALL default to `Direct`, matching the SDK's own default so the addition changes no
existing deployment, and SHALL be carried by `LoadFrom`. `Gateway` routes every request over HTTPS on the
account's single endpoint.

**Without this the framework could not talk to the Cosmos emulator at all.** The linux emulator's
`vnext-preview` image serves Gateway only, and `Direct` mode additionally makes some client options
invalid (`OpenTcpConnectionTimeout` throws when the mode is not `Direct`), so a setting the framework
hard-coded decided which servers were reachable. The gap was invisible because the suite that would have
caught it was environment-gated *and* could not have passed if ungated.

#### Scenario: Default client options

- **Given** a default-constructed `CosmosDB.Stores.Settings`
- **When** `GetCosmosClientOptions()` is called
- **Then** the result has `RequestTimeout == TimeSpan.FromSeconds(30)`, `AllowBulkExecution == true`, and a `CosmosGuidIdSerializer` instance as its `Serializer`

#### Scenario: A fresh serializer per call

- **Given** a `CosmosDB.Stores.Settings`
- **When** `GetCosmosClientOptions()` is called twice
- **Then** each result carries its own newly constructed `CosmosGuidIdSerializer`

#### Scenario: Cosmos maps its constructor arguments onto the RemoteSettings slots

- **Given** `new CosmosDB.Stores.Settings("https://acct.documents.azure.com", "db", "accountKey", "orders")`
- **When** the inherited properties are read
- **Then** `Location` is the endpoint, `Name` is the database, `Password` is the account key, `UserName` is the container name, `Port` is `0` and `UseSecure` is `true`

#### Scenario: An empty PartitionKeyPath is the default, everywhere

- **Given** `PartitionKeyPath` null, `""` or `"/id"`
- **When** validation runs and a container is created
- **Then** validation accepts it and the container is partitioned on `/id`: `EffectivePartitionKeyPath` is the one
  producer for both. Before TASK-650 validation accepted `""` while creation fell back only on null, and Cosmos DB
  refuses a container on an empty path (measured)

#### Scenario: PartitionKeyPath defaults to /id

- **Given** a default-constructed `CosmosDB.Stores.Settings`
- **When** `PartitionKeyPath` is read
- **Then** it is `"/id"`

### Requirement: CosmosDB settings accept any PartitionKeyPath and the stores refuse one other than /id

The system SHALL let `CosmosDB.Stores.Settings.PartitionKeyPath` be assigned and copied by `LoadFrom`
without validation, and SHALL provide an internal `RequireAddressablePartitionKeyPath()` that returns
when the path is null, empty or `"/id"` and otherwise throws `NotSupportedException` naming the path
and stating that only a container partitioned on `'/id'` is accepted. `CosmosDBStore` and
`AsyncCosmosDBStore` SHALL call it in their settings-taking constructors and in
`SetSettings(ISettings)` (for a Cosmos settings object or one loaded from a `RemoteSettings`), before
creating a `CosmosClient`.

#### Scenario: A non-/id path is refused when the store takes the settings

- **Given** a `CosmosDB.Stores.Settings` with `PartitionKeyPath = "/tenantId"`
- **When** it is passed to `SetSettings` on a `CosmosDBStore` or `AsyncCosmosDBStore`, or to their constructor that takes settings
- **Then** a `NotSupportedException` is thrown whose message names `'/tenantId'`, and no `CosmosClient` is created

#### Scenario: The settings object itself accepts the path

- **Given** a `CosmosDB.Stores.Settings`
- **When** `PartitionKeyPath = "/tenantId"` is assigned, or copied from another instance by `LoadFrom`
- **Then** no exception is thrown — the refusal happens only when a store takes the settings

#### Scenario: An empty path is accepted

- **Given** a `CosmosDB.Stores.Settings` with `PartitionKeyPath = ""`
- **When** a Cosmos store takes the settings
- **Then** no exception is thrown, because a null or empty path passes the check alongside `"/id"`

### Requirement: RavenDB settings build and initialize a DocumentStore, refusing credentials it cannot use

The system SHALL implement `RavenDB.Stores.Settings.CreateDocumentStore()` to construct a
`DocumentStore` with `Urls = new[] { Location }`, `Database = Name` and
`Conventions = new DocumentConventions { RequestTimeout = RequestTimeout }`, to call `Initialize()`
on it, and to return the initialized instance. A non-empty inherited `UserName` or `Password` SHALL be refused with
`NotSupportedException`: RavenDB authenticates with a client certificate (TASK-724: they were accepted and unused, so a
caller believing the store signed in got an anonymous one). `UseSecure` stays unused; the URL's scheme decides.

#### Scenario: The returned store is already initialized

- **Given** `new RavenDB.Stores.Settings("http://localhost:8080", "db")`
- **When** `CreateDocumentStore()` is called
- **Then** an `IDocumentStore` is returned on which `Initialize()` has already been invoked, with a single URL and `Database == "db"`

#### Scenario: Credentials RavenDB cannot use are refused (TASK-724)

- **Given** `new RavenDB.Stores.Settings("https://secure.raven", "db", "user", "secret")`
- **When** `CreateDocumentStore()` is called
- **Then** `NotSupportedException` is thrown (a store was created with no credential configuration); a secured cluster
  is reached with a certificate on a `DocumentStore` passed to the store

#### Scenario: Request timeout default

- **Given** a default-constructed `RavenDB.Stores.Settings`
- **When** `RequestTimeout` is read
- **Then** it is `TimeSpan.FromSeconds(30)`, and that value is placed on `DocumentConventions.RequestTimeout` by `CreateDocumentStore()`

#### Scenario: Raven fixes port and secure flag

- **Given** `new RavenDB.Stores.Settings("http://srv", "db")`
- **When** `Port` and `UseSecure` are read
- **Then** they are `0` and `false`, hard-coded by the constructor rather than exposed as parameters

### Requirement: Each provider chooses its own default port and transport-security default

The system SHALL default the connection port and `UseSecure` per provider constructor:
`MSSqlSettings` 1433 with `useSecure = true`; `MySqlSettings` 3306 with `useSecure = false`;
`PostgreSqlSettings` 5432 with `useSecure = false`; `MongoDB.Stores.Settings` 27017 (both
constructors, including the parameterless one); `RedisSettings` 6379 with `useSsl = false`;
`CosmosDB.Stores.Settings` port 0 with secure `true`; `RavenDB.Stores.Settings` port 0 with secure
`false`; `TimescaleDBSettings` requires the port explicitly; `SqLiteSettings` and
`InfluxDB.Stores.Settings` have no port at all.

#### Scenario: MSSql is secure by default and MySQL is not

- **Given** `new MSSqlSettings("s", "d")` and `new MySqlSettings("s", "d")`
- **When** `UseSecure` is read on each
- **Then** the MSSql instance is `true` (yielding `Encrypt=True`) and the MySQL instance is `false` (yielding no `SslMode` fragment)

#### Scenario: The parameterless MongoDB constructor still sets the port

- **Given** `new MongoDB.Stores.Settings()`
- **When** `Port` is read
- **Then** it is `27017`, assigned by the constructor body rather than inherited as zero

#### Scenario: TimescaleDB has no port default

- **Given** the `TimescaleDBSettings` parameterized constructor
- **When** its signature is inspected
- **Then** `port` is a required argument with no default value, unlike every other SQL provider

### Requirement: Password-bearing settings never hold a null password from their constructors

The system SHALL default `PasswordSettings.Password` to `string.Empty`, and SHALL coerce a null
`password` argument to `string.Empty` in `PasswordSettings`, `SqlSettings`, `SqLiteSettings`,
`MongoDB.Stores.Settings`, `RavenDB.Stores.Settings`, `CosmosDB.Stores.Settings` and
`RedisSettings` — `RemoteSettings`' own parameterized constructor takes a non-nullable `password`
and forwards it to the `PasswordSettings` constructor, which applies the same coercion, but it
assigns `username` straight into `UserName` with no coercion, so that non-nullable property (whose
field initializer is `null!`) can hold a null.

#### Scenario: A null password argument becomes empty

- **Given** `new PasswordSettings("L", "N", null)`
- **When** `Password` is read
- **Then** it is `string.Empty`, so `string.IsNullOrEmpty(Password)` guards in connection-string builders behave identically to the "no password" case

#### Scenario: A null username argument also becomes empty in the provider constructors

- **Given** `new SqlSettings("L", "N")` with `username` and `password` omitted
- **When** `UserName` and `Password` are read
- **Then** both are `string.Empty`, because the constructor forwards `username ?? string.Empty` and `password ?? string.Empty` to `RemoteSettings`

#### Scenario: Redis passes empty strings rather than nulls for the unused slots

- **Given** `new RedisSettings("srv")`
- **When** `Name`, `UserName` and `Password` are read
- **Then** all three are `string.Empty`, which `GetId()` and `GetConnectionString()` both treat as "unset"

#### Scenario: RemoteSettings coerces the password it forwards but not the username

- **Given** `new RemoteSettings("L", "N", null!, null!, 1433)`, whose `username` and `password` parameters are both declared non-nullable
- **When** `UserName` and `Password` are read
- **Then** `Password` is `string.Empty`, coerced by the `PasswordSettings` constructor it forwards to, while `UserName` is `null`, assigned straight through into a property annotated non-nullable

### Requirement: ElasticSearch settings carry per-type index configuration with an unset result window

The system SHALL expose `ElasticSearch.Stores.Settings.IndexSettings` as an
`IEnumerable<IndexSettings>` defaulting to `null!`, and SHALL define `IndexSettings` with a
`TypeName` (the full CLR type name used to map a type to an index), a `Name` (the custom index name)
and a nullable `MaxResultWindow`.

#### Scenario: The index settings collection is not initialized

- **Given** a default-constructed `ElasticSearch.Stores.Settings`
- **When** `IndexSettings` is read
- **Then** it is `null` despite the non-nullable annotation, so consumers must null-check before enumerating

#### Scenario: MaxResultWindow is unset rather than 10000

- **Given** a default-constructed `IndexSettings`
- **When** `MaxResultWindow` is read
- **Then** it is `null` — the documented 10,000 default is the ElasticSearch server default, not a value this object supplies
