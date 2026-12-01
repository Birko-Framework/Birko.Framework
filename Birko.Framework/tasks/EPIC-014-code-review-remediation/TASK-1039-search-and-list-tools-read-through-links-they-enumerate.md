---
id: TASK-1039
parent: EPIC-014
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P1
assignee: agent
created: 2026-12-01
depends-on: [TASK-1038]
blocks: []
findings: [CR-H148]
pr: null
github-issue: null
jira-key: null
---

# `search_code` and `list_files` check only their directory, then read and list what they enumerate through links

## Context

Found by [[TASK-1038]]'s close-gate code review (2026-12-01, its finding 2, pre-existing; filed as CR-H148, continuing
EPIC-014's CR series at high severity: it is the sandbox escape TASK-1038 closed, through two other doors).

`Birko.AI/Tools/SearchCodeTool.cs` and `ListFilesTool.cs` call `PathHelper.IsPathSafe` on the target directory only, then
`Directory.EnumerateFiles(..., RecurseSubdirectories = recursive)`. Every file it yields is read
(`File.ReadAllLines`, search) or listed without a check. So:

- a **file symlink** inside the workspace pointing outside (`ws/passwd -> /etc/passwd`) is refused by `read_file` since
  TASK-1038, but `search_code` still reads it and returns its matching lines;
- a **directory link** (symlink or junction) inside the searched tree is descended into by the recursive enumeration
  (.NET does not skip reparse points by default), so `list_files` and `search_code` walk the link's target.

## Acceptance criteria

- [ ] Neither tool reads, lists or descends into anything that `IsPathSafe` (with the tool's workspace and allowed roots)
      refuses: each enumerated file is checked before it is read or listed, and a directory link whose target is outside
      is not descended into (skip reparse points in the enumeration and check each linked directory explicitly, or
      check every yielded path)
- [ ] Tests, red first, on the link kinds each platform has (junctions on Windows; symlinks on Linux, run in the SDK
      container locally as TASK-1038 did): a file symlink and a directory link pointing outside are neither returned nor
      read by either tool; a link pointing inside still is
- [ ] The other file tools (`read_file`, `write_file`, `edit_file`, `append_to_file`) are checked for the same pattern and
      named in the outcome
- [ ] `CLAUDE.md` § Recent Updates names the change; DraCode told

## Out of scope

- Time-of-check/time-of-use (TASK-1038's documented limit).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-1039` — leave empty until then._
