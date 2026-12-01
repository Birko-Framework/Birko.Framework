---
id: TASK-1038
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] Before the under-directory test, each existing path component's link target is resolved
      (`FileSystemInfo.ResolveLinkTarget(returnFinalTarget: true)`); a path that does not exist yet is judged by its
      deepest existing ancestor's resolved path plus the rest. The working directory and every allowed root are
      resolved the same way.
- [ ] Tests, red first: a symlinked directory escaping the workspace is refused; a link pointing inside stays allowed;
      a not-yet-existing file under a linked directory is judged by the link's target; on Windows a junction as well as
      a symlink (junctions need no developer mode; a symlink test that cannot create its link reports that, never
      passes vacuously); an allowed external root reached through a link still works
- [ ] The Birko.AI tool tests pass; `CLAUDE.md` § Recent Updates names the change

## Out of scope

- Time-of-check/time-of-use: a link created between the check and the open. Recorded as a known limit in the doc.

## Human test plan

N/A — fully covered by automated tests (junction and symlink created by the tests).

## Implementation plan

_Populated by `/tasks plan TASK-1038` — leave empty until then._
