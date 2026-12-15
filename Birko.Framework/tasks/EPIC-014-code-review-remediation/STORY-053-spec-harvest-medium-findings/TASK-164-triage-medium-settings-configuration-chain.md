---
id: TASK-164
parent: STORY-053
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
picked-by: fix-next
created: 2026-08-09
depends-on: []
blocks: []
# findings: ids this task remediates, from a review/audit/spec-harvest pass (CR-* SEC-* SH-* VC-*)
findings: [SH-M275, SH-M276, SH-M277, SH-M278, SH-M279, SH-M280, SH-M281, SH-M282, SH-M283, SH-M284, SH-M285, SH-M286, SH-M287, SH-M288, SH-M289]
pr: null
github-issue: null
jira-key: null
---

# Triage the 15 medium spec-harvest findings in `settings-configuration-chain`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-053]] — which held all
421 medium findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **15** findings
that fall in the `settings-configuration-chain` area.

**Findings:** `SH-M275`–`SH-M289` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Medium severity →
`### area: settings-configuration-chain`, lines 2124–2215.

**SH-M279 and SH-M280 moved to [[TASK-653]] (2026-10-17)**, ahead of this triage, because Symbio TASK-928 needs them
before go-live. That task also covers the sinks the harvest did not raise: the PostgreSQL and MySQL connectors'
`RemoteSettings` fallback and SQLite's `Password`. Triage the other 13 here.

