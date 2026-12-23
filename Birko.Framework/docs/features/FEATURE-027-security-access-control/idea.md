---
id: FEATURE-027
created: 2026-12-23
owner: ai
# status: idea | review (built, sign-off pending) | done | dropped | superseded
status: done
---

# Security: access control

> Stakeholder-readable. Backfilled on 2026-12-23 from [EPIC-020](../../../tasks/EPIC-020-security-access-control/EPIC.md), whose work was tracked only in `tasks/` (the
> [[roadmap]] DV5 finding). **Nothing here is reconstructed narrative**: the Problem section is the epic's own "Area of
> concern" text, and each decision row is one of its real stories or groups of tasks. See [decisions.md](decisions.md)
> § History log for what this backfill does and does not claim.

**In one sentence:** Apps can now decide what a signed-in person may do with one particular record ("owns this presentation"), invite people who have not signed in yet, keep a separate login on each device, and trust only the proxies they list when reading a visitor's address.

## Problem

How a consumer decides **what an authenticated caller may do**, as distinct from *who* they are. The
framework already authenticates (`Birko.Security.Jwt`, `Birko.Security.AspNetCore`, external logins via
`Birko.Models.Users.UserLogin`), and it authorizes **globally** (roles, permission strings,
`RequirePermission`, the `*` wildcard). It has no answer for **per-resource** authority ("owns this
presentation") or for granting access to someone who has not signed in yet.

Prompted 2026-10-13 by consumers (Reps, the presentation project) that need public reads and gated writes
behind an external login. The decision taken then was **not** to run `Birko.Security.OAuth.Server` as a
central login: it has no OIDC, and the risky part of auth is the login itself, which is the host's job.

Out of scope at the epic level: authentication / identity providers, OIDC in the OAuth server, and
admin UIs (consumer work).

> **Boundary moved 2026-10-28 (decided by the user, in the Presenter session):** OpenID Connect *sign-in* (verifying a
> provider's `id_token`) is now the framework's: `Birko.Communication.OAuth.OpenIdConnect`, [[TASK-778]]. Presenter,
> Reps and Symbio verify an `id_token` with one tested implementation instead of each writing it. Policy stays in the
> apps (who may sign in, user provisioning, cookies and session), and OIDC in the OAuth *server* stays out of scope.

## Prototype

**N/A** — backfilled after the work shipped; nothing was prototyped, and inventing a prototype decision now would
misrepresent the record.
