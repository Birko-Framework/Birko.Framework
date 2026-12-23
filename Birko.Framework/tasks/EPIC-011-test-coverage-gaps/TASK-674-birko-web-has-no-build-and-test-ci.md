---
id: TASK-674
parent: EPIC-011
feature: FEATURE-011
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: ai
created: 2026-10-19
depends-on: []
blocks: []
# findings: ids this task remediates — from a review/audit/harvest/drill pass, or from ordinary
# field use with no pass behind it at all. Prefixes: see /tasks intake
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Web has no build-and-test CI — type-check the libraries and build the Playground on every push

## Context

The `Birko.Web` repo (`Birko-Framework/Birko.Web`, checked out at `Birko\Web`) holds
`Birko.Web.Core`, `.Components`, `.Shell` and `.Testing`. **Its only GitHub workflow is
`token-parity`** (`.github/workflows/token-parity.yml`). That workflow is path-filtered to
`Birko.Web.Components/css/**` and checks only that the generated CSS was not hand-edited. Nothing
in CI compiles, type-checks or exercises the TypeScript. Measured 2026-10-19: `gh workflow list`
on the repo returns that one workflow, and the v0.1.11 / v0.1.12 releases (TASK-524 OAuth sign-in,
TASK-525 reorderable tabs / resizable split panels) ran no check on their code at all.

The framework repo's workflows don't cover it either. `build-and-test.yml` is .NET only.
`token-parity.yml` there checks out Birko.Web, but only to compare CSS against `tokens.json`.
Today a type error or a broken export in Birko.Web shows up only when a consumer (Symbio, the
Playground) next builds it, or in a local Playground smoke run that someone remembers to do.

**What a build means here.** The libraries publish **TypeScript source**: every `package.json`
`exports` entry points at `src/**/*.ts`, and none of them has a `build`, `test` or `typecheck`
script. Consumers bundle them with esbuild (`Birko.Web.Playground/build.js`, resolving `Birko\Web`
by walk-up or `BIRKO_SRC`). So "does it build" has two parts:

1. **Type-check each library.** Each `tsconfig.json` already sets `noEmit: true` and `strict: true`,
   and maps sibling libraries through `paths` (e.g. Components → `../Birko.Web.Core/src/...`), so
   `tsc -p <lib>/tsconfig.json` is the whole check. Measured 2026-10-19 with TypeScript 5.6.3:
   **Core, Components and Shell report 0 errors.** **Testing fails**, but only on missing peer
   packages (`puppeteer`, `@playwright/test`) and missing `@types/node` (`process`), plus one
   implicit `any` (`src/puppeteer/page-objects/form.ts:21`). Its code is fine; nothing installs
   what it imports.
2. **Bundle a real consumer.** `Birko.Web.Playground` (`Birko-Framework/Birko.Web.Playground`,
   `npm run build`) imports the libraries through their package subpaths. Building it catches what
   `tsc` cannot: a broken `exports` entry, a subpath a consumer uses that no longer resolves, an
   esbuild-only failure.

The Playground also ships browser checks (`verify.mjs` with `?smoke=1`, `entry-points-check.mjs`,
`subpath-check.mjs`, `a11y-*-check.mjs`, `keyboard-check.mjs`, `webkit-check.mjs` and others).
They are the real regression coverage for the components, but each needs a browser, so they are
the second step below, not the first.

Related: [[TASK-052]] adopts a unit-test runner (vitest) for the Web bucket. It has nothing for CI
to run until it lands. When it does, its `test` script joins this workflow, and that wiring belongs
to whichever of the two lands second.

## Acceptance criteria

- [x] A `build-and-test` workflow in the Birko.Web repo's root `.github/workflows/`. Actions reads
      only the root directory, as `token-parity.yml`'s header records. It runs on push and
      pull_request to `main` with **no path filter**, plus `workflow_dispatch`.
- [x] The workflow type-checks Core, Components and Shell with `tsc -p` against a **pinned**
      TypeScript version, and fails on any error.
- [x] `Birko.Web.Testing` type-checks too: the workflow installs its peer packages and
      `@types/node` (or a dev-dependency manifest does), and the `form.ts:21` implicit `any` is
      fixed. A library left out of the check is reported in the workflow file as a deliberate
      exclusion with its reason, never dropped silently.
- [x] The workflow checks out `Birko-Framework/Birko.Web.Playground` beside it, in the layout its
      `build.js` resolves (or with `BIRKO_SRC` set), and runs `npm ci && npm run build`. A failed
      bundle fails the job.
