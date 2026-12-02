---
id: TASK-1037
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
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

- [x] The 11 models' `CreatedAt` / `UpdatedAt` / `PrevUpdatedAt` are declared as instants on SQL (`TIMESTAMPTZ` on
      PostgreSQL, `DATETIMEOFFSET` on SQL Server) and read back as `DateTimeKind.Utc` on every provider, without SQL
      attributes on Birko.Models.Users or Birko.Data.Tagging
- [x] A table created before keeps working until it is altered (as TASK-1027: reads correct meanwhile), and
      `PlanRepair` offers the type change for these tables
- [x] Live tests on all four SQL providers: a fresh table has the instant type; an existing `TIMESTAMP` table reads
      correctly before and after the ALTER
- [x] Symbio and the FlowerFur deploy are told the exact ALTERs for the 11 tables, as their own ledger row
- [x] `CLAUDE.md` § Recent Updates names the tables

## Out of scope

- Other plain-`AbstractLogModel` types in consumers: each consumer decides its own models.

## Human test plan

N/A — fully covered by the live SQL tests; the production ALTER is the consumer's deploy step.

## Implementation plan

Decided 2026-12-02 at pick (the user): **both routes** — a backend-neutral marker on the models, and a fluent `IsUtc()`
for any `DateTime` a mapping names — and **all domains**, not only the 11 reported tables: the Customers, Inventory,
Pricing and Product models derive from the plain log model too (33 in all). Both routes become a `[UtcField]` in
`DataBase.LoadField`, so `CreateAbstractField` stays the one producer, and TASK-1027's read and repair paths apply.

## Outcome (2026-12-02)

- `UtcTimestampsAttribute` (`[UtcTimestamps]`, Birko.Data.Core; class-level, inherited): a model's `CreatedAt` /
  `UpdatedAt` / `PrevUpdatedAt` are instants.
  - `DataBase.LoadField` appends a `UtcField` for those three properties of a marked model.
  - The marker is matched by full name, so a copy of Birko.Data.Core compiled into another assembly counts.
  - The plain `AbstractLogModel` stays unmarked, so a consumer's own models change only when the consumer marks them.
- Fluent mapping:
  - `FieldBuilder.IsUtc()` sets `FieldDescriptor.IsUtc`.
  - `ModelMapRegistry.ApplyToDatabase` registers it with the new `DataBase.RegisterUtc(type, property, bool)`. False
    removes it; lifetime and inheritance are the same as `RegisterMaxLength`.
  - It refuses (rule 55) a property that is not a `DateTime` or `DateTime?`, or that is not a column.
- Marked, 33 models:
  - Users 9: User, UserLogin, UserProfile, UserSession, UserTenant, UserRole, Role, RolePermission, Tenant.
  - Tagging 2: Tag, EntityTag.
  - Customers 4: Address, BaseCustomer, ContactPerson, CustomerBankAccount.
  - Inventory 7: InventoryDocument, InventoryDocumentLine, StockBalance, StockItem, StockItemVariant, StockMovement,
    StorageLocation.
  - Pricing 7: Currency, CurrencyRate, Discount, PriceGroup, PriceList, PriceListEntry, Tax.
  - Product 4: MeasureUnit, Product, ProductPartnerCode, UnitConversion.
- Left unmarked, to raise with the user:
  - The abstract bases in Birko.Models (`AbstractPercentage`, `AbstractTree`, `ValueData`). Marking them would change
    consumers' own models.
  - `OAuthClientEntity`. Marking it would change DraCode's live OAuth tables.
- Tests, red first:
  - `Task1037UtcTimestampTests` in Birko.Models.SQL.Tests (9): the marker, inheritance, unmarked models unchanged, the
    fluent route, its two refusals, and `RegisterUtc(false)`. 4 failed before the loader change.
  - One test per domain project (Users.SQL 9, Customers.SQL 4, Inventory.SQL 7, Pricing.SQL 7, Product.SQL 4,
    Tagging 2). All 33 failed with the markers removed.
  - `Task1037LogModel*Tests` repeat TASK-1027's checks on a marked plain log model. Live on PostgreSQL (UTC and
    Europe/Bratislava), SQL Server and MySQL, plus SQLite: a new table has the instant type, and an old wall-clock table
    reads as UTC before `PlanRepair`'s ALTER and after it. All pass. They were not run red: the loader's red run above
    is the proof that the marker matters.
- Regression suites: Models.SQL 81, Users.SQL 43, Customers.SQL 28, Inventory.SQL 26, Pricing.SQL 12, Product.SQL 10,
  Tagging 30, Data.SQL 1280, SQLite 3256, Users 9, Patterns 166. Symbio.Birko builds.
- Consumers:
  - Symbio persists its own adapted Customers, Pricing, Inventory and Product entities, so only the 11 Users and
    Tagging tables reach its database.
  - The PostgreSQL type change is the one `PlanRepair` emits, per table and per column (`createdat`, `updatedat`,
    `prevupdatedat`): `ALTER TABLE "<table>" ALTER COLUMN "<col>" TYPE TIMESTAMPTZ USING "<col>" AT TIME ZONE 'UTC'`.
  - Symbio (symbio-d6) and the FlowerFur deploy (godzilla-74) were told, with the statements for the 11 tables.
- **Follow-up, the user's decision (2026-12-02): "mark them so we don't have any other issue there in future".** The four
  classes left unmarked above are marked too:
  - Birko.Models' `AbstractTree`, `AbstractPercentage` and `ValueData`. Every model built on them is now marked:
    Birko.Data.SQL's `AbstractDatabaseTree`, `AbstractDatabasePercentage` and `DatabaseValueData`, and FisData.Stock's
    `Category`, `Repository`, `PriceGroup` and `Tax` view models (FisData is being folded into Symbio).
  - `OAuthClientEntity`, so DraCode's `oauth_clients` on SQL needs the type change.
  - Red first: 5 tests (`Task1037UtcTimestampBaseTests` 4 in Birko.Data.SQL.Tests, `Task1037OAuthClientUtcTests` 1)
    failed with the four markers stashed.
  - Green: Data.SQL 1284, the OAuth store factory 282 offline and 132 live on the SQL providers, Models 38, OAuth.Server
    76. DraCode was told.
- **Deployed (reported by Symbio, 2026-12-02):** the 33 ALTERs on the 11 tables were applied to FlowerFur production
  with image `eshop-46476bb66`, built on framework `f9af94fb`.
