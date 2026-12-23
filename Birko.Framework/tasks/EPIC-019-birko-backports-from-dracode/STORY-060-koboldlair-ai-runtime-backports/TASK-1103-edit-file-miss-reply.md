---
id: TASK-1103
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

# edit_file returns up to 8,000 characters of the file on every miss

## Context

Found by TASK-1100's review of Birko.AI's default tools (2026-12-18); filed as its own task by the user's decision (a
feature, not a defect). When `old_text` is not found, `edit_file` answers with a preview of up to 8,000 characters of the file, every time — on a long session the misses alone fill the context. Unblocks: DraCode TASK-312.

## Acceptance criteria

- [x] A miss answers with the closest matching lines (or a short window around them) instead of the file's head; within the TASK-1100 result cap
- [x] Tests for a near miss and a file much larger than the preview

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-19)

A miss answers with the lines most like `old_text` (its trimmed lines lined up with the file's; else the line most like
its first non-blank line by shared character pairs, at least 0.5), numbered, three lines around, at most 4,000
characters and within the result cap; it says "check the indentation" when only surrounding whitespace differs, and
"No line in the file resembles it" with no lines otherwise. The user's decision: an `old_text` that matches once after
converting its line endings to the file's is applied, `new_text` converted the same way, answered `"OK"` with a note.

Split: with `EditFileTool.cs` reverted, all 7 edit tests fail (`A_miss_shows_the_closest_lines_not_the_file_head`,
`A_miss_that_differs_only_in_indentation_says_so`, `A_miss_with_nothing_alike_says_so_without_lines`,
`A_miss_stays_within_a_small_result_cap`, `An_old_text_with_LF_is_applied_to_a_CRLF_file_in_the_file_s_line_ending`,
`An_old_text_with_CRLF_is_applied_to_an_LF_file`, `A_line_ending_match_found_twice_is_refused`).
