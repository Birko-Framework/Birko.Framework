---
id: TASK-1193
parent: null
status: done
priority: P2
assignee: ai
created: 2027-01-02
depends-on: []
blocks: []
related: [TASK-1049]
findings: [FIELD-1193]
pr: null
github-issue: null
jira-key: null
---

# GitMergeTool's delete_branch refuses a branch the merge just landed, when another branch is checked out

## Context

Reported by the DraCode session (2027-01-02), from reading; reproduced here. `GitMergeTool` with `delete_branch` calls
`DeleteBranchAsync` without force, so `git branch -d`, which judges "fully merged" against the checked-out branch, not
the merge target. `GitService.MergeAsync` checks the target out, merges, and checks the caller's branch back out. With
any branch other than the target checked out, the branch is not merged into that one, and git refuses.

Reproduced with `other` checked out, merging `feature/probe` into `main` with `delete_branch`:
- the merge landed (`main` contains the feature);
- the tool answered `Error: git branch -d feature/probe failed (1): error: the branch 'feature/probe' is not fully merged`;
- the branch was kept, and `afterMerge` never ran.

Its one consumer is DraCode's `SentinelAgent`.

## Acceptance criteria

- [x] The delete is judged against the merge target; nothing unmerged is ever forced
- [x] A delete that still fails is reported beside the merge, which stands, and `afterMerge` still runs
- [x] Tests, red with each half reverted

## Outcome (2027-01-02)

**The fix.** `GitMergeTool` deletes through a new `DeleteMergedBranchAsync`, which judges the branch against the merge
target. If `GitService.GetUnmergedBranchesAsync(target)` still lists it, the branch is kept and the reply says so;
otherwise it is force-deleted, which is safe because the target contains it. A delete git still refuses (the branch is
checked out in another worktree) is reported as "The branch … was not deleted: …" beside "Merged …", which stands, and
`afterMerge` still runs. The reply now names the deletion ("Deleted …").

**Judgement call.** The stricter alternative, keeping the plain `-d` and checking the target out again to delete, was
rejected. It would move the caller's checkout a second time for something the service's own "merged into" check
already answers.

**Proof.** Two tests in `Task1049BranchReviewTests`:
- `Delete_branch_works_while_another_branch_is_checked_out` (the reported case): merged, deleted, hook run, and `other`
  still checked out.
- `A_branch_that_cannot_be_deleted_is_reported_and_the_merge_and_hook_stand`.

Restoring the plain `-d` fails the first. Removing the catch fails the second, because the base tool's error path
answers "Error:" for the landed merge.

**Regression:** `Birko.VersionControl.Git.Tests` 52 of 52. The project is excluded from the spec map, so no spec applies.
Documented in the project `CLAUDE.md` and Recent Updates. DraCode's `SentinelAgent`, the one consumer, gets a truthful
reply. Committed on the user's explicit approval, after auto mode twice held the self-recorded close.

## Human test plan

N/A — headless, covered by tests against temporary repositories.

Convention gate: clean; full /verify-conventions run (rulebook rung 1, rules 9 and 22 applied) and verify-birko-conventions checks 1-10 (generic + verify-birko-conventions)
