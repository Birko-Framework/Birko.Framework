---
id: TASK-602
parent: STORY-038
feature: FEATURE-016
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: unassigned
created: 2026-10-14
depends-on: []
blocks: []
# findings: ids this task remediates — from a review/audit/harvest/drill pass, or from ordinary
# field use with no pass behind it at all. Prefixes: see /tasks intake
findings: [FIELD-040]
pr: null
github-issue: null
jira-key: null
---

# No edit form guards unsaved changes, so any navigation silently discards typed input

> **Moved from WorkoutTracker TASK-151 on 2026-10-14.** It was filed there as Birko.Web work, where the framework's pick never saw it. Every TASK / STORY / FEATURE id in the body below is **WorkoutTracker's**. There, TASK-151 stays open as the Reps-side check, blocked on this task.


> **P3 → P2, 2026-08-08 (roadmap re-rank).** Silent data loss across twelve edit forms, on a bottom-nav app
> where a mis-tap is one thumb away. Losing typed input is not polish.

## Where this lives, and why the two halves point at different places

`parent: STORY-009` (frontend Birko.Web backports) but `feature: FEATURE-002` — the project's own rule: **the
`feature:` says whose behaviour changes, the parent story says where the code lands.** A user would notice this on
the plan-builder and dictionary forms, which are FEATURE-002's; the mechanism is a leave-guard over the framework's
hash `Router`, which is STORY-009's.

Filed under STORY-004 first, which `/tasks triage` caught on 2026-08-04: that story is `done`, and a `done` story
cannot carry open work without lying about itself. Re-homed rather than reopening the story.

## Context

**Found 2026-08-04 while arguing about TASK-140's navigation**, not from a report. The owner asked whether the new
Plans segment pills should also appear on the exercise editor; the answer turned on whether leaving a half-filled
form costs anything, so it got checked: **nothing in `Reps.Web/src` references `beforeunload`, a dirty flag, or any
leave-confirmation.** Twelve pages carry an edit form (`plan-edit`, `phase-edit`, `variant-edit`, `template-edit`,
`workout-exercise-edit`, `exercise-edit`, …) and none of them notices unsaved work.

**This is live today, not only a consequence of that proposal.** Type half an exercise into `#/library/new` and then
tap the bottom nav, or `Back`, or the browser/PWA back gesture, and the input is gone with no prompt. It is quiet
because the current exits are deliberate — `Back` reads as "I am leaving" and the bottom nav is a long thumb-move
from a form field — so nobody has hit it hard enough to file it.

**P3, and the reasoning matters more than the number.** Nothing is corrupted and nothing is lost that the user had
committed; the cost is retyping. It is filed because it is the **unblock condition for a change the owner may want**:
pills (or any lateral navigation) on a detail screen is a data-loss trap while this gap exists, and that trade was
made explicit rather than left as an unexplained "no" — see FEATURE-002's D12 clarification.

## Change

A shared dirty-check, not twelve of them. Sketch, deliberately not a design:

- The pages already read their fields into a form model on save. The cheapest honest signal is comparing that model
  to the values the page mounted with — no per-field bookkeeping, and it correctly reports "not dirty" when a user
  types something and then types it back.
- One confirm on leave, reusing `confirmDelete`'s dialog family (`birko-web-components/dialogs`) rather than
  `window.confirm` — TASK-062 replaced native dialogs for exactly this reason and a new one must not reintroduce them.
- The hash router is the interesting part: a leave-guard has to intercept a route change the app performs itself,
  which is a framework concern (`Router`) rather than a per-page one, so this likely lands as a backport under
  STORY-009 with the pages opting in.
- `beforeunload` covers the tab-close / reload case and is a different, cruder mechanism (no custom text, fires on
  every reload). Worth deciding explicitly whether it is in scope, rather than adding it because it is easy.

## Acceptance criteria

- [x] Typing into any edit form and then navigating away (bottom nav, `Back`, or an in-app link) prompts once, and
      staying keeps the typed values intact.
- [x] A form the user has *not* touched navigates away with no prompt — including one where a value was typed and
      then reverted by hand.
