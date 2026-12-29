---
id: TASK-1156
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-25
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# An OS-backed, per-user ISecretProvider for desktop apps (Windows first)

## Context

Asked for by the Latent session (its FEATURE-002 "AI assist"), filed by the user's choice (2026-12-25), built after the
defect queue. Latent keeps several AI service setups, each with an API key; the keys are encrypted with Birko.Security's
`FieldCipher` (TASK-532) in the app's settings file, and the one master secret must be kept by the operating system for
the user's account. `ISecretProvider` has `InMemorySecretProvider`, `AzureKeyVaultSecretProvider` and
`VaultSecretProvider` (HashiCorp); none suits a desktop app. No task or consumer covers it (no `ProtectedData` use under
Consumers); DraCode's `ProviderKeyCipher` was the encryption half, which `FieldCipher` replaced, and where the master is
kept was never solved here. Latent builds a local `ISecretProvider` stand-in meanwhile and swaps by one registration.

**Decided by the user (2026-12-29):** Windows keeps the secrets in Credential Manager (advapi32 via P/Invoke, no new
package). Linux (Secret Service) and macOS (Keychain) are follow-up tasks; until then they refuse by name.

## Acceptance criteria

- [x] A new project (e.g. `Birko.Security.Desktop`) so the OS dependency stays out of `Birko.Security`, registered per
      CLAUDE-maintenance (slnx, workspace, aggregator, docs index, CLAUDE.md, README)
- [x] Windows: an `ISecretProvider` backed by DPAPI (CurrentUser scope, small values in a per-user store) or Credential
      Manager; every member (`Get`, `GetWithMetadata`, `Set`, `Delete`, `List`) with tests
- [x] An unsupported platform refuses by name; it never falls back to plaintext
- [x] Linux (Secret Service / keyring) and macOS (Keychain) recorded as follow-ups or built, decided when picked
- [x] A documented recipe: FieldCipher's master secret generated once (`RandomNumberGenerator`, at least
      `MinimumMasterSecretBytes`) and kept through the provider

## Outcome (2026-12-29)

**Decisions (the user's):** Windows keeps the secrets in Credential Manager. Linux and macOS are follow-ups, filed as
TASK-1161 and TASK-1162; until they are built, `ForCurrentUser` refuses there by name.

**What was built.** A new shared project, `Birko.Security.Desktop`. Registered in the slnx, the workspace, the Sandbox
aggregator, README, CLAUDE-projects, `docs/security.md` and the spec map (`security-and-authorization`).
- `DesktopSecretProvider.ForCurrentUser(appName)`: the current user's store, keys under `"{appName}/"`. Off Windows,
  `PlatformNotSupportedException` naming the platform; never a file or memory fallback.
- `WindowsCredentialSecretProvider` (`ISecretProvider`) over advapi32 `CredRead` / `CredWrite` / `CredDelete` /
  `CredEnumerate`. Generic credentials, persisted per user on this machine. No NuGet package.
- Members answer as `InMemorySecretProvider`: a missing key reads null and deletes as nothing; the list is the keys under
  a path in ordinal order; not hierarchical.
- A value over 2560 bytes of UTF-8 is refused, not truncated. The value's bytes are cleared after each write and read.

**Found while testing, measured: Credential Manager is inconsistent with names differing only in case.** After `Key`
then `key` were written, reading `KEY` returned the old value in 3 of 4 runs. A delete by another spelling sometimes
found nothing, which also left test entries behind. The provider therefore stores every target name lower-cased, so
`Key`, `key` and `KEY` are always one entry. The caller's spelling is kept in the credential's comment and returned by
the list. After the change: 5 of 5 runs pass and nothing is left over.

**Tests.** `tests/Birko.Security.Desktop.Tests`, 6 cases:
- a set, overwrite, metadata, delete round trip (a second delete does nothing);
- the list scoped to the app and path, in ordinal order;
- case-insensitive keys;
- input refusal and the 2560-byte limit (2561 refused and nothing stored, 2560 kept);
- the FieldCipher master-secret recipe;
- off Windows, the refusal by name.

On Windows they use the real Credential Manager under a run-unique prefix and clean up in `IAsyncLifetime`. xUnit 2 does
not call `IAsyncDisposable` on a test class; measured, the first version left entries, which were then removed. On Linux
(CI) the refusal case asserts and the Windows cases return early. Red before: the project did not exist.

**Recipe** (in `docs/security.md`, the project CLAUDE.md and README): `FieldCipher.GenerateMasterSecret()` once, kept
through the provider, opened with `FieldCipher.FromSecretProviderAsync`.

**For Latent:** replace its local stand-in with `DesktopSecretProvider.ForCurrentUser("Latent")` (one registration).
Import `Birko.Security.Desktop.projitems` in its aggregator.

## Human test plan

1. On Windows, store a secret, sign out and back in: it is still readable by the same user.
2. As another Windows user on the same machine, it is not readable.
