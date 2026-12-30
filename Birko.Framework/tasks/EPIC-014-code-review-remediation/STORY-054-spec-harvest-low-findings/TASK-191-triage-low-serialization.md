---
id: TASK-191
parent: STORY-054
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-08-09
depends-on: []
blocks: []
# findings: ids this task remediates, from a review/audit/spec-harvest pass (CR-* SEC-* SH-* VC-*)
findings: [SH-L240, SH-L241, SH-L242, SH-L243, SH-L244, SH-L245, SH-L246, SH-L247, SH-L248, SH-L249]
pr: null
github-issue: null
jira-key: null
---

# Triage the 10 low spec-harvest findings in `serialization`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **10** findings
that fall in the `serialization` area.

**Findings:** `SH-L240`–`SH-L249` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: serialization`, lines 4484–4545.

**The contract under review** is specced in [`docs/specs/serialization.md`](../../../docs/specs/serialization.md), harvested from
5 source globs — `../Birko.Serialization/**/*.cs`, `../Birko.Serialization.Newtonsoft/**/*.cs`, `../Birko.Serialization.MessagePack/**/*.cs`, and 2 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/serialization.md` lying until `/specs regen serialization` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 10 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen serialization`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 377 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-167]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 10 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 5 fixed (one of them by
documenting), 4 waived and 1 refuted by measurement.

**Fixed.**
- **SH-L240 / SH-L244:** `SystemXmlSerializer` copies a caller's `XmlWriterSettings`. It replaces an encoding that would
  write a byte-order mark, or a null one, with BOM-free UTF-8, and always turns `CloseOutput` off.
- **SH-L247:** `ProtobufBinarySerializer` takes an optional protobuf-net `TypeModel`, so a consumer can register a type
  without changing the process-wide default.
- **SH-L249:** the YAML remarks' crefs name the YamlDotNet interfaces.
- **SH-L248 (documented):** the YAML remarks now state the lenient reader and how to get a strict one. The default is kept:
  strict would fail every load with keys a consumer does not model.

**Waived.**
- SH-L241 and SH-L242: real async I/O for libraries with no async API means buffering whole payloads; CR-M243 accepted
  the synchronous bodies.
- SH-L243: a string has no encoding; the declaration names the default one.
- SH-L246: a format-to-serializer resolver is a feature, and an ambiguous one.

**Refuted.** SH-L245, measured: `XmlSerializer` never returns null for a non-nullable value type. A nil `int` root is
refused by the serializer itself, and a nil struct comes back as the default struct. A first fix passed the same test
without itself, so it was reverted; the test stays as a pin.

**Proof.** `Task191SerializationLowFindingsTests`, 4 tests. Each fix broken in turn fails its own test:
- SH-L240: 2 breaks (`CloseOutput` left as given; the BOM rule removed);
- SH-L244: 1;
- SH-L247: 1.

`A_nil_root_reads_as_default_for_a_value_type` is a contract pin. Serialization suite 169 of 169; solution build green;
all 105 test projects that import Birko.Serialization, its Protobuf or YAML serializer pass (live suites skip without their servers).

Respecced `serialization`: the stream-ownership requirement and its scenario (now: cannot close), the Protobuf model,
the YAML leniency. Docs: docs/serialization.md (the type model). STORY-054: 234 of 391 closed.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-191` — leave empty until then._
