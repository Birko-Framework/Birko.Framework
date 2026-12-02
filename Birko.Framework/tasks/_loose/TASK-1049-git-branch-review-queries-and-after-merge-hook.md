---
id: TASK-1049
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-534]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.VersionControl.Git: branch review queries and an after-merge hook, for DraCode

## Context

Asked for by DraCode (its TASK-132, which adopts Birko.VersionControl.Git from TASK-534 and deletes its own
`GitService`). The user chose "Birko first" there and "file and build it next" here (2026-12-02). DraCode's Git tab
builds on two queries, and its `GitMergeTool` records a merge in the project's changelog through an `onMerged` hook.

## Acceptance criteria

- [x] `ListBranchesAsync(path, baseBranch)`: each local branch but the base, with ahead / behind and its last commit
      (sha, subject, date). DraCode's merge check and feature names stay in DraCode.
- [x] `GetBranchFilesAsync(path, branch, baseBranch, caps)`: per file against the merge base, renames detected:
      - path, old path, status, added / deleted lines, binary, and the file's patch;
      - a per-file and a total patch cap, with a `Truncated` flag per file and on the whole;
      - null for an unknown branch, so a name never reaches git as an option.
- [x] `GitMergeTool`'s optional after-merge hook: called only after a successful merge, its note appended, a throwing
      hook reported in the reply rather than thrown.
- [x] DraCode told.

## Out of scope

- DraCode's merge check per branch and its feature-name parsing (its policy).

## Human test plan

N/A — fully covered by automated tests against real temporary repositories.

## Outcome (2026-12-02)

- `GitService.ListBranchesAsync`:
  - `for-each-ref` sorted newest first, fields separated by U+001F (a subject may hold any character).
  - One `rev-list --left-right --count base...branch` per branch.
  - Empty outside a repository.
- `GitService.GetBranchFilesAsync`:
  - `--name-status -z -M` and `--numstat -z -M`, so any character in a path is safe.
  - The unified diff is split per file and matched by position, since one diff lists its files in the same order in
    every format. This improves on DraCode's header regex, which a path containing " b/" would have broken.
  - Caps default to DraCode's 20 000 / 200 000. A file whose patch is left out keeps its line counts.
- Models: `GitBranchSummary`, `GitFileChangeStatus`, `GitBranchFileChange`, `GitBranchFiles`, and `GitMerged` (the
  hook's context: project, branch, target, merge commit, repository path).
- `GitMergeTool(git, resolveProjectPath, afterMerge)`. The hook is skipped on a conflict. A throwing hook gives "The
  after-merge step failed: …" after the merge line; the caller's own cancellation still propagates.
- Tests: `Task1049BranchReviewTests`, 9, real repositories:
  - branches with ahead / behind, a subject containing '|', newest first, another base, outside a repository;
  - every change kind (added, modified, deleted, renamed, binary, a path with a space);
  - both caps;
  - an unknown and an option-like name;
  - the hook called, skipped on a conflict, throwing, or returning null.
- Suite 38/38.
- No spec: Birko.VersionControl.Git is in the map's no-area list (its contract lives in its tests).
