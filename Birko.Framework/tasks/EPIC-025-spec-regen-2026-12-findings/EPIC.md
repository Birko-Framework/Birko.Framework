---
id: EPIC-025
# status — one of: planned, in-progress, done, cancelled
status: in-progress
created: 2026-12-23
owner: ai
affects: [Birko.Data.SQL, Birko.AI, Birko.Data.Migrations, Birko.Data.Repositories, Birko.Rules, Birko.Data.Aggregation]
# kind: omit for a normal epic; `review-intake` marks the epic a review pass was filed into
kind: review-intake
# source: review-intake epics only — the pass that produced the findings, plus where they came from
source: specs regen 2026-12-23 at bb2114be, committed 8433193f
---

# Spec regen 2026-12 findings

## Area of concern

The 2026-12-23 spec regen (17 areas written, one harvest agent per group of areas) reported suspected bugs: behaviour
read from the code that looks wrong, specced as it is. **None is measured**, so every task here starts by reproducing it
(rule 54) and either fixes it with a regression test or closes it with the evidence. The user chose to file all 11, and
three follow-ups from the same run: the views-and-aggregation full regen, three self-contradicting spec statements, and the
verify anchoring gap that hid views-and-aggregation's staleness.