- [x] **Prove the gate can fail:** on a scratch branch, an introduced type error in one library and
      a broken `exports` subpath each turn the run red, and both runs are linked in the task's
      progress log. A workflow that has only ever been seen green has not been tested.
- [x] The Playground browser checks the step above defers (at least `verify.mjs` `?smoke=1` and
      `entry-points-check.mjs`) run in the workflow under a headless browser, **or** are filed as
      their own follow-up task with the reason they did not fit here.
- [x] Birko.Web's `CLAUDE.md` / `README.md` say what CI runs and how to run the same checks locally.

## Out of scope

- The vitest runner itself and moving `backport-smoke` into unit tests: [[TASK-052]].
- Consumer E2E suites built on `Birko.Web.Testing` (Symbio, FisData.Stock.Web). Those run in the
  consumers' own CI.
- Publishing or versioning the packages. Releases stay tag-driven, as they are today.
- `token-parity` (unchanged).

## Human test plan

N/A — covered by automated checks. The deliverable is a CI gate, and the acceptance criteria
include proving it goes red on an introduced type error and on a broken subpath.

## Progress (2026-12-01)

- **Workflow** `.github/workflows/build-and-test.yml` on Birko.Web `task/TASK-674` (`9efab90`): push and pull_request to
  `main`, no path filter, plus `workflow_dispatch`.
  - `typecheck`: `tsc -p` for Core, Components and Shell, with TypeScript pinned at 5.6.3. The latest release is 7.0.2;
    moving to it is its own change.
  - Testing gets its optional peers and Node types installed, pinned, types only (`@types/node@22.20.7`,
    `puppeteer@25.19.0`, `@playwright/test@1.65.1`). With them it type-checks with 0 errors. The `form.ts:21` implicit
    `any` was only the missing puppeteer types, so no code change.
  - `playground`: Birko.Web.Playground checked out at `Birko/Consumers/…` beside `Birko/Web`, then `npm ci`, `node build.js`,
    `entry-points-check.mjs` and `verify.mjs` (with `PG_SKIP_FONT_METRIC_CHECKS`, as in the Playground's `pages.yml`).
  - Deferred, with the reason in the workflow: `device-fix-check` (no pointing device on the runner) and the
    trusted-input checks (focus flakes). Filed as [[TASK-1030]].
- **Every step run locally against the branch:** the four `tsc` runs exit 0; the bundle builds; `entry-points-check`
  433/433; `verify.mjs` exits 0 in 42 s.
- **Found on the way:** `verify.mjs` exited 1 with 0 failing checks ("SUITES THAT NEVER REPORTED: i18n-chain-smoke"),
  and that failed the Playground's Pages deploy of `7e1cf07`. The cause was the TASK-604 console-silence row in
  backport-smoke: it swapped `console.log` and restored a saved copy, which threw away i18n-chain-smoke's own wrapper.
  Fixed in Playground `c130d33` (spy on warn and error only, and restore only if still ours).
- **Red-proof branches, local:** `ci-red/type-error` (`3022279`, Core `tsc` exits 2, TS2322) and `ci-red/broken-export`
  (`e1ab006`, `./data/*` pointed at a missing folder). On the second the bundle still builds, through the Playground's
  alias, and `entry-points-check` exits 1 on every `data/*` component. Still to do: run both on GitHub and link the runs;
  that needs the workflow on `main` and the scratch branches pushed. Waiting on the user's push.


## Proven on GitHub (2026-12-01)

The workflow was merged to Birko.Web main as `d5587fb` (no tag: CI and docs only) and pushed with the user's go-ahead.

| Run | Result |
|---|---|
| [main, push](https://github.com/Birko-Framework/Birko.Web/actions/runs/46675286678) | success: typecheck and playground |
| [`ci-red/type-error`](https://github.com/Birko-Framework/Birko.Web/actions/runs/46675365114) | **failure** at "Type-check Birko.Web.Core"; the playground job passed (esbuild does not type-check, which is why there are two jobs) |
| [`ci-red/broken-export`](https://github.com/Birko-Framework/Birko.Web/actions/runs/46675374952) | **failure** at "Entry points"; typecheck passed (a broken `exports` entry is not a type error, and the bundle builds through the alias) |

Both scratch branches were then deleted, locally and on GitHub. The Playground's Pages deploy is green again on
`c130d33`. Done: the human test plan is N/A, and every criterion is met or handed to [[TASK-1030]].
