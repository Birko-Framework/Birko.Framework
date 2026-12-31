---
id: TASK-452
parent: EPIC-014
feature: FEATURE-014
status: done
priority: P3
assignee: ai
created: 2026-09-17
depends-on: []
blocks: []
related: [TASK-313, TASK-316]
findings: []
pr: null
affects: [Birko.Data.Core, Birko.Data.ViewModel, Birko.Data.Localization]
---

# The "detach before writing to a store-owned object" rule now has three implementations

## Context

[[TASK-313]] established the rule — *a decorator never writes to an object the inner store returned; hand
it a detached copy* — and implemented `Object.MemberwiseClone`-by-reflection in
`Birko.Data.Localization/Decorators/LocalizedEntityFields.cs`, `internal` to that project.

[[TASK-316]] hit the identical hazard in the ViewModel repositories' update merge and could not reuse it:
a shared project's `internal` is only visible when both are imported into the same consumer assembly, and
a consumer may import `Birko.Data.ViewModel` without `Birko.Data.Localization`. So it wrote the helper
twice more — once per sync/async repository tree.

**Three implementations of one rule is the shape § Conventions keeps recording as the cause of drift.**
Nothing is broken today; all three are byte-equivalent.

## Acceptance criteria

- [x] One producer, in `Birko.Data.Core`, reachable from every project that needs it
- [x] All three call sites forward to it; the two in `Birko.Data.ViewModel` and the one in
      `Birko.Data.Localization` keep their current behaviour, measured by their existing suites
- [x] The `MemberwiseCloneMethod == null` branch stays **defensive, not witnessed**, and is still labelled
      as such — do not "simplify" it into a throw
- [x] A test asserts the copy is faithful for a field with **no public setter**, which is the specific
      thing that rules out a property-wise copy

## Outcome (2026-12-31)

**One producer.** `Birko.Data.Models.StoreOwned.Detach<T>` (new `Birko.Data.Core/Models/StoreOwned.cs`) is a memberwise
clone by reflection, so it copies every field, public and private. The three copies now forward to it:
- `LocalizedEntityFields.Detach`;
- `AbstractViewModelRepository.Detach`;
- `AbstractAsyncViewModelRepository.Detach`.

Both ViewModel trees and Localization already import Data.Core, so the producer is reachable from each.

**The copies were not byte-equivalent, as the task said they were.** The two ViewModel copies *returned the live
instance* when `MemberwiseClone` could not be resolved; Localization threw. The producer keeps Localization's throw. The
branch is labelled **defensive, not witnessed** (the BCL guarantees the method, so no supported runtime reaches it), and
the null check is kept rather than removed. A quiet return of the store's own instance is exactly the corruption the rule
prevents (rule 22). Nothing observable changes, since the branch is unreachable.

**Tests.** `Task452StoreOwnedDetachTests` (Data.Core, 3 tests):
- the copy is another instance, and writing to it leaves the original;
- the copy keeps a property with a private setter and a private field;
- null is refused.

**Proof.** Two named reverts, each caught by its own test:
- *return the live instance*: fails `The_copy_is_another_instance…`;
- *a property-wise copy over public writable properties*, the alternative this rule rejects: fails
  `The_copy_keeps_a_property_without_a_public_setter…`.

The null test is a contract pin, not evidence.

**Regression:** all 126 test projects that import Birko.Data.Core, Birko.Data.ViewModel or Birko.Data.Localization are
green, including the ViewModel and Localization suites that measure the three call sites' behaviour.

**Specs:** unchanged. `entity-localization` states the behaviour ("a detached copy"), not the mechanism.

**Human test plan:** N/A — internal refactor, covered by automated tests.

## Human test plan

`N/A — fully covered by automated tests.`
