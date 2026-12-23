---
id: TASK-1099
parent: STORY-038
feature: FEATURE-016
status: done
priority: P1
assignee: ai
created: 2026-12-18
depends-on: []
blocks: []
related: []
findings: [FIELD-1094]
pr: null
github-issue: null
jira-key: null
---

# A disabled `b-button` lets the tap fall through to whatever is behind it, and cannot say why it is disabled

> **Filed from WorkoutTracker TASK-163 on 2026-12-18**, following the 2026-10-14 move rule (TASK-600/602/605): the
> Birko.Web change is tracked here, and WorkoutTracker TASK-163 stays open as the Reps adoption and device check.
> Every TASK / FEATURE id below that is not this one is **WorkoutTracker's**.

## Context

Found on Reps' device pass of 2026-08-10 (WorkoutTracker TASK-160). `:host([disabled]), :host([loading])` set
`pointer-events: none` on the host (`Birko.Web.Components/src/inputs/b-button.ts`), so a tap on a disabled button is
not absorbed by it: it lands on the layout behind it. Playwright's trace, clicking a disabled button:

```
locator resolved to <b-button disabled class="log" id="light-done">
  - <div class="entry light">…</div> intercepts pointer events
```

Nothing happens and nothing is said, so a user cannot tell a deliberately disabled control from a broken app. The
owner's report was hedged for exactly that reason: *"the buttons were not responding or some form check maybe was not
validating"*. Reps meets it on a gate that works as designed: "Hotovo" on a timed step stays disabled until the hold
timer has been run and stopped, and nothing on screen says so.

A consumer cannot fix it from outside: the host refuses the pointer, so no listener the consumer adds can run.

## Decision 2026-12-18 (the user)

Asked in the WorkoutTracker session. **The button itself shows the reason**: a `disabled-reason` attribute, shown in a
small bubble at the button when a disabled button is tapped (options weighed: an event only, with each consumer
rendering its own hint; a toast, which appears away from the button and which Reps does not use).

## Change

- **The host absorbs the tap.** The host stops being `pointer-events: none` when disabled or loading; the inner
  `<button>` keeps native `disabled` and gets `pointer-events: none`, so the hit lands on the host and no `:hover`
  style runs. A capture-phase `click` guard on the host, registered before any consumer listener, stops the event
  (`stopImmediatePropagation` + `preventDefault`) while the button is disabled (`boolAttr('disabled')`, which folds in
  a disabled `<fieldset>`) or loading. That replaces what the host's `pointer-events: none` protected: consumer
  listeners on the host never run for a disabled button, and neither does a programmatic `.click()`.
- **`disabled-reason`** — when set, the guard fires a cancelable `disabled-press` event `{ reason }` (composed,
  bubbles). Not cancelled → the button shows the reason in a bubble anchored above it (below when there is no room),
  in the top layer (`popover="manual"`) so a scroll container or sticky bar does not clip it. It closes after a few
  seconds, on the next tap anywhere, or on scroll. Without `disabled-reason` the tap is absorbed and nothing is shown.
- **Assistive technology** — the reason is also rendered as visually hidden text in the shadow root and linked from the
  inner button by `aria-describedby`, so a screen reader announces it with the dimmed button. The bubble is a
  `role="status"` live region.
- No change to the disabled look, and no new focus behaviour: the inner button stays natively disabled, so it is not
  focusable.

## Acceptance criteria

- [x] A tap on a disabled or loading `b-button` no longer reaches the element behind it, and no `click` listener on the
      host or above it runs.
- [x] With `disabled-reason`, the tap shows the reason in a bubble at the button; `disabled-press` fires first, and
      cancelling it suppresses the bubble.
- [x] The reason reaches assistive technology through `aria-describedby` on the inner button.
- [x] The disabled look is unchanged and the disabled button is still not focusable.
- [x] A disabled `<fieldset>` around a `b-button` still blocks its click.
- [x] The bubble's colours come from `--b-*` tokens and are readable in light and dark.
- [x] A Playground check covers the absorbed tap, the bubble, the cancelled event and the fieldset case.
- [x] The component inventory row in `Birko.Web.Components/CLAUDE.md` lists `disabled-reason` and `disabled-press`.

