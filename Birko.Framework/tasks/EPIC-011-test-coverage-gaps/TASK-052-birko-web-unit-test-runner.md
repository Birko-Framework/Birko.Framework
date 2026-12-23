---
id: TASK-052
parent: EPIC-011
feature: FEATURE-011
status: done
priority: P2
assignee: ai
created: 2026-07-06
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Adopt a web unit-test runner for Birko.Web.* (migrate backport-smoke)

## Context

The `Birko.Web.*` frontend bucket (`Birko.Web.Core` / `.Components` / `.Shell`) has **no unit-test
runner** — confirmed 2026-07-06: no `*.spec.ts` / `*.test.ts` anywhere in the Web bucket and no
vitest/jest/mocha in any of the three `package.json`s. The only automated regression coverage for the
web APIs today is `Consumers/Birko.Web.Playground/src/backport-smoke.ts` — 17 assertions run in a real
browser via the playground's `verify.mjs` (Puppeteer, gated to `/?smoke=1`). That works but is an
unusual mechanism: the checks live in a consumer app, not beside the libraries, and they only run when
someone builds + verifies the playground.

This task stands up a proper runner (**vitest** is the natural fit for the esbuild/TS setup) in the Web
bucket and migrates the backport-smoke assertions into co-located `*.test.ts`, so the web libs get
first-class unit tests like the .NET side.

**Nuance — not everything migrates cleanly:**
- Pure logic ports directly: `Formatter.duration` / Intl passthrough, `readThrough` (with a fake `fetch`).
- `MirrorStore` uses **IndexedDB** → needs `fake-indexeddb` (or a jsdom/happy-dom env) under vitest.
- `<b-sync-status>` and `BMobileAppShell` are **custom elements + shadow DOM** → jsdom's web-component
  support is limited; these may need vitest **browser mode** (Playwright provider) or stay as the
  playground browser smoke. Decide per-assertion; don't force shadow-DOM checks into jsdom if flaky.

The playground `backport-smoke.ts` + `verify.mjs` gate can be **retired once vitest covers the same
behaviours**, or kept for the genuinely browser-only bits (PWA/SW, real shadow rendering) — record which.

**Rescoped 2026-12-23, before implementation** (the user's decisions, FEATURE-011 D5). Two premises above no longer
hold: CI now runs the Playground harnesses on every Birko.Web push (TASK-674), and `backport-smoke` grew from 17
assertions to ~4,500 lines, mostly component checks. Nothing in the repos uses vitest or jest (measured: .NET xUnit,
consumer E2E Playwright Test, Symbio's SSG tests plain `node:assert`), and Birko.Web has no dependencies. So: **Node's
own runner, `node --test` + `node:assert`**, and only the pure-logic assertions move. IndexedDB code stays in the
browser (no `fake-indexeddb`: that would be the repo's first dependency).

## Acceptance criteria

- [x] A vitest setup in the Web bucket (root config or per-lib), wired to the existing TS/esbuild
      resolution (the `birko-web-*` path aliases), with a `test` script in the relevant `package.json`(s).
- [x] Pure-logic + IndexedDB assertions from `backport-smoke.ts` migrated to co-located `*.test.ts`
      (Formatter.duration, readThrough online/offline/404-evict, MirrorStore via `fake-indexeddb`,
      wake-lock/audio-cue no-throw, `registerServiceWorker` best-effort).
- [x] Custom-element/shadow-DOM assertions (`b-sync-status`, `BMobileAppShell`) either run under vitest
      browser mode or are explicitly left in the playground smoke — the split is documented.
- [x] `backport-smoke.ts` / `verify.mjs` updated: retired for what vitest now covers, kept for the
      browser-only remainder (or removed entirely if fully covered) — no double-maintenance without a reason.
- [x] CI/dev entry point documented (how to run the web unit tests).

## Outcome (2026-12-23)

**The runner:** `npm test` at the Birko.Web root (a private `package.json` holding only that script) runs
`node --import ./test/register.mjs --test "Birko.Web.*/src/**/*.test.ts"`. Node 24 strips the types; `test/resolve-ts.mjs`
(a resolve hook, 10 lines) maps the libraries' `./x.js` imports to `./x.ts`. No dependency, no lockfile. The tests are
excluded from the libraries' tsconfigs (they need Node's types) and type-checked by `test/tsconfig.json`. CI job `unit`
(Node 24) runs both, installing `typescript@5.6.3` + `@types/node@22.20.7` for the type-check only, pinned, unsaved.

**Moved (35 tests, unchanged in meaning), each deleted from `backport-smoke`** with a one-line pointer left in its place:
Core `http/http-utils.test.ts` (CR-M263 `unwrapList`, `apiErrorMessage`), `http/api-client.test.ts` (CR-L395 refresh
retry, TASK-493 `getHeaders` / `patch()`, TASK-508 `postForm`: headers, multipart boundary, one shared refresh,
timeouts in both directions, never queued), `i18n/i18n.test.ts` (CR-M263 plural and missing key, TASK-105
`parseDecimal`); Shell `modules/permissions.test.ts` (CR-M266), `modules/route-builder.test.ts` (CR-M266, TASK-140),
`commands/entity-search-provider.test.ts` (CR-L398). One porting detail: Node's `navigator` has no `onLine`, which
`ApiClient` reads as offline, so `api-client.test.ts` sets it to true for its tests (as a browser on a network) and the
patch test asserts the request was tried before it was queued, the browser's path.

**Stays in the browser, recorded in README § Checks:** components and anything on `BaseComponent`; IndexedDB code
(`MirrorStore`, `readThrough`, the action queue, `SyncManager` replay); localStorage persistence (M261, M262); the
wake lock, audio cue and service-worker registration. Node also runs class fields with define semantics where the
libraries compile with `useDefineForClassFields: false`: that differs only for a field a base class also sets, the
components' pattern.

**Proven able to fail:** with the guarded behaviour broken on purpose and the file restored after each: ProblemDetails
`title` before `detail` → 1 failing ("detail wins over title"); an unmatched hash leaving the store alone → 2 failing
(the two TASK-140 clear checks); `getHeaders` applied after auth and tenant → 1 failing ("cannot override
Authorization or X-Tenant-Id"). The other moved tests were proven when their checks were first filed; here they are
contract pins.

**Nothing else moved:** `npm test` 35/35 (0.4 s); the tests and the three libraries type-check; Playground
`backport-smoke` **496/496** with the checks removed, `verify` 0 failing, `entry-points-check` 439/439. Docs: README §
Checks (item 3, what belongs where), CLAUDE.md § CI. **Found, not fixed:** the Playground's `sync-interrupt-smoke.ts`
does not type-check (pre-existing, nothing runs `tsc` over the harnesses) → [[TASK-1116]].

Closed 2026-12-23 on the user's sign-off (merged).

## Out of scope

- Consumer E2E (that's `Birko.Web.Testing` / Playwright, a separate concern).
- The Xaml/.NET test projects (already covered by their `Birko.Xaml.*.Tests`).

## Human test plan

- [x] N/A for the logic tests (assertions). The kept smoke bits run green in their runner: Playground `verify.mjs`,
      backport-smoke 496/496 (2026-12-23). The CI job `unit` runs on the first push.

## Implementation plan

_Populated by `/tasks plan TASK-052` — leave empty until then._
