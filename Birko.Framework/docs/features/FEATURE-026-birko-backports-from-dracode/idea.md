---
id: FEATURE-026
created: 2026-12-23
owner: ai
# status: idea | review (built, sign-off pending) | done | dropped | superseded
status: done
---

# Birko framework backports from DraCode

> Stakeholder-readable. Backfilled on 2026-12-23 from [EPIC-019](../../../tasks/EPIC-019-birko-backports-from-dracode/EPIC.md), whose work was tracked only in `tasks/` (the
> [[roadmap]] DV5 finding). **Nothing here is reconstructed narrative**: the Problem section is the epic's own "Area of
> concern" text, and each decision row is one of its real stories or groups of tasks. See [decisions.md](decisions.md)
> § History log for what this backfill does and does not claim.

**In one sentence:** Generic sign-in, web and AI-agent code that the DraCode / KoboldLair app had to write for itself was moved into the framework, so every Birko app gets it; and the storage and AI-provider gaps DraCode hit while adopting it were fixed.

## Problem

Building the **DraCode / KoboldLair** consumer (`Consumers/DraCode`) left generic capability written app-side because
the framework did not provide it yet. A review on 2026-10-07 sorted DraCode's own auth code (and, separately, its web
client) into "DraCode policy — stays" and "generic — belongs in Birko". This epic is the framework-side home for the
generic part, as [[EPIC-016]] is for Reps.

A second review on 2026-10-08 covered the KoboldLair engine itself — the core library (`DraCode.KoboldLair`) and the rest
of the server — and produced STORY-060 and STORY-061. Two of its tasks are Birko defects found on the way, not
backports ([[TASK-536]], and the broadcast half of [[TASK-537]]).

The consumer side — deleting DraCode's local copy once the framework version ships — stays in DraCode as its
`EPIC-018` (adopt Birko framework upstreams); each task here names the DraCode task that adopts it. STORY-060/061 are
adopted by DraCode `EPIC-018 / STORY-040` (TASK-125 – TASK-140).

## Prototype

**N/A** — backfilled after the work shipped; nothing was prototyped, and inventing a prototype decision now would
misrepresent the record.
