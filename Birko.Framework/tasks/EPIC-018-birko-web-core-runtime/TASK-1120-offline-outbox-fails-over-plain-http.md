---
id: TASK-1120
parent: EPIC-018
feature: FEATURE-018
status: done
priority: P1
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
related: [TASK-198, TASK-199]
findings: [FIELD-1120]
pr: null
github-issue: null
jira-key: null
---

# Over plain HTTP the offline outbox cannot queue a write, and the save throws

## Context

Found 2026-12-23 on the user's iPhone while running FEATURE-018's device checks for TASK-198 and TASK-199, on a test page
served over plain HTTP from the LAN (`http://192.168.1.9`). A save whose connection died never reported anything, even
without locking the screen. Probes on the phone narrowed it: a bare `fetch` with `AbortController` rejected at 3.1 s
(`AbortError`), timers ran, IndexedDB opened in 20 ms, and **`ActionQueue.enqueue` threw `TypeError: crypto.randomUUID is
not a function`**. `crypto.randomUUID` exists only in a secure context (HTTPS or `localhost`), so over HTTP:

- **the outbox could queue no write at all**: `ActionQueue.enqueue` minted its entry id with `crypto.randomUUID()`;
- **`ApiClient` let the failure escape**: `_queue` awaited `onQueueAction` unguarded, so `post` / `put` / `patch` /
  `delete` threw instead of returning their envelope, leaving the write neither sent, queued nor reported;
- **`b-file-upload` could not add a file**, for the same id.

Production over HTTPS is unaffected; an intranet tool or LAN install over HTTP lost every offline write.

## Acceptance criteria

- [x] One id helper in Birko.Web.Core, `randomId()`: `crypto.randomUUID()` where it exists, else the same RFC 4122
      version-4 id from `crypto.getRandomValues` (every context has it); used by `ActionQueue` and `b-file-upload`.
- [x] A queue hook that throws makes the call return `{ ok: false, status: 0 }` (not queued), logged, never an exception.
- [x] Unit tests: the fallback returns valid, distinct v4 ids with `randomUUID` absent; the throwing hook online and
      offline gives the envelope. The `ApiClient` tests fail on the old code.
- [x] On a real iPhone over plain HTTP, a write queues and syncs (FEATURE-018's device checks).

## Outcome (2026-12-23)

`Birko.Web.Core/src/random-id.ts` (exported), used by `ActionQueue.enqueue` and `b-file-upload`. `ApiClient._queue`
catches a throwing `onQueueAction` and returns the unsent envelope, with a `console.error` naming the write.
`random-id.test.ts` (3: the API is used where present; 200 ids valid v4 and 1,000 distinct without it) and two
`api-client.test.ts` tests (online after a network error, and offline). **`npm test` 40/40; the two `ApiClient` tests
fail on the old code (38/40).** Type checks clean; Playground `verify` 0 failing.

**On the device (the user's iPhone, Safari, plain HTTP, 2026-12-23):** a direct outbox write succeeded, then TASK-198's
and TASK-199's checks passed through the outbox (see those tasks). Before the fix the same page could queue nothing.

## Human test plan

- [x] (passed 2026-12-23, by the user, iPhone Safari over `http://192.168.1.9`) A write that cannot be sent is queued and
      later synced, and an outbox write works, on a page served over plain HTTP.
