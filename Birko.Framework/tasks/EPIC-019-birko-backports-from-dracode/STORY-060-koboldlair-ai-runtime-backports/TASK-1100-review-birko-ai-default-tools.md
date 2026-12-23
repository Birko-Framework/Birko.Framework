---
id: TASK-1100
parent: STORY-060
feature: FEATURE-026
status: done
priority: P2
assignee: ai
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-1098]
findings: [FIELD-1095]
pr: null
github-issue: null
jira-key: null
---

# Review Birko.AI's default tools for agents that run without a person

## Context

Asked for by the user (2026-12-18), after DraCode's TASK-300 had to strip two of the defaults from its server agents.

Every `Agent` gets nine tools from `Agent.CreateTools()` (`Birko.AI/Agents/Agent.cs`, about line 80): `list_files`,
`read_file`, `write_file`, `edit_file`, `append_to_file`, `search_code`, `run_command`, `display_text`, `ask_user`
(`Birko.AI/Tools/`). They were shaped for an agent with a person at a console. A consumer running agents headless
(DraCode's KoboldLair server, its Kobolds, Wyrm and Wyvern) gets the same set, and several tools then mislead the model.
Read in the code, **not measured** unless said:

- **`ask_user`** with no `PromptCallback` and `Options.Interactive` true answers
  "Error: Console input not available in library mode" (`AskUserTool.cs`, about line 78), every time. DraCode
  measured the effect: a Kobold told to confirm a location with it never got a confirmation and decided alone (DraCode
  TASK-300, which now removes `ask_user` and `display_text` from every Kobold).
- **`display_text`** shows text to nobody on a headless run; the model believes it told someone.
- **`write_file`** reads a missing `content` as the empty string, writes an empty file and replies OK, though its
  schema marks `content` required (`WriteFileTool.cs`, about line 27; DraCode TASK-318 is blocked on this). It answers
  an existing file with "Warning: … exists", which a caller cannot tell from success.
- **`read_file`**, **`run_command`** and **`search_code`** return their whole output, uncapped, and **`list_files`** and
  **`search_code`** walk `node_modules`, `.git`, `bin` and `obj`: one large read overflows the context, which the
  provider answers with a 400 that fails the run (DraCode TASK-296).
- **`read_file`** has no line range; there is no tool to delete or move a file (an agent uses OS-specific shell
  commands); **`run_command`** takes `command` and `arguments` apart and runs without a shell, which small models get
  wrong; **`edit_file`** returns up to 8,000 characters of the file on every miss (DraCode TASK-312).
- `FileModificationValidator` compares a file's write time with a step's start with no slack (seen with DraCode
  TASK-283; harmless in practice).

## Review (2026-12-18, read in the code and measured across the consumers)

Every finding in Context holds in the code: `ask_user` answers an error with no callback (interactive) or no auto-answer
(non-interactive); `display_text` reports "displayed" to a logging-only callback; `write_file` writes an empty file for a
missing `content` and answers an existing file with "Warning:", which the agent's `isError` (`StartsWith("Error:")`,
`Agent.cs` ~482) reads as success; `read_file`, `run_command`, `search_code`, `list_files` cap nothing and the shared walk
(`SandboxedFiles.Enumerate`) skips nothing; `edit_file` returns up to 8,000 characters on a miss.

Who gets the default nine: every one of Birko.AI.Agents' 21 registered agent types (none overrides `CreateTools`).
Consumers: DraCode CLI (`Interactive` from config, prompt callback set after construction — a person); DraCode
KoboldLair's Kobolds (built from those types: `Interactive` default true, no prompt callback, a logging message callback;
TASK-300 strips both tools by hand); DraCode's orchestrator agents and BardStudio (their own tool sets); Symbio
(`Interactive = false`, no callbacks: both tools answer errors).

## Decisions (the user's, 2026-12-18)

- **Headless: decide per model call.** `ask_user` is offered only when a prompt callback is set (interactive) or a
  non-interactive auto-answer is configured; `display_text` only when a person is attached. No new option; DraCode's
  TASK-300 strip becomes removable. Rejected: an explicit `AgentOptions` flag every interactive consumer must set.
- **Big results: cut with a note, and `read_file` pages** (`offset` / `limit`, moved into this task from the feature
  list, since a cap needs it); `search_code` / `list_files` say how to narrow; `run_command` keeps the start and the end.
  Rejected: storing full outputs behind a `read_output` handle.
- **Cap: 30,000 characters** per tool result, `AgentOptions`, 0 = unlimited.
- **Skip list: defined, with defaults** (`.git`, `node_modules`, `bin`, `obj`), configurable; skipped unless asked.
- **Feature gaps as their own tasks** (delete/move, a shell command line, `edit_file`'s miss reply, the validator's clock
  slack), each naming the DraCode task it unblocks.

## Acceptance criteria

- [x] Each of the nine tools is reviewed for an agent with a person and one without, and each finding above is
      reproduced (a test or a measurement) or closed with its evidence (rule 54); the result is recorded here.
