---
id: TASK-1161
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-29
depends-on: [TASK-1156]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Security.Desktop on Linux: the Secret Service (D-Bus, libsecret / secret-tool)

## Context

Follow-up of TASK-1156, filed by the user's decision (2026-12-29: Windows now, Linux and macOS as follow-ups).
`DesktopSecretProvider.ForCurrentUser` refuses on Linux by name today; it must never fall back to a file or to memory.
Build an `ISecretProvider` over the Secret Service (D-Bus, libsecret / secret-tool) for Linux desktops (GNOME Keyring, KWallet through the Secret Service API), answering as `WindowsCredentialSecretProvider` does (a missing key reads
null and deletes as nothing, the list is the keys under a path in ordinal order, the app prefix keeps applications
apart), and have `ForCurrentUser` return it. Native interop; it can only be tested on Linux, not on the Windows
development machine, so it needs a test run there (CI runs on Linux for the Linux one).

## Acceptance criteria

- [ ] An `ISecretProvider` over the Secret Service (D-Bus, libsecret / secret-tool); every member (`Get`, `GetWithMetadata`, `Set`, `Delete`, `List`) with tests on Linux
- [ ] `ForCurrentUser` returns it on Linux; still no plaintext fallback where the store is unavailable (refuse by name)
- [ ] Docs (`docs/security.md`, project CLAUDE.md/README), spec, Recent Updates

## Human test plan

Run the tests on a Linux machine and check the stored entry in the system's own keyring tool.
