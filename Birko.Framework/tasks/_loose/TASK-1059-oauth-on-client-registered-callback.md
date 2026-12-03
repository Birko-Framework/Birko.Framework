---
id: TASK-1059
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-03
depends-on: []
blocks: []
related: [TASK-519, TASK-520]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Security.OAuth.Server.AspNetCore: an OnClientRegistered callback after a client is registered

## Context

Asked for by DraCode (its TASK-110, adopting `MapOAuthServer` from TASK-519 / 520); the user chose "build it now"
(2026-12-03). DraCode's own `/register` records the admin who registered a client as its owner (its ServiceKeyRegistry,
so the key shows in that admin's Settings → API keys). Birko's `HandleRegisterAsync` had no hook after a registration,
so DraCode could not drop its own endpoint.

## Acceptance criteria

- [x] An optional `OAuthServerEndpointOptions.OnClientRegistered(ClientRegistrationResponse, HttpContext, CancellationToken)`,
      awaited after `ClientRegistration.RegisterAsync` succeeds and before the 201 is written. Unset: nothing changes.
- [x] Not called on a refused registration.
- [x] A failure in it is not answered with a 201 for an unrecorded client (how to report it was left to us).
- [x] Tests over TestServer; DraCode told with the commit once it is on main.

## Human test plan

N/A — covered by tests over a real TestServer.

## Outcome (2026-12-03)

- `OnClientRegistered` on `OAuthServerEndpointOptions`; `HandleRegisterAsync` takes the options and awaits it after the
  registration, before `NoStore` and the 201. The callback gets the registration (client id and secret) and the request,
  whose `User` is the caller.
- **When it throws** (our call): the client just registered is deleted again (`IOAuthClientStore.DeleteAsync`, with
  `CancellationToken.None`), and the app's exception propagates, so its own error handling answers and logs it. Its id and
  secret were never sent, so a client the app failed to record must not stay in the store. A failed deletion does not
  replace the app's exception.
- Tests: `Task1059OnClientRegisteredTests`, 5 (the callback sees the client id, secret and caller, and the client is
  already stored; a malformed body and `authorization_code` without a `redirect_uri` do not call it; a throwing callback
  sends no 201 and leaves no client; no callback, unchanged). They do not build without the option. Suite 18 / 18.
- Found writing the test: registration accepts an unknown grant type (201), consistent with extension grants being
  allowed; not a defect, recorded in the test.
- Docs: the project's CLAUDE.md and README.
- Signed off by the user on 2026-12-03.
