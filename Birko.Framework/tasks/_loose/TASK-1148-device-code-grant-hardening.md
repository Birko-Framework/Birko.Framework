---
id: TASK-1148
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P1
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [FIELD-1148]
pr: null
github-issue: null
jira-key: null
---

# Device-code grant hardening: single-use codes, one decision per code, scope narrowed to the approver

## Context

Reported from DraCode (its TASK-348), read from the code at `a89cf997`. Two hardening points in
`Birko.Security.OAuth.Server`'s RFC 8628 device-code grant:

- A device code should be exchanged for tokens once, and decided (approved or denied) once.
- An approval should not give the device more scope than the approving user holds; the scope was narrowed only to the
  client's allowed scopes and the server's supported ones.

## Acceptance criteria

- [ ] A device code gives tokens once; a later exchange is refused, and of concurrent exchanges exactly one succeeds
- [ ] A decided (approved, denied or redeemed) code cannot be decided again
- [ ] An approval narrows the code's scope, and so its access and refresh tokens, to the scopes the approver holds
- [ ] The ASP.NET Core endpoint gets those scopes from the app through a new option; while it is unset an approval is
      refused (the user's decision), a denial still works
- [ ] Tests for each, the concurrency case on every store backend

## Outcome (2026-12-24)

**Single use and one decision.** `DeviceCodeStatus.Redeemed` (3) is new. Every write the endpoints make to a device code
goes through `IDeviceCodeStore.TryUpdateIfStatusAsync(record, expected, change)`: a conditional update in the factory
store (`UpdateIfAsync`) and the in-memory store, a re-read-and-write default otherwise (documented as not atomic). The
token endpoint claims `Authorized → Redeemed` before issuing; the poll's timestamp is written only over the status it
read, so it no longer overwrites a decision or a redemption made meanwhile (it was a whole-record write).
`ApproveAsync` decides only from `Pending`.

**Scope.** `DeviceAuthorizationHandler.ApproveAsync(userCode, userId, approved, approverScopes, ct)`: the new required
parameter is the approver's scopes; on approval the code's scope is intersected with them (the refresh token carries
the narrowed scope too); an approver holding none of the requested scopes is refused (`access_denied`); approving with
`null` throws `ArgumentNullException`; a denial ignores it. `OAuthServerEndpointOptions.ResolveUserScopes`
(`Func<ClaimsPrincipal, IEnumerable<string>>?`, no default) supplies it to `POST /device/approve`; unset, an approval is
answered 500 `server_error`.

**Breaking:** `ApproveAsync` gained a required parameter, and the endpoint refuses approvals until `ResolveUserScopes`
is set. The only consumer, DraCode, is updating its side.

**Pinned:** `Task1148DeviceCodeTests` (single use, re-decision, redeemed-then-approve, scope narrowing incl. refresh,
none held, null scopes); the shared store contract's `Of_concurrent_polls_of_one_approved_device_code_exactly_one_gets_tokens`
and `Of_concurrent_status_claims_on_one_device_code_exactly_one_succeeds`, plus a second poll in the device flow test;
endpoint tests for the unset option and for narrowing. Reverting the token handler fails 4 of them; disabling the
narrowing fails 3. OAuth.Server 84, InMemory 31, StoreFactory 327 (the device tests also live, required, on PostgreSQL,
MySQL, SQL Server, MongoDB, Elasticsearch and RavenDB: 8 each, all passing), AspNetCore 20.

**Not done here:** the authorization-code grant narrows to the client's scopes and the user's consent alone, the same
question for `/authorize`; filed as TASK-1149.

## Human test plan

N/A — fully covered by automated tests (the DraCode side is tested in its own PR).
