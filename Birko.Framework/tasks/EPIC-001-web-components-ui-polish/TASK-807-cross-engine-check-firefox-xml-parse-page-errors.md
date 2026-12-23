---
id: TASK-807
parent: EPIC-001
feature: FEATURE-001
status: done
priority: P2
assignee: ai
created: 2026-11-03
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# cross-engine-check fails in Firefox on 8 "XML Parsing Error" page errors

## Context

Playground `cross-engine-check.mjs` (bare-smoke in Chrome and Firefox) reports `chrome 113/113`, `firefox 113/113`,
then `FAIL - firefox: 8 page error(s)`, every one an `XML Parsing Error` at `/?smoke=1`: "no root element found"
(line 1, col 29) ×3, "syntax error" ×2, "mismatched tag. Expected: </b>." ×2, "not well-formed" ×1. Measured
2026-11-03 on Playground main and Birko.Web main (v0.4.1), with and without the Playground's new `launch-browser.mjs`
(Firefox is launched as before), so it is not that change. Found while fixing the flaky Playground checks.

The texts look like deliberately malformed XML that a page parses with `DOMParser` (`application/xml`): Firefox
reports a parse error on the console, and puppeteer's Firefox path surfaces it as a `pageerror`; Chrome does not. The
two parsers in Birko.Web are `Birko.Web.Core/src/diff/xml-tree.ts:60` (TASK-771's `XmlTree`, which treats a parse error
as a result) and `Birko.Web.Components/src/data/b-xml-viewer.ts:204`. Which suite or card feeds them under `?smoke=1`,
and when it started (TASK-771 landed 2026-10-26; the check was last green when?), is not measured.

The check excuses an engine difference only by exact message, filed (`KNOWN_ENGINE_DIFFERENCES`, TASK-466), never
by "ignore page errors in Firefox".

## Acceptance criteria

- [x] The source of each of the 8 errors named (suite or card, input, which parser).
- [x] Decided, with the reason recorded: a framework defect (the component should not surface a parse error as a page
      error in Firefox) is fixed in Birko.Web with a check that fails without it; or a reporting difference of
      Firefox for an input that is *meant* to be malformed is excused by exact message in `KNOWN_ENGINE_DIFFERENCES`
      with this task named.
- [x] `node cross-engine-check.mjs` passes on both engines.

## Out of scope

- TASK-466 (the invalid form control `steps` not focusable), already excused.

## Human test plan

N/A — fully covered by automated tests (cross-engine-check is the test).

## Implementation plan

Not drafted: measure the sources, then decide per the criteria.

## Outcome (2026-12-22)

**Sources, measured** by running each suite alone in Firefox 155 (`?smoke=1&only=…`): `diff-vectors-smoke` 3, `xml-diff-smoke`
5, `backport-smoke` and `whitespace-smoke` 0. Every one is a deliberately malformed input whose `null` / "not XML" result
the suite asserts:

| Input | Through | Firefox's message |
|---|---|---|
| `'not xml at all'` | `xmlToTree` (both suites) | syntax error, line 1 column 1 |
| `'<!DOCTYPE html><html><body>x'` | `xmlToTree` (both suites) | no root element found, column 29 |
| `'<a><b></a>'` | `xmlToLines` (both suites) | mismatched tag. Expected: </b>., column 9 |
| `'{"a":1}'` as a side | `b-json-diff format="xml"` (xml-diff) | not well-formed, column 1 |
| `'<!DOCTYPE html>…'` as a side | `b-json-diff format="xml"` (xml-diff) | no root element found, column 29 |

All go through `Birko.Web.Core/src/diff/xml-tree.ts:60` (`DOMParser`, `application/xml`).

**Decided: a reporting difference of Firefox, not a framework defect.** Firefox logs every `DOMParser` parse failure to
the console and puppeteer's Firefox path surfaces that as a page error; Chrome logs nothing. Nothing is thrown, the code
treats the failure as a result, and no page code can stop Firefox's log. So the check excuses these four messages
**exactly**: the type, the position the input puts it at, on the smoke page; a new parse error, another position or
another page still fails (shown on five synthetic cases). The excuse list now names each entry's task, and the report
prints it (the label said TASK-466 for everything).

`cross-engine-check`: chrome 113/113, firefox 113/113, green. Playground commit "Birko TASK-807".
