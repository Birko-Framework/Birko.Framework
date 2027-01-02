---
id: TASK-465
parent: null
feature: null
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P3
assignee: ai
created: 2026-09-19
depends-on: []
blocks: []
related: [TASK-457, TASK-118]
findings: [FIELD-006]
pr: null
github-issue: null
jira-key: null
---

# Every `pr:` SHA recorded before the monorepo resolves to nothing

Found while signing off [[TASK-118]], whose `pr:` named four commits and **none of them exist**:

```
$ git cat-file -t c4dd307
NOT FOUND
```

[[TASK-457]] consolidated 349 repositories with `git filter-repo --to-subdirectory-filter`, which
**rewrites every commit hash** — the tree of each commit changes, so its SHA does. History is intact
and `git log --follow` still works; only the identifiers moved. Nobody recorded that the task files
point at the old ones.

**Measured: 11 task files** carry a `pr:` in the old `[Repo@sha, …]` form. Every one is dangling.

## Why it matters more than it looks

The `pr:` field is the only link from a closed task to the change that closed it. This family does
not branch per task and has no PRs, so there is no second route — no branch name, no merge commit, no
issue thread. A dangling SHA means *"what actually shipped for this task?"* has no answer, which is
exactly the question anyone re-opening a closed defect asks first. Several of the entries in
`CLAUDE.md` § Conventions cite a task's commit as the evidence for a rule.

## They are recoverable, which is what makes this cheap

The rewritten commits keep their **messages**, and this family's messages carry the finding or task id:

```
git log --all --oneline --grep=SH-H048     # -> 4b586710, b6afe04a, 2726f2b3, 70302b0b
git log --oneline -1 -- <a file the change touched>
```

TASK-118's four were recovered that way in a couple of minutes and its field now carries the new SHAs.

## Acceptance

1. Each of the 11 files' `pr:` entries is re-mapped to the SHA that survives, by message or by a file
   the change touched. Where an entry genuinely cannot be resolved, say so **in the field** — a
   silently dropped reference is worse than a recorded gap.
2. The new form drops the `Repo@` prefix: one repo, so naming it is noise that will read as a second
   repository to a future reader.
3. ⚠ **Check the prose, not just the frontmatter.** Task bodies, `## Outcome` sections and
   `CLAUDE.md` § Recent Updates also quote SHAs inline (TASK-255 cites `531d816`, TASK-259 and others
   quote commits in their reasoning). The frontmatter is the easy half; a claim like *"`git show
   531d816` shows the parameter did not exist before that commit"* is load-bearing reasoning that now
   cannot be checked.
4. Record the mapping rule itself somewhere durable — probably beside the integration model in
   `CLAUDE.md`, which already explains why this family has one commit per fix. A reader who hits a
   dangling SHA should find the `--grep` recipe rather than re-deriving it.

## Out of scope

- Rewriting history again to restore the old hashes. Not possible, and not desirable.
- The consumer repos. They were deliberately left untouched by TASK-457, so their SHAs are intact.

## Outcome (2027-01-02)

**1–2. The `pr:` fields: all re-mapped, none unresolved.** 10 files carried the old `[Repo@sha, …]` form; TASK-118, the
eleventh, had been fixed when this was filed. Each entry was resolved within the project directory it named (test projects
are now under `tests/`) to the commits whose **subject** names the task, e.g. `fix(TASK-129): …` and `test(TASK-129): …`.
A first pass that also counted bodies picked up later commits that merely cite the task (`TASK-151` mentions TASK-129),
so only a subject attributes, the same rule `/specs` uses. Every new SHA is verified to exist, and the `Repo@` prefix is
dropped.

| Task | New `pr:` |
|---|---|
| TASK-129 | 88a9a5ed, 41853919, 82d164e1, dff62f62, 6777fbec, 6a9acb35, 8d356601 |
| TASK-214 | f3e71822, 2d623c04 |
| TASK-218 | be1975f3, 62bc1c7c, a084aac6, 4b07f09c |
| TASK-219 | f3701876, 64c4515a, 78e873f5, 54bf15d0 |
| TASK-220 | a177b3f6, 21f0b54c, 85f46b47 |
| TASK-221 | f51af0a3, 9dd2828a |
| TASK-222 | f99286fe, d80f52d2, caf3ec84, 488ae244, 52f1235b |
| TASK-223 | f0e83f39, 68e256eb |
| TASK-224 | d7628c27, e775b7e2, 266e665d |
| TASK-225 | f31661cc, bc4acf85, 4254aa0b |

**3. The prose: checked, measured, and recorded as a gap rather than rewritten.** Of 394 backticked commit-like hashes
in the task files, the CLAUDE docs, CHANGELOG and `docs/`, **316 do not resolve, across 130 files**.
- They cannot be re-mapped by lookup. TASK-457 recorded the old per-project repositories as "kept archived", but none
  can be found: not in the `Birko-Framework` organisation (8 repositories now), not in the owner's account, not on disk.
  A global search finds only one unrelated third-party copy.
- Each one can still be recovered by its message, and `CLAUDE-maintenance.md` § Integration model now carries that
  recipe (command tested) and says to quote monorepo SHAs with no `Repo@` prefix from now on.
- Rewriting 130 historical records by inference was rejected: a wrong mapping is worse than a recorded gap, as the
  acceptance's own "say so" asks.

**Flagged for the user.** TASK-457's "the old repos are kept archived" no longer appears true. If they were deleted, the
two release tags TASK-457 said to migrate first went with them.

## Human test plan

N/A — task-file metadata and documentation.

Convention gate skipped: task-file metadata and CLAUDE-maintenance.md text only; no code changed
