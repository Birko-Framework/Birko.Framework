---
id: TASK-782
parent: null
feature: null
status: done
priority: P2
assignee: ai
created: 2026-10-29
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Ship Slovak and Czech translations with Birko.Web.Components

## Context

Found in TASK-781's human test (2026-10-29): with the Playground's locale switch finally loading its bundle on the
published page, switching to SK or CZ changed number formats and **no visible text**. Birko.Web.Components ships only
`locales/en.json` (200 strings under `bwc.*`); everything else falls back to English. The Playground carries its own
partial `cs.json` / `sk.json` (21 strings each: quantity stepper, carousel, gallery, Close), and nearly all of those are
screen-reader labels. The user asked for it to be filed as a task (`docs/BRIEF.md`, 2026-10-29).

Every Birko.Web app would get these, not only the Playground — Symbio and the other Slovak-facing consumers ship their
UI in Slovak.

## Acceptance criteria

- [x] `Birko.Web.Components/locales/sk.json` and `cs.json` translate every key in `en.json` (200 today), same structure,
      the `{placeholder}` names kept exactly
- [ ] Wording reviewed by the user (Slovak) before merge; Czech reviewed too, or marked as a draft in the task
- [x] `locale-keys-check.mjs` (Playground) also fails when a key in `en.json` is missing from `sk.json` / `cs.json`, or a
      `{placeholder}` differs — so a new English string cannot ship untranslated silently
- [x] The Playground copies the library's `sk.json` / `cs.json` and drops its own partial bundles (or keeps only
      Playground-specific keys, merged on top)
- [x] Check what is NOT driven by `bwc.*`: date / time pickers' month and day names (Intl, or `BDatePicker.setLocale`),
      the Playground's own copy (ribbon commands, card lines — English by design unless decided otherwise); record each
      as covered, out of scope, or a follow-up task
- [x] README of Birko.Web.Components lists the shipped locales and how a consumer serves them (`setBasePath`)

## Human test plan

On the published Playground, after the push:

1. Appearance → SK. Visible text changes in at least: date picker (placeholder, Today / Clear), pagination, data table
   (search, "No data", page size), file upload (drop zone), confirm dialog (buttons), JSON diff (Tree / Side by side,
   Only changes), multi-select / tag input hints, empty state.
