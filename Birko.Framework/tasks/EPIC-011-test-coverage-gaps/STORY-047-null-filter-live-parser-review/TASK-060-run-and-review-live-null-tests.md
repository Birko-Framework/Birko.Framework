---
id: TASK-060
feature: FEATURE-011
parent: STORY-047
status: done
priority: P2
assignee: ai
created: 2026-07-18
affects: [Birko.Data.MongoDB.Tests, Birko.Data.CosmosDB.Tests, Birko.Data.RavenDB.Tests]
---

# Run & review the live null-filter parser tests

## Scope

Execute the env-var-gated live null-filter tests against real backends and review the results.

## Steps

1. Bring up backends (docker):
   - MongoDB: `docker run -p 27017:27017 mongo` → `BIRKO_MONGO_HOST=localhost`
   - RavenDB: `docker run -p 8080:8080 ravendb/ravendb` → `BIRKO_RAVEN_URL=http://localhost:8080`
   - Cosmos: Azure Cosmos emulator (linux image or Azure) → `BIRKO_COSMOS_CONNECTION=<conn string>`
2. Run each suite with its env var set:
   - `dotnet test Birko.Data.MongoDB.Tests --filter MongoFilterMatrixLiveTests`
   - `dotnet test Birko.Data.CosmosDB.Tests --filter CosmosFilterMatrixLiveTests`
   - `dotnet test Birko.Data.RavenDB.Tests --filter RavenFilterMatrixLiveTests`
   Each runs the full shape matrix (STORY-047) and reports per-shape OK / DIVERGE / THROW on failure.
3. If any fail, determine whether it is a real semantic divergence (e.g. Cosmos `= null` vs `IS_NULL`) or a
   serialization/indexing nuance, and record the finding; fix or document as appropriate.
4. Follow-up (optional, per STORY-047): extend the live matrix beyond null, and adopt a real Skipped
   mechanism (`Xunit.SkippableFact` / Testcontainers).

## Done when

- The three live null tests pass against real backends (or divergences are documented with a decision).
- Any provider-specific null/missing behaviour is written up in the relevant sub-project CLAUDE.md.

## Outcome (2026-12-31)

**Run.** Local runs against Docker backends, with `BIRKO_REQUIRE_LIVE=1`:
- `MongoFilterMatrixLiveTests`: passed.
- `RavenFilterMatrixLiveTests`: passed.
- `CosmosFilterMatrixLiveTests`: did not complete locally. The two-day-old emulator container answered 503
  (`ServiceUnavailable`, substatus 20003, a gateway timeout) to every request, from this suite and from another Cosmos
  suite alike. That is the local emulator, not a translation result.

**The same three suites already run live on every push.** `live-tests.yml` runs each of these test projects unfiltered,
against MongoDB, RavenDB and the Cosmos emulator, with `BIRKO_REQUIRE_LIVE=1` set workflow-wide, so a suite that could not
reach its server fails rather than skips. On `8f4e3616` (run 52939821936) they passed:

| Job | Passed |
|---|---|
| CosmosDB | 728 of 728 |
| MongoDB | 669 of 669 |
| RavenDB | 592 of 592 |

Each matrix is one of those tests.

**Divergences.** The real one this task anticipated, Cosmos `= null` against a missing member, was found and fixed by
TASK-896. "Has a value" is `IS_DEFINED(x) AND NOT IS_NULL(x)` and "null" its complement; this is documented in
`Birko.Data.CosmosDB/CLAUDE.md` § *Filters answer null and missing members as C# does*. MongoDB and RavenDB answer every
shape as LINQ-to-Objects does, so they have no provider-specific null behaviour to document.

**Optional follow-ups**, as the story marks them:
- A real skip mechanism: superseded by `BIRKO_REQUIRE_LIVE`, which makes an absent server a failure in CI and a reported
  skip elsewhere.
- Extending the matrix beyond null: done since; the matrices cover equality, negation, bools, grouping and nested members.

Nothing was changed by this task.

**Human test plan:** N/A — the live suites run in CI on every push.

## Human test plan

N/A — the live suites run in CI on every push.
