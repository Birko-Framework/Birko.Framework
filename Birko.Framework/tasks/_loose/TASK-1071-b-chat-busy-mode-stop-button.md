---
id: TASK-1071
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-06
depends-on: []
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# b-chat has no way to stop a running reply: its one button only sends, and only with text

## Context

Asked for by DraCode's session (dracode-f7) for DraCode TASK-250, 2026-12-06: a Stop button for a running Dragon
reply, in b-chat (the user's choice, per that session). b-chat's button lives in the shadow root and `_send` returns on
an empty input, so a consumer cannot turn it into Stop.

## Acceptance criteria

- [x] A busy mode: `busy` attribute and `setBusy(busy)`. While busy and the input is empty (or whitespace), the button
      reads the stop label (`ChatConfig.stopLabel`, else `bwc.chat.stop`, else "Stop") and a click emits `stop` (no
      detail), no `send`.
- [x] While busy with text typed, the button reads Send again and sends as today (DraCode queues messages sent while
      its agent answers). Enter always sends, never stops.
- [x] Not busy: unchanged. `disabled` wins over busy: no Stop on a disabled chat.
- [x] The accessible name follows the visible label; the button does not change width between the two labels.
- [x] `bwc.chat.stop` in en, cs, sk. README, the component table and Recent Updates say it.
- [x] A Playground check (busy + empty → `stop`, no `send`; busy + text → `send`; not busy → unchanged; disabled wins;
      Enter never stops), in build-and-test's browser-checks matrix.

## Human test plan

In the Playground: a b-chat set busy. With the input empty the button reads Stop; click it, `stop` is reported. Type a
letter: it reads Send, same width; clear it: Stop again. Enter with text sends. Not busy: Send as before.

## Done (2026-12-06, Birko.Web v0.5.21)

Signed off by the user in the browser demo. Birko.Web `1b26083` + `fb1d2d8` (CHANGELOG, versions), merged as `9fd81fe`,
tagged `v0.5.21`; Playground `ed4f581` (chat-busy-check 22/22 on the fix, 15/22 on v0.5.20). On the fix build:
i18n-gaps 10/10, locale-keys 26/26, locale-switch 51/51, a11y-name 43, rerender-leak passes. API.md has no b-chat
section, so the README carries it. Type-check runs in CI on push. DraCode told.

In use in DraCode TASK-250 (its PR 160); DraCode's session reports its human test passed in Chrome (Stop during a reply, back to Send, typing still sends), 2026-12-06.
