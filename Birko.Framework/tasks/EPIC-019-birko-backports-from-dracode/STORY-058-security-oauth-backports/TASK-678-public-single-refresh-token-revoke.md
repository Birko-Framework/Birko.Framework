---
id: TASK-678
parent: STORY-058
feature: FEATURE-026
status: done
priority: P3
assignee: ai
created: 2026-10-19
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# OAuthServer: revoke one refresh token by its plaintext value (logout)

## Context

DraCode TASK-108 moved its GitHub sign-in sessions onto the OAuth server through `IssueForSubjectAsync` ([[TASK-517]]).
Its `/auth/logout` must end one session, but the server offers no public way to: the stored form of a refresh token
comes from the internal `ClientSecretHasher`, and the only public revoke, `IRefreshTokenStore.RevokeFamilyAsync`, signs
the person out on every device. So DraCode's `FederatedSessions.HashRefreshToken` copies the hex SHA-256 format, and a
DraCode test fails if it changes.

RFC 7009 token revocation is the protocol form of this; an endpoint is not needed for DraCode.

Adopted in the consumer by a DraCode follow-up that deletes `FederatedSessions.HashRefreshToken`
(`Consumers/DraCode/DraCode.KoboldLair.Server/Auth/FederatedSessions.cs`).

## Acceptance criteria

- [x] A public call on `TokenEndpointHandler` (or `OAuthServer`) revokes the refresh token a caller presents, given the
      client id, without revoking the rest of its family
- [x] An unknown token, or one belonging to another client, is a no-op (RFC 7009 §2.2: the response does not reveal it)
- [x] Tests: revoke → that token no longer refreshes, a sibling in the same family still does; another client's token
      is untouched

## Out of scope

- An RFC 7009 `/revoke` endpoint in Birko.Security.OAuth.Server.AspNetCore (file separately if a consumer needs it)

## Human test plan

N/A — library behaviour, covered by unit tests.

## Implementation plan

Drafted 2026-12-01 at pick. `TokenEndpointHandler.RevokeRefreshTokenAsync(clientId, refreshToken)`: hash as the
`refresh_token` grant does, find the record, and end that session only when the token is this client's, live and
unexpired; everything else is a no-op. A trusted host call like `IssueForSubjectAsync`. Tests first in
`tests/Birko.Security.OAuth.Server.Tests/RefreshTokenRevokeTests.cs`.

## Outcome (2026-12-01)

- `public Task<bool> RevokeRefreshTokenAsync(string clientId, string refreshToken, CancellationToken ct = default)`:
  - it claims the record through `TryRevokeAsync`, so a racing refresh cannot also win, then **deletes** it;
  - it returns `true` when a live session ended. It returns `false` for an unknown, empty, expired, foreign-client or
    already-revoked token (including one a refresh rotated) and when a racing refresh won;
  - an empty client id throws `ArgumentException`.
- **Decided by the user 2026-12-01, after the close-gate review:** delete on logout. A revoked record would make a stale
  copy of the token, refreshed later by another tab or a timer, read as a replay, and that revokes every session of
  the user (CR-L350). Chosen over a new "logged out" column (a schema change in every OAuth store) and over keeping the
  replay behaviour.
- Tests (`RefreshTokenRevokeTests`, 8):
  - Red against a do-nothing stub: 3 failed. The two no-op tests were proven red by removing the client check and by
    revoking the family on an already-revoked token. The delete was proven by removing it: 3 red, both stale-copy
    cases included.
  - `Birko.Security.OAuth.Server.Tests` passes 76/76. The importers: AspNetCore 13/13, InMemory 26/26, StoreFactory 264/264 live on every backend (BIRKO_REQUIRE_LIVE=1,
    after restarting containers another session had stopped).
- Close-gate review (code-review, medium), 5 findings:
  - The stale-copy family revocation: fixed by the delete.
  - The silent stale-token and racing-refresh no-ops: now reported as `false`. The successor of a rotated token cannot
    be found without lineage, which no store records.
  - The expired token: refused.
  - Rotation off: tested.
- `ClientSecretHasher` stays internal: DraCode no longer needs the hash format.
