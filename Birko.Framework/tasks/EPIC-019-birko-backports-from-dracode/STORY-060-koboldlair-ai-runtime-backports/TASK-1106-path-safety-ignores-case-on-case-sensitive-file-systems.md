---
id: TASK-1106
parent: STORY-060
feature: FEATURE-026
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-19
depends-on: []
blocks: []
related: [TASK-1101, TASK-1038, TASK-1067]
spawned-from: TASK-1101
pr: null
github-issue: null
jira-key: null
---

# PathHelper's workspace check ignores letter case, also on a case-sensitive file system

## Context

Found by TASK-1101's sixth review (2026-12-19). `PathHelper.IsPathSafe` and `IsUnderDirectory` (Birko.Helpers) compare
paths with `OrdinalIgnoreCase` everywhere. On Linux (case-sensitive), `/home/u/WS` is a different directory from the
workspace `/home/u/ws`, yet it passes as inside it, and `WorkspacePath.Resolve` reads a leading-'/' path through the same
comparison. So `read_file`, `write_file`, `edit_file`, `append_to_file`, `list_files` and `search_code` can reach a
sibling directory whose name differs from the workspace (or an allowed path) only in letter case. DraCode's Kobolds run
on Linux.

TASK-1101 closed it for `delete_file` and `move_file` only, with a case-exact check on Linux in
`WorkspacePath.RefuseDestructive`; this task is the shared helper's fix, which reaches every tool and every other caller
of `IsPathSafe`.

## Acceptance criteria

- [x] `IsPathSafe` / `IsUnderDirectory` compare with the file system's case rule (exact on Linux; decide macOS, which is
      usually case-insensitive, and Windows, which is), measured, not assumed
- [x] Every caller found and checked (the AI file tools, `WorkspacePath.Resolve`, anything else in the framework)
- [x] Tests: a sibling spelled with other letter case is outside on Linux, the same spelling inside; Windows unchanged
- [x] TASK-1101's Linux-only check in `RefuseDestructive` removed or kept on purpose, said here

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-19)

**The user's decisions:** first "exact except Windows", then, after review showed the guards needed the opposite in each
direction, **measure and choose**: case is decided by the disk. The destructive tools' own exact-case check is removed
(one producer of the rule).

**Measured** (a read-only probe, `scratchpad/probe/probe.cs`): two spellings that differ only in case are the same entry
exactly when the other spelling opens something and the parent does not list both exactly. Windows NTFS: same; a Windows
folder made case-sensitive (fsutil): different (a fixed "ignore case on Windows" rule was wrong there); Linux ext4/overlay
and tmpfs: different. **Not measured:** Linux ext4 casefold (this WSL kernel cannot mount it) and macOS (no machine).
Listing a 499,996-entry temp folder took 806 ms, the name as search pattern 0.3 ms: the probe looks both spellings up by
pattern (both, because a case-sensitive Windows folder applies the pattern case-sensitively too).

**Built:** `PathHelper.IsUnderDirectory`: an exact match as before; a match that differs only in case asks
`PathHelper.IsSameEntry` (public), segment by segment, the drive letter ignoring case, anything unreadable "not the same".
`IsPathSafe`, `WorkspacePath.Resolve`, every `PathValidator` check and every guard (root, .git, mount points, the walk's
cycle check) follow it. `WorkspacePath.IsUnderIgnoringCase` (text only) is kept for one job: `Resolve` keeps a path that
spells the workspace in other case absolute, so `IsPathSafe` decides it on the disk instead of it becoming a nested
'ws/Home/u/ws/...' tree; it runs after the "first segment exists in the workspace" rule, so '/App/x' still reaches an
'App' folder of a workspace '/app'. Also restored from the removed check: the path as written must sit under a root; a
moved link's target text must land under a root, and off Windows its resolution gets the text uncollapsed (Linux follows
a link before '..', TASK-1101's code collapsed it first).

