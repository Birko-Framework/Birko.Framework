---
id: TASK-1101
parent: STORY-060
feature: FEATURE-026
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-1100]
spawned-from: TASK-1100
pr: null
github-issue: null
jira-key: null
---

# An agent has no tool to delete or move a file

## Context

Found by TASK-1100's review of Birko.AI's default tools (2026-12-18); filed as its own task by the user's decision (a
feature, not a defect). With no `delete_file` / `move_file`, an agent reaches for OS-specific shell commands through `run_command` (`rm`, `del`, `mv`), which small models get wrong per OS and which the workspace path checks (`PathHelper.IsPathSafe`) do not cover. Unblocks: DraCode's Kobolds' file housekeeping (named in its TASK-300 review).

## Acceptance criteria

- [x] `delete_file` and `move_file` tools under the same workspace and allowed-path checks as `write_file`
- [x] In the default set; tests for a path outside the workspace refused, a missing source, an existing target

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-19)

The user's decision: files and directories. `delete_file` deletes a file, an empty directory, or with `recursive=true` a
tree; `move_file` moves or renames a file or a directory, an existing destination file only with `overwrite=true`, an
existing directory never. Both join the default set (eleven tools) and pass `WorkspacePath.RefuseDestructive`: in the
workspace or an allowed path (`IsPathSafe`, links resolved), never a root, never under or named `.git`; a tree that holds
a `.git` (a nested repository) is not deleted. A directory holding only hidden entries counts as non-empty.

Merge gate (first review): the root and `.git` refusals ran on the path as written, so a link to `.git` or to the root
passed them, and a directory holding the workspace inside an allowed path could be deleted or moved with it. Both
checks now run on the written and the resolved path, and anything that contains a root is refused. A Windows 8.3 alias
(`GIT~1`) was measured already expanded by `Path.GetFullPath`, and is pinned by a test.

Tests: `Task1101To1103FileAndCommandToolsTests` (27 facts for this task, at the end). The tools are new API, so they have no failing-before split.
The merge-gate guards do: with the pre-review `RefuseDestructive`, on Linux, `A_link_to_git_or_to_the_root_is_refused`
and `A_directory_holding_the_workspace_is_refused_inside_an_allowed_path` fail (2 of 24; the link test returns early on a
Windows account that cannot create links). `A_windows_short_name_for_git_is_refused` is a contract pin.

Second review: (1) an NTFS stream suffix (`.git::$INDEX_ALLOCATION/config`) hid `.git`: segments are now compared
without a stream suffix and trailing dots or spaces; (2) on a case-sensitive file system a case-only rename skipped the
existence checks and could replace a different file: it counts only when no entry has the exact destination name; (3) a
link was judged by its target, so a link to a folder outside the workspace could not be deleted: a link is judged where
it sits and deleting it removes only the link; (4) a recursive delete that fails part way now says some contents may be
gone; (5) the walk skipped hidden directories even with `include_ignored`, so `.git` was named "Not walked" with a hint
that did not work on Linux: with no ignore list it now walks hidden directories too (`Task1100DefaultToolsTests` gains
that assertion). Split: undoing (2), (3) and (5) on Linux fails 4 tests (both link tests, the case rename, the
TASK-1100 list test); undoing (1) on Windows fails `An_ntfs_stream_suffix_does_not_hide_git`; (4)'s test pins the new
message.

Third review: a link given with a trailing separator (`vendor/`) is followed by the file system, so it was judged and
deleted as its target; both tools now trim the trailing separator first. Without the trim, on Linux,
`A_link_to_a_folder_outside_the_workspace_can_be_deleted_and_only_the_link_goes` fails (1 of 154).