## As built (2026-12-18)

Two departures from the Change section above, both found while building it:

- **The reason is shown on `pointerup`, not on `click`.** `b-button` is form-associated, so with `disabled` set the
  browser suppresses its click exactly as on a native disabled `<button>`; a click-based reason never fired. Pointer
  events are still delivered, in Chromium and in WebKit (Reps' `webkit-mobile` lane, iPhone 13 profile). The capture
  click guard stays for `loading`, which is not the disabled attribute and is clicked normally.
- **The bubble is the catalogue's own `b-tooltip`** in its anchored mode (`showFor`, a top-layer popover) rather than a
  new popover in `b-button`. Its colours are `--b-tooltip-bg` / `--b-tooltip-text`: about 12:1 in light, 14:1 in dark.
  The tooltip and the reason spans are rendered only on a button that has a `disabled-reason`.

Behaviour change for consumers' test suites: a Playwright click on a disabled `b-button` used to retry until the button
was enabled, because the host refused the pointer. It now lands at once and does nothing, so a spec that clicked a
briefly disabled button and relied on that wait must wait for it to be enabled first. Reps had one
(`week-realign.spec.ts`); its full suite is otherwise unchanged. Mention it in the CHANGELOG entry for the release.

Checks: Playground `button-disabled-reason-check.mjs` 20/20 (12/19 against the old button, the fall-through visible as
`behind`); `entry-points-check`, `verify.mjs`, `keyboard-check`, `focus-ring-check`, `device-fix-check`,
`a11y-*` and `rerender-leak-check` pass; `webkit-check` 103/104 with only the known TASK-467 item.

## Out of scope

- Using the attribute in Reps: WorkoutTracker TASK-163.
- Disabled-state explanations on other controls (`b-select`, `b-switch`, …). File them separately if a consumer needs one.

## Human test plan

- [x] On a phone (iOS Safari and Android Chrome), in the Playground: tap a disabled button with a reason. The reason
      appears at the button, is readable, and nothing behind the button reacts. Repeat in dark theme.
  - [x] **Android Chrome — passed 2026-12-20** (Xiaomi Mi A2 Lite, Android 10, Chrome 158, over USB). The Playground
        was served from the PC (`adb reverse`), and each fixture was put on the page through DevTools: a button inside a
        full-width panel that logs every click it hears. Each tap was a real touch (`adb shell input tap`), not a
        script-made event:
        - enabled (the control case): the button heard it, and so did the panel behind it;
        - disabled with `disabled-reason`, light theme: only `disabled-press` fired, and the bubble showed
          "Run the timer first." above the button (bubble colours #1E293B / #E2E8F0), with the reason linked through
          `aria-describedby`; the panel behind heard nothing;
        - disabled with `disabled-reason`, dark theme: the same, with the bubble at #0F172A / #E2E8F0, readable;
        - inside a disabled `<fieldset>`: the same as the disabled case;
        - `loading`: nothing heard and no bubble;
        - disabled without a reason: nothing heard and no bubble.
        One thing to note: in dark theme the disabled button's own label has low contrast (dark text on dimmed blue).
        This is the existing disabled look, which the task deliberately leaves unchanged.
  - [x] **iOS Safari, light theme — passed 2026-12-22**, by the user, with real taps on an iPhone over Wi-Fi. A temporary
        Playground page (not committed) held the same cases, each button inside a panel logging what it heard: enabled →
        button and panel; disabled with a reason and inside a disabled fieldset → the bubble "Run the timer first." and only
        `disabled-press`; loading and disabled without a reason → nothing. The page's own theme switch misbehaved on the
        phone (a fault of the test page, not of b-button); dark theme was then checked by opening the page in dark from its URL.
  - [x] **iOS Safari, dark theme — passed 2026-12-22**, by the user: the bubble shows and reads on the dark background.
