---
id: TASK-1106
parent: STORY-060
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-19
depends-on: []
blocks: []
related: [TASK-1101, TASK-1038, TASK-1067]
spawned-from: TASK-1101
pr: null
github-issue: null
jira-key: null
---

# PathHelper's workspace check ignores letter case, also on a case-sensitive file system

## Context

Found by TASK-1101's sixth review (2026-12-19). `PathHelper.IsPathSafe` and `IsUnderDirectory` (Birko.Helpers) compare
paths with `OrdinalIgnoreCase` everywhere. On Linux (case-sensitive), `/home/u/WS` is a different directory from the
workspace `/home/u/ws`, yet it passes as inside it, and `WorkspacePath.Resolve` reads a leading-'/' path through the same
comparison. So `read_file`, `write_file`, `edit_file`, `append_to_file`, `list_files` and `search_code` can reach a
sibling directory whose name differs from the workspace (or an allowed path) only in letter case. DraCode's Kobolds run
on Linux.

TASK-1101 closed it for `delete_file` and `move_file` only, with a case-exact check on Linux in
`WorkspacePath.RefuseDestructive`; this task is the shared helper's fix, which reaches every tool and every other caller
of `IsPathSafe`.

## Acceptance criteria

- [ ] `IsPathSafe` / `IsUnderDirectory` compare with the file system's case rule (exact on Linux; decide macOS, which is
      usually case-insensitive, and Windows, which is), measured, not assumed
- [ ] Every caller found and checked (the AI file tools, `WorkspacePath.Resolve`, anything else in the framework)
- [ ] Tests: a sibling spelled with other letter case is outside on Linux, the same spelling inside; Windows unchanged
- [ ] TASK-1101's Linux-only check in `RefuseDestructive` removed or kept on purpose, said here

## Human test plan

N/A — fully covered by automated tests.
