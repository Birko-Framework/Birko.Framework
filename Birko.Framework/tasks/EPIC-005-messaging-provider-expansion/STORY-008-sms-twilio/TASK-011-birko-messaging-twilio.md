---
id: TASK-011
feature: FEATURE-005
parent: STORY-008
status: todo
priority: P3
assignee: ai
created: 2026-05-28
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Implement Birko.Messaging.Twilio

## Context

Twilio SMS implementation. Introduces an `ISmsSender` abstraction in `Birko.Messaging` if not already present, then implements it over the Twilio REST API.

## Acceptance criteria

- [ ] `ISmsSender` abstraction exists in `Birko.Messaging` (added if missing)
- [ ] `Birko.Messaging.Twilio` shared project exists, registered everywhere
- [ ] `TwilioSmsSender` implements `ISmsSender`
- [ ] Settings descendant with account SID, auth token, default from-number
- [ ] Templated body via existing Razor / string-template pipeline
- [ ] Delivery status callback support
- [ ] xUnit tests (mocked HTTP client)
- [ ] CLAUDE.md / README.md / License.md / .gitignore

## Out of scope

- Twilio Voice / Video / WhatsApp

## Re-ranked (2026-12-07, the user's decision)

P1 → P3. No consumer needs this provider yet; it is built when one does, and that consumer's need sets its priority then.
