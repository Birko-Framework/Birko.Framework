---
id: TASK-1038
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P1
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
findings: [FIELD-058]
pr: null
github-issue: null
jira-key: null
---

# `PathHelper.IsPathSafe` does not follow symlinks or junctions, so a link inside the workspace escapes the sandbox

## Context

Reported by DraCode (session dracode-9f, from its TASK-122; DraCode's user asked for it to be filed), 2026-12-01.
Confirmed in code: `Birko.Helpers/Path/PathHelper.cs` `IsPathSafe(path, workingDirectory[, allowedExternalPaths])`
compares `Path.GetFullPath` strings only. A link inside the workspace that points outside it therefore passes: with
`workspace/escape -> C:\Windows`, `workspace/escape/x` reads as safe.

The Birko.AI file tools sandbox an agent with it: `ReadFileTool`, `WriteFileTool`, `EditFileTool`, `AppendToFileTool`,
`ListFilesTool`, `SearchCodeTool`. An agent that can create a link, or that works in a workspace that already contains
one, reads and writes outside the sandbox.

## Acceptance criteria

- [x] Before the under-directory test, each existing path component's link target is resolved
      (`FileSystemInfo.ResolveLinkTarget(returnFinalTarget: true)`); a path that does not exist yet is judged by its
      deepest existing ancestor's resolved path plus the rest. The working directory and every allowed root are
      resolved the same way.
- [x] Tests, red first: a symlinked directory escaping the workspace is refused; a link pointing inside stays allowed;
      a not-yet-existing file under a linked directory is judged by the link's target; on Windows a junction as well as
      a symlink (junctions need no developer mode; a symlink test that cannot create its link reports that, never
      passes vacuously); an allowed external root reached through a link still works
- [x] The Birko.AI tool tests pass; `CLAUDE.md` § Recent Updates names the change

## Out of scope

- Time-of-check/time-of-use: a link created between the check and the open. Recorded as a known limit in the doc.

## Human test plan

N/A — fully covered by automated tests (junction and symlink created by the tests).

## Implementation plan

Drafted 2026-12-01 at pick: a `ResolveLinks(path)` that walks the components, following each existing link (`FileSystemInfo.LinkTarget`, recursively for chains and linked parents, bounded) and applying `..` to the resolved path; `IsPathSafe` compares resolved paths and refuses what cannot be resolved. Tests first, junctions on Windows, symlinks on Linux (a Docker SDK container locally, CI otherwise).

## Outcome (2026-12-01)

- `PathHelper.ResolveLinks(path)` (public): absolute, with every existing symlink or junction replaced by its target
  (recursively, at most 40 hops, so a loop throws `IOException`). A component that does not exist is appended as it
  is, and `..` is applied to the resolved path. `IsPathSafe` (both overloads) compares the resolved path with the
  resolved workspace and allowed roots, refuses one that cannot be resolved, and skips an allowed root that cannot be.
- Tests: `PathHelperLinkTests` (7), on every link kind the platform has: an escaping link refused; an inner link
  allowed; a not-yet-existing file judged by its linked parent; `..` after a link; an allowed root through a link; a
  workspace reached through a link; ordinary paths unchanged.
  - Red first: on Windows with junctions, 4 failed against the old code. On Linux (a `dotnet/sdk:10.0` container, from
    a copy of the tree) with symlinks, the same 4 failed against `HEAD`'s `PathHelper` and all 7 pass with the fix.
    This machine cannot create symlinks without admin, so the Windows run covers junctions and the Linux run covers
    symlinks; a test that cannot create its link says so in its output.
  - The old code also refused a workspace reached through a link (a false refusal); fixed with it.
  - `Birko.Helpers.Tests` 134/134; Birko.AI 75, Agents 86, Providers 268, Resilience.Data 24.
- Known limit, documented on the method: time of check vs time of use.
- **Close-gate review (code-review, medium), 7 findings:**
  - **Fixed, a bypass:** on Windows, `..` after an inner link. Windows applies `..` to the text before following
    links, so `ws\L\..\..\outside` opens `<root>\outside`, while the first version followed the link first and judged
    it inside. `ResolveLinks` now applies `..` as each OS does: by text first on Windows, against the link's target on
    Linux. Red first on Windows. The two `..` tests assert what each OS opens.
  - **Fixed:** a not-fully-qualified link target (`\dir`, `D:dir`, relative) resolves against the link's directory,
    not the process drive.
  - **Fixed:** direct `ResolveLinks` tests (a loop, a dangling link, a relative target, the inner-link climb) and the
    `mklink` helper reading stderr before waiting.
  - **Already done:** the docs.
  - **Noted, not changed:** an 8.3 short name against a long one can refuse a path that is inside. That is a false
    refusal, the safe direction, and CI is Linux.
  - **Filed:** `search_code` and `list_files` read and list what they enumerate through links, as [[TASK-1039]] (P1,
    CR-H148).
- Final runs: `Birko.Helpers.Tests` 138/138 on Windows (junctions) and 137/137 on Linux (symlinks, `dotnet/sdk:10.0`
  container).
