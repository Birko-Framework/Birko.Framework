---
id: FEATURE-025
created: 2026-12-12
owner: both
# status — one of: idea, review (built, sign-off pending), done, dropped, superseded
status: idea
---

# Event sourcing: record what changed and why, not only the whole record

> Stakeholder-readable. A project manager or end user should understand the problem and the proposed shape without reading any code.

## Problem

Asked for by FinStat (2026-12-12), first discussed in the framework session on 2026-12-05; the user's words are in
`docs/BRIEF.md`. When a store is wrapped with event sourcing, every change adds an event to a history. Today an
update event holds a copy of the whole record after the change, labelled only "Updated", and nothing says why the
change happened.

That is too coarse for FinStat's company monitoring. It has 98 kinds of change notice ("name changed", "VAT
registration removed"), and wants to read them from one history per company instead of writing its own change rows.
From whole-record copies it would have to compare every pair of versions itself, and a re-import of unchanged data
would add a copy each time and flood the history. It also cannot tell an import from a manual edit, or which
register and filing a change came from.

It also matters for size: a whole copy per change grows with record size times number of changes.

No product uses the event-sourcing wrapper today (Symbio and DraCode include the code but do not call it), so changing
what an update event can hold disturbs nobody, and both changes are opt-in.

## Proposed shape

Grilled 2026-12-12; see decisions.md.

- **What an update holds, chosen per store:** the whole record (today's behaviour, the default) or only what changed,
  with each changed field's old and new value. Fields inside nested parts are followed, and items in lists are matched
  by their identity, so the history says "address added" or "this address's street changed", not "item 2 changed". An
  update that changes nothing real adds nothing. Rebuilding a record from its history applies the changes in order,
  helped by a full copy every 100 updates.
- **Why it changed, optional:** code can wrap a block of work in a named cause ("RPO import, batch 42, filing X"), and
  every change inside it is recorded under that name with those details. Operations sent as commands are named after
  the command automatically. Only details marked for recording are kept, and fields such as a password can be left
  out of the history or recorded only as "changed".
- **Undo, later:** everything one cause did can be reversed (a bad import batch, say), with a conflict check
  where something changed the same field since, and a record can be restored to an earlier version. Built after
  the above has shipped.
- **Not included:** a history that records only which operation was called. It could not show what changed, and
  rebuilding would mean re-running code that may since have changed.

## Open questions distilled from the grill

The grill resolved every question it raised — see decisions.md.

| id | question | type | blocked-by | state | claimed-by |
|----|----------|------|------------|-------|------------|
| Q1 | Three modes (full, diff, method name) or one full/diff switch plus a separate cause? | decision | — | resolved → D1 | — |
| Q2 | How is a record rebuilt from a history of changes? | decision | Q1 | resolved → D2 | — |
| Q3 | Where does the "before" come from on a single update? | decision | Q1 | resolved → D3 | — |
| Q4 | Which fields never count as a change? | decision | Q1 | resolved → D4 | — |
| Q5 | Does the framework produce FinStat's 98 typed notices? | decision | Q1 | resolved → D5 | — |
| Q6 | What does a change look like, including nested parts and lists? | decision | Q1 | resolved → D6 | — |
| Q7 | How does each event say whether it holds a whole record, a change or a periodic copy? | decision | Q1 | resolved → D7 | — |
| Q8 | How does the cause reach the history? | decision | Q1 | resolved → D8 | — |
| Q9 | How are secrets and personal data kept out of it? | decision | Q8 | resolved → D9 | — |
| Q10 | What happens on an update that changes nothing? | decision | Q4 | resolved → D10 | — |
| Q11 | Where does the cause's name go, without losing whether it was a create, update or delete? | decision | Q8 | resolved → D11 | — |
| Q14 | How would an action be reversed? | decision | Q1, Q6, Q8 | resolved → D13 | — |
| Q12 | What does an event hold today, and what changes on every save? | research | — | resolved — events carry a free-text type and an unused metadata slot; version, created/updated times change on every save | — |
| Q13 | Does any product use the wrapper today? | research | — | resolved — Symbio and DraCode include it but never call it | — |

**Fog** — concerns not yet precise enough to state as a question:

- How the event-bus bridge's subscribers read a change event, once they get one instead of a whole record.

## Out of scope (initial)

- A "method name only" history (D12).
- FinStat's own typed notices: they are FinStat's rules over the recorded changes (D5).

## Prototype

Pending
