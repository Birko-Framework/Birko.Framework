---
id: TASK-1062
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-04
depends-on: []
blocks: []
related: [TASK-234, TASK-1063]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Telemetry: move the ASP.NET Core parts into Birko.Telemetry.AspNetCore — breaking

## Context

Asked for by DraCode (its TASK-124, Birko telemetry in the Aspire dashboard); the user chose "split it" (2026-12-04).
DraCode wants the store wrappers (`WithAsyncBulkInstrumentation`) in its data library, a plain `Microsoft.NET.Sdk` project
also referenced by its CLI, which is to be published as a single file. Birko.Telemetry used ASP.NET Core
(`CorrelationIdMiddleware`, `UseBirkoCorrelationId`), so importing it forced `Microsoft.AspNetCore.App` onto the CLI.

DraCode suggested keeping `BirkoTelemetryOptions` and `AddBirkoTelemetry` in Birko.Telemetry. They moved too: the options
configure only the middleware, and keeping them would have added a `Microsoft.Extensions.Options` package to
Birko.Telemetry, which under central package management needs a version pin in every consumer (Symbio's props has none).

## Acceptance criteria

- [x] New `Birko.Telemetry.AspNetCore` (shproj + projitems): `CorrelationIdMiddleware`, `BirkoTelemetryOptions`,
      `TelemetryServiceExtensions` (`AddBirkoTelemetry`, `UseBirkoCorrelationId`), same `Birko.Telemetry` namespace.
- [x] Birko.Telemetry keeps the conventions, the instrumentation, the wrappers and their extensions, with no package or
      framework dependency. `tests/Birko.Telemetry.Tests` drops its `Microsoft.AspNetCore.App` reference and builds (54
      of 54 pass), so an ASP.NET type added back fails it.
- [x] The middleware and registration tests moved to `tests/Birko.Telemetry.AspNetCore.Tests` (10 of 10).
- [x] Registered in the slnx, the workspace, the spec map (ignored, like Birko.Telemetry); the Sandbox aggregator imports
      it and builds. Docs: both projects' CLAUDE.md / README, docs/telemetry.md, dependencies.md, consumers.md,
      CLAUDE-projects.md, README.md, Recent Updates.
- [x] Affected consumers: only Symbio (Symbio.Api calls both methods; Symbio.Birko must import the new projitems). Told,
      and it adds the import on its side. DraCode does not import Birko.Telemetry yet.

## Human test plan

N/A — a build-time split covered by both test projects building and passing, and by the Sandbox and Symbio builds.

## Outcome (2026-12-04)

Done; signed off by the user.
