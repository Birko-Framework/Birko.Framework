---
id: TASK-183
parent: STORY-054
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-08-09
depends-on: []
blocks: []
# findings: ids this task remediates, from a review/audit/spec-harvest pass (CR-* SEC-* SH-* VC-*)
findings: [SH-L250, SH-L251, SH-L252, SH-L253, SH-L254, SH-L255, SH-L256, SH-L257, SH-L258, SH-L259, SH-L260, SH-L261, SH-L262, SH-L263, SH-L264, SH-L265, SH-L266, SH-L267]
pr: null
github-issue: null
jira-key: null
---

# Triage the 18 low spec-harvest findings in `settings-configuration-chain`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **18** findings
that fall in the `settings-configuration-chain` area.

**Findings:** `SH-L250`–`SH-L267` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: settings-configuration-chain`, lines 4546–4655.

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

- [x] All 18 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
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
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 369 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-164]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 18 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 17 fixed (SH-L250 and L267
narrower), 1 already fixed (SH-L259, TASK-724). Measured first: `tcp:h,0` and `Port=0` from a configuration-bound
instance (L255), `User ID=;Password=;` (L264), `Default Timeout=30` with no data source for a Name-only SQLite settings
(L265), and `:6379` for an empty Redis host (L263).

**Behaviour that now refuses.** Each is a quiet wrong answer turned into a named error:
- **SH-L250:** the SQL connector cache refuses a same-id hit whose settings differ in a value, such as a password, a
  timeout or a TLS option, as `StoreLocator` already did (SH-M305). A second store used to run on the first one's
  settings.
- **SH-L265:** a SQLite settings with no Name refuses to compose. It opened a temporary database.
- **SH-L256:** `LoadFrom` from a foreign `ISettings` refuses.
- **SH-L267:** a negative Redis database index refuses.

**Honoured.**
- **SH-L251:** `CommandTimeout` on SQL Server and MySQL.
- **SH-L252:** `UseBinaryImport = false` on PostgreSQL (INSERT instead of COPY, tested live).
- **SH-L253, L254:** TLS on the Timescale constructor; port and TLS on the Mongo constructor.
- **SH-L255:** default ports on the parameterless SQL constructors.
- **SH-L264:** empty credentials left out of the connection string.

**Defaults.** `Location`, `Name`, `UserName`, InfluxDB `Token` / `Organization` and ElasticSearch index settings are
empty rather than `null!` (SH-L257, L258, L260, L261). The two readers that relied on null now test for blank: the SMTP
host check and Vault's default address. Redis treats a blank host as localhost (L263), and its `GetConnectionString`
is virtual (L262). The SqlSettings message names `MSSqlSettings` (L266).

**Proof.** `Task183*` tests in 12 suites (Configuration, MSSql, MySQL, PostgreSQL, TimescaleDB, MongoDB, InfluxDB,
ElasticSearch, Redis, SQLite, Vault, Messaging). Each fix broken in turn fails its own test: L250 (2 tests), L251 SQL Server and MySQL, L252 (2 live tests, PostgreSQL in Docker), L253, L254, L255 on all four providers, L256 (2), L257 (2), L258, L260, L261, L262, L263, L264 on all three providers, L265 twice (the relative file and the refusal), L266, L267, and the SMTP and Vault blank checks. Two tests that passed when their fix was broken were tightened and re-proved: L266's used FluentAssertions' case-insensitive WithMessage, and Vault's default constructor already sets the address. SH-L259 needed no change.
Full regression: 176 of 183 projects green on the first run. Five failed and were fixed. The connector check now compares against the settings a connector was CREATED from, because Timescale converts a RemoteSettings. AzureBlob's TenantId / ClientId read empty as unset. Three tests that pinned the old behaviour were inverted (rule 56): LoadFrom from a foreign source, an unset Location reading null, and the SQLite connector cache sharing a connector across differing values, which TASK-270 had recorded as a limitation, not a decision. The Avalonia datetime screenshot is the known TASK-1170; ForeignAttributes has no tests. Re-run after the fix: 37 SQL-importing suites green, and the live PostgreSQL suite 3016 of 3016. No consumer under C:\Source uses a pattern that now refuses.

Respecced `settings-configuration-chain`: two requirement titles rewritten, because they asserted the old behaviour
(LoadFrom ignores foreign sources; the SQLite path is null when either part is missing). Also the connector-cache
refusal, connection-string keys, default ports, UseBinaryImport and the Redis host and index. STORY-054: 287 of 391
closed.

**Follow-up after CI (2026-12-30).** Live CI on `339753ad` failed one Elasticsearch test (`Task851PerIndexTermsLimitTests`).
SH-L260's empty `IndexSettings.Name` default passed through `ElasticSearchStoreHelper.ResolveIndexName`'s `?? StorageName`,
so an unnamed index setting named its index with the empty string. An empty name now falls back as null did. A unit test was
added; it fails with the fix removed. The live Elasticsearch suite passes 869 of 869 against a local container. Symbio
reported 5 of 6,019 tests failing on `339753ad`, all from one test class that opened one SQLite file as both
`PasswordSettings` and `SqLiteSettings`. That is the SH-L250 refusal working as intended, and Symbio fixed its test.

**Human test plan:** N/A — a library with no UI, fully covered by automated tests (the COPY path against a live
PostgreSQL in Docker).

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-183` — leave empty until then._