**The contract under review** is specced in [`docs/specs/settings-configuration-chain.md`](../../../docs/specs/settings-configuration-chain.md), harvested from
13 source globs — `../Birko.Configuration/Settings.cs`, `../Birko.Data.SQL/Stores/SqlSettings.cs`, `../Birko.Data.SQL.MSSql/Stores/MSSqlSettings.cs`, and 10 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/settings-configuration-chain.md` lying until `/specs regen settings-configuration-chain` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 15 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen settings-configuration-chain`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-053]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 406 medium findings — they belong to the other 21 per-area tasks under [[STORY-053]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Low-severity findings in this area — [[TASK-183]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Human test plan

N/A — fully covered by automated tests: every finding is a settings-class contract (identity, copy, composed
connection string) asserted by the Task164* tests in eight test projects, with no UI or live-server surface.

## Implementation plan

_Populated by `/tasks plan TASK-164` — leave empty until then._

## Outcome

Of the 15 medium `settings-configuration-chain` findings, 4 were already fixed: the SQL Server, MySQL, Timescale and
SQLite connection strings all compose through driver builders (SH-M279, M280, M284), and RavenDB refuses credentials
it cannot use (SH-M282). SH-M283 is refuted by the user's decision: `LoadFrom` is a copy, unset values included, and
its doc now says so. SH-M281 is part already fixed, part refuted. The other 10 are fixed:
- **Store identity:** `GetId` now includes the fields that change what a store reads and writes. The Elastic index
  mapping (SH-M285) was still silent, because `StoreLocator` compares only simple values, and Symbio's Affiliate module
  locates `ElasticSearchStore` through it. The Cosmos partition key path, the Mongo auth database, replica set and TLS,
  and the Redis key prefix and raw connection string (SH-M286–M288) already threw on a collision since SH-M305. They now
  get a store each. The Redis raw string is hashed, because it carries the password.
- **Base-typed copies:** Redis delegates to its base for a non-Redis source (SH-M275). Timescale, Influx and Elastic
  override `LoadFrom(Settings)`, so a copy keeps their own fields (SH-M276–M278).
- **Connectors:** a `SqlSettings` that is not the provider's own keeps its timeouts in the SQL Server, PostgreSQL and
  MySQL connectors (SH-M289). TimescaleDBSettings takes the PostgreSQL path.

Step 6: with the ten production files reverted to HEAD, 13 of the 14 new tests fail. `LoadFrom_copies_an_unset_value`
passes (SH-M283's pin). Three existing tests pinned the old behaviour and were updated: Redis's and Mongo's id formats,
and Mongo's dropped user name (inverted).

Merge gate, correctness (first pass, 5 findings, all addressed):
- The Elastic id also needed `MaxTermsCount`.
- The Mongo id needed the raw connection string, hashed.
- The `user@` fix for SH-M281 would break servers with auth off; it was withdrawn and that half refuted.
- The Cosmos id now uses the effective partition key path (empty is `/id`) and the client options.
- The PostgreSQL and MySQL connectors had SH-M289's timeout loss too; fixed, with tests.

Judgement calls: the Redis raw connection string enters the id as the first 8 bytes of its SHA-256, not verbatim,
because an id appears in `StoreLocator`'s exception messages and is not a secret. The Elastic client cache stays keyed
by the settings id, so a different mapping gets its own client. Keying by address was tried and broke
Task851PerIndexTermsLimitTests, which plants a client per settings id.

## Progress log

- step 2 — picked (the user chose it on the recommendation, 2026-12-15); ranked above TASK-172 because SH-M285–M288 let two configurations share one cached store, so writes silently reach the wrong index, partition or cluster
- step 3 — verified: already fixed — SH-M279 (TASK-653: PostgreSqlSettings.ComposeConnectionString), SH-M280 (SqlConnectionStringBuilder / MySqlConnectionStringBuilder), SH-M284 (SqliteConnectionStringBuilder in SqLiteConnector.ComposeConnectionString), SH-M282 (credentials now throw NotSupportedException: RavenDB authenticates by certificate). Narrower — SH-M286/M287/M288: StoreLocator (SH-M305) now throws when settings share a GetId but differ in a value property, so the collision is loud, not silent; GetId still cannot tell legitimate distinct configurations apart. SH-M281: credentials are escaped now; a user name with an empty password is still dropped. Hold — SH-M275 (no else branch), M276 (no LoadFrom(Settings) override), M277 (LoadFrom takes its own Settings type: an overload), M278 (no override, no GetId), M285 (IndexSettings is a collection, which StoreLocator.SameValues does not compare: still silent; Symbio Affiliate uses StoreLocator with ElasticSearchStore), M289 (derived MSSqlSettings drops SqlSettings timeouts). SH-M283 needs the user's decision (copy semantics)
- step 3b — not planned: the verified findings are independent one-place fixes across eight settings classes; no feature link, no open unknowns after SH-M283's decision
- step 5 — fixes in RedisSettings, TimescaleDB/InfluxDB/ElasticSearch/CosmosDB/MongoDB Settings, MSSqlConnector, Configuration Settings (doc); tests Task164* in 8 projects (11); 3 pinned tests updated (Redis id, Mongo id, Mongo user name inverted); all 47 importing suites green after those updates; solution builds 0 errors
- step 6 — reverted the 8 production files: 10/11 failed; fix-dependent = all but LoadFrom_copies_an_unset_value (contract pin, SH-M283 refuted)
- step 7 — respecced settings-configuration-chain; requirements changed: identity formats (Mongo, Cosmos, Elastic, Redis), cache-key field list and the three collision scenarios, LoadFrom is a copy, Redis copies base fields from a non-Redis source, Timescale/Influx/Elastic override LoadFrom, Mongo keeps a user name without a password
- step 8 — handed to /tasks close --unattended; outcome in status:, commit in git log
- step 8 — merge gate, correctness pass 1: 5 findings, all addressed (Elastic MaxTermsCount and Mongo raw hash in ids, Mongo user-name half withdrawn and refuted, Cosmos effective path and client options in the id, PostgreSQL/MySQL connector timeouts); tests added in Cosmos, Mongo, Elastic, PostgreSQL, MySQL; affected suites green
- step 6 (final, after pass 1) — reverted the 10 production files: 13/14 failed; contract pin = LoadFrom_copies_an_unset_value (SH-M283 refuted); all 51 importing suites green
- step 8 — merge gate, correctness pass 2: clean. Gate verdicts: correctness pass (2 passes); standards pass (solution builds 0 errors; no nullable warnings in the change; Recent Updates 9.7 KB after rolling two 2026-12-03/04 entries); intent pass (15 findings verdicted, SH-M283 decided by the user, SH-M281's second half refuted on the review's evidence, spec regenerated, STORY-053 recounted); security pass (raw connection strings enter ids hashed, never verbatim; no credential in any id); comments pass
- follow-up (2026-12-15, found at TASK-172's merge gate, a security nit): the raw connection string enters the Mongo and Redis ids as an HMAC-SHA256 under a key random per process, not an unsalted SHA-256, so a logged id cannot be tested offline against guessed passwords; ids only need to agree within a process. Redis 21/21, MongoDB 604/604
