---
id: TASK-1037
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
related: [TASK-1027]
findings: [FIELD-057]
pr: null
github-issue: null
jira-key: null
---

# The Users and Tagging models' CreatedAt / UpdatedAt are still wall clocks: 11 tables TASK-1027 did not reach

## Context

Reported from the FlowerFur production deploy (godzilla-74, 2026-12-01, relayed by birko-framework-0e). The user decided
2026-12-01 that it is a gap to fix, not intended.

[[TASK-1027]] made `AbstractDatabaseLogModel`'s `CreatedAt` / `UpdatedAt` / `PrevUpdatedAt` `[UtcField]` instants
(`Birko.Data.SQL/Models/AbstractLogModel.cs`). These 11 models derive from the plain `Birko.Data.Models.AbstractLogModel`
(Birko.Data.Core) instead, so their audit columns are still declared `TIMESTAMP` and read back as
`DateTimeKind.Unspecified`. A `ToUniversalTime()` then shifts them by the machine's offset, and `UserSession` and
`UserLogin` are the likely victims. The values stored on FlowerFur production are correct, since that server runs on UTC.

- Birko.Models.Users: `User`, `UserLogin`, `UserProfile`, `UserSession`, `UserTenant`, `UserRole`, `Role`,
  `RolePermission`, `Tenant` (tables Users, UserLogins, UserProfiles, UserSessions, UserTenants, UserRoles, Roles,
  RolePermissions, Tenants)
- Birko.Data.Tagging: `Tag`, `EntityTag` (Tags, EntityTags)

A DDL that converted these tables as well stopped on staging with reverse drift ("declared TIMESTAMP, stored
TIMESTAMPTZ"), so they were left as they were, on staging and production.

**Constraint:** Birko.Models.Users is documented "clean, no SQL attrs", and Birko.Data.Tagging carries no SQL dependency,
so `[UtcField]` cannot simply go on the models. Routes to weigh at planning: a UTC option in the fluent mapping
(`Birko.Models.SQL` `ModelMap`, used by the `Birko.Models.Users.SQL` mappings) plus a registration for Tagging, or a
backend-neutral instant marker the SQL field loader reads.

## Acceptance criteria

- [ ] The 11 models' `CreatedAt` / `UpdatedAt` / `PrevUpdatedAt` are declared as instants on SQL (`TIMESTAMPTZ` on
      PostgreSQL, `DATETIMEOFFSET` on SQL Server) and read back as `DateTimeKind.Utc` on every provider, without SQL
      attributes on Birko.Models.Users or Birko.Data.Tagging
- [ ] A table created before keeps working until it is altered (as TASK-1027: reads correct meanwhile), and
      `PlanRepair` offers the type change for these tables
- [ ] Live tests on all four SQL providers: a fresh table has the instant type; an existing `TIMESTAMP` table reads
      correctly before and after the ALTER
- [ ] Symbio and the FlowerFur deploy are told the exact ALTERs for the 11 tables, as their own ledger row
- [ ] `CLAUDE.md` § Recent Updates names the tables

## Out of scope

- Other plain-`AbstractLogModel` types in consumers: each consumer decides its own models.

## Human test plan

N/A — fully covered by the live SQL tests; the production ALTER is the consumer's deploy step.

## Implementation plan

_Populated by `/tasks plan TASK-1037` — leave empty until then._
