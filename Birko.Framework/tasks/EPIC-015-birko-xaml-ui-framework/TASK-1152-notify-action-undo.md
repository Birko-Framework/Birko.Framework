---
id: TASK-1152
parent: EPIC-015
feature: FEATURE-015
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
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

## Human test plan

1. Open the Birko.Xaml gallery page for the control in light and dark themes and check it matches the web counterpart.
2. Use it with the keyboard only (focus ring, arrows, Enter/Space) and with the mouse.
