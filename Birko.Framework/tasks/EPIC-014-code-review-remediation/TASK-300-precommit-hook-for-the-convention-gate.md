---
id: TASK-300
parent: EPIC-014
feature: FEATURE-014
status: done
priority: P3
assignee: ai
created: 2026-09-07
depends-on: []
blocks: []
related: [TASK-267]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A skill instruction is not an enforcement mechanism — only a hook cannot be skipped

## Context

Spawned at [[TASK-267]]'s close, from its own *"⚠ Deliberately not done"* section. That task fixed the
mechanism by which this repo's project-local convention checks are *reachable*: the generic
`verify-conventions` skill gained a step 0 that globs `.claude/skills/verify-*conventions*/SKILL.md`,
runs its own pass, hands off, names the extension on its report header, and reports a 🛑 for one it
found but did not run.

That is as hard as a skill system allows — the instruction is in the file that always loads, at the
top, with a blocker for the negative case. **Nothing compels an agent to execute it.** The generic
skill's own § *Where this runs* already names [[update-config]] as the mechanism that can: a
`PreToolUse` / pre-commit hook is configured in `settings.json` and executed by the harness, not by
Claude, so it is the one door that cannot be reasoned past.

## Why P3, and why it is filed rather than acted on

**The trigger condition has not been observed.** TASK-267's escalation clause is conditional — *"if
the gate is seen to skip step 0 in practice, that is the escalation"* — and step 0 has fired correctly
on every run since it shipped (measured: TASK-267's own close, and the three-entry 🛑 it produced on
its first ordinary use, which is a gate working rather than a gate being skipped).

Filed anyway because § Task tracking's rule is that work described in a closed task's prose
evaporates, and this is a real, currently-unenforced gap with a named owner skill. It is rankable here
and invisible there. Contrast TASK-254, which answered *"is X owed the same treatment?"* with **no**
and correctly filed nothing — that was symmetry; this is a stated remedy nobody scheduled.

## Acceptance criteria

1. **Measure first whether the gate is actually being skipped.** Before building anything, establish a
   rate: how many `/tasks close` and `/fix-next` runs in this repo since TASK-267 executed step 0, and
   how many did not. A hook that guards a door nobody walks past is cost with no measured return, and
   this repo's own rules (§ TASK-283) say to re-measure a premise before deciding you are blocked *or*
   safe. **If the rate is zero, closing this task as "not needed, measured" is a legitimate outcome** —
   record the number.
2. If a hook is built: it runs the convention gate on staged changes and **fails the commit** on a 🛑.
   It must not fire on a 💡.
3. **The opt-out is part of the fix and is tested** (§ SH-H037). A commit that legitimately needs to
   bypass the gate must have a door that opens, and that door must be exercised — a guard whose escape
   hatch throws is a wall wearing a door's label.
4. It must not duplicate the skill's checks in a second implementation. The hook **invokes** the
   existing pass; a second copy of the rule list is the shape § Conventions keeps recording as a rule
   with one statement and two implementations.
5. Scope: this repo's gate. Whether the generic layer should ship such a hook for every adopting repo
   is a `project-lifecycle-skills` question — file it there if it arises, and remember **task numbers
   collide across trees**, so never express it as `depends-on:`.

## Out of scope

- Changing what the Birko checks assert (TASK-267's boundary, inherited).
- The `## Recent Updates` rolling rule — `~10 KB of entries` (retuned 2026-09-19; was `~5–8 entries`)
  — that is a `/roll-birko-changelog` run, not a hook.

Convention gate: 3 findings, all resolved in this change (a committed self-test in CI, the Recent Updates entry, the CLAUDE.md commit-rule bullet); generic + verify-birko-conventions

## Outcome (2027-01-01) — the user's decision: a hook that checks for the gate's record

**Criterion 1, measured before building.** Of 762 tasks closed since TASK-267, **39** record a convention-gate run. Of the
68 from TASK-1100 on, **none** do, including every task closed in this session, which used a close helper that never ran
the gate. The escalation TASK-267 named ("if the gate is seen to skip step 0 in practice") has fired.

**What was built** (the user chose a hook that checks for a record, over fixing only the helper or recording the gap):

- `Birko.Framework/.claude/hooks/convention-gate-record.py`, a `PreToolUse` hook on Bash, wired in
  `Birko.Framework/.claude/settings.json`. On a `git commit` it checks every task file that differs from HEAD (staged or
  not) and moves to `status: done`. It denies the commit unless the file carries `Convention gate: <result>` or the
  opt-out `Convention gate skipped: <reason>`. A task already done at HEAD is not re-checked.
- **It checks the record, never the rules (criterion 4).** The checks stay in `verify-conventions` and
  `verify-birko-conventions`, which a shell hook cannot run. `verify-birko-conventions` § *Recording the run* says what
  to write.
- `.gitignore` now shares `.claude/settings.json` and `.claude/hooks/`; both were ignored with the rest of `.claude/*`.
- `CLAUDE.md` lists it with the rules that bite on every commit; `CLAUDE-maintenance.md` § Integration model explains it.

**Tests (criteria 2 and 3).** `--self-test` runs every path in a throwaway repo with this layout:
- done without a record → denied;
- with a record → allowed;
- with a reasoned opt-out → allowed;
- an opt-out without a reason → denied;
- still todo → allowed;
- not a commit → allowed;
- already done at HEAD → not re-checked.

The `helper-scripts` workflow runs it, triggered by changes under `.claude/hooks/`.

**Proof:**
- *opt-out ignored*: the opt-out case fails;
- *never denies*: both deny cases fail.

**Live in this session**, proven: a probe task moved to done without a record, then a `git commit --dry-run`, was denied
by the hook with its message.

**Criterion 5:** scope is this repo. Whether the generic layer should ship such a hook is a `project-lifecycle-skills`
question; it is not filed there from here.

**Affects every session in this working tree**, including other live sessions: their task-closing commits now need the line.

**Human test plan:** in a session started in Birko.Framework, move a task to `status: done` without either line and run
`git commit`; the hook refuses and names the task. Add `Convention gate skipped: test` and the commit proceeds.

## Human test plan

In a session started in Birko.Framework, move a task to status: done without either line and run git commit: the hook refuses and names the task. Add "Convention gate skipped: test" and the commit proceeds.
