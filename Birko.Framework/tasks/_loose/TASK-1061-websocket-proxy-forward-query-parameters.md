---
id: TASK-1061
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: verify
priority: P2
assignee: agent
created: 2026-12-04
depends-on: []
blocks: []
related: [TASK-542, TASK-569]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Communication.WebSocket: the proxy forwards named client query parameters upstream

## Context

Asked for by DraCode (its TASK-140, moving the KoboldLair client host's /dragon and /wyvern proxies onto
`MapWebSocketProxy`). The user chose "build it, refuse collision" (2026-12-04). A reconnecting browser resumes its Dragon
session with `?sessionId=`, and `MapWebSocketProxy`'s upstream URI was fixed per endpoint, so only the credential could
reach the upstream.

## Acceptance criteria

- [x] `WebSocketProxyOptions.ForwardQueryParameters` (empty by default) names client query parameters passed upstream:
      each non-empty value, URI-escaped (name and value), after the upstream URI's own query and before a QueryString
      credential; absent or empty ones are left out; a repeated parameter keeps its non-empty values in order.
- [x] Under the QueryString transport a name equal to `CredentialQueryParameter` (case-insensitively, as ASP.NET reads a
      query) is refused at `MapWebSocketProxy`, so a client cannot send a second credential. Under the Header transport
      it is an ordinary parameter. A blank name is refused.
- [x] Tests (`Task1061ForwardQueryParametersTests`, real Kestrel upstream and proxy): a named parameter arrives escaped,
      an unnamed one and an empty one do not, the upstream query and credential stay; nothing forwarded by default;
      repeated values; Header transport; the two refusals. Without the change they do not compile; with it the suite
      passes 107 of 107.
- [x] README, project CLAUDE.md and Recent Updates.

## Human test plan

N/A — fully covered by automated tests (the tests run a real upstream and proxy over sockets). DraCode exercises it end to
end when TASK-140 lands.
