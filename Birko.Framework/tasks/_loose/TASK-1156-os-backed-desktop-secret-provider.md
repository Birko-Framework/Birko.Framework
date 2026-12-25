---
id: TASK-1156
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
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

## Acceptance criteria

- [ ] A new project (e.g. `Birko.Security.Desktop`) so the OS dependency stays out of `Birko.Security`, registered per
      CLAUDE-maintenance (slnx, workspace, aggregator, docs index, CLAUDE.md, README)
- [ ] Windows: an `ISecretProvider` backed by DPAPI (CurrentUser scope, small values in a per-user store) or Credential
      Manager; every member (`Get`, `GetWithMetadata`, `Set`, `Delete`, `List`) with tests
- [ ] An unsupported platform refuses by name; it never falls back to plaintext
- [ ] Linux (Secret Service / keyring) and macOS (Keychain) recorded as follow-ups or built, decided when picked
- [ ] A documented recipe: FieldCipher's master secret generated once (`RandomNumberGenerator`, at least
      `MinimumMasterSecretBytes`) and kept through the provider

## Human test plan

1. On Windows, store a secret, sign out and back in: it is still readable by the same user.
2. As another Windows user on the same machine, it is not readable.
