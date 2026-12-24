---
id: TASK-1149
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [FIELD-1149]
pr: null
github-issue: null
jira-key: null
---

# The authorization-code grant: decide whether its scope is narrowed to what the user holds, as device approval now is

## Context

Raised with TASK-1148. `AuthorizationEndpointHandler` narrows the requested scope to the client's allowed scopes (and the
server's supported ones); the signed-in user's consent then covers that scope. Since TASK-1148 a device approval narrows
the scope to the approver's own (`ResolveUserScopes`). Whether `/authorize` should do the same is a design decision.

## Acceptance criteria

- [ ] Decide (the user), and record it, whether an authorization code's scope is narrowed to the user's own scopes
- [ ] If yes: the same `ResolveUserScopes` option applies to `/authorize`, with tests; if no, the reason recorded

## Human test plan

N/A — fully covered by automated tests.
