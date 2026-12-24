---
id: TASK-1149
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [FIELD-1149]
pr: null
github-issue: null
jira-key: null
---

# The authorization-code grant narrows its scope to what the user holds, as device approval does

## Context

Raised with TASK-1148. `AuthorizationEndpointHandler` narrows the requested scope to the client's allowed scopes (and the
server's supported ones); the signed-in user's consent then covers that scope. Since TASK-1148 a device approval narrows
the scope to the approver's own (`ResolveUserScopes`). Whether `/authorize` should do the same is a design decision.

## Acceptance criteria

- [x] Decide (the user), and record it, whether an authorization code's scope is narrowed to the user's own scopes
- [x] If yes: the same `ResolveUserScopes` option applies to `/authorize`, with tests; if no, the reason recorded

## Outcome (2026-12-24)

**Decided (the user, 2026-12-24, confirmed here after DraCode's user asked for it): yes, as TASK-1148; and refuse while
`ResolveUserScopes` is unset, as device approval does.**

**Fix:** `AuthorizationEndpointHandler.HandleAuthorizeAsync(request, userId, userScopes, ct)` and
`HandleConsentAsync(request, userId, approved, userScopes, ct)`: the new parameter is the user's scopes. The requested
scope (already narrowed to the client's allowed and the server's supported scopes) is narrowed to them before the consent
check, so the scope shown for consent (`RequestedScope`), the consent recorded, the code and its tokens, refresh token
included, never carry a scope the user lacks; a prior consent wider than what the user now holds issues only what they
hold. A user holding none of the requested scopes is refused (`access_denied`). `HandleAuthorizeAsync` requires the
scopes; `HandleConsentAsync` requires them to approve and ignores them on denial. One rule for both routes:
`ScopeUtil.NarrowToHeld`, which device approval now uses too. `GET /authorize` reads `ResolveUserScopes` and answers
500 `server_error` while it is unset.

**Breaking:** both handler methods gained a required parameter, and `/authorize` refuses until `ResolveUserScopes` is
set. The only consumer, DraCode, already sets it (its PR 282); its tests that call `HandleConsentAsync` directly need the
extra argument.

**Pinned:** `Task1149AuthorizeScopeTests` (consent narrows code, tokens and the recorded consent; a wider prior consent;
the scope shown; none held on both steps; null scopes), endpoint tests for the unset option and for narrowing through
`/authorize`. Disabling the narrowing fails 5 of them. OAuth.Server 89, InMemory 31, StoreFactory 327, AspNetCore 22.

## Human test plan

N/A — fully covered by automated tests.
