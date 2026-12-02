---
id: TASK-1045
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-256, TASK-1041]
findings: []
pr: null
github-issue: null
jira-key: null
---

# MongoDB shifts a wall-clock `DateTime` by the machine's UTC offset, against the framework's wall-clock rule

## Context

Found at [[TASK-1041]] (2026-12-02), running the sync knowledge contract live on MongoDB from a UTC+1 machine. A
`DateTime` with `Kind=Unspecified` (10:00), written through `AsyncMongoDBStore`, read back as 09:00 `Kind=Utc`. The
MongoDB driver's default `DateTimeSerializer` treats an unspecified value as **local** time, converts it to UTC on write,
and returns UTC on read.

The framework's rule for a plain `DateTime` (TASK-256, CLAUDE-conventions "A value that a driver INFERS a type for…") is
that it **stores the wall-clock components as supplied**. The SQL providers keep 10:00 and read back `Unspecified`.
MongoDB is a second, inferring producer, so the same model stores different values on SQL and MongoDB. The shift is
invisible on a UTC machine, and CI runs on UTC Linux, which is why no MongoDB suite has caught it.

- **Scope:** every plain `DateTime` property stored through Birko's MongoDB stores. This is not specific to sync. The
  old `Birko.Data.Sync.MongoDb` model had the same default.
- **Measured not to matter for:** `DateTime.UtcNow` values (`Kind=Utc`), which round-trip exactly. Sync knowledge is
  stamped with `UtcNow`, so TASK-1041's contract uses UTC values.

## Acceptance criteria

- [x] Decide, recorded with the user, what a plain `DateTime` means on MongoDB. Option one: the wall clock, as on SQL,
      which needs a serializer registration that stores `Unspecified` as given. Option two: an instant, documented as a
      provider difference. A `[UtcField]` / `[UtcTimestamps]` property is an instant either way.
- [x] A live test run with a non-UTC `TZ` (the Linux container can set `TZ=Europe/Bratislava`) that fails first. Its
      evidence: on this machine, 10:00 `Unspecified` read back as 09:00.
- [x] The effect on data already stored is stated before the change: existing documents hold UTC-converted values.

## Out of scope

- The other document backends, unless measured to do the same.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

Decided 2026-12-02 with the user: a plain `DateTime` on MongoDB is the **wall clock**, as on every other backend.

Measured first (this machine, UTC+1, a June date, so +2 in summer), 10:00 written and read back through each backend's
store factory:

| Backend | `Unspecified` | `Local` | `Utc` |
|---|---|---|---|
| SQLite, PostgreSQL, MySQL, SQL Server | 10:00 Unspecified | 10:00 Unspecified | 10:00 Unspecified |
| RavenDB, Cosmos DB, Elasticsearch, InMemory, JSON, XML | 10:00 | 10:00 | 10:00 Utc |
| **MongoDB** | **08:00 Utc** | **08:00 Utc** | 10:00 Utc |

MongoDB was the only one. A filter still matched, because the constant was shifted too; the harm is between machines
in different zones.

Design, as built: a member-map convention, registered in `MongoSerialization.EnsureRegistered()`, puts one
`BirkoDateTimeSerializer` on every `DateTime` / `DateTime?` member (a member's own `[BsonDateTimeOptions]`,
`[BsonRepresentation]` or `[BsonSerializer]` wins).
- `Unspecified` is stored as its components taken as UTC (10:00 stays 10:00); `Local` is converted and `Utc` stored as
  before; every value reads back `Utc`, as before.
- **A second decision, from a measurement (2026-12-02):** the first build read a plain `DateTime` back `Unspecified`, as
  SQL does, and made the audit timestamps instants by member (the driver maps an inherited member once, on the declaring
  class, so `[UtcTimestamps]` could not choose). The event store's contract then failed on MongoDB: `EventRecord.OccurredAt`
  is stamped from `UtcNow` and unmarked, so it read back `Unspecified` and its `ToUniversalTime()` shifted by an hour.
  Consumers stamp many such fields. The user chose "store as given, read back Utc": nothing written from `UtcNow`
  changes, in value or kind.

## Outcome (2026-12-02)

- `Birko.Data.MongoDB/Serialization/MongoDateTimeSerialization.cs`: `BirkoDateTimeSerializer` and
  `BirkoDateTimeConvention`, registered before the `AbstractModel` class map. The aggregation time-bucket check accepts
  the serializer (it stores the BSON date a read returns, as the driver's UTC default does).
- **Tests:** `Serialization/Task1045DateTimeTests.cs`, 5 offline and 1 live. Without the fix, 3 of 6 fail on this UTC+1
  machine, including the live store test. With it, Birko.Data.MongoDB.Tests passes 555 of 555 live.
- **Regression:** every suite importing Birko.Data.MongoDB passed live (BackgroundJobs 23, EventSourcing 27,
  Localization 19, Migrations 20, ViewModel 6, Views 42, StoreFactory 26, Sync 80, Outbox 168, Grants 60, OAuth 282,
  Workflow 112).
- **CI:** live-tests.yml runs the MongoDB suites with `TZ=Europe/Bratislava`, so a shift fails there.
- **Data already stored:** documents written on a UTC machine (Symbio's and DraCode's servers, CI) are unchanged.
  Unspecified values a non-UTC machine wrote hold the shifted hours and read back as they were stored; there is no
  record of which documents those are, so they are not rewritten.
- **Measured not to matter elsewhere:** the other ten backends kept 10:00 for all three kinds (the table above).
- **Spec:** `core-model-contracts`, scoped: one requirement added; the user accepted it.
