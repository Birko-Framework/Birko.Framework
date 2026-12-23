---
id: TASK-1035
parent: STORY-061
feature: FEATURE-026
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P1
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# The string form of `CanAccess` compares the user's Guid, so a non-Guid subject never owns anything

## Context

Reported by DraCode (session dracode-9f, approved by its user; the Birko user agreed to take it 2026-12-01), found while
adopting [[TASK-541]] in DraCode TASK-139.

`CurrentUserOwnerAccessExtensions.CanAccess(this ICurrentUser, string? owner, …)` compares
`user.UserGuid?.ToString("D")`, and its doc says that matches DraCode's `ApiOwnership`. It does not: DraCode compares
the raw subject (the user-id claim, `ClaimTypes.NameIdentifier` by default, the token's `sub`), because `UserGuid` is
null for a subject that is not a Guid. DraCode's owners are such subjects: `github:4242` (GitHub sign-in),
`service:<name>` (API keys, client_credentials), or a Guid. As shipped, every GitHub user and API key would be
answered 404 on their own resources.

Callers of the string overload: none in the framework or in Symbio (measured 2026-12-01); DraCode is about to adopt it.

## Acceptance criteria

> Criteria 1, 2 and 4 changed 2026-12-01 after the close-gate review (see Outcome): the first draft normalised a Guid
> subject to "D" and had the interface default read `NameIdentifier`. Both could refuse an owner stored raw, or read a
> claim a custom implementation does not map.

- [x] `ICurrentUser.Subject` (`string?`): the user-id claim's raw value, unchanged, when non-empty, else
      `UserGuid?.ToString("D")`, else null. `ClaimsCurrentUser` and `ResolvedPermissionsCurrentUser` read the configured
      `ClaimMappingOptions.UserIdClaim`, the claim `UserGuid` parses; the interface default is `UserGuid?.ToString("D")`
      only, so other implementations keep compiling and no claim is guessed
- [x] `CanAccess(this ICurrentUser, string? owner, string? viewAllPermission = null)`: sees-everything passes, or the
      owner equals `user.Subject` or `UserGuid?.ToString("D")`, ordinally; a null or empty caller or owner never
      matches. The Guid overload is unchanged, and documented as owning nothing for a non-Guid subject
- [x] The doc comments no longer claim a match with DraCode that does not hold
- [x] Tests, red first: `github:4242` matches `github:4242` and not `github:4243` or `GITHUB:4242`; `service:ci`
      matches; a Guid subject matches as written and in "D" form (upper case and N form too); no claim but a `UserGuid`
      falls back to it, and the default guesses no claim; an empty subject never matches an empty owner; `*` and a
      named view-all permission pass; both claims users read `UserIdClaim = "sub"` and ignore a different
      `NameIdentifier`; a null user throws `ArgumentNullException`
- [x] `CLAUDE.md` § Recent Updates and the project's CLAUDE.md describe it

## Out of scope

- The Guid overload and `OwnerAccess` itself, which are right.

## Human test plan

N/A — fully covered by automated tests; DraCode's adoption is DraCode's own test.

## Implementation plan

1. Tests first in `tests/Birko.Security.AspNetCore.Tests/User/CurrentUserOwnerAccessTests.cs` (the fake user gains
   claims) and a `ClaimsCurrentUser` case.
2. `ICurrentUser.Subject` with the default body; overrides in the two implementations via one shared helper.
3. `CanAccess(string)` over `Subject`; docs.

## Outcome (2026-12-01)

- `ICurrentUser.Subject`, with a default interface body; `CurrentUserSubject.From` is the claims users' one producer;
  the string `CanAccess` matches `Subject` or `UserGuid` "D". Both read one claim, so it matches no one else. Both
  overloads throw `ArgumentNullException` for a null user (that was a `NullReferenceException` before).
- Red first: against a stub that kept the old value, 4 tests failed (GitHub, service, both claims users). After the
  review rework: dropping the `Subject` comparison turns 5 red, and dropping the claims users' override turns 4 red.
  Both breaks were restored byte for byte.
- `Birko.Security.AspNetCore.Tests` 199/199, `Birko.Security.Grants.Tests` 187/187 (the other importer), Symbio.Birko
  builds. No caller of the string overload in the framework or Symbio; no other `ICurrentUser` implementation in the
  framework or the consumers.
- Close-gate review (code-review, medium), 6 findings, all acted on:
  - The interface default read `NameIdentifier`, a second producer of the claim choice that could disagree with a custom
    implementation's `UserGuid`. It is now `UserGuid` only.
  - Any Guid-parsable subject was rewritten to "D", so a raw-stored 32-hex or upper-case owner failed. `Subject` is now
    raw, and the "D" form matches through `UserGuid`.
  - The Guid overload owns nothing for a non-Guid subject: documented.
  - The test gaps: both claims present, and the N form.
  - The pre-existing null user: `ArgumentNullException`.
- Recent Updates was over budget, so TASK-1013's entry rolled into CHANGELOG.md.
