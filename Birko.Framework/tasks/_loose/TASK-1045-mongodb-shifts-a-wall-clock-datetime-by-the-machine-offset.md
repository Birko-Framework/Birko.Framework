---
id: TASK-1045
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] Decide, recorded with the user, what a plain `DateTime` means on MongoDB. Option one: the wall clock, as on SQL,
      which needs a serializer registration that stores `Unspecified` as given. Option two: an instant, documented as a
      provider difference. A `[UtcField]` / `[UtcTimestamps]` property is an instant either way.
- [ ] A live test run with a non-UTC `TZ` (the Linux container can set `TZ=Europe/Bratislava`) that fails first. Its
      evidence: on this machine, 10:00 `Unspecified` read back as 09:00.
- [ ] The effect on data already stored is stated before the change: existing documents hold UTC-converted values.

## Out of scope

- The other document backends, unless measured to do the same.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-1045` — leave empty until then._
