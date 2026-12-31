---
id: TASK-239
parent: EPIC-014
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P3
assignee: ai
created: 2026-08-17
depends-on: []
blocks: []
related: [TASK-234, TASK-229]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Packages declared that .NET 10 already provides — `NU1510`, the mirror image of TASK-234

## Context

Found while draining [[TASK-234]], and it is that task's **opposite**: TASK-234 is about a project using a
package it never declares; this is a project declaring a package it never needed.

```
error NU1510: PackageReference Microsoft.Extensions.DependencyInjection.Abstractions will not be pruned.
              This package is automatically available and does not need to be referenced explicitly.
```

`NU1510` is a **warning** by default and an **error** under the `-warnaserror` that `verify-conventions`
runs and that TASK-234's build sweep uses — so it is noise in every sweep, and it has already appeared in
three test projects across three different batches:

- `Birko.Data.Sync.RavenDB.Tests`
- `Birko.Security.AspNetCore.Tests`
- `Birko.Communication.WebSocket.Tests`

**Three is what was observed, not what exists.** They were noticed because a batch happened to build them;
nobody has swept for the code.

## Why it is worth more than a tidy-up

**`Birko.Packages.props` carries a `PackageVersion` for that exact package**, attributed to
`Birko.Data.Repositories`:

```
<PackageVersion Include="Microsoft.Extensions.DependencyInjection.Abstractions" Version="10.*" />
```

So the question is not only "which test projects over-declare" but **whether a shared project is declaring
something the framework already provides** — in which case TASK-234's ownership rule has been applied to a
package that should not be owned at all, and the entry in `Birko.Packages.props` is dead weight every CPM
consumer carries.

The same question applies to any other `Microsoft.Extensions.*` declaration in the family: several of those
became part of the shared framework in .NET 8–10, so a declaration written against an earlier target may now
be exactly this defect.

## Rescoped 2026-11-04 — part of this was done by later work

Found re-checking EPIC-014's open tasks against the code. **Done:** the `Birko.Data.Repositories` question. [[TASK-462]] (`865f60be`) measured that package as needed and
suppressed `NU1510` there with the reason (`Birko.Data.Repositories.projitems`).
**Remaining, and this is the task now:** the census by `NU1510` across every project was never run, and test projects
still declare packages .NET 10 provides (e.g. `tests/Birko.Communication.WebSocket.Tests`, and the CQRS, Data.Tagging
and MessageQueue test projects).

## Acceptance criteria

- [x] A sweep reports every project emitting `NU1510`, by building with `-warnaserror` and matching the
      **code**, not a hand-listed set of project names — the three above are observations, not a census
- [x] Each redundant `PackageReference` removed, and the project still builds and tests green
- [x] **`Birko.Data.Repositories` answered specifically**: does it still need
      `Microsoft.Extensions.DependencyInjection.Abstractions` on net10, or is its declaration — and the
      `Birko.Packages.props` entry that exists to serve it — the same defect one layer up?
- [x] Any `PackageVersion` left with no declaring projitems is removed from `Birko.Packages.props` in the
      same change, since that file's contract is "one entry per package a shared project declares"
- [x] The framework-wide sweep is `-warnaserror` clean afterwards, so the next batch's failures are its own

## Out of scope

- TASK-234's under-declared packages. Same file, opposite direction, and the two should not be tangled: one
  is measured against `using` statements, this one against what the SDK ships.

## Outcome (2026-12-31)

**Census by the code, not by names.** `dotnet restore Birko.Framework.slnx --force` covers all 183 test projects, each
confirmed to be in the solution. On its own it reported `NU1510` for **one** project. That number was blind:
`Birko.Data.Repositories.projitems` sets `NoWarn NU1510` (TASK-462), and the setting reaches every project that imports
it, hiding that project's *own* redundant packages too.

Re-run with the suppression overridden (`-p:NoWarn=`), it reports **23 warnings in 15 projects**. Each was sorted by where
the reference is declared:

- **9 declared in a test project's own `.csproj`, all removed.** `DependencyInjection` from Data.Composition, Data.SQL,
  Data.SQL.Caching, Data.SQL.ViewModel, Data.Sync.Tenant, Data.Tenant and EventBus.Tenant tests;
  `DependencyInjection.Abstractions` from Communication.WebSocket tests; `Logging.Abstractions` from Security.Grants
  tests. Each of the nine builds and tests green with `-warnaserror:NU1510`: 107, 37, 43, 1291, 28, 43, 126, 28 and 199,
  all passed.
- **14 inherited from a shared project, kept.** `DependencyInjection.Abstractions` comes from `Birko.Data.Repositories`,
  measured load-bearing for consumers that don't use ASP.NET Core and suppressed with that reason by TASK-462. This
  answers the `Birko.Data.Repositories` criterion: it still needs the package, so its `Birko.Packages.props` entry stays.
  `Caching.Memory` (from `Birko.Messaging.Razor`) and `Logging` (from `Birko.Logging.File`) fire only in the
  `Birko.Framework.csproj` aggregator. The aggregator references ASP.NET Core, which ships both packages; a plain net10.0
  library or console consumer of those projitems does not get them, so the declarations are needed.

**`Birko.Packages.props`:** every `PackageVersion` still has a declaring projitems; nothing to remove.

**After.**
- The default restore reports **0** `NU1510`, so the framework-wide `-warnaserror` sweep is clean for this code.
- The unsuppressed restore reports exactly the 14 inherited, load-bearing lines.

**Not done here:** the TASK-462 suppression still hides a consumer's own `NU1510`. That trade-off is recorded there; this
census shows how to see past it (`-p:NoWarn=`).

**Human test plan:** N/A — build hygiene, covered by the builds and suites above.

## Human test plan

N/A — restore and build are mechanical.

## Implementation plan

_Populated by `/tasks plan TASK-239` — leave empty until then._
