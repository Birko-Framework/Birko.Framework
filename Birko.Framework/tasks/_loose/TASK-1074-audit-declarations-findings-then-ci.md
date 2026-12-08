---
id: TASK-1074
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-08
depends-on: []
blocks: []
related: [TASK-478, TASK-234]
findings: []
pr: null
github-issue: null
jira-key: null
---

# audit-declarations has 4 open findings, so it cannot run in CI yet

## Context

Found by TASK-478 (2026-12-08). The user decided the generated-file check runs on every push, because its answer
depends only on the commit. `audit-declarations` passes the same test (it reads only this repo), but
`dotnet run audit-declarations.cs -- --fail-on-finding` exits 1 today with 4 undeclared (project, package) pairs:

| Package | Project |
|---|---|
| Microsoft.Azure.Cosmos | Birko.Data.EventSourcing.CosmosDB |
| MongoDB.Driver, MongoDB.Bson | Birko.Data.EventSourcing.MongoDB |
| MongoDB.Driver, MongoDB.Bson | Birko.Data.Localization.MongoDB |
| RavenDB.Client | Birko.Data.Localization.RavenDB |

Each project `using`s the package without declaring it or documenting why (the rule from CLAUDE-maintenance.md
§ External dependencies, TASK-234).

## Acceptance criteria

- [x] Each of the 4 pairs is declared or documented per § External dependencies; the audit exits 0.
- [x] `audit-declarations -- --fail-on-finding` runs in `build-and-test.yml` after the build, proved able to fail.
- [x] CLAUDE-maintenance.md's TASK-478 note updated to say it now runs.

## Human test plan

N/A: the audit's exit code and the CI run are the test.

## Done (2026-12-08)

All four are satellites (shape 2 of § External dependencies): each builds on its base store, which declares the package
(`Birko.Data.CosmosDB` → Microsoft.Azure.Cosmos, `Birko.Data.MongoDB` → MongoDB.Driver, `Birko.Data.RavenDB` →
RavenDB.Client), so declaring it again would be NU1504 wherever both are imported. Each `.projitems` now carries the
TASK-234 pairing comment, in the wording the Migrations satellites use. The audit: 0 findings over 183 projects, exit 0;
with one comment removed, exit 1 (measured). `build-and-test.yml` runs `audit-declarations -- --fail-on-finding` after
the build; CLAUDE-maintenance.md's TASK-478 note says so.
