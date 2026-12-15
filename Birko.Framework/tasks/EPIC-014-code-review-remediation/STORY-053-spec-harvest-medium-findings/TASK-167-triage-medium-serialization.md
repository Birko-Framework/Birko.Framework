---
id: TASK-167
parent: STORY-053
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
picked-by: fix-next
created: 2026-08-09
depends-on: []
blocks: []
# findings: ids this task remediates, from a review/audit/spec-harvest pass (CR-* SEC-* SH-* VC-*)
findings: [SH-M261, SH-M262, SH-M263, SH-M264, SH-M265, SH-M266, SH-M267, SH-M268, SH-M269, SH-M270, SH-M271, SH-M272, SH-M273, SH-M274]
pr: null
github-issue: null
jira-key: null
---

# Triage the 14 medium spec-harvest findings in `serialization`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-053]] — which held all
421 medium findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **14** findings
that fall in the `serialization` area.

**Findings:** `SH-M261`–`SH-M274` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Medium severity →
`### area: serialization`, lines 2038–2123.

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

- [x] All 14 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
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
- [x] [[STORY-053]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 407 medium findings — they belong to the other 21 per-area tasks under [[STORY-053]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Low-severity findings in this area — [[TASK-191]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Human test plan

N/A — fully covered by automated tests: every finding is a library contract with no UI surface, asserted by
Task167SerializationFindingsTests (Birko.Serialization.Tests) and Task167StringContentTypeTests (Birko.MessageQueue.Tests).

## Implementation plan

_Populated by `/tasks plan TASK-167` — leave empty until then._

## Outcome

The six `ISerializer` implementations now answer the same input the same way. Verdicts are in the findings file.
- **Null and polymorphism:** a null graph is written in its format's null form and reads back as null; Protobuf refuses
  one, and so do XML's untyped overloads, which have no element name for it (SH-M268). `Serialize<T>` keeps writing as
  `T` in System.Text.Json and MessagePack, by the user's decision; the difference from Newtonsoft and YAML is documented
  (SH-M265, waived).
- **Text encoding:** Newtonsoft and YAML write UTF-8 with no BOM, their byte reads skip a BOM and refuse invalid UTF-8
  (SH-M263/M264/M267), and they refuse an empty payload (SH-M266).
- **Async shape:** every async member throws a null argument at the call and reports cancellation and failures in its
  Task (SH-M269). Newtonsoft's async read no longer goes through `Task.Run` (SH-M274).
- **Configuration:** System.Text.Json's writer options govern every write (SH-M270). Newtonsoft writes nulls (SH-M271).
  MessagePack defaults to `UntrustedData` (SH-M262).
- **Protobuf and content type:** Protobuf writes by the runtime type explicitly (SH-M272). The new
  `ISerializer.StringContentType` labels the binary formats' base64 strings, and the message-queue adapter sends it
  (SH-M273).
- **SH-M261** held only narrowly: .NET's own `new XmlReaderSettings()` already refuses a DTD. It is documented.

The shared mechanics live in the new internal `SerializerSupport` (Birko.Serialization/Core).

Step 6: with the six serializers and `ISerializer` reverted to HEAD, 30 of the 57 new test cases fail, named in the log.
The 27 that pass are contract pins: the DTD default, SH-M265's documented write-as-`T` (4 cases), the polymorphic base,
XML's declared subtype, Protobuf's empty read, null refusal and untyped write, and the merge gate's guards (custom-key
dictionary, lone surrogate, XML untyped null, Newtonsoft date handling, unresolvable subtype, base converter, lazy
sequence ×2, non-public subtype, trickling stream, proxy ×2, Newtonsoft initializer, public helper, options finished
after construction, Protobuf untyped list, many custom-key dictionaries). The guards pin behaviour the old code had, which intermediate versions of this change broke.

Judgement calls:
- **Polymorphism (SH-M265):** "write the real object" was built and then withdrawn. Four review passes found five
  ways a runtime-type write broke what writing as `T` did: declared polymorphism, a converter of `T`'s own, an
  interface or collection `T` (a LINQ iterator), a non-public or proxy runtime type, and a resolver that cannot describe
  the subtype. A fourth-pass security note added the inverse risk: a base-typed reference used to limit output would
  leak derived fields. With that explained, the user chose to keep writing as `T` (2026-12-15). The guard tests written
  for the runtime-type rule stay as pins of write-as-`T`.
- **Writer options (SH-M270):** they are folded into a write copy of the serializer options, since every writer option
  has a serializer-options counterpart, so the writes keep System.Text.Json's streaming APIs. The first version wrote
  through a buffered `Utf8JsonWriter`, which the merge gate found had stopped streaming.
- **Empty-payload exception (SH-M266):** the refusal is `InvalidDataException`, one type for both libraries, rather than
  each library's own exception.
- **Strict decoding (SH-M267):** invalid UTF-8 now throws where it used to read on; that is the point of the finding.

Merge gate, correctness (first pass, 7 findings; 6 fixed in this change):
- `UntrustedData` refused dictionaries keyed by the caller's own type; the default comparer is now the fallback.
- The strict encoding also threw on writes, for a string with a lone surrogate; writes use the replacing encoder again.
- XML's untyped null wrote `<anyType>`, which reads back only as `object`; those overloads refuse null.
- Newtonsoft's empty check read the first token before the caller's settings applied; it peeks characters now.
- System.Text.Json writes had stopped streaming; writer options are folded into the options instead.
- Runtime-type writes threw under a resolver that cannot describe the subtype; they fall back to `T`.

Second pass, 6 findings; 5 fixed, 1 documented:
- Writer options given only to indent reset the caller's encoder and depth; unset writer values now keep the options'
  values.
- A converter owning `T` was bypassed by the runtime-type write; `T` keeps the write.
- The `Peek`-based empty check misread a short network read as end of input; it reads now, handing the first character
  back to the parser.
- A resolver failure on a non-public subtype escaped; any such failure now writes as `T`.
- A lazy sequence passed as `IEnumerable<X>` was written as the iterator type; interfaces and collections keep `T`.
- The nit: the custom-key comparer fallback has no hash-flood protection, which the docs now say plainly, along with the
  opt-out (`MessagePackSecurity.UntrustedData`).

Third pass, 3 findings, all fixed:
- Writer options given for another reason reset `WriteIndented`; the output is now indented when either side asks.
- The runtime-type choice rebuilt metadata on every write; it is now cached per (declared, runtime) pair.
- A lazy-loading proxy was written by its own members; dynamic-assembly types now write as `T`.

Fifth pass, 3 findings, all fixed:
- A BOM made the stream reader swap in lenient UTF-8; the reader's encoding now declares the preamble, with detection off.
- Writer options could not switch indentation off. They now decide it both ways, per SH-M270 (a bool has no "not set",
  so the third pass's either-side rule is replaced).
- The write copy of the options was taken at construction, so later converters reached reads but not writes; it is
  made on first write.

Sixth pass, 3 findings: the custom-key comparer fallback threw and caught once per dictionary (now cached per key
type); an untyped Protobuf list might not round-trip through `NonGeneric` (measured: it does, now pinned by a test); and
the Recent Updates entry overstated the MessagePack protection (corrected).

Seventh pass, 3 findings, all documented trade-offs rather than defects:
- A 0-byte JSON store file fails to load with Newtonsoft or YAML (the first pass's answer below; now named in Recent
  Updates).
- Newtonsoft's async reads now block the caller's thread on a slow stream, like XML, YAML and Protobuf (SH-M274's
  consistency). `ISerializer` says so and points a UI caller to `Task.Run`.
- MessagePack's untrusted profile caps nesting at 500 levels, which was unlimited; this is named in the remarks, docs,
  spec and Recent Updates, with the `MaximumObjectGraphDepth` way out.

The gate stops here: the passes went from code defects (passes 1-6) to documented trade-offs (pass 7).

The first pass's seventh finding, "an empty file now stops a Newtonsoft/YAML JSON store from loading", is not a regression of the default:
System.Text.Json, every JSON store's default serializer, already refused an empty stream, so Newtonsoft and YAML now
match it (SH-M266's decision). TASK-721's atomic save, which writes to a temp file and renames it, is what keeps a crash
from leaving a 0-byte file.

Flagged, not fixed: in the 104-suite importer run, Birko.BackgroundJobs.Tests had one failure (132/133) that two reruns
did not reproduce (133/133). It is not attributed to this change: none of its code paths serialize differently for its
payloads. If it recurs, it is a flake to file.

## Decisions (the user's, 2026-12-14/15)

- **SH-M265:** first `Serialize<T>` writes the real object (2026-12-14); **changed 2026-12-15** after four merge-gate
  passes: write as the declared type in System.Text.Json and MessagePack, as before (a base-typed reference limits what
  is written, so a derived field such as a password hash does not leave), and document that Newtonsoft and YAML write
  the runtime type. The finding is waived by that decision.
- **SH-M266:** empty or whitespace input is refused by Newtonsoft and YAML, as System.Text.Json and MessagePack refuse
  it; Protobuf keeps returning a default object, because empty bytes are a valid protobuf message.
- **SH-M268** (after measuring): a null graph is written in its format's null form by System.Text.Json (`null`),
  Newtonsoft (`null`), YAML (`--- `), MessagePack (`C0`) and XML (`xsi:nil`), all of which read back as null;
  Protobuf keeps `ArgumentNullException`, because its 0 bytes read back as an empty object.
- **SH-M269:** async members throw a null argument at the call; cancellation and serialization failures arrive in the
  returned Task, in all six.
- **SH-M270:** the writer options govern every System.Text.Json write; omitted, they default from the serializer
  options (indent, encoder).
- **SH-M271:** Newtonsoft's default writes null properties, as System.Text.Json does.
- **SH-M273** (after measuring: no implementer outside the framework; a default member breaks nothing):
  `ISerializer.StringContentType`, defaulting to `ContentType`; MessagePack and Protobuf answer
  `application/x-msgpack+base64` / `application/x-protobuf+base64`, and the message-queue adapter, whose bodies are
  strings, sends it as the header.

## Progress log

- step 2 — picked; ranked above the remaining STORY-053 medium tasks because SH-M261 is untrusted-input reachable and silent (caller reader settings drop the XXE/DTD hardening), with SH-M262 (MessagePack trusted-data profile on queue payloads) beside it
- step 3 — verified: 13 hold as written; SH-M261 narrower — measured on net10.0, `new XmlReaderSettings()` is already DtdProcessing.Prohibit with a null resolver and throws on a DTD, so only a caller that sets DtdProcessing.Parse (a deliberate choice) gets DTD processing; no caller passes reader settings (grep of Framework and Consumers). Consumers: SystemJson/SystemXml widely, Yaml in Presenter (string path), Newtonsoft/MessagePack/Protobuf only in Birko.Sandbox. SH-M265/M266/M268/M269/M270/M271/M273 need the user's decisions
- step 3b — plan: the decisions above are the brief; 6 serializers + ISerializer + the queue adapter, one change per finding, tests per finding in Task167SerializationFindingsTests
- step 3b — 2026-12-15: SH-M273 decided after measuring (no implementer outside the framework; a default member breaks nothing); SH-M265 refined: polymorphic declared types and XML keep the declared type (recorded in Outcome)
- step 5 — fix in Birko.Serialization (ISerializer, SerializerSupport new, SystemJson, SystemXml), .Newtonsoft, .Yaml, .MessagePack, .Protobuf, Birko.MessageQueue JsonMessageSerializer; tests Task167SerializationFindingsTests (35 cases) + Task167StringContentTypeTests (2); 6 null-refusal tests inverted; 3 test doubles take object?; Serialization 143/143, MessageQueue 87/87, all 104 importing suites green (BackgroundJobs one unreproduced failure, two reruns 133/133); solution builds 0 errors, no nullable warnings in the change
- step 6 — reverted the six serializers + ISerializer: 27/35 failed; fix-dependent = derived members (stj, msgpack), null round-trip (5), stream BOM (2), async null-arg / cancelled / read-failure, empty payload (4), BOM bytes (3), invalid UTF-8 (2), MessagePack untrusted, Newtonsoft caller thread, string content type, JSON nulls, WriteIndented, writer options; contract pins = DTD default, derived members (newtonsoft, yaml), polymorphic base, XML XmlInclude, Protobuf empty read / null refusal / untyped write
- step 7 — respecced serialization; requirements changed: uniform surface (StringContentType, object?), content types, null graph written (Protobuf refuses), base64 labelled, defaults (Newtonsoft Include, MessagePack UntrustedData, writer options from options), DTD scenario, JSON nulls alike, writes by own type with polymorphism exception, writer options govern every write, cancellation, async shape, no BOM + strict decode, invalid UTF-8 refused, empty payload refused (new), MessagePack untrusted, Protobuf NonGeneric, no thread pool
- step 8 — handed to /tasks close --unattended; outcome in status:, commit in git log
- step 8 — merge gate, correctness pass 1: 7 findings; 6 fixed (MessagePack key comparer fallback, write encoding replaces, XML untyped null refused, Newtonsoft peek, STJ writer options folded so writes stream, runtime type only when the resolver describes it), 1 answered (empty JSON store file: STJ default already refused it); 6 guard tests added; re-split 28/41 fail on HEAD, 13 pins; Serialization 149/149
- step 8 — merge gate, correctness pass 2: 6 findings; 5 fixed (writer options keep unset values, converter on T keeps the write, empty check reads not peeks, any resolver failure writes as T, interfaces/collections/non-public keep T; Protobuf generic back to Serialize<T>), 1 nit documented (no hash-flood protection for custom keys); 6 guard cases added; re-split 29/47 fail on HEAD, 18 pins; Serialization 155/155
- step 8 — merge gate, correctness pass 3: 3 findings, all fixed (indent when either side asks, type choice cached per pair, dynamic-assembly proxies write as T); 3 guard cases added; Serialization 158/158
- step 6 (final) — reverted to HEAD: 29/50 failed, 21 pins (7 original + 14 merge-gate guards); fix-dependent as listed at the first split plus Writer_options_govern_the_async_write and Writer_options_keep_the_callers_encoder_and_depth
- step 8 — merge gate, correctness pass 4: 3 findings; 2 fixed (SerializerSupport public for split aggregators, Newtonsoft reads with Ignore so an explicit null keeps an initializer), 1 decided: SH-M265 back to writing as T (the user's decision after the explanation); runtime-type machinery removed; Serialization 160/160
- step 6 (final, after the SH-M265 decision) — reverted to HEAD: 27/52 failed, 25 pins; fix-dependent as at the first split, less SH-M265's two cases, plus the two writer-option cases
- step 8 — merge gate, correctness pass 5: 3 findings, all fixed (strict stream decoding survives a BOM, writer options decide indentation both ways, write options copied on first write); 4 guard cases added; Serialization 163/163
- step 6 (final, after pass 5) — reverted to HEAD: 30/55 failed, 25 pins; adds Writer_options_decide_indentation_both_ways and A_BOM_does_not_turn_strict_stream_decoding_off (×2) to the fix-dependent
- step 8 — merge gate, correctness pass 6: 3 findings; comparer cached per key type, Protobuf untyped list measured to round-trip (pinned), Recent Updates wording corrected; Serialization 165/165
- step 6 (final, after pass 6) — reverted to HEAD: 30/57 failed, 27 pins; all 34 serializer-using suites green on the final code
- step 8 — merge gate, correctness pass 7: 3 findings, all documented trade-offs (empty store file, sync-wrapped async reads block the caller, MessagePack nesting cap 500); docs, spec and Recent Updates updated. Gate verdicts: correctness passes after 7 passes (fixes listed in Outcome; SH-M265 decided by the user); standards pass (solution builds 0 errors; no nullable warnings in the change — the one CS8604 in RedisProducer predates it; Recent Updates under budget at 10.1 KB; serialization project docs updated); intent pass (all 14 findings verdicted in the findings file, user decisions recorded, spec regenerated, STORY-053 updated, split recorded); security pass (MessagePack untrusted default, XXE default measured, base-typed write limits output by decision; custom-key collections without hash-flood protection documented with the opt-out); comments pass
