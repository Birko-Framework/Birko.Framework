---
id: TASK-1068
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-05
depends-on: []
blocks: []
related: [TASK-1058, TASK-1065, TASK-1066, TASK-1060, TASK-1070]
findings: []
pr: null
github-issue: null
jira-key: null
---

# keyboard-check's key-tip steps read a layer that is only closed between two levels, then crash the run

## Context

Found by the TASK-1065/1066 soak (2026-12-05). The ribbon key-tip block of the Playground's `keyboard-check.mjs` failed
in 5 of 30 runs under framework-build load and 4 of 6 at `PG_CPU_THROTTLE=4`:

```
FAIL a declared tab tip opens its tab (data; )
FAIL Escape goes back to the tab tips (S)
FAIL H opens Home and shows its commands' tips ()
```

The tab opened (`data`) but its tip `S` showed one step late. `settleTips` (TASK-1058) waits for a change, then for
60 ms without one; the first guess, a layer briefly closed between levels outlasting that window, did not hold up (see
Progress). Whether the check or b-ribbon is late is not known. Then `key(arrowTip)` pressed `undefined`,
read from badges that never appeared, and puppeteer threw `Unknown key: "undefined"`, ending the run 115 checks early.
That also kept the later blocks (TASK-1065's kanban, TASK-1066's carousel) from running at all.

## Acceptance criteria

- [x] The cause named, then `settleTips` (or b-ribbon, if it is the component) fixed.
- [x] `key()` with no key fails a named check and returns instead of throwing.
- [x] The key-tip block passes in 6 of 6 runs at `PG_CPU_THROTTLE=4`, and the full check runs to its end.

## Human test plan

N/A — a check-timing fix, covered by keyboard-check in CI and the throttled runs.

## Progress (2026-12-05)

- **Crash guard done** (Playground 1679fd6): a missing key tip fails `a key tip expected from an earlier step is there`
  and the run continues; every throttled run since ran to its end (266 checks).
- **Cause not named.** The closed-layer theory was tried (a closed layer counted only after 500 ms): still 3 of 6
  failing at 4x throttle, so it was reverted rather than adopted (rule 54). A trace of the layer states (logged per poll)
  then passed 11 of 11 traced runs at 4x, against 7 failures in the 12 untraced runs before, so either the trace's
  timing hides it or it needs load that was present then. In the passing traces every key switches the layer straight
  to its next tips (`open:1AHI` → `open:S`), with no closed or empty state in between.
- Next: capture the layer's states without per-poll logging (record in the page, print only on failure, as TASK-1060's
  trace), then fix. Until then the block fails some throttled and loaded runs; CI's runner has not shown it.

## Done (2026-12-06, Playground bf4a94b)

- **Cause, measured by a probe** (a tab tip pressed in the page, the layer read synchronously and per frame):
  `open:AH` → same task `open:` → 1 frame `open:` → 2 frames `open:S`. Selecting the tab sets `active`, the re-render
  morphs the layer's badges away while it stays open, and the command tips come two `requestAnimationFrame`s later.
  `settleTips` took that open, empty layer as settled once it held 60 ms, which two frames outlast under load: the
  logged failure exactly (Data active, no tips; Escape then hit the old level, and H found no tip). The earlier guess
  was a *closed* layer, which is why waiting on `closed` changed nothing.
- **Fix:** an open layer with no badges never counts as settled (bounded, 3 s).
- **Proof the check can fail:** with `requestAnimationFrame` slowed to 100 ms in the page, the old settle fails the
  three steps every run (`data; ` / `` / `S`), the new one passes them, and the whole check 266 of 266.
- **Measured:** plain 266 of 266; 6 of 6 at `PG_CPU_THROTTLE=4`, 0 failures. The layer's states stay recorded in the
  page (a MutationObserver, no polling) and are printed only when a key-tip step fails.
- **Found along the way, a b-ribbon race, filed as [[TASK-1070]]:** a key pressed inside those two frames acts on the
  tab level, and the pending frame then re-opens the mode the key ended.
