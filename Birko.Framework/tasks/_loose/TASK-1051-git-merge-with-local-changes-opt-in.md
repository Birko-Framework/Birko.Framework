---
id: TASK-1051
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-534, TASK-1049]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.VersionControl.Git: an opt-in to merge with uncommitted local changes, judged by git

## Context

Asked for by DraCode (its TASK-132 adoption). The user chose "build it now" (2026-12-02). In KoboldLair the repository
is the project folder, which always holds KoboldLair's own changing tracked files (`specification.features.json`,
task files). `GitService.MergeAsync` refused any dirty working tree, so nearly every merge from the Git tab or Dragon
was refused. DraCode's own merge had left the call to git, which refuses only when a local change would be
overwritten.

## Acceptance criteria

- [x] An opt-in, off by default, so the strict refusal stays for everyone else: `GitServiceOptions.MergeWithLocalChanges`,
      honoured by `MergeAsync` and so by `GitMergeTool`.
- [x] With it, a merge proceeds and unrelated local changes stay. When git refuses (a local change the merge or the
      checkout of the target would overwrite), nothing changes and the caller gets git's message.
- [x] The read-only merge check is unchanged.
- [x] DraCode told.

## Human test plan

N/A — covered by tests against real repositories, DraCode's repro included.

## Outcome (2026-12-02)

- `MergeAsync` skips its dirty-tree refusal under the option. Git then refuses the checkout or the merge before changing
  anything, and that arrives as `GitCommandException` with git's message ("…would be overwritten by merge").
- A failed merge is now aborted only when one is in progress (`MERGE_HEAD`). When git refused up front there is none, and
  `git merge --abort` with local changes present cannot always restore them.
- Found while testing: with `core.autocrlf=true` (this machine), a bare `git merge` that refuses rewrites the refused
  file's line endings. The text is kept and `git status` shows the same modification. That is git's behaviour, which
  DraCode's old merge had too; the tests compare without CR.
- Tests: `Task1051MergeWithLocalChangesTests`, 5:
  - the strict default still refuses;
  - DraCode's repro merges and the unrelated change stays modified and unstaged;
  - an overlapping change is refused with HEAD unchanged and no merge in progress;
  - a checkout of the target that would overwrite is refused on the original branch;
  - the merge tool over a lenient service.
  Suite 43/43.
- No spec: Birko.VersionControl.Git is in the map's no-area list.