Fourth review: (1) a link whose target is gone is now deleted and moved by its own kind (Windows refused it, and
move_file called it missing). Measured: on Linux .NET already reports a broken link as existing, so undoing this fix
fails nothing there; the Windows case is unmeasured, because this account cannot create links (the test returns early).
(2) A recursive delete crossed into a mounted file system (a Docker bind mount would lose the host's files): a tree
that is or holds a mount point in `/proc/self/mountinfo` is refused (Linux; on Windows a mount point is a reparse point
the delete does not enter; macOS has no table and is not covered). Measured in a privileged container with a tmpfs
mount (`BIRKO_TASK1101_MOUNT`): with the check disabled `A_tree_holding_a_mount_is_not_deleted` fails (1 of 158).
(3) A blank allowed path is the current directory to `IsPathSafe` but was skipped as a root: roots now come from every
allowed path `IsPathSafe` accepts, resolved as it resolves them; `A_blank_allowed_path_cannot_open_the_current_directory_to_deletion`
failed until then.

Fifth review: (1) a stream suffix also hid a root (`C:\data\ws::$INDEX_ALLOCATION`), so per-check stripping was the
wrong layer: on Windows a segment with ':' or a trailing dot or space is now refused before any comparison
(`Path.GetFullPath` already drops a trailing dot, measured); (2) `.git` was read only below the longest containing root,
so an allowed path inside `.git` hid it: it is now read below every root; (3) a move that cannot rename copies, and
copying a link copies its target: a link whose existing target is outside the allowed paths is not moved. Split: undoing
(1) and (2) on Windows fails `An_ntfs_stream_suffix_does_not_hide_a_root` and `An_allowed_path_inside_git_does_not_open_it`;
undoing (3) on Linux fails `A_link_to_outside_content_is_not_moved_but_a_link_inside_is`. Accepted, not fixed (nit): a
link swapped for a directory between the check and the delete; the check is not a lock, as `IsPathSafe` documents
(TASK-1038).

Sixth review: (1) `IsPathSafe` compares ignoring letter case, so on Linux a sibling spelled with other case
(`/home/u/WS` beside the workspace `/home/u/ws`) passed as inside: the destructive tools now also need the path under a
root with exact case on Linux. Without it, on Linux, `A_sibling_differing_only_in_case_is_outside` fails (1 of 162). The
shared helper has the same gap for every file tool; filed as TASK-1106 (P2) rather than widened here. (2) The `.git` scan
skipped every reparse point, while `Directory.Delete` enters the ones that are not links (cloud-files placeholders,
deduplicated folders): it now walks every directory the delete would enter. No test can create such a placeholder here;
the nested-repository test pins the walk.

Seventh review: the case check passed when any candidate was inside, so a link to a case-variant sibling still got
through, the link-move guard used the case-blind `IsPathSafe`, and the check ran on Linux only (macOS volumes can be
case-sensitive). Now every candidate, the resolved one included, must be under a root with exact case on every system
but Windows (`WorkspacePath.IsUnderARootExactly`, roots from one `WorkspacePath.Roots`), and the move guard uses it.
Split on Linux: with `Any` the delete-through-link assertion fails; with only the old move guard the move assertion
fails (`A_sibling_differing_only_in_case_is_outside`, 1 of 162 each).

Eighth review: (1) a move that copies follows a link at the destination and writes through it: a destination that is
a link is refused (`A_link_at_the_destination_is_never_written_through` fails without it, Linux); (2) the `.git` scan
walked a mounted file system, or looped through a bind mount of an ancestor, before the mount check refused it: the
mount check runs first and the scan honours cancellation (with the old order, `A_tree_holding_a_mount_is_not_deleted`
answers the .git refusal and fails, Linux, privileged container). Accepted, not fixed (nit): HFS+ ignores some Unicode
code points, so `.g‌it` opens `.git` there (git's CVE-2014-9390); HFS+ is no longer macOS's default (APFS since
2017, which does not fold names this way).

Ninth review: (1) Windows directories can be case-sensitive (fsutil setCaseSensitiveInfo, WSL), so skipping the
exact-case check there was wrong: it now applies on every system, and an absolute path spelled with other case than the
root is refused (a relative path is built from the root and always matches); without it on Windows,
`An_absolute_path_spelled_with_other_case_is_refused_on_every_system` fails. (2) An unreadable mount table read as "no
mounts": on Linux it is now unknown, and a non-empty directory is not deleted; with the old fallback,
`An_unreadable_mount_table_is_unknown_not_empty` fails (Linux).

Tenth review: (1) exact case on Windows refused workspace files behind a junction whose target is spelled in other
case (pnpm's node_modules, 'C:' against a root 'c:'): the user's decision is to ignore case on Windows as `read_file` and
`write_file` do (the shared `IsPathSafe`), which reverts the ninth review's Windows half; a case-sensitive Windows folder
is a known gap, left with TASK-1106. (2) Off Linux and Windows there is no mount table, so a recursive delete could empty
a share or disk image mounted under the workspace (macOS): the user's decision is to refuse there, so mounts are
"unknown" on those systems and a non-empty directory is not deleted (files, empty directories and moves still work).

Eleventh review (the last, the user's decision): (1) a relative link keeps its text, so moved to another directory it
can lead outside, and a dangling one skipped the check: where the link will lead from its destination is now checked,
dangling links included (`A_relative_link_is_not_moved_where_it_would_lead_outside` fails without it, Linux); (2) the
tools trimmed the name first, so on Linux `delete_file 'notes '` deleted `notes`: the name as given wins when it exists
(`A_name_with_a_trailing_space_is_taken_as_given_when_it_exists` fails without it, Linux); (3, nit) the mount refusal
named host paths: they are now relative to the workspace.

Final: `Task1101To1103FileAndCommandToolsTests` 27 facts for this task; Birko.AI.Tests 167 and
Birko.AI.Orchestration.Tests 46 green on Windows and on Linux (`dotnet/sdk:10.0`, privileged for the tmpfs mount).