- [x] Saving, then navigating, never prompts (the save clears the baseline).
- [x] The prompt is the app's own dialog, not `window.confirm` (TASK-062 removed those on purpose).
- [ ] *(Reps TASK-151)* Delete-and-leave still works: the confirm-delete flow must not stack two dialogs.
- [ ] *(Reps TASK-151)* Every one of the twelve edit pages is covered by the shared mechanism, or its exemption is
      recorded — a guard on some forms and not others is worse than none, because the user learns to trust it.
- [x] E2E: one case per mechanism (in-app navigation, and reload if it is in scope). Verified red first.

## Human test plan

- [x] On the device, start a new exercise, type a name, tap `Dnes` — confirm the prompt appears and that staying
      keeps the name.
- [x] Repeat with the iOS back-swipe, which is the gesture most likely to bypass an in-app guard.
- [x] Save an exercise, then leave — no prompt.
- [x] Delete an exercise from its editor — one dialog, not two. *(Reps TASK-151, 2026-11-29: Android, one "Vymazať tento cvik?", straight to the list; headless 7/7, red without the page's dispose() before navigate)*

## Implementation plan

Decisions (the user, 2026-11-28): the dialog is "Discard changes?" with **Keep editing** (cancel, also Escape) and a
danger **Discard**; `beforeunload` (tab close / reload) is **in scope**.

In Birko.Web, worktree `C:\Source\Birko\Web-TASK-602` on `task/TASK-602`:
1. **Core `Router`:** a leave guard (`setLeaveGuard(fn)`, `fn` returns `boolean | Promise<boolean>`, true = may leave).
   On `hashchange` with a guard answering "stay", put the previous hash back with `history.replaceState` (no
   re-render, no second hashchange), keep the page; "leave" re-runs the navigation. `navigate()` goes through the same
   check. One pending prompt at a time (a second change while asking is ignored).
2. **Core form baseline:** a helper that snapshots a form model and answers `isDirty(current)` by value (typed then
   reverted = clean), `reset(model)` after a save; plus `beforeunload` wiring while dirty.
3. **Components:** `confirmDiscard()` on the themed `confirm` (danger, "Discard" / "Keep editing"), `bwc.dialog.*`
   keys in every shipped locale.
4. **Mobile shell:** its bottom-nav highlight follows the router's navigation, not raw `hashchange`, so a cancelled
   navigation does not flash the other tab.
5. **Tests:** unit tests for the router guard and the baseline; a Playground page and an e2e case per mechanism
   (in-app navigation, reload), red first. Gate the Playground on "✓ Built".
6. Reps' twelve edit pages opt in under Reps TASK-151 (its repo); this task ships the mechanism.

## Evidence (2026-11-28)

Birko.Web `task/TASK-602` @ `44c2ebb` (worktree `C:\Source\Birko\Web-TASK-602`), v0.5.11 in its CHANGELOG; not merged
or tagged until sign-off. Playground `a9cab0b` adds `leave-guard-check.mjs`.

- **Built as planned, with one deviation in step 4:** the mobile shell keeps listening to `hashchange` but reads the hash
  in a microtask, after the router has put a refused change back (a cancelled leave no longer flashes the other tab).
  A confirmed leave is re-dispatched as a `hashchange`, so the shell and any other listener see it as before.
- **Step 5's unit tests are the Playground check:** Birko.Web has no unit-test runner; its checks are Playwright over
  the real modules. `leave-guard-check.mjs` 16/16 on the worktree: dirty + link asks, Keep editing keeps the hash, the
  value and the page (1 render), asks again, Discard leaves; untouched, typed-then-reverted and saved leave with no
  prompt; dirty + back and dirty + `navigate()` ask; a dirty page leaving the document gets the browser's
  `beforeunload` warning, a clean one none; no page errors.
- **Red:** on main the check does not build (`FormBaseline`, `guardUnsavedChanges`, `confirmDiscard` do not exist).
  With the router's put-back removed, exactly "Keep editing: still on the form" and "asks again" fail.
  `page.close({ runBeforeUnload })` raises no dialog event in this Playwright (measured), so the reload case navigates.
- **Regression:** Playground locale-keys 23, i18n-gaps 10, entry-points 433, subpath, escape-in-modal 27,
  split-transition 26, device-fix 301, rerender-leak, testing-smoke 4 pass; Core, Components, Shell `tsc --noEmit`
  clean; Playground builds ("✓ Built").
- **Left to Reps TASK-151:** wiring the twelve edit pages (or recording an exemption) and the delete-and-leave check (a
  page clears its guard before it deletes and navigates). The human test plan runs on the device there.

## Device pass and rework (2026-11-29)

Reps (workouttracker-53) ran the human test on Android: Mi A2 Lite, Chrome, real taps and the phone keyboard, its
exercise form wired on branch task/TASK-151 against `44c2ebb`. Its headless `leave-guard.spec` was 5/5, and red with
the page wiring removed.

- **Passed:**
  - an untouched form left silently;
  - typed + bottom-nav tap asked "Zahodiť zmeny?", and Keep editing kept the page and the text;
  - the Android system back button asked, and Discard left;
  - a saved form left silently;
  - pull-to-refresh showed Chrome's own warning, and its Cancel kept the text.
- **Two framework findings, both fixed in `a5be120`:**
  1. After a refused bottom-nav tap, `BMobileAppShell` kept the refused tab lit. The microtask read did not help,
     because a listener registered before the router's runs its microtask before the router's listener.
  2. After a refusal, the next back press did nothing visible: popstate to the same hash and no `hashchange`. The
     refused tap had pushed an entry that `replaceState` turned into a duplicate of the form's.
  - **Fix:** a refused change is undone through history, never rewritten. The router stamps each entry's position in
    `history.state.birkoRouterIndex`. An unstamped entry (a link, a tap) is undone with `history.back()`, a back or
    forward step with `history.go()` by the difference, and leaving redoes it. The undo is a real `hashchange`, so the
    shell follows it (its microtask workaround is reverted). `navigate()` asks before it pushes.
  - `leave-guard-check` has 29 checks, with a `BMobileAppShell` around the page. On `44c2ebb` exactly the 6 new rows
    fail: the dead press after a refused link and after a refused back, the refused tab lit, and `navigate()` adding
    an entry.
- **Reps' own bug on the device:** the page read its baseline from the controls before the `b-*` inputs filled in. The
  `FormBaseline` doc and the README now say to take the baseline from the model you render.
- **Not tested:** the iOS Safari back-swipe (no iPhone connected).
- **Reps' note, not acted on:** `guardUnsavedChanges` needs the Router instance, which Reps builds in `app.ts`, where
  no page can import it, so Reps added a small router registry. A framework default (say, the last Router
  constructed) would spare each consumer that. That is a separate decision.
- **Re-test on `a5be120` passed (2026-11-29)**, same phone, browser and input as the first pass; Reps' full E2E 258/258 in
  both lanes on this build (Reps never touches `history.state`).
  - A refused tab tap keeps Plány lit: the undo fires `popstate` / `hashchange` to `#/`, then back to the form.
  - The next back press asks at once (no dead press), and is undone the same way.
  - Back, Keep editing, back again asks again; Discard lands on `#/library`, the previous page.
  - Every earlier pass holds: untouched and saved leave silently; pull-to-refresh warns; Discard does not save.
- **iOS pass on `a5be120` (2026-11-29), run by the user:** iPhone 13 mini, Safari, Reps task/TASK-151 served over the
  tailnet (`tailscale serve`, HTTPS).
  - An untouched form leaves on a back-swipe with no dialog.
  - Typed + back-swipe asks "Zahodiť zmeny?"; Keep editing keeps the form and the text.
  - A second swipe asks again at once.
  - Discard lands on the exercise list, nothing saved.
  - After a refused Dnes tap, Plány stays lit.
- **Signed off by the user, 2026-11-29.** Released together with TASK-605 and TASK-782 as one v0.5.11 (the user's
  choice), so it is merged and tagged when those two are signed off; it closes at that merge.
- **Status (superseded by the line above):** the human test plan is complete on Android and iOS; ready for the user's sign-off; then merge and tag as v0.5.11 with TASK-605 and TASK-782. Reps wires its
  other 11 pages after the tag.
- **v0.5.11 widened (the user, 2026-11-29):** all five of TASK-602, 605, 782, 974 and 954 in one tag, after the Slovak
  read (782), the keyboard test (974) and the screen-reader test (954).

**Merged 2026-11-29:** Birko.Web `1cfaa11`, tag v0.5.11 (local, not pushed).

## Closed 2026-12-01

verify → done, the user's call: every Human test plan step passed and Birko.Web v0.5.11 is merged. The unticked criteria are the consumer half, owned by Reps TASK-151.
