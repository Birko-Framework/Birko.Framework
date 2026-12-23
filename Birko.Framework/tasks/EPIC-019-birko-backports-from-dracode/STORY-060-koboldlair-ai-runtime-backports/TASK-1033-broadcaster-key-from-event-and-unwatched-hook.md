---
id: TASK-1033
parent: STORY-060
feature: FEATURE-026
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# KeyedEventBroadcaster: take the key from the event, and a hook for an event nobody watches

## Context

Asked for by DraCode (session dracode-9f, approved by its user; the Birko user agreed to take it 2026-12-01) so DraCode
TASK-131 can delete `KoboldRunEventSource` and use [[TASK-533]]'s `KeyedEventBroadcaster<TKey, TEvent>`. Two things it
still does that the broadcaster does not:

1. **Key from the event.** DraCode publishes `KoboldRunEvent`s that carry their `RunId`. Use:
   `new KeyedEventBroadcaster<Guid, KoboldRunEvent>(keyOf: e => e.RunId)`, then `Publish(evt)`.
2. **Adopting an unwatched key.** DraCode TASK-184: a run registry adopts every run nobody registered, at its
   `RunStartedEvent`, and must receive that event. Today an event for a key with no subscriber is discarded, so the
   adopter cannot see the event that told it to adopt.

DraCode does not need the sequence copied onto `TEvent`; `LiveEvent.Sequence` is enough.

## Acceptance criteria

- [x] An optional constructor argument `Func<TEvent, TKey>? keyOf`, and `bool Publish(TEvent @event)` routing by it;
      without a selector it throws `InvalidOperationException`. `Publish(key, event)` is unchanged
- [x] `Action<TKey, TEvent>? Unwatched` is called synchronously, outside the broadcaster's locks, when `Publish`
      finds no subscriber for the key. If it subscribes, the same event is delivered to the new subscriber (sequence 1
      on a fresh key) and `Publish` returns `true`; if not, the event is discarded and `Publish` returns `false`
- [x] An exception from the hook is swallowed (`Publish` still never throws for it)
- [x] Re-entrancy: a `Publish` from inside the hook, on the same thread for the same key, does not call the hook
      again. The rule is documented on the property
- [x] Concurrency is documented: `Publish` still never waits on another thread, so the hook may run concurrently for
      one key and must be idempotent; each event is delivered at most once per subscriber
- [x] `tests/Birko.EventBus.Tests/KeyedEventBroadcasterTests.cs` covers: routing by selector; no selector throws; the
      hook subscribes and the subscriber gets the event as sequence 1; the hook declines and `Publish` returns false;
      a throwing hook is swallowed; no hook call when a subscriber exists; the hook is called again once the key was
      forgotten; concurrent first publishes on one key, with no duplicate delivery and no deadlock; the re-entrant
      publish. Each new test seen red before the change
- [x] `Birko.EventBus/CLAUDE.md`'s Live row and `CLAUDE.md` § Recent Updates describe the API

## Out of scope

- Copying the sequence onto `TEvent` (not needed by DraCode).
- DraCode's adoption (DraCode TASK-131 / TASK-184).

## Human test plan

N/A — fully covered by automated tests; the broadcaster has no UI, and DraCode's adoption is DraCode's own test.

## Implementation plan

1. Tests first in `KeyedEventBroadcasterTests.cs`, against the API above; see them fail to compile, then stub the API
   and see each fail on behaviour.
2. `KeyedEventBroadcaster`: `keyOf` constructor argument; `Publish(TEvent)`; `Unwatched` property. `Publish(key, e)`
   delivers as now; on no subscriber, unless this thread is already inside the hook for this key, it calls the hook
   (try/catch) and tries delivery once more, without the hook.
3. Re-entrancy mark: a `[ThreadStatic]` list of (broadcaster, key) pairs being adopted on this thread.
4. Docs: the property's remarks, the EventBus CLAUDE.md row, Recent Updates.

## Outcome (2026-12-01)

Built test-first. The new suite is `tests/Birko.EventBus.Tests/KeyedEventBroadcasterKeyOfAndUnwatchedTests.cs`; the
TASK-533 file is untouched. It failed to compile first; against a stub of the API, 9 of 13 failed on behaviour. Of the 4
that passed against the stub, two pin unchanged behaviour. The other two (a throwing hook is swallowed; no hook call
while subscribed) were proven by breaking the implementation: rethrowing turned the swallow tests red, and calling the
hook unconditionally turned the subscribed-key test red. Both breaks were restored byte for byte.
`Birko.EventBus.Tests` passes 147/147 and `Birko.Communication.SSE.AspNetCore.Tests` 8/8 (the other broadcaster user).
The other six projects importing Birko.EventBus build.

**Close-gate review (code-review, medium), 9 findings.**
- Fixed:
  - The concurrency advice: `GetOrAdd(key, factory)` alone can run the factory, and so subscribe, on every racing
    thread. The remarks now give a `Lazy` inside `GetOrAdd`, and the concurrent test uses that and asserts exactly one
    subscriber.
  - "Sequence 1" now holds only with one publisher per key; with racing publishers the announcing event can be later.
    Documented.
  - A `keyOf` returning null throws `InvalidOperationException` naming the selector, and `Publish(key, event)` with a
    null key returns false rather than throwing out of `Dictionary`.
  - Swallowed hook failures are counted in a new `UnwatchedFailures`, and the catch is `Exception`.
  - An `async` hook is documented as unsupported (it returns at its first await).
  - The ambiguous `<see cref="Publish"/>`.
  - The concurrent test's deadlock assertion, which asserted nothing.
- Documented, not changed: an event published after `Complete(key)` calls the hook, since a completed key is not
  remembered. Remembering every completed key would grow without bound, and DraCode adopts only at a run's start event.
  The remarks say the hook must decide from the event.
- Kept: on a broadcaster whose `TKey` and `TEvent` are the same type, `Publish(x)` compiles and throws without a
  selector. That is the one-argument API DraCode asked for, and the message names the fix.
