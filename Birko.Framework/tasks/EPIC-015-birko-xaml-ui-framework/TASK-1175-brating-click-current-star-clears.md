---
id: TASK-1175
parent: EPIC-015
status: done
priority: P2
assignee: ai
created: 2027-01-01
depends-on: []
blocks: []
findings: []
---

# BRating: an opt-in "click the current star to clear the rating"

## Context

Requested by the Latent session on 2027-01-01, for Latent's star rating task (its TASK-036, decision D17; its owner decided
to ask the framework rather than work around the control). Builds on [[TASK-1151]] (BRating, signed off 2026-12-31).

Today `BRating.Pick(value)` returns early when `value == EffectiveValue`, so a click on the current star raises nothing and
marks the press handled.

**Asked for:**
1. An opt-in property, off by default, so the web twin's behaviour stays the default (name ours, e.g. `AllowClear`).
2. With it on, a left click on the star equal to the current `Value` sets `Value` to 0 and raises `ValueChanged` with
   `NewValue` 0.
3. Keyboard: our call. Latent clears with its own 0 key at window level, so nothing is required.
4. The automation peer still announces "Not rated" after a clear.

**To decide before building:** whether the web `b-rating` gets the same option, for parity (EPIC-015's parity list), or the
desktop option is recorded as a divergence.

## Acceptance criteria

- [x] The property exists, off by default; with it off, behaviour is unchanged (pinned)
- [x] With it on, clicking the current star clears to 0 and raises `ValueChanged` (0); clicking another star still sets it
- [x] The automation peer reads "Not rated" after a clear
- [x] Parity decided: web twin given the option, or the divergence recorded in PARITY.md
- [x] Gallery's Rating card shows it, for the human test

## Outcome (2027-01-01) — built on both controls (the user's decision), signed off

**Desktop.** `BRating.AllowClear`, off by default. With it on, a left click on the star equal to the current value picks
0: `Value` becomes 0, `ValueChanged` is raised with `NewValue` 0, and the automation peer announces "Not rated". The keys
never clear, because the clear is in the pointer handler only. Latent clears from the keyboard with its own key.

**Web** (Birko.Web v0.5.30, tagged locally; task commit `9370353`, merged in `2be4462`). `b-rating` `allow-clear`. A
checked radio sends no `change`, so the label's click is read. It clears to an empty value with one `change`
(`{name, value: ""}`). Space on the focused radio clicks the radio, never its label, so it does not clear.

Parity is kept: `PARITY.md`'s b-rating row names both, and `Birko.Xaml.Avalonia/CLAUDE.md`'s BRating entry is updated.

**Tests**

| Side | Tests | Covers |
|---|---|---|
| Desktop (`BRatingTests`) | 2 | with the option: clear to 0, `ValueChanged` (3 → 0), "Not rated", another star still picks, Space does not clear; without it (off by default): a click on the current star changes nothing |
| Web (Playground `rating-smoke`) | 5 | the clear, the one empty change, another star picks, a click on the radio itself does not clear, without the attribute nothing changes |

**Proof:**
- desktop, *no clear in the pointer handler*: the `AllowClear` test fails; the off-by-default test is a contract pin;
- web, *the label handler disabled*: 2 of the 5 fail (110 of 112).

**Regression:** Avalonia 540 of 540; Playground verify with every smoke, 0 failing checks.

**Sign-off:** the user ran the human test plan on both, the Gallery's Rating card and the Playground's "Rating — click the
current star to clear", on 2027-01-01; both passed.

## Human test plan

In the Gallery's Rating card, on the example with the option on: click a star, then click the same star; the rating clears
and reads "Not rated". On an example with the option off, clicking the current star changes nothing.

Convention gate: full /verify-conventions + verify-birko-conventions run 2027-01-01; 2 findings, both fixed in this change (Birko.Xaml.Avalonia/CLAUDE.md BRating entry, Recent Updates entry); 0 nullable warnings in the changed files
