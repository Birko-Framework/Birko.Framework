---
id: TASK-1039
parent: EPIC-014
feature: FEATURE-014
# status: todo | in-progress | verify | done | cancelled
status: done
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

- [x] Neither tool reads, lists or descends into anything that `IsPathSafe` (with the tool's workspace and allowed roots)
      refuses: each enumerated file is checked before it is read or listed, and a directory link whose target is outside
      is not descended into (skip reparse points in the enumeration and check each linked directory explicitly, or
      check every yielded path)
- [x] Tests, red first, on the link kinds each platform has (junctions on Windows; symlinks on Linux, run in the SDK
      container locally as TASK-1038 did): a file symlink and a directory link pointing outside are neither returned nor
      read by either tool; a link pointing inside still is
- [x] The other file tools (`read_file`, `write_file`, `edit_file`, `append_to_file`) are checked for the same pattern and
      named in the outcome
- [x] `CLAUDE.md` § Recent Updates names the change; DraCode told

## Out of scope

- Time-of-check/time-of-use (TASK-1038's documented limit).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

Drafted 2026-12-01 at pick: one walker both tools use, in place of the recursive enumeration. It goes one folder at a time, judges each file or folder link with `IsPathSafe` (the tool's workspace and allowed roots), skips a refused one, walks a folder link pointing inside, and stops cycles. Tests first, on junctions (Windows) and file and folder symlinks (Linux, SDK container).

## Outcome (2026-12-01)

- `Birko.AI/Tools/SandboxedFiles.cs` (internal), the one producer for `search_code` and `list_files`:
  - It walks the tree itself instead of `RecurseSubdirectories`.
  - A file or folder that is a link is judged by `PathHelper.IsPathSafe` and skipped when refused. Anything else sits
    inside a folder already judged.
  - A folder link pointing inside is walked, under the path it was reached by.
  - Only cycles are cut: a link whose target contains a folder on the way there.
  - Unchanged: `IgnoreInaccessible`, the default hidden and system skip, and cancellation.
- Found in my own review before closing: the first version remembered every resolved folder. That hid a real folder
  behind a link that sorted before it (`alias -> elsewhere` made `elsewhere/` vanish from the listing). Now only cycles
  are cut, and a test pins this.
- Tests: `Task1039LinkEnumerationTests` (9).
  - Red first on Windows (junctions): 3 failed against HEAD's tools, all pass with the fix. The file-symlink tests print
    NOT RUN here, because this machine cannot create symlinks without admin.
  - Red first on Linux (`dotnet/sdk:10.0` container, file and folder symlinks): 5 failed against HEAD's tools, all 9
    pass with the fix.
  - Final runs: `Birko.AI.Tests` 84/84 on Windows and on Linux; Agents 86; Orchestration 42.
- The other file tools (`read_file`, `write_file`, `edit_file`, `append_to_file`) were checked for the same pattern and
  do not have it. Each resolves one path through `WorkspacePath.Resolve`, judges that full path with `IsPathSafe`, which
  follows links since TASK-1038, and opens the same string it judged.
- Known limits, as for TASK-1038: time of check vs time of use, and hard links (which cannot be told apart from the
  file).
