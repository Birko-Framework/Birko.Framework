---
id: TASK-466
parent: null
feature: FEATURE-001
# status: done | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: todo
priority: P2
assignee: ai
created: 2026-09-19
depends-on: []
blocks: []
related: [TASK-001, TASK-035, TASK-136]
findings: [FIELD-007]
pr: null
github-issue: null
jira-key: null
---

# Firefox shows no validation bubble for an invalid `b-*` control, and logs an error instead

Found by running [[TASK-001]]'s sixteen-week-old *"Verify in Chromium + Firefox"* item, which had sat
unrunnable because `verify.mjs` launches Chromium only.

## What happens

A `<form>` containing an invalid form-associated `b-*` control, with a real `type="submit"` button:

| | submit suppressed | native validation bubble | console |
|---|---|---|---|
| Chromium | yes | **shown** | clean |
| Firefox | yes | **never shown** | `Error: The invalid form control with name='x' is not focusable.` |

The **correctness half agrees** — both engines refuse to submit, which is what
`form-assoc-smoke` § 8i asserts and it passes in both (113/113 for `bare-smoke` in both engines too).
What differs is that Firefox cannot focus the control in order to show its bubble, because the
focusable element lives inside a **shadow root**, so it gives up and logs.

⚠ **Measured, after getting it wrong first.** The obvious reading is that the harness positions its
test forms at `left:-9999px` and an off-screen control is not focusable. That is not it: a probe that
built the same form **on-screen** produced the error identically — 2 errors for 2 forms, one
off-screen and one visible, both with `submitted: false`. The cause is the shadow boundary, not the
position.

## Why it matters

The user sees the form **do nothing**. No bubble, no focus jump, no message — just a Save button that
does not save. In Chromium the same page explains itself.

`form-assoc-smoke` § 8i already names this population precisely: *"A page that wrapped `b-*` in a
`<form>` with a real `type="submit"` button and did its own validation in the submit handler used to
get that handler called unconditionally… Now the browser refuses first and the handler never runs."*
On Firefox such a page additionally has no native fallback to fall back to.

**Consumers using `b-form` are unaffected** — `validate()` renders its own errors (TASK-136), which is
most of this family's surface. The exposed population is a raw `<form>` relying on native constraint
validation.

## Options, none of them free

1. **`setValidity`'s third argument.** `ElementInternals.setValidity(flags, message, anchor)` takes an
   *anchor* element — the thing the browser focuses and points the bubble at. If the components pass
   their inner control as the anchor, Firefox may be able to resolve it. **Measure whether Firefox
   honours an anchor inside a shadow root before building anything on it**; if it does, this is the
   fix and it is small.
2. **Render the message ourselves** when the browser will not, which is what `b-form` already does —
   but doing it in the control means deciding where it goes in `bare` mode, which has no error row by
   construction ([[TASK-001]]).
3. **Document it and leave it**, pointing consumers at `b-form` or `novalidate` + their own messages.
   Cheapest, and the least honest of the three if option 1 turns out to work.

## Acceptance

1. Option 1 is **measured first**, in Firefox, before any option is chosen — the whole task turns on
   whether an anchor crosses the shadow boundary there.
2. Whatever is chosen, `cross-engine-check.mjs` stops allow-listing the message by name. It is
   currently excused there *because this task exists*; an allow-list entry that outlives its task is
   the thing this family keeps recording as a stale blanket.
3. The behaviour is pinned per engine. Both engines suppressing the submit is the half that already
   works and must keep working — a fix that restores the bubble by making the form submittable would
   be a regression, not a fix.

## Out of scope

- Chromium's bubble content or styling.
- `b-form`'s own error rendering, which is unaffected and is the recommended path.

## Outcome (2026-12-22)

**Option 1, measured first (acceptance 1).** The controls already passed their inner control as `setValidity`'s anchor,
and Firefox still logged. A minimal form-associated element, Firefox 155 and Chrome, a real click on a real submit
button: anchor only → Firefox logs "is not focusable" (Chrome clean); the anchor plus ANY focusable host (`delegatesFocus`,
host `tabindex=-1`, or `tabindex` set only on the `invalid` event) → clean, and focus on the anchor, also when the anchor
is not the first focusable element. Both engines refused the submit in every variant. So the anchor does cross the
shadow boundary in Firefox, once the host itself is focusable.

**The fix:** `FormControlComponent` listens for `invalid`, which the browser fires on each invalid control BEFORE it
focuses the first one, and gives the host `tabindex=-1` (unless it has its own); it comes off when focus leaves the
control. Nothing outside validation changes. Removing it on a timer instead dropped Chrome's focus to `<body>`
(measured). **`delegatesFocus` was built first and rejected by the review:** it sends label clicks and `host.focus()` to
the FIRST focusable element (`b-qty-stepper`'s minus button, a chip's remove button, `b-color-picker`'s swatch) and pulls
focus on any click inside a control (`b-markdown-editor`'s preview onto Bold).

**Found on the way, same defect:** `formAnchor()` must return a focusable element, and four controls anchored on a wrapping
`div` that no engine can focus (Chrome logged "not focusable" too): `b-tag-input`, `b-sortable-picker`, `b-rating`,
`b-country-select`. Each now anchors on its input (`b-rating` its checked radio, `b-country-select` its inner control's
anchor).

**Pinned per engine (acceptance 3):** Playground `form-validation-focus-check`, ten controls (`b-input` required and under
`min`, `b-qty-stepper`, `b-tag-input` with a chip, `b-color-picker`, `b-multi-select`, `b-country-select`, `b-rating`,
`b-sortable-picker`, `b-date-range-picker`) in Chrome and Firefox: the submit is refused, nothing is logged about a control
not being focusable, focus lands on `formAnchor()` exactly, no tabindex is left once focus moves on; and outside
validation a click on `b-markdown-editor`'s preview moves focus to no other element of it. **82/82; 60/82 on main.**

**The allow-list entry is gone (acceptance 2):** `cross-engine-check` no longer excuses "is not focusable" (on main it
appeared in 3 of 4 runs); green in both engines with the fix.

**Nothing else moved:** `verify` 0 failing, `keyboard-check` 266/266, `focus-ring-check` 54/54, `a11y-name` 43,
`a11y-description`, `escape-in-modal` 27/27, `leave-guard` 29, `country-select-po` 15/15, `sortable-drag` 19/19,
`webkit-check` green. One review pass (four findings: the two `delegatesFocus` side effects, the check's coverage, its
test server serving outside `wwwroot`), all fixed. Docs: Components CLAUDE.md § the form-associated base.

Parked at verify: the bubble itself is drawn by the browser outside the page and cannot be captured headless; the checks
prove its precondition (focus reaches the anchor, no error).

## Human test plan

- [x] (passed 2026-12-22, by the user, in Firefox: the bubble at Title, then at the stepper's number field, then at the tag input) In Firefox, a raw `<form>` with a required `b-input` and a Save button: Save shows Firefox's "Please fill out this
      field" bubble at the input and does not submit. The same in Chrome.