2. Same with CZ.
3. Read the Slovak wording on those components: natural, no English left, no broken `{placeholder}`.
4. Reload: the language stays (TASK-781's `pg-locale`).
5. Back to EN: everything English again.

## Notes

- The Playground's `subpath-check.mjs` already proves a switch loads the bundle under the Pages subpath (TASK-781).
- Birko.Web is a separate repository (`Birko\Web`); the translations land there, the check change in Playground.

## Evidence (2026-11-29)

Birko.Web `task/TASK-782` @ `dc5ae46` (worktree `C:\Source\Birko\Web-TASK-782`), v0.5.11 in its CHANGELOG with
TASK-602 and TASK-605. All three are merged and tagged as one v0.5.11, the CHANGELOG entries joined. Playground
`8c86b8d`.

- **Source of the wording:** Symbio's production `sk.json` / `cs.json`, which already translated all 281 en.json keys
  (three of them as plural forms where English has one string). Its own `common.*` keys and the stale
  `bwc.datePicker.*` (an old key shape for month arrays) are left out. Language-neutral values stay as English: OK,
  `{index} / {count}`, `HH:mm`, `#RRGGBB`, A/B, and EU in Czech.
- **One wording change, the user's decision:** 17 announcements per language that agree with `{label}` start with the
  noun, "Položka {label} zdvihnutá / položená / presunutá / je už prvá…". `{label}` is the user's own item name, so a
  bare feminine ending did not agree with "Squat" or "Dôležité". Three Slovak validation messages gain their final
  period (English and Czech have it).
- **Criterion 2 is open:** the Slovak needs your read on the human test. The Czech is Symbio's production wording plus
  the same noun change, unreviewed by a Czech speaker: **mark it a draft** unless someone reviews it.
- **Check:** locale-keys-check section 3 is 26/26 on the branch and fails on main (no translations). Mutated, it names
  each break: a key a translation lacks, a stale key, `{idx}` for `{index}`, and plural forms without `other`.
- **Playground:** `build.js` serves each locale as the library's bundle with the Playground's own file merged on top.
  `locales/sk.json` keeps only `pg.*` and `bws.common.new`; `locales/cs.json` is deleted, since all its keys were the
  library's. Its Slovak had a neuter wording for the tree-menu messages, replaced by the library's. Results:
  i18n-gaps 10/10, locale-switch 47/47, subpath, and a full verify clean except TASK-605's suite, which is absent from
  this branch.
- **Not driven by `bwc.*`:**
  - The date pickers' month and day names: filed as TASK-1026.
  - `bws.*` (Birko.Web.Shell ships no bundle by design; a consumer translates its keys): out of scope.
  - The Playground's own copy (ribbon commands, card lines): English by design, out of scope.
- **At the v0.5.11 merge:** TASK-602 adds four `bwc.dialog` keys (`discardTitle`, `discardMessage`, `discard`,
  `keepEditing`), which sk / cs must gain then. The check fails until they do. Reps already uses
  "Zahodiť zmeny?" for the title.
- **Push order:** the Playground commit needs Birko.Web with the bundles. Pushed first, its published page would lose
  the Czech it served before.

## Human test run (2026-11-29, Claude in Chrome, local Playground built from `task/TASK-782`)

- Steps 1–2: SK and CZ switch the date picker (Dnes / Vymazať, Vyberte dátum, months' arrows), pagination (Stránkovanie,
  "95 položiek", "10 / strana"), data table ("Žiadne dáta" / "Žádná data"), file upload ("Pustite súbory sem alebo
  kliknite"), confirm dialog (Potvrdiť / Zrušiť), JSON diff (Strom, Vedľa seba, Len zmeny, Rozbaliť, Zbaliť, "Nie je čo
  porovnať") and the multi-select options list. No `{placeholder}` left.
- Step 4: the language survives a reload (`pg-locale`). Step 5: EN restores English.
- **English left:** b-select's and b-multi-select's default placeholder "Select..." and b-inline-edit's "Click to edit"
  are hard-coded defaults with no key, in every locale; and the date picker's month and day names ([[TASK-1026]]).
  Neither is a key this task translates. Tag input and empty state have no library strings.
- Step 3 (is the Slovak natural) is the user's read.

**Follow-up (2026-11-29, the user's decisions):**
- The Slovak drop zone read wrong ("Pustite súbory sem…", a copy of "drop files here"). `dropEmpty` is now "Presuňte sem
  súbory alebo kliknite a vyberte ich", the user's pick; `dropMore` follows the same pattern.
- The hard-coded placeholders go into this task: `b-select` (searchable) and `b-multi-select` read
  `bwc.select.placeholder` / `bwc.multiSelect.placeholder` ("Vyberte..." / "Vyberte..."), `b-inline-edit` reads
  `bwc.inlineEdit.placeholder` ("Kliknutím upravíte" / "Klikněte pro úpravu"); the `placeholder` attribute still wins.
  Birko.Web `089bf11`; Playground `43aab30` (locale-switch-check 51/51, its three Slovak rows red with the component
  edits stashed); locale-keys-check 26/26; Components tsc clean. The full verify fails only on the 954 and 605 checks,
  whose code is on their own branches.

- `fileUpload.drop` is "Pustením ich nahráte" (the user, 2026-11-29; Birko.Web on task/TASK-782).

**Signed off by the user, 2026-11-29.** Ships in v0.5.11 with TASK-602, 605, 954, 974.

**Merged 2026-11-29:** Birko.Web `1cfaa11`, tag v0.5.11 (local, not pushed).
