---
id: TASK-1083
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1081]
blocks: [TASK-1084]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Ignore and mask entity fields in events, per entity and per store

## Context

FEATURE-025 D9 (the owner asked for it per entity, set where the store is wrapped): a field can be left out of every
event, or recorded only as "changed" without its values (a password hash). An attribute on the model, and the same lists
given when wrapping a store whose model cannot be annotated. Applies to full, diff and snapshot payloads alike.

Decisions: D9 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] An ignored field never appears in a full, diff or snapshot event.
- [x] A masked field appears in a diff as changed with no old or new value, and in a full or snapshot event without its value.
- [x] The same lists given at wrapping time behave as the attributes.
- [x] Rebuilding (TASK-1085) leaves an ignored or masked field at its default; documented as the limit, also for undo (D13).

## Outcome (2026-12-29)

**What was built**
- `[EventIgnore]` and `[EventMask]` attributes, and `EventSourcingOptions { Ignore, Mask }`: the same rules as dotted
  property paths, given where the store is wrapped. All four wrappers and every `WithEventSourcing` overload take the
  options.
- Both combine into one `EventFieldPolicy`, resolved once per wrapper. A listed path that names no property, or one both
  ignored and masked, is refused there.
- *Full payload:* written from a copy (through the wrapper's serializer) with ignored and masked fields at their default
  (`Redact`). The stored entity keeps its values; only the event leaves them out.
- *Diff:* `EntityDiffer.Compute(before, after, policy)` skips an ignored field and records a changed masked one as `Set`
  with `Masked` and no values. It also redacts the whole values it carries (`RedactValue`): an object set whole, a list
  recorded whole, an added or removed item. Otherwise a masked field nested in a new item would leak through it.
- *Snapshot:* the same `Redact`; written by TASK-1085.
- *Rebuild limit:* applying a masked change changes nothing. A rebuild from the redacted full payload plus diffs leaves
  ignored and masked fields at their default, which the tests check and the docs state; the same holds for undo (D13).

**Judgement calls**
- *Cleared, not removed.* A redacted field is written with its default (a JSON null), not dropped from the payload. This
  works with any serializer. The value never appears, which is what D9 protects; ignored and masked read alike in a full
  payload.
- *Paths address list items by property* (`Members.Email` for every member), not one item.

**Tests.** `Task1083IgnoreAndMaskTests`, 4 cases:
- the policy from attributes at depth equals the lists' policy; wrong paths and both-lists are refused;
- the diff: ignored absent, masked with no values, nothing secret in the serialized diff, and the rebuild leaves defaults;
- whole values are redacted;
- the full payload through a real wrapper and event store carries no secret, by attribute and by list; a misspelled path
  is refused at wrap time.

Results:
- Without the wrapper's redaction and the differ's policy, 3 of 4 fail; the policy-rules test is a contract pin.
- EventSourcing 77/77. Composition, EventBus and EventSourcing.SQL build.

Respec: `store-decorator-composition` gains the requirement. Docs: Birko.Data.EventSourcing `CLAUDE.md`. Recent Updates
(the three oldest entries rolled, under the user's approval for these tasks).

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