**Review of the disk rule:** (1) a file-system root was trimmed on one side only, so '/' was not inside '/' (and
`PathValidator` refused 'C:\\'): both sides are now trimmed alike, a root keeping its separator
(`A_file_system_root_is_inside_itself` fails with the one-sided form); (2) when both spellings open but the parent
cannot be listed, the disk cannot be asked: first the system's usual rule, then, after the next review (in a
case-sensitive Windows folder that rule let a sibling through), **refused**, the user's decision (unmeasured: no folder
here that can be opened but not listed). (3) One spelling existing proves two entries (on a folding volume the other
would open it); neither existing (a folder not made yet) falls to the system's rule, so on Windows a not-yet-created
allowed folder spelled in other case is still inside (`One_spelling_existing_is_two_entries_and_neither_follows_the_system`
fails on Windows with "different"). (4) .NET's simple pattern reads '\\' as an escape, legal in a Linux name: such a
name gets the full listing (`A_name_with_a_backslash_matches_itself_on_linux` fails without it). Next review: (5) "the
same" now needs positive evidence, the listing finding the real entry and not both spellings (a listing that found
neither, 'ws.' or a short name, read as "the same"; `A_listing_that_finds_neither_spelling_is_not_evidence` fails without
it, Windows); (6) the system's rule for "neither exists" is replaced by `PathHelper.FoldsCase`, which asks the nearest
existing folder through one of its entries (a new folder inherits its case rule), so a case-sensitive Windows folder is
right for folders not made yet too (`A_case_sensitive_windows_folder_is_judged_by_its_own_rule` fails with the system
rule); (7, pre-existing) an empty directory contained every absolute path on Linux: it contains nothing
(`An_empty_directory_contains_nothing` fails without it, Linux). The next review made that nit important (a link cycle or a mount
could be missed when unsure), and the two directions are now one design: the disk check answers yes, no or **unknown**,
and `IsUnderDirectory(path, dir, whenUnsure)` lets each caller say which way unknown falls: `false` (the default) for a
check that allows what is inside, `true` for a guard that refuses what is inside (the root and .git guards, the mount
check, the walk's cycle check), so both refuse when unsure. A listing that finds neither spelling, and an unlistable
parent, are unknown. `FoldsCase` climbs to the parent when a folder cannot answer (an empty one), as a new folder takes
its rule from where it is made. On Windows '/' and '\\' are one separator, so 'C:/' contains 'C:\\x' again (a regression
of the root fix). Undoing each on Windows fails its test: `When_the_disk_cannot_say_the_caller_chooses`,
`An_empty_folder_takes_its_case_rule_from_its_parent`, `A_root_written_with_either_separator_contains_its_paths`.
Ninth review (the user's extra pass): climbing borrowed an ancestor's rule, wrong under a folder made case-sensitive below a
folding drive, so a folder that cannot answer is now **unknown**, which both kinds of caller refuse
(`An_empty_folder_cannot_say_and_both_kinds_of_caller_refuse` fails against the climbing version; the cost: a folder not
made yet, spelled in other case, under an empty folder is refused; the exact spelling works). Its other finding, that the
wildcard fallback skipped hidden entries, was **measured false** (the parameterless listing keeps dot-names); the listing
now states the rule explicitly and `A_hidden_wildcard_named_sibling_is_not_the_same_folder` pins it.

**Split:** with the probe undone (case ignored always), on Linux `A_sibling_differing_only_in_case_is_outside_where_it_is_its_own_directory`
(Birko.Helpers), `Read_and_write_refuse_a_sibling_differing_only_in_case` and TASK-1101's
`A_sibling_differing_only_in_case_is_outside` fail; on Windows `A_case_sensitive_windows_folder_is_judged_by_its_own_rule`.
Each review fix fails its own test when undone: `A_path_through_an_outside_link_into_the_workspace_is_refused`,
`A_moved_link_is_judged_by_its_text_and_by_where_linux_resolves_it`, `The_workspace_path_in_other_case_is_refused_not_nested`,
`A_workspace_folder_named_like_the_workspace_in_other_case_is_still_reachable` ('/tmp' standing in for '/app'). The
volume-dependent tests (`..._exactly_where_the_volume_folds_case`) are pins here: no folding volume off Windows to run on.

**Tests green on Linux** (`dotnet/sdk:10.0`): Birko.Helpers 154, Birko.AI 202, AI.Agents 86, AI.Orchestration 46,
Data.JSON 521, Data.XML 599, BackgroundJobs.JSON 17 and XML 17, Storage 55, Storage.AzureBlob 62; on Windows Helpers 155
and AI 202; the solution builds.
