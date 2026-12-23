---
id: TASK-1119
parent: null
feature: null
status: done
priority: P1
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
related: [TASK-052]
findings: [FIELD-1119]
pr: null
github-issue: null
jira-key: null
---

# The parity list counts Birko.Web's unit tests as web pieces

## Context

Found 2026-12-23 while running the full Avalonia suite for TASK-1118, before any push: `ParityListTests.Every_web_piece_has_exactly_one_valid_row("Shell")`
failed with "commands/entity-search-provider.test exists on the web but has no row". TASK-052 (merged the same day) put
Birko.Web's unit tests beside the code as `*.test.ts`, and `WebCheckout.ShellNames` / `ComponentNames` list every
`*.ts` except `.d.ts` (and Shell's `index.ts`), so a test file became a web piece demanding a desktop counterpart. The
Framework's xaml-web-parity job would have turned red on the next push.

## Acceptance criteria

- [x] `WebCheckout` leaves out `*.test.ts` in both sections, with the `.d.ts` rule, through one predicate.
- [x] A regression test on a throwaway checkout: components and Shell names leave out unit tests, declarations and `index.ts`.
- [x] The full Avalonia suite passes.

## Outcome (2026-12-23)

`WebCheckout.IsSource` (not `.d.ts`, not `.test.ts`) is used by both lists. `WebCheckoutTests` builds a checkout in a
temp folder (a component with a `.test.ts` and a `.d.ts`, Shell files with tests and `index.ts`) and requires exactly
`b-stat` and `commands/entity-search-provider`. **Both tests fail on the old enumerator (0/2) and pass on the fix
(2/2).** Full Birko.Xaml.Avalonia.Tests 521/521 (with TASK-1118's uncommitted badge work in the tree, which it also covers).

## Human test plan

N/A — fully covered by automated tests.
