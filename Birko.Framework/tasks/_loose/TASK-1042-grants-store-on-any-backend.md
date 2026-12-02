---
id: TASK-1042
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-1032, TASK-1013]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Security.Grants on any backend: its store over IStoreFactory instead of SQL only

## Context

The user's decision (2026-12-02), from the store-factory survey at [[TASK-1032]]. `Birko.Security.Grants.SQL` (175
lines) puts the grants on an `AsyncDataBaseBulkStore`. Nothing in it is SQL-specific beyond that store type, so a store
over `IStoreFactory` would run grants on every backend, as TASK-1013 did for the OAuth server.

Consumers (measured 2026-12-02): Presenter (`Presenter.Birko.Core`, `Presenter.Host/Identity/IdentityStores.cs`) and
Symbio use Grants. Their SQL tables must keep working: same table and column names, or a written migration.

## Acceptance criteria

- [x] A factory-backed grants store, and a registration that takes an `IStoreFactory`: `services.AddBirkoGrantStores(factory)` (added 2026-12-02 at the user's request; refuses a backend that cannot claim, at registration)
- [x] The grants store tests bound to it on SQLite offline and on the live backends, green with `BIRKO_REQUIRE_LIVE=1`
- [x] Presenter's and Symbio's existing SQL tables read back through it unchanged, proven by a test against a table the
      SQL store created; or the package is kept as a thin SQL entry point over the factory store
- [x] Whether `Birko.Security.Grants.SQL` is removed or kept is decided with the user at planning, with the consumers'
      migration written down; `CLAUDE.md` § Recent Updates notes it; Presenter and Symbio told

## Out of scope

- The grant model and its evaluation.

## Human test plan

Presenter is the one consumer, and its sign-in and grant path now runs on the factory stores. Run it against a copy of
a real presenter.db that holds grants:

1. Start Presenter against the copied database. Startup must not fail: `GrantStoreIndexes.EnsureAsync` runs on the
   existing tables.
2. Sign in as an existing deck owner. Their decks are listed, and opening one works (the existing grants are read).
3. Share a deck as viewer with a second account by email; sign in with that account (verified email). The invitation
   is redeemed once, the deck opens read-only, and an edit is refused.
4. Revoke the viewer and reload as the viewer: the deck is no longer reachable.
5. Note for the WAL check: the database file mode is unchanged by this task (see the outcome).
## Implementation plan

Decided 2026-12-02 with the user, in three steps:
1. Replace Grants.SQL and migrate Presenter.
2. Measure the invitation claim on every backend and refuse the unsafe ones.
3. After the user asked "what can we do to support ravendb and elastic?": make the claim use the backend's
   compare-and-set (`IAsyncConditionalUpdateStore.UpdateIfAsync`), which RavenDB and Elasticsearch implement on the
   document version, and turn the refusal into a capability check.

The factory stores went into a new project, Birko.Security.Grants.Stores, so Grants core gains no Data.Patterns
dependency. The storage shape went onto the models as BCL attributes.

## Outcome (2026-12-02)

- **Correction to the context above:** only Presenter used Grants.SQL (`IdentityStores`, SQLite); Symbio does not use
  Grants at all.
- **Birko.Security.Grants:**
  - `ResourceGrant` / `Invitation` carry the BCL `[Table]` (`BirkoResourceGrants`, `BirkoInvitations`), `[Key]`,
    `[Required]` and `[MaxLength(255)]` on the indexed strings: the old mapping's tables and columns.
  - `InvitationService`'s claim, revoke and claim-release go through `GuardedUpdateAsync`. It uses `UpdateIfAsync`
    when the store implements `IAsyncConditionalUpdateStore<Invitation>`, and otherwise the guarded filtered update
    as before.
- **New Birko.Security.Grants.Stores:**
  - `ForwardingAsyncBulkStore<T>`: all members virtual, with an Elasticsearch refresh after writes.
  - `FactoryResourceGrantStore`, and `FactoryInvitationStore`, which forwards `UpdateIfAsync`.
  - `GrantStoreBackends.Require`: refuses a backend without the compare-and-set (JSON, XML), by name, at construction.
  - `GrantStoreIndexes.EnsureAsync(factory)`: the three lookup indexes and a unique token-hash index through
    `IIndexingStoreFactory`; it throws on a failure.
- **Measured** with the two-instance claim contract (ported from Grants.SQL's InvitationClaimTests):
  - Guarded filtered update: SQLite, PostgreSQL, MySQL, SQL Server and MongoDB passed every repeated run. It failed on
    RavenDB (a revoke and a redemption both applied, 4 of 7 runs), Cosmos DB (both succeeded), Elasticsearch (the
    losing sign-in threw `StoreConcurrencyException`), InMemory (two redemptions both succeeded) and JSON/XML (every
    case).
  - After the compare-and-set: every backend passed, 8 of 8 full live runs (58 tests).
  - One SQL Server failure appeared once in a full run, before the change. Its message was not captured, and it did
    not recur in 10 further runs. It is recorded here as unexplained, not adopted (rule 54).
- **Tests:** `Birko.Security.Grants.Stores.Tests`, 58 offline and live. They cover the claim contract, the grant
  service, the invitation lookups, the idempotent index ensure, JSON/XML refusal, and a legacy database. The legacy
  database is `Fixtures/LegacySqLiteGrantsDatabase.sql`, dumped from Grants.SQL's own stores before deletion: it reads,
  takes new grants, and keeps the token hash unique.
  - Regression: Grants 187, Health.Security.Grants 5, and the old Grants.SQL suite 28 (run before deletion, on the
    compare-and-set path) all pass.
- **Removed:** Birko.Security.Grants.SQL and its test project (17 files).
- **Updated:** `.slnx` and workspace (renamed in place), Sandbox aggregator, README, CLAUDE-projects (catalog and flow),
  CLAUDE-maintenance, docs/security.md, the Grants and Grants.AspNetCore READMEs, Localization.SQL's CLAUDE.md, and the
  spec map.
- **Spec:** `/specs regen security-and-authorization`, scoped. 1 requirement changed (redemption via the
  compare-and-set, plus a two-instance scenario), 1 removed and 1 added (SQL-only persistence becomes any backend).
  The user accepted it.
- **Presenter** (Consumers repo, its own commit):
  - `IdentityStores` builds the factory stores over a SQLite factory on presenter.db. Its `JournalMode` is null, to
    leave the file's mode alone.
  - `GrantSqlMappings` is no longer registered, and `GrantStoreIndexes.EnsureAsync` runs at startup.
  - Presenter.Birko.Core imports Grants.Stores. Presenter tests: 399 of 400.
  - The one failure, `The_shared_database_is_not_switched_to_WAL`, also fails on Presenter's committed code with
    the old stores (measured by stashing the change). It is pre-existing: framework TASK-941 makes plain
    `PasswordSettings` switch a SQLite file to WAL, which Presenter's `DatabaseSettings` was written to avoid.
    Reported to the user; not changed here.
- **Checks:** Birko.Sandbox 20 verified. Symbio.Birko builds. The spec-links check passes.

## Human test result (2026-12-02, run by the user in Presenter, reported by the Presenter session)

- Database: the local presenter.db written by the old Grants.SQL (1 admin grant, 1 owner grant, 1 saved deck).
- Step 1: startup clean; `GrantStoreIndexes.EnsureAsync` ran over the existing tables.
- Step 2: signed in as the bootstrap administrator and as the deck owner; the existing deck listed and opened.
- Extra: saving a new deck (200) wrote an owner grant and deleting it (204) removed it; the table is back to its 2 rows;
  no errors in the log.
- Steps 3-4 (share, redeem, revoke): **not run**. Presenter has no share endpoint or UI yet (its TASK-062), so
  invitations are covered only by this task's automated tests (the claim contract on every backend).
- Step 5: presenter.db went from `delete` to `wal` in this run. That is the pre-existing TASK-941 effect noted in the
  outcome, not this task's `IdentityStores` (which passes `JournalMode = null`). The decision is with the user.
- **WAL, resolved (2026-12-02, the user's decision, relayed by the Presenter session):** Presenter accepts WAL, because
  forcing DELETE would bring back its stale-schema bug (its TASK-296). Its TASK-116 (branch, not merged) sets
  `JournalMode = "WAL"` on its settings and uses them for the grants factory too, which removes the `JournalMode = null`
  from 76dba41. No framework change (TASK-941 stands).
- **Presenter TASK-116 merged (2026-12-02, Presenter local main 64d7389, not pushed):** every Presenter store, the grant
  stores included, opens presenter.db with `SqLiteSettings { JournalMode = "WAL" }`; the `JournalMode = null` from
  76dba41 is gone. The user re-ran steps 1-2 (sign in, existing deck, save, delete) on a copy of the real presenter.db
  with it: passed, and the file went from `delete` to `wal` as intended. Presenter tests 401/401.
- **Signed off (2026-12-02, the user):** done on steps 1-2, which passed twice in the real app. Steps 3-4 rest on this
  task's automated claim contract (all nine backends) and move to Presenter's TASK-062 human test, which is blocked on
  the two additions filed as TASK-1046.
