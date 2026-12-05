---
id: TASK-1067
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-05
depends-on: []
blocks: []
related: [TASK-173]
findings: []
pr: null
github-issue: null
jira-key: null
---

# On Linux the file tools re-root every absolute path into the workspace

## Context

Requested by DraCode (TASK-008, its KoboldLair Docker images run on Linux); the user chose to build it, 2026-12-05.

`WorkspacePath.Resolve` (TASK-173, SH-L171) read every path with a single leading `/` as workspace-relative, the useful
convention on Windows (`/src/a.ts`), where a real absolute path starts with a drive. On Linux every absolute path starts
with `/`, so:

- an absolute path into the workspace (`/data/projects/shop/workspace/src/a.ts`) was nested inside it;
- an allowed external path (`AgentOptions.AllowedExternalPaths`) could never be reached;
- an absolute path outside both read a missing workspace file ("Could not find a part of the path") instead of
  `IsPathSafe`'s "Access denied". Safe, but misleading.

Seen in DraCode's `AdHocSandboxTests.An_ad_hoc_run_cannot_reach_an_absolute_path_outside_its_worktree` (passes on
Windows, fails on ubuntu). `list_files` had its own copy of the rule; `search_code` used `Path.Combine`, which made
`/src` absolute and denied it on any OS.

## Decision (the user's, 2026-12-05)

DraCode proposed "absolute when inside the workspace or an allowed path, else workspace-relative", and also expected
`/etc/passwd` to be refused; on Linux the two cannot both hold. The user chose "relative if it exists": a single-`/`
path reads, in order,

1. absolute when that lands in the workspace or an allowed external path;
2. workspace-relative when its first segment exists in the workspace (`/src/a.ts`);
3. absolute when its first segment exists at the file-system root (`/etc/passwd`, refused by `IsPathSafe`);
4. otherwise workspace-relative, so a model can still create `/newdir/a.ts`.

A name in both the workspace and the root reads as the workspace's. On Windows, rule 3 now also applies
(`/Windows/x` is refused rather than "not found").

## Acceptance criteria

- [x] `WorkspacePath.Resolve` takes the allowed external paths and implements the rule; all six file tools use it
      (`list_files` and `search_code` moved onto it).
- [x] Tests on this machine's real absolute paths written with a leading `/` (`Task1067WorkspacePathTests`, 6): into the
      workspace, into an allowed path, outside both (Access denied), `/src/a.ts`, a new `/newdir`, list and search.
      4 of 6 red on the old code (the two convention tests pass on both).
- [x] Green on Linux: CI's ubuntu job (the case DraCode hit). build-and-test run 47555635843 on 0a404382,
      ubuntu-latest: Birko.AI.Tests 90 of 90, every suite green (2026-12-05).
- [x] DraCode's `AdHocSandboxTests` passes on Linux: DraCode's full suite 1053 of 1053 on ubuntu, .NET 10, in the
      koboldlair-server image, with 4e8f6465 in the working tree (DraCode, 2026-12-05); that test and the absolute-path
      cases failed before it.

## Human test plan

In DraCode's Linux Docker image: ask an agent to read a file by its absolute path inside the project, to read `/src/...`
relative, and to read `/etc/passwd`. The first two return the file; the third answers "Access denied".

## Done (2026-12-05)

Signed off by the user. Spec `llm-provider-and-agents` regenerated for the new rule (scoped; evidence pass not re-run).