- [x] An agent that cannot reach a person (no `PromptCallback`, not `Interactive`) is not offered `ask_user` or
      `display_text` by default; an interactive one keeps both. DraCode's TASK-300 strip becomes removable.
- [x] Each reproduced defect is fixed with a regression test that fails without the fix, or filed as its own task here
      when it is a feature (a line range, delete/move tools), with the DraCode task it unblocks named.
- [x] CLAUDE.md of Birko.AI lists the default set and which agents get which; Recent Updates entry; DraCode's tasks
      TASK-300, TASK-318, TASK-296 and TASK-312 are told what changed (their Birko half named).

## Out of scope

- DraCode's own tools (`update_plan_step`, `reflect`, `ask_human`, …) and its prompts.
- Summarising a conversation with a model call (DraCode TASK-296's out of scope).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

Drafted 2026-12-18 at filing, by the DraCode session (`--no-grill`; revisit when picked).

1. **Reproduce first.** One test file per tool group under the Birko.AI tests: `ask_user` and `display_text` on an
   agent with no callback and `Interactive` on and off; `write_file` without `content` and over an existing file; each
   output-returning tool on a large input; the walk over `node_modules` / `.git`. Record each result in this file.
2. **Headless default set.** `Agent.CreateTools()` leaves out `ask_user` and `display_text` when the options say no
   person can answer (no `PromptCallback` on the agent's `ask_user`, `Interactive` false with no
   `DefaultPromptResponse`, or an explicit `AgentOptions` flag; decide which is the clearest contract and note why).
   Consumers that set a callback after construction (DraCode's CLI, `Program.cs` about line 514) must keep the tool:
   check the order they use.
3. **`write_file`.** A missing `content` is an error naming the argument; an existing file without overwrite is a
   tool error, not a warning that reads as success (check what callers parse).
4. **Output size.** A cap per tool result, with a cut result saying so and how to narrow the request (a line range,
   a pattern); `list_files` and `search_code` skip `.git`, `node_modules`, `bin`, `obj` unless asked. Shared with
   DraCode TASK-296; agree the cap's default there.
5. **Features found by the review** (`read_file` line range, delete/move, `run_command` with a shell line,
   `edit_file`'s miss reply, the validator's clock slack): each its own task here if not done in this one.
6. CLAUDE.md, Recent Updates, and a note on each DraCode task named above.

## Outcome

**Offered per call** (`Agent.OfferedTools`; the provider is given it on every call): `ask_user` only when someone can
answer (a prompt callback on an interactive agent, set before or after construction, or a `DefaultPromptResponse` on a
non-interactive one); `display_text` only when a person is attached; every other tool always, and any tool the
conversation already called stays offered for the rest of it (also read from a history restored from JSON). `Tools` keeps
all nine. DraCode's TASK-300 strip of both tools is now removable.

**Results capped** at `AgentOptions.MaxToolResultCharacters` (30,000; 0 unlimited) by `ToolOutput`, the note included in
the cap so the agent's safety net (applied to every result, custom tools' too) never cuts a tool's own note. `read_file`
pages: `offset` / `limit`, a file over the cap returned as pages of whole lines in its own line ending ending with where
the next starts, and a line longer than a page read by `from_char`. `run_command` keeps its start and end.
`list_files` / `search_code` skip `AgentOptions.IgnoredDirectories` (`.git`, `node_modules`, `bin`, `obj`) unless
`include_ignored` or targeted directly, and say what they skipped — on a no-result answer too, and first otherwise.

**`write_file`:** a missing `content` is an error naming it (an empty string still writes an empty file); an existing
file without `check_exists=false` is an `Error:` the agent counts as one (it was a `Warning:` read as success).

**Filed** (the user's decision): TASK-1101 delete/move tools, TASK-1102 a shell command line for `run_command`, TASK-1103
`edit_file`'s miss reply (DraCode TASK-312), TASK-1104 the validator's clock slack.

Tests: `Task1100DefaultToolsTests`, 18 facts — the offer (headless, a late callback, a non-interactive auto-answer, what
the provider is given, a used tool kept, a restored history), `write_file` (missing content, an existing file), `read_file`
(pages to the end within the cap, a range and past the end, one huge line by characters, CRLF kept, the agent keeping the
next-page offset), the skip list (listing, search, configurable, the note on no result), the caps (head and tail, a custom
tool's result through the agent). They use the new API, so on the old code they do not compile. The six Birko.AI suites
green (599 + the new); the solution builds.

Merge gate, correctness: two passes. Pass 1: the agent's cap cut the tools' notes (fixed: notes fit inside the cap); one
huge line unreadable (fixed: `from_char`); the skipped note lost on no result (fixed); a used tool dropped from the list
(fixed). Pass 2: a restored JSON history (fixed); CRLF lost by paging (fixed).

## Progress log

- 2026-12-18 picked (the user: "finish 1096 then do 1100")
- 2026-12-18 reviewed and measured (consumers), decided with the user, built; two review passes; TASK-1101..1104 filed; spec llm-provider-and-agents, Birko.AI CLAUDE.md, Recent Updates (two entries rolled)
