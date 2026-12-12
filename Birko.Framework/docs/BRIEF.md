# Brief

## Origin

Adopted into the project layer on 2026-10-20 by `/adopt-project`. **No original brief exists**: the framework predates
the layer, and its opening request was never recorded verbatim. Its history lives in [README.md](../README.md),
[CHANGELOG.md](../CHANGELOG.md), the decisions under [docs/features/](features/) and [docs/adr/](adr/), and the commit
log.

## Recovered from session history

Backfilled 2026-10-21 from stored Claude Code sessions, which reach back only to 2026-09-20; earlier sessions are no
longer stored, so this is partial.

### 2026-09-30 — became TASK-508 (EPIC-018 / FEATURE-018)

> [pasted: a framework task brief, "Framework task: add a multipart upload method to Birko.Web.Core's ApiClient." —
> `postForm<T>(path, form, opts?)` with a per-call timeout, not queueable, sharing the 401 refresh; written for Symbio
> TASK-839's photo upload]

### 2026-09-30 — became TASK-509

> i was thinking if birko.models shoudl not be outside the frammework

> file is as a task for now

### 2026-10-13 — became EPIC-020 (Birko.Security.Grants)

> a qurstion to decide some of my projects like  reps,  presntation maybe other will  hang up on some login gating and acces so som part would not be  avaliabele for public (createm update delete operations etc) shoudl i buidl myself my oauth server for thise things?

> that why it was a question   ok whith for example an external login how can igrand access who is admin who is some partial owner?

> create a task for Birko.Security.Grants

### 2026-10-14 — became TASK-592 (EPIC-001 / FEATURE-001)

> 1-3 wor a question can the icons be easily changed?

> file a task for option 1, the icon slot

### 2026-10-16 — became TASK-652 (EPIC-015)

> [pasted: "Add a HideNullMembers option to Birko.Xaml.Avalonia's ObjectTree" — a `StyledProperty<bool>`, default
> false, that skips null named members (properties, dictionary and JsonObject entries) but never array items; written
> for DesktopFinstatApiTester]

### 2026-10-19 — became EPIC-021 (entity localization for catalogues)

Asked in a Symbio session (its STORY-081: English catalogue and per-language slugs for the first storefront).

> woudl liek to do it the framework way also add the methods we need to work with translations efectively

> yes, file it like that

## Amendments

<!-- Append-only. Each requirement-changing request made after adoption, verbatim, dated, naming the feature it became. -->

<!-- Backfilled 2026-10-21 from stored Claude Code session history. -->

### 2026-10-20 — became EPIC-022

> firsly  WorkoutTracker. Its 20 string HasPrecision  did you checked other projects like symbio or dracode if thy are safe? secondly we added some  improvement to localization for sql providers how about other porviders?

### 2026-10-22 — became FEATURE-019 (Office-like `b-ribbon`)

> can you look at the extension look hot the ribbon bar looks the  goups are not the same height for example and what is missing from office ribbon behaviour?

> gve me the list to confirm one by one

Answered one item at a time in the session's picker: the full layout fix (equal-height groups, aligned rows, labels at
the bottom), and every one of the eight Office behaviours (with the Quick Access Toolbar and rich tooltips, and with
toggle buttons, galleries and inputs). Web first, with the Avalonia ribbon's parity filed for later.

### 2026-10-26 — became FEATURE-020 (Birko.Xaml comparison engine, diff viewer, tag input, accordion look) and TASK-768

Asked in the ClientApi.CSharp session (the FinStat desktop tester) and relayed here by that session; the user's own words
stay in that session's history. The relay, as received:

> new Birko.Xaml parity components needed by the FinStat desktop tester — please run them through your feature lifecycle.
> The user (František) asked for this in my session and chose "full lifecycle" for the framework part (feature + tasks +
> tests in Birko.Xaml.Avalonia.Tests + Gallery demo + CHANGELOG)

It named the diff engine (`diffJson`, `xmlToTree` / `xmlToLines`), the `b-json-diff` viewer, `b-tag-input`, `b-accordion`
(an Expander look on Avalonia), and the `FieldType.Password` plain-text bug, which became TASK-768. Grill answers from the
user in this session: engine in Birko.Xaml.Core; shared test vectors, owned by Birko.Web; both viewer views as two tasks;
strict tag-input parity; Expander theme only.

