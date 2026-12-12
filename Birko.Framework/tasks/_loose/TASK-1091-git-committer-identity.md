---
id: TASK-1091
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P1
assignee: agent
created: 2026-12-12
depends-on: []
blocks: []
related: [TASK-1049, TASK-1051]
findings: [FIELD-1091]
pr: null
github-issue: null
jira-key: null
---

# GitService commits fail for a user with no git identity: give it a committer

## Context

DraCode's request (its TASK-270, P1, 2026-12-12): `GitService.CommitAsync` passed only `--author`, and git takes the
committer from `user.name` / `user.email` config. DraCode's server image runs as a user with no git config, so every
commit failed with "Committer identity unknown" (exit 128), seen live in a Linux container. `InitAsync` writes the
author as the repository's identity, so only repositories GitService did not create were hit. `MergeAsync`'s `--no-ff`
merge makes a commit too, and there git also needs an author.

## Decisions (the user's, 2026-12-12)

- The identity applies **always** when configured, over the machine's and the repository's config (not only when git
  has none).
- With no committer set, it **falls back to the author** options.

## Acceptance criteria

- [x] `GitServiceOptions.CommitterName` / `CommitterEmail`; every commit and merge commit is made as them, else as
      `AuthorName` / `AuthorEmail` (each only as a pair); neither set, git's own config decides as before.
- [x] A per-call author passed to `CommitAsync` stays that commit's author.
- [x] Works with no git identity anywhere (Linux, a fresh user).
- [x] Tests fail on the old code.

## Human test plan

N/A — covered by automated tests, including a run on Linux with no git identity.

## Done (2026-12-12)

`GitService` passes `-c user.name=… -c user.email=…` (`IdentityArgs`) on `commit` and on the `--no-ff` merge: `-c`
overrides every config level for that one command, so the commit's committer (and, without `--author`, its author) is
that identity whether or not the machine has one. Tests (`Task1091CommitterIdentityTests`, 7): over a repository's own
identity the configured committer commits, the author pair is the fallback, a half committer pair falls back, a
per-call author stays the author, with nothing configured the repository's identity commits as before, a merge commit
is made as the identity (author and committer), and with no identity anywhere a configured identity commits (runs
only where the machine has none). On the old `GitService` 5 of the first 6 fail (the "nothing configured" one passes
both ways). Windows: the suite passes (50; the no-identity test returns early here). Linux container with no git
identity: the suite passes (50), and the no-identity test fails on the old code.
