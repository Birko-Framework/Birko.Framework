---
id: TASK-1100
parent: STORY-060
feature: null
status: todo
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

## Acceptance criteria

- [ ] Each of the nine tools is reviewed for an agent with a person and one without, and each finding above is
      reproduced (a test or a measurement) or closed with its evidence (rule 54); the result is recorded here.
- [ ] An agent that cannot reach a person (no `PromptCallback`, not `Interactive`) is not offered `ask_user` or
      `display_text` by default; an interactive one keeps both. DraCode's TASK-300 strip becomes removable.
- [ ] Each reproduced defect is fixed with a regression test that fails without the fix, or filed as its own task here
      when it is a feature (a line range, delete/move tools), with the DraCode task it unblocks named.
- [ ] CLAUDE.md of Birko.AI lists the default set and which agents get which; Recent Updates entry; DraCode's tasks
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