### 2026-10-29 — became TASK-782 (Slovak and Czech translations shipped with Birko.Web.Components)

Asked while testing TASK-781's Playground on the published page:

> 5 do we have the tokens localized to sk/cz or it uses en fallback? i cannot see a component that shows sk or cz texts

Answered: English fallback — Birko.Web.Components ships only `locales/en.json` (200 strings); the Playground's own
partial cs/sk bundles (21 strings each) are almost all screen-reader labels. Offered the library-level fix, and asked
whether to start it or file it:

> fiel as a task

### 2026-10-29 — became TASK-783 (Birko.Xaml gallery: presentable, built by CI, linked)

> can we update the desktop app that it looks better for birko.xaml. some ci for buildin git on commit and add link into wiki and the  https://birko-framework.github.io/ page

Picked from previews: a ribbon layout like the web Playground; CI builds for Windows x64, Linux x64 and macOS (Apple
Silicon), plus screenshots.

### 2026-10-30 — became FEATURE-021 (Birko.Web ↔ Birko.Xaml parity list, kept by a test)

> what components from birko.web aremissing in xaml? we shoudl keep them synced some of them are system build so its or when thety are skipped

Answered with a survey of every `b-*` component (built as a XAML control, a themed Avalonia control, a form field only,
an Avalonia control without a Birko theme, or missing), and offered a parity list plus a test that fails on a new web
component without a row. Then:

> start the feature with the parity list and test

Grill answers in the session's picker: a Markdown table the test reads; the test fails on a web piece with no row, on a
row whose web piece is gone, and on a row naming a desktop control that does not exist; Birko.Web.Shell is covered too,
one row per file; tour, chat, gallery, segmented, button-group, toolbar, empty, skeleton and stale-banner are skipped.

### 2026-11-21 — became FEATURE-022 (`b-kanban`: move rules, lanes, narrow layout, card buttons)

The DraCode session asked for three additions to `b-kanban` so DraCode's project Board can be built on it: per-column
drag rules (a column whose cards cannot be dragged in or out, with a way to refuse or undo a move), lanes inside a
column (To do split by priority, a move between lanes changes the priority), and a stacked layout when the board is
narrow instead of sideways scrolling; plus card buttons that do not start a drag. Offered as a feature, a filed task, or
a narrower first step:

> a, start the feature

Grill answers in the session's picker: a per-column lock plus an optional move-rule callback; a move can be refused
before it happens and undone after a failed save; lanes as a list on a column; the narrow layout opt-in; reordering
switchable per column; a card's own controls exempt from dragging; Up/Down crosses lanes; a clickable mockup first.

### 2026-11-22 — became FEATURE-023 (`b-kanban`: quieter column headers)

The DraCode session asked, after running its board on v0.4.21, for "a way to hide the per-column footer ("N cards"
repeats the header count) and to show the lock as just the icon (with an accessible label) instead of the "Locked" chip
in every header. When the whole board is locked, the chip repeats four times. A board-level `locked` might suit that
case." Offered as a new feature or folded into the open work:

> Close; request as new feature

### 2026-11-22 — became FEATURE-024 (app shell: an "Auto" theme)

The DraCode session asked for an "auto" theme in `BCoreAppShell` that follows the browser's `prefers-color-scheme`:
`setTheme('auto')` and a saved `auto` apply dark or light and switch live, `currentTheme` reports `auto`, the default
when nothing is saved can be auto (or is configurable per app), and the header theme menu offers Auto. Offered as a
feature to capture, to capture and build now, or not now:

> Capture as feature (Recommended)


### 2026-12-12 — became FEATURE-025 (event sourcing: diff mode for update events, cause in Metadata)

In the framework session on 2026-12-05, theoretical at the time:

> until  the run finish wanted to discuss eventsourcing. dous it store wol eobject or just som ediff part?

> was thinkin about the store size in a future project mabe. just  theoretical for now

In the FinStat session on 2026-12-12, for FinStat's monitoring events:

> can we use eventsourcing to do the monitoring events?

> if wee  extended evet sourcing to be able to log diffs or parameters and method name?

> so we woudl have like 3 modes in eventsourcing?  normal (full) that we have yet. diff one and the method name one?

Then, here:

> yes start it
