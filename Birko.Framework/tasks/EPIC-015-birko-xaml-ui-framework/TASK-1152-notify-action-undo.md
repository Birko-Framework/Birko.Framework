---
id: TASK-1152
parent: EPIC-015
feature: FEATURE-015
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# IDialogService.Notify with an action (Undo), as the web b-toast has, for Latent

## Context

FEATURE-015 D20 (the user, 2026-12-24). The web `b-toast` takes `action?: ToastAction` (label defaulting to `bwc.common.undo`), the undo-instead-of-confirm pattern of TASK-545; the desktop `IDialogService.Notify(message, variant)` has no action. Latent's photo workspace needs an undo toast. The notification store (PARITY.md `notifications/notification-store | missing`) stays out of scope. Ordered after the defect queue.

## Acceptance criteria

- [ ] An action overload on `IDialogService` / `DialogService.Notify`: a label (default the Undo text) and a callback, invoked once on click
- [ ] The toast stays long enough to use the action and is reachable by keyboard
- [ ] Tests; the gallery shows it; the PARITY.md `b-toast` row notes the action

## Outcome (2026-12-29)

**What was built.** `IDialogService.Notify(message, NotifyAction action, variant)`, the web's `b-toast` with an `action`.
- `NotifyAction` (Birko.Xaml.Core) is the action and its label.
- `DialogService` (Birko.Xaml.Avalonia) draws the message and an outlined button: `Label`, else the localized "Undo"
  (`bwc.common.undo`).
- The button's first click closes the toast and runs the action, once.
- The toast stays `ActionToastDuration` (10 s, as the web). It is paused while the pointer is on it or keyboard focus is
  inside it, and resumes with at least `ActionToastMinimumRemaining` (1 s, the web's minimum).
- The button is a tab stop with the Birko focus ring; Enter runs it.
- Its automation name says the action is available ("Photo deleted Undo is available.").

**Judgement calls**
- *A default interface member that refuses, not one that falls back.* Adding a plain member would break every
  implementation (BardStudio's test fake, Latent's stand-in). A default that called `Notify(message, variant)` would show
  the toast without its action, which is a quiet fallback. So it throws `NotSupportedException` naming the implementer.
- *Time on a `TimeProvider`* (`DialogService.Time`, the system clock by default). Measured: the headless platform runs
  `DispatcherTimer` on its render ticks, not real time. A first version timed with `DispatcherTimer`; its timing tests
  passed or failed by how often the test ticked. The tests now drive a manual clock.
- *Focus lost on close* (the web's `onFocusLost`, TASK-974) is not ported. A closed toast that held focus leaves focus
  where Avalonia puts it. Recorded for a follow-up if Latent needs it.

**Tests.** `Task1152ActionToastTests`, 7 cases:
- the default label, the automation name, one run on two clicks, and a custom label;
- keyboard reach and Enter;
- expiry at 10 s;
- a keyboard-focus pause, then the resume with the 1 s minimum;
- a hover pause, then the resume with what was left;
- an implementer without the member refuses by name;
- the `toast-action.png` baseline, reviewed.

Results:
- With `Pause()` made a no-op, exactly the two pause tests fail.
- The suite's scan required the capture to set its theme in its own body; fixed.
- Avalonia suite 537/537 twice; Xaml.Core 121/121.

**Also**
- PARITY.md's `b-toast` row notes the action.
- Docs: Birko.Xaml.Avalonia `CLAUDE.md` and `README.md`, `docs/xaml.md`; Recent Updates entry.
- Gallery: a Toast card (plain, and "Delete with Undo" with a log), the Gallery's first `DialogService` demo
  (Birko.Xaml.Gallery repo).

Human test plan not yet run: status `verify`.

## Human test plan

1. Open the Birko.Xaml gallery page for the control in light and dark themes and check it matches the web counterpart.
2. Use it with the keyboard only (focus ring, arrows, Enter/Space) and with the mouse.

## Sign-off

2026-12-31: the human test plan was run in the Birko.Xaml Gallery by the user, and passed.
