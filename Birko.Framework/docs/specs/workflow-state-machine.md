---
area: workflow-state-machine
generated-at: 9e550d9ec7a10ff152823f5e857e2100b6894cb1
generated-on: 2026-12-18
sources:
  - ../Birko.Workflow.Stores/FactoryWorkflowInstanceStore.cs
  - ../Birko.Workflow.Stores/Models/WorkflowInstanceModel.cs
  - ../Birko.Workflow/Core/IWorkflowDefinition.cs
  - ../Birko.Workflow/Core/IWorkflowEngine.cs
  - ../Birko.Workflow/Core/IWorkflowInstance.cs
  - ../Birko.Workflow/Core/IWorkflowInstanceStore.cs
  - ../Birko.Workflow/Core/StateChangeRecord.cs
  - ../Birko.Workflow/Core/WorkflowInstanceOwnership.cs
  - ../Birko.Workflow/Core/WorkflowStatus.cs
  - ../Birko.Workflow/Definition/StateBuilder.cs
  - ../Birko.Workflow/Definition/StateDefinition.cs
  - ../Birko.Workflow/Definition/TransitionBuilder.cs
  - ../Birko.Workflow/Definition/TransitionDefinition.cs
  - ../Birko.Workflow/Definition/WorkflowBuilder.cs
  - ../Birko.Workflow/Definition/WorkflowDefinition.cs
  - ../Birko.Workflow/Execution/TransitionResult.cs
  - ../Birko.Workflow/Execution/WorkflowEngine.cs
  - ../Birko.Workflow/Execution/WorkflowException.cs
  - ../Birko.Workflow/Execution/WorkflowInstance.cs
  - ../Birko.Workflow/Extensions/WorkflowServiceCollectionExtensions.cs
  - ../Birko.Workflow/Visualization/DotDiagramGenerator.cs
  - ../Birko.Workflow/Visualization/IWorkflowDiagramGenerator.cs
  - ../Birko.Workflow/Visualization/MermaidDiagramGenerator.cs
# source-commits: omitted — since the monorepo migration (TASK-457) every source above is inside this
# repo, so `generated-at` covers them (regen step 5c). The old per-sibling shas no longer resolve here.
shaped-by: []
# 2026-12-02 (TASK-1032): a scoped regen of the persistence requirements; the evidence pass was NOT re-run.
# shaped-by-derived / -unresolved below are carried from the 2026-10-12 pass (325 feature-linked tasks: 59
# resolved, 266 not; 9 refused by the state gate). TASK-1032 has no feature, so it adds no entry.
shaped-by-derived: true
shaped-by-unresolved: 266
---
# Workflow state machine, guards, actions and persistence

## Purpose

This capability lets an application describe a finite state machine in code — named states with
entry/exit actions, and named triggers that move an instance from one state to another subject to
guard predicates — and then drive concrete instances of that machine over a typed payload
(`TData`). A definition is built once with a fluent builder (`WorkflowBuilder<TData>`) and validated
at `Build()` time; instances (`WorkflowInstance<TData>`) carry the current state, a status, the
payload, and an append-only history of state changes. `WorkflowEngine` is the only component that
mutates an instance: it resolves the transition for a trigger, evaluates guards, runs the
exit/transition/entry actions in a fixed order, records history, and reports the outcome as a
`TransitionResult` (success / denied / not-found) or throws for the illegal cases.

Because definitions hold `Func` delegates they are never persisted; only instances are.
`IWorkflowInstanceStore<TData>` is the persistence seam, implemented once, as `FactoryWorkflowInstanceStore<TData>`
over a backend's store factory, so SQL, MongoDB, RavenDB, Cosmos DB, Elasticsearch, JSON, XML and InMemory all run
the same code. It serializes the payload and the history to strings and stores them alongside the current state and
status in one model, `WorkflowInstanceModel`. Because every workflow keeps its instances in one table/collection,
the workflow name is a required argument on every operation that needs one, and a
save aimed at another workflow's instance is refused. Two diagram generators (Mermaid, Graphviz DOT)
render a definition for documentation.

Consumers are application services that need approval chains, order/document lifecycles or any
state-gated process, plus the DI extension `AddWorkflowEngine` that registers the engine and the
default diagram generator.

## Requirements

### Requirement: Workflow name is validated at builder construction

The system SHALL reject a null, empty or whitespace-only workflow name when `WorkflowBuilder<TData>`
is constructed, by throwing `ArgumentException` with parameter name `name`.

#### Scenario: Whitespace workflow name

- **Given** an application constructing a workflow definition
- **When** `new WorkflowBuilder<OrderData>("   ")` is called
- **Then** an `ArgumentException` is thrown with message "Workflow name cannot be null or empty." and `ParamName` `"name"`

#### Scenario: Valid workflow name

- **Given** an application constructing a workflow definition
- **When** `new WorkflowBuilder<OrderData>("OrderApproval")` is called
- **Then** the builder is created and the eventual `WorkflowDefinition<TData>.Name` is `"OrderApproval"`

### Requirement: State and transition names are validated when declared

The system SHALL reject a null, empty or whitespace-only state name in `State(name)` and reject a
null, empty or whitespace-only `trigger`, `fromState` or `toState` in
`Transition(trigger, fromState, toState)`, throwing `ArgumentException` naming the offending
parameter.

#### Scenario: Empty state name

- **Given** a `WorkflowBuilder<TData>`
- **When** `State("")` is called
- **Then** an `ArgumentException` is thrown with message "State name cannot be null or empty." and `ParamName` `"name"`

#### Scenario: Empty trigger

- **Given** a `WorkflowBuilder<TData>`
- **When** `Transition("", "Draft", "Submitted")` is called
- **Then** an `ArgumentException` is thrown with message "Trigger cannot be null or empty." and `ParamName` `"trigger"`

#### Scenario: Empty destination state

- **Given** a `WorkflowBuilder<TData>`
- **When** `Transition("submit", "Draft", " ")` is called
- **Then** an `ArgumentException` is thrown with message "ToState cannot be null or empty." and `ParamName` `"toState"`

### Requirement: Build validates the initial state

The system SHALL, in `WorkflowBuilder<TData>.Build()`, throw `InvalidOperationException` when
`InitialState` was never set, when the configured initial state is not among the declared state
names, when the state it names was declared `IsFinal()`, or when a transition leaves a final state, which could never fire
(TASK-179, SH-L387). `InitialState` SHALL refuse a blank name with `ArgumentException`, as `State` and `Transition` do
(SH-L374); `Guard`, `Action`, `OnEntry` and `OnExit` SHALL refuse a null delegate or reason (SH-L375); and `Build()` SHALL
copy the builders' action and guard lists, so a builder used afterwards cannot change a built definition (SH-L373).

#### Scenario: InitialState never set

- **Given** a builder with states declared but no `InitialState(...)` call
- **When** `Build()` is called
- **Then** an `InvalidOperationException` with message "InitialState must be set before building." is thrown

#### Scenario: InitialState names an undeclared state

- **Given** a builder with states `Draft` and `Approved` and `InitialState("New")`
- **When** `Build()` is called
- **Then** an `InvalidOperationException` with message "InitialState 'New' is not defined as a state." is thrown

#### Scenario: InitialState is a final state

- **Given** a builder where `State("Closed").IsFinal()` and `InitialState("Closed")`
- **When** `Build()` is called
- **Then** an `InvalidOperationException` with message "InitialState 'Closed' cannot be a final state." is thrown

### Requirement: Build validates that every transition endpoint is a declared state

The system SHALL, in `Build()`, throw `InvalidOperationException` for the first transition whose
`FromState` or `ToState` is not among the declared state names, naming the trigger and the offending
state.

#### Scenario: Transition to an undeclared state

- **Given** a builder with states `Draft` and `Submitted` and `Transition("approve", "Submitted", "Approved")`
- **When** `Build()` is called
- **Then** an `InvalidOperationException` with message "Transition trigger 'approve' references undefined ToState 'Approved'." is thrown

#### Scenario: Transition from an undeclared state

- **Given** a builder with states `Draft` and `Submitted` and `Transition("reopen", "Archived", "Draft")`
- **When** `Build()` is called
- **Then** an `InvalidOperationException` with message "Transition trigger 'reopen' references undefined FromState 'Archived'." is thrown

### Requirement: Build refuses a duplicate state name and performs no other structural validation

The system SHALL reject, with `InvalidOperationException` naming the state, a definition that declares a state name
more than once (the engine reads the first declaration, so the second's actions and `IsFinal` never took effect). It
SHALL NOT reject duplicate `(trigger, fromState)` pairs — they are alternatives the engine tries in order —
unreachable states, states with no outgoing transitions, or the absence of any final state.

#### Scenario: Duplicate state declarations are refused

- **Given** a builder where `State("Done")` is called twice
- **When** `Build()` is called
- **Then** `InvalidOperationException` is thrown naming `Done`

#### Scenario: Two transitions sharing trigger and source state

- **Given** `Transition("submit", "Draft", "Fast")` with a guard and `Transition("submit", "Draft", "Slow")` with no guard
- **When** `Build()` is called
- **Then** the definition builds with both transitions present in `Transitions` in declaration order

#### Scenario: No final state at all

- **Given** a builder whose states are all non-final
- **When** `Build()` is called
- **Then** the definition builds and no instance of it can ever reach `WorkflowStatus.Completed`

### Requirement: Fluent builders accumulate configuration in declaration order

The system SHALL collect multiple `OnEntry` / `OnExit` actions per state and multiple `Guard` /
`Action` entries per transition in the order they were declared, expose `And()` returning the parent
`WorkflowBuilder<TData>` from both `StateBuilder<TData>` and `TransitionBuilder<TData>`, and default
a guard's denial reason to `"Guard failed"` when none is supplied.

#### Scenario: Multiple entry actions run in declaration order

- **Given** `State("Approved").OnEntry(a).OnEntry(b)`
- **When** the definition is built
- **Then** `StateDefinition<TData>.OnEntryActions` contains `a` then `b`, and the engine awaits them in that order

#### Scenario: Guard reason defaults

- **Given** `Transition("approve", "Submitted", "Approved").Guard(i => i.Data.Amount < 1000)`
- **When** the guard predicate returns false during a fire
- **Then** the resulting `TransitionResult.DenialReasons` contains the single entry `"Guard failed"`

#### Scenario: Chaining back to the parent builder

- **Given** a `StateBuilder<TData>` or `TransitionBuilder<TData>`
- **When** `And()` is called
- **Then** the originating `WorkflowBuilder<TData>` instance is returned so further states/transitions can be declared

### Requirement: Definition-level permitted triggers are state-only and de-duplicated

The system SHALL, in `WorkflowDefinition<TData>.GetPermittedTriggers(state)`, return the distinct
triggers of all transitions whose `FromState` equals the given state, without evaluating any guard
and without consulting any instance.

#### Scenario: Duplicate triggers collapse

- **Given** two transitions both triggered by `"submit"` from state `Draft`
- **When** `GetPermittedTriggers("Draft")` is called
- **Then** the result contains `"submit"` exactly once

#### Scenario: Guards are ignored at definition level

- **Given** a `"submit"` transition from `Draft` whose guard would fail for every instance
- **When** `GetPermittedTriggers("Draft")` is called
- **Then** `"submit"` is still returned

#### Scenario: State with no outgoing transitions

- **Given** a definition where no transition has `FromState == "Closed"`
- **When** `GetPermittedTriggers("Closed")` is called
- **Then** an empty list is returned

### Requirement: Instances are created in the definition's initial state and Active

The system SHALL, in `WorkflowInstance<TData>.Create(definition, data)`, mint a new `Guid` as
`InstanceGuid`, set `CurrentState` to `definition.InitialState`, set `Status` to
`WorkflowStatus.Active`, keep the supplied `data` reference as `Data`, and start with an empty
`History`.

#### Scenario: Freshly created instance

- **Given** a definition whose `InitialState` is `"Draft"`
- **When** `WorkflowInstance<OrderData>.Create(definition, data)` is called
- **Then** `CurrentState == "Draft"`, `Status == WorkflowStatus.Active`, `History` is empty, `Data` is reference-equal to `data`, and `InstanceGuid != Guid.Empty`

#### Scenario: Two creates never share an id

- **Given** the same definition and payload
- **When** `Create` is called twice
- **Then** the two instances have different `InstanceGuid` values

### Requirement: Instances can be restored with an explicit state, status and history

The system SHALL, in `WorkflowInstance<TData>.Restore(instanceId, currentState, status, data, history)`,
reconstruct an instance verbatim from the supplied values, treating a null `history` as an empty
history, and SHALL expose `History` as an `IReadOnlyList<StateChangeRecord>` typed over the
internally appended `List<StateChangeRecord>`, which it returns directly rather than as a copy or
wrapper.

#### Scenario: Restore with history

- **Given** a persisted state `"Submitted"`, status `Active` and two `StateChangeRecord` entries
- **When** `Restore` is called with them
- **Then** `CurrentState == "Submitted"`, `Status == WorkflowStatus.Active` and `History` contains the two records in the supplied order

#### Scenario: Restore without history

- **Given** `history` passed as `null`
- **When** `Restore` is called
- **Then** `History` is an empty list rather than null

#### Scenario: Restore accepts a state the definition does not contain

- **Given** a persisted `CurrentState` of `"Retired"` that no longer exists in the current definition
- **When** `Restore` is called and a trigger is later fired
- **Then** `Restore` succeeds, and the engine finds no matching transition and returns `TransitionResult.NotFound("Retired", trigger)`

### Requirement: Firing observes cancellation before doing any work

The system SHALL call `cancellationToken.ThrowIfCancellationRequested()` as the first statement of
`WorkflowEngine.FireAsync`, before type-checking the instance, before status checks and before any
guard or action runs.

#### Scenario: Already-cancelled token on a guard-only transition

- **Given** an active instance and a transition with guards but no actions
- **When** `FireAsync(definition, instance, "submit", new CancellationToken(true))` is awaited
- **Then** an `OperationCanceledException` is thrown, the instance's `CurrentState` and `Status` are unchanged, and no history record is appended

### Requirement: Firing requires the concrete WorkflowInstance type

The system SHALL throw `ArgumentException` (parameter name `instance`) when the `IWorkflowInstance<TData>`
passed to `FireAsync` is not a `WorkflowInstance<TData>`, because the engine mutates the instance
through internal setters.

#### Scenario: Foreign IWorkflowInstance implementation

- **Given** a caller-supplied class implementing `IWorkflowInstance<TData>` that is not `WorkflowInstance<TData>`
- **When** `FireAsync` is awaited with it
- **Then** an `ArgumentException` with message "Instance must be created via WorkflowInstance<TData>.Create()." and `ParamName` `"instance"` is thrown

### Requirement: Transitions run to completion; follow-up triggers are raised, not fired

The system SHALL run each transition on an instance to its end before anything else happens on that instance:

- independent `FireAsync` calls on one `WorkflowInstance` object SHALL be serialized — another caller waits until the
  running call has finished and then evaluates against the state it left;
- an action or a state-changed subscriber that wants to advance the instance SHALL call
  `IWorkflowEngine.Raise(definition, instance, trigger)`, which queues the trigger and returns at once; the queued
  triggers SHALL run in order after the current transition, inside the same `FireAsync` call, each to completion, and
  each may raise more;
- a `FireAsync` on the instance from inside its own transition (a flow carrying the running fire's token) SHALL throw
  `InvalidOperationException` naming `Raise`, at once — so it neither interrupts the transition nor waits for it. From an
  action this fails the action, so the instance is `Faulted`; code that awaited such a fire to chain transitions — which
  worked before TASK-172 — must `Raise` instead (breaking, the user's decision);
- `Raise` with no transition running on the instance in the calling flow SHALL throw `InvalidOperationException`
  naming `FireAsync`;
- when the caller's own transition — or a follow-up's — fails, is cancelled, is denied or finds no transition, the
  triggers raised during it (a guard can raise) SHALL be discarded, and only those: each raise is tagged with the
  transition candidate whose guard or action made it, and a denied candidate's raises are dropped before the next
  candidate is tried;
- once the caller's token is cancelled, no further follow-up SHALL start: the next one is reported with an
  `OperationCanceledException` as its `Error` and the rest are discarded; when a raised trigger's transition fails or is cancelled, its outcome SHALL be
  reported (see the result requirement) — the instance `Faulted` on a failure, rolled back with its status unchanged on a
  cancellation — and the remaining queued triggers are discarded;
- `Raise` and the draining of the queue SHALL share a lock, so branches of one action may raise concurrently, and a
  `Raise` after the fire has drained its queue SHALL be refused rather than accepted and lost.

`History` SHALL return a snapshot that is safe to enumerate while another thread fires. The lock guards one in-memory
object: `LoadAsync` builds a new object per load, so two requests that each load the same instance are not serialized —
their race is the store's ([[TASK-1093]]). Work an action starts carries the transition's token, so a `FireAsync` from it
while the transition runs is refused like any fire from inside (use `Raise`) — so a chain that leads back through work the
transition started (A's action fires B, whose action fires A) is refused at once rather than deadlocking; the refusal
SHALL be thrown at the call, not into the returned `Task`, so a fire nobody awaits is not refused silently. For detached work
(started, not awaited) the outcome depends on timing — refused while the transition runs, a normal fire after — so
detached work advances the instance with `Raise` while the transition runs. The fire SHALL stop accepting raises in the
same locked step that finds its queue empty (and on every other way out), so a `Raise` is either run or refused, never
accepted and dropped. One fire SHALL
run at most `WorkflowEngine.MaxFollowUps` (1000 by default, positive) raised follow-ups; past it, it SHALL stop with a
failed follow-up naming a probable cycle and discard the rest.

Because fires of one instance take turns, an action SHALL NOT await a fire that can wait for its own transition — a fire
of another instance whose action awaits a fire of this one, or a fire of its own instance arriving from a flow outside the
transition (a hosted consumer); the documented rule is the state-machine and actor one, send rather than wait: raise the
own instance's trigger, start another instance's fire without awaiting it or after `FireAsync` returns. As a safety net,
`WorkflowEngine.LockWaitTimeout` (and `WorkflowEngineOptions.LockWaitTimeout`), null by default, SHALL make a fire that
waits longer than it for the instance's turn throw `WorkflowLockTimeoutException`, changing nothing on the instance; a
value that is zero, negative (other than infinite) or beyond the lock's limit SHALL be refused with
`ArgumentOutOfRangeException` when it is set. Argument errors (a null or foreign instance) SHALL arrive in the returned
`Task`; only the run-to-completion refusal is thrown at the call.

#### Scenario: A second independent fire waits and sees the new state

- **Given** a `"submit"` transition from `Draft` to `Review` whose action is still running for one call
- **When** a second, unrelated `"submit"` is fired on the same instance
- **Then** it does not complete until the first has; it then returns `NotFound` (Review has no `"submit"`), and `History` holds one record

#### Scenario: A raised trigger runs after the transition that raised it

- **Given** `Review`'s `OnEntry` raises `"approve"`
- **When** `"submit"` is fired from `Draft`
- **Then** during the entry action the instance is still in `Review`; afterwards it is in `Approved`, `History` reads `Review`, `Approved`, the result is the `submit` success with one follow-up (`approve`, success), and each transition was announced exactly once, in that order

#### Scenario: A direct fire from inside the transition is refused

- **Given** `Review`'s `OnEntry` calls `FireAsync(..., "approve")`
- **When** `"submit"` is fired
- **Then** it completes at once with `WorkflowActionException` whose inner `InvalidOperationException` names `Raise`

#### Scenario: The lock-wait timeout ends a cross-instance deadlock

- **Given** an engine with `LockWaitTimeout` of 300 ms, and instances `A` and `B` whose `Review` entry action awaits a fire of the other
- **When** both are fired at once, so each action waits for the other instance's turn
- **Then** both fires end with `WorkflowActionException` wrapping `WorkflowLockTimeoutException`, instead of hanging

#### Scenario: A failed transition discards what it raised

- **Given** `Review`'s first `OnEntry` raises `"approve"` and its second throws
- **When** `"submit"` is fired
- **Then** `WorkflowActionException` is thrown, the instance is back in `Draft`, and `approve` never ran

### Requirement: Completed and faulted instances reject all triggers

The system SHALL throw `WorkflowCompletedException` when `instance.Status` is
`WorkflowStatus.Completed` and `WorkflowFaultedException` when it is `WorkflowStatus.Faulted`, both
carrying the definition's `Name` and the instance's `InstanceGuid`, and SHALL accept triggers for both
`Active` and `NotStarted`.

#### Scenario: Trigger on a completed instance

- **Given** an instance whose `Status` is `Completed`
- **When** `FireAsync(definition, instance, "reopen")` is awaited
- **Then** a `WorkflowCompletedException` is thrown with message "Workflow '{name}' instance '{id}' is already completed and cannot accept new triggers." and `WorkflowName`/`InstanceGuid` populated

#### Scenario: Trigger on a faulted instance

- **Given** an instance whose `Status` is `Faulted`
- **When** `FireAsync` is awaited with any trigger
- **Then** a `WorkflowFaultedException` is thrown with message "Workflow '{name}' instance '{id}' is faulted and cannot accept new triggers."

#### Scenario: Trigger on a NotStarted instance

- **Given** an instance restored with `Status == WorkflowStatus.NotStarted`
- **When** a valid trigger is fired and succeeds
- **Then** the transition is applied, history is appended, and `Status` becomes `Active` (or `Completed` at a final state).
  It stayed `NotStarted`: the engine only ever assigned `Completed` or `Faulted` (TASK-179, SH-L377)

#### Scenario: A guard that throws is named

- **Given** a transition whose guard throws
- **When** its trigger is fired
- **Then** a `WorkflowGuardException` carries the workflow, instance, state and trigger with the guard's exception inside,
  and the instance is unchanged (nothing ran, so it is not faulted). It escaped raw (TASK-179, SH-L367)

#### Scenario: A null definition or trigger is refused

- **Given** `FireAsync(null, instance, "go")` or `FireAsync(definition, instance, null)`
- **When** it is awaited
- **Then** `ArgumentNullException` names `definition` or `trigger` (TASK-179, SH-L376)

### Requirement: An unmatched trigger is a result, not an exception

The system SHALL return `TransitionResult.NotFound(instance.CurrentState, trigger)` when no
transition in the definition has both `FromState == instance.CurrentState` and
`Trigger == trigger`, leaving the instance untouched.

#### Scenario: Trigger not defined for the current state

- **Given** an active instance in state `Draft` and a definition where `"approve"` only leaves `Submitted`
- **When** `FireAsync(definition, instance, "approve")` is awaited
- **Then** the result has `IsNotFound == true`, `IsSuccess == false`, `FromState == "Draft"`, `ToState == null`, `Trigger == "approve"`, `DenialReasons` empty, and the instance's state, status and history are unchanged

### Requirement: The first transition whose guards pass fires

The system SHALL try the transitions leaving the current state with the fired trigger in declaration order, and SHALL
fire the first whose guards all pass. It SHALL return `Denied` only when every candidate is denied, carrying every
candidate's failing guard reasons in order.

#### Scenario: An unguarded fallback is reached

- **Given** `Transition("submit", "Draft", "Fast").Guard(i => i.Data.Amount < 100)` declared before `Transition("submit", "Draft", "Slow")` with no guard
- **When** `"submit"` is fired on an instance whose `Amount` is 500
- **Then** the instance moves to `Slow`; with `Amount` 50 it moves to `Fast`

#### Scenario: Every candidate denies

- **Given** two `"go"` transitions from `Draft` whose guards fail with `"not A"` and `"not B"`
- **When** `"go"` is fired
- **Then** the result is `Denied` with reasons `"not A"`, `"not B"`

#### Scenario: Engine-level permitted triggers agree with that selection

- **Given** the `Fast`/`Slow` definition and an instance with `Amount` 500
- **When** `GetPermittedTriggers(definition, instance)` is called
- **Then** `"submit"` is listed, because a transition of that group passes its guards

### Requirement: All failing guards are reported and nothing is mutated

The system SHALL evaluate every guard of the selected transition (no short-circuit), and when one or
more predicates return false SHALL return `TransitionResult.Denied` carrying every failing guard's
reason in declaration order, without running any exit, transition or entry action and without
changing state, status or history.

#### Scenario: Two guards fail

- **Given** a transition with guards `(p1,"needs approver")` and `(p2,"needs budget")`, both returning false
- **When** the trigger is fired
- **Then** the result has `IsDenied == true`, `DenialReasons == ["needs approver", "needs budget"]`, `ToState == null`, and no action delegate was invoked

#### Scenario: All guards pass

- **Given** a transition whose every guard predicate returns true
- **When** the trigger is fired
- **Then** the transition proceeds to its action phases

### Requirement: A successful transition runs actions in a fixed order and records history last

The system SHALL, on a permitted transition, await the source state's `OnExitActions`, then the
transition's `Actions`, then assign `CurrentState = transition.ToState`, then await the destination
state's `OnEntryActions`, then set `Status = Completed` if the destination is `IsFinal`, then append
a `StateChangeRecord(fromState, toState, trigger, DateTime.UtcNow)` to `History`, then invoke the
optional state-changed callback, and finally return `TransitionResult.Success`.

#### Scenario: Ordinary transition

- **Given** an active instance in `Draft`, a `"submit"` transition to `Submitted`, an exit action on `Draft`, a transition action, and an entry action on `Submitted`
- **When** the trigger is fired
- **Then** the three actions ran in the order exit → transition → entry, `CurrentState == "Submitted"`, `Status` is still `Active`, `History` has one record `("Draft","Submitted","submit", <UTC now>)`, and the result is `Success` with `FromState`/`ToState`/`Trigger` populated

#### Scenario: Entry actions observe the new state

- **Given** an `OnEntry` action on the destination state that reads `instance.CurrentState`
- **When** the transition runs
- **Then** the action observes the destination state name, because `CurrentState` is assigned before the entry actions are awaited

#### Scenario: Reaching a final state completes the instance

- **Given** a transition whose destination state was declared `IsFinal()`
- **When** the trigger is fired successfully
- **Then** `Status == WorkflowStatus.Completed`, the history record is still appended, and any subsequent `FireAsync` throws `WorkflowCompletedException`

#### Scenario: Missing state definitions are tolerated

- **Given** a custom `IWorkflowDefinition<TData>` whose `States` does not contain the transition's `FromState` or `ToState`
- **When** the trigger is fired
- **Then** the corresponding exit/entry action loops are skipped (`FirstOrDefault` returned null), the state change still applies, and no exception is raised for the missing definitions

#### Scenario: Cancellation token is propagated to every action

- **Given** exit, transition and entry actions that accept the token
- **When** `FireAsync` is awaited with a token
- **Then** the same `CancellationToken` instance is passed to each action invocation

### Requirement: An action failure faults the instance and is wrapped; a cancellation is undone

The system SHALL catch any exception thrown by an exit, transition or entry action — a `WorkflowException` included —
reset `CurrentState` to the source state, set `Status` to `WorkflowStatus.Faulted`, and throw
`WorkflowActionException` carrying the workflow name, instance id, the phase state (source state for exit/transition
actions, destination state once entry actions are running), the trigger and the original exception as
`InnerException`; no history record SHALL be appended. An `OperationCanceledException` thrown while the caller's token is
cancelled SHALL instead reset `CurrentState` to the source state, leave `Status` as it was and propagate unwrapped, so
the instance can be fired again. Side effects of actions that already ran are not undone in either case, so after a
cancellation a retry runs them again: actions on a path that can be cancelled and retried must be idempotent (the
user's decision, taken with that consequence stated).

#### Scenario: Transition action throws

- **Given** an active instance in `Draft` and a `"submit"` transition to `Submitted` whose action throws `InvalidOperationException`
- **When** the trigger is fired
- **Then** a `WorkflowActionException` is thrown with `State == "Draft"`, `Trigger == "submit"`, message "Action failed during transition 'submit' in state 'Draft' of workflow '{name}'.", `InnerException` the original exception; `CurrentState == "Draft"`, `Status == Faulted`, `History` empty

#### Scenario: Entry action throws — state is rolled back

- **Given** the destination state's `OnEntry` action throws
- **When** the trigger is fired
- **Then** `WorkflowActionException.State` is the destination state name, but `instance.CurrentState` is rolled back to the source state and `Status` is `Faulted`, so a faulted instance never reports a state its history does not contain

#### Scenario: Cancellation during an action is undone

- **Given** an action that observes the token and throws `OperationCanceledException` after the token is cancelled
- **When** the trigger is fired
- **Then** `OperationCanceledException` propagates, `CurrentState` is the source state, `Status` is still `Active` and `History` is unchanged

#### Scenario: A WorkflowException from an action is rolled back like any failure

- **Given** an `OnEntry` action that throws a `WorkflowException` (or a subclass)
- **When** the trigger is fired
- **Then** `WorkflowActionException` wraps it, `CurrentState` is the source state and `Status` is `Faulted`

### Requirement: The state-changed callback is invoked after the transition, and cannot undo it

The system SHALL announce each committed transition exactly once, right after it commits and before the next queued
trigger runs, so subscribers hear transitions in the order of the history, passing the record, the definition's `Name`
and the instance's `InstanceGuid`. Each subscriber SHALL be called on its own. An exception from one SHALL NOT fault the
transition, reach the caller or stop the next subscriber; it SHALL be recorded in
`StateChangedSubscriberFailures` — on `IWorkflowEngine`, so a host holding the interface can read it — keyed by exception
type with the last one kept, and not announced through any event. Callbacks registered through `AddWorkflowEngine(o => o.PublishStateChanges = true)` SHALL each be a separate
subscriber, resolved at each notification (the engine takes a subscriber source), so a callback that itself needs the
engine is not circular; a failure resolving them SHALL be recorded the same way. A subscriber that wants to advance the
instance SHALL call `Raise`; one that calls `FireAsync` on it is refused (recorded), and one that waits for a fire of the
same instance from another thread waits for the transition it is part of.

#### Scenario: Callback receives the record

- **Given** a `WorkflowEngine` constructed with a callback
- **When** a transition from `Draft` to `Submitted` via `"submit"` succeeds
- **Then** the callback is invoked once with that `StateChangeRecord`, the workflow name and the instance id

#### Scenario: Callback throws after a completed transition

- **Given** a callback that throws `InvalidOperationException`
- **When** a transition succeeds and the callback is invoked
- **Then** `FireAsync` returns the success result, `CurrentState` is the destination, the history record stays, and `StateChangedSubscriberFailures` holds the exception under `System.InvalidOperationException`

#### Scenario: One throwing subscriber does not silence the next

- **Given** a callback combining a subscriber that throws and one that counts
- **When** a transition succeeds
- **Then** the counting subscriber is still called

#### Scenario: A subscriber raises the next trigger

- **Given** a subscriber that raises `"approve"` on hearing `Review`
- **When** `"submit"` is fired
- **Then** the instance ends in `Approved` and the subscriber heard two transitions, once each

### Requirement: Engine-level permitted triggers are instance- and guard-aware

The system SHALL return an empty list from `WorkflowEngine.GetPermittedTriggers` when the instance's
`Status` is `Completed` or `Faulted`; otherwise it SHALL group the transitions leaving
`instance.CurrentState` by trigger and return the trigger of each group in which any transition's
guards all pass for that instance, as `FireAsync` tries them in order.

#### Scenario: Terminal instance

- **Given** an instance whose `Status` is `Completed` or `Faulted`
- **When** `GetPermittedTriggers(definition, instance)` is called
- **Then** an empty list is returned regardless of the definition's transitions

#### Scenario: Guard-denied trigger is hidden

- **Given** an active instance in `Submitted` and an `"approve"` transition whose guard fails for it
- **When** `GetPermittedTriggers(definition, instance)` is called
- **Then** `"approve"` is not in the result, while `WorkflowDefinition.GetPermittedTriggers("Submitted")` still lists it

#### Scenario: NotStarted instance is not treated as terminal

- **Given** an instance with `Status == NotStarted` in the initial state
- **When** `GetPermittedTriggers(definition, instance)` is called
- **Then** the guard-passing triggers of the initial state are returned

### Requirement: TransitionResult exposes exactly one outcome flag, its follow-ups, and never a null list

The system SHALL construct results only through `Success`, `Denied`, `NotFound` and `Failed`, such that `Success` sets
`IsSuccess` with both `FromState` and `ToState`, `Denied` sets `IsDenied` with the supplied reasons and a null `ToState`,
`NotFound` sets `IsNotFound` with a null `ToState` and no reasons, and `Failed` sets `IsFailed` with the exception as
`Error` — a follow-up's outcome only, since the caller's own failure is thrown: an action failure (the instance is
`Faulted`), an `OperationCanceledException` (rolled back, or never started), or a `WorkflowCompletedException` /
`WorkflowFaultedException` when an earlier transition already completed or faulted the instance; a guard's exception
leaves the instance as it was (guards run before any action), so a caller reads `Status` rather than assume a fault.
After the caller's own transition commits nothing throws: a cancellation that stops the remaining follow-ups is reported
there too (the user's decision). `DenialReasons` and `FollowUps` SHALL be
empty rather than null when there are none. `FollowUps` SHALL hold the results of the triggers raised during the fire, in
the order they ran; the caller's own transition is reported as it happened (the user's decision), a failed follow-up
included.

#### Scenario: Success shape

- **Given** `TransitionResult.Success("Draft", "Submitted", "submit")`
- **When** the result is inspected
- **Then** `IsSuccess` is true, `IsDenied`, `IsNotFound` and `IsFailed` are false, `ToState == "Submitted"`, and `DenialReasons` and `FollowUps` are empty

#### Scenario: NotFound shape

- **Given** `TransitionResult.NotFound("Draft", "approve")`
- **When** the result is inspected
- **Then** `IsNotFound` is true, `ToState` is null and `DenialReasons.Count == 0`

#### Scenario: A failed follow-up is reported, not thrown

- **Given** a subscriber that raises `"approve"`, whose action throws
- **When** `"submit"` is fired
- **Then** the result is `submit`'s success with one follow-up whose `IsFailed` is true and `Error` a `WorkflowActionException`; the instance is `Faulted` in `Review`

### Requirement: Workflow exceptions carry the workflow name and instance id

The system SHALL expose `WorkflowName` and `InstanceGuid` on `WorkflowException` and on all three
subclasses (`WorkflowCompletedException`, `WorkflowFaultedException`, `WorkflowActionException`),
with `WorkflowActionException` additionally exposing `State` and `Trigger`.

#### Scenario: Diagnosing a faulted transition

- **Given** a `WorkflowActionException` caught by the caller
- **When** its properties are read
- **Then** `WorkflowName`, `InstanceGuid`, `State`, `Trigger` and `InnerException` identify the workflow, the instance, the phase and the root cause

### Requirement: DI registration provides a singleton engine and the Mermaid generator

The system SHALL register, from `AddWorkflowEngine()`, a singleton `IWorkflowEngine` instance with no
state-changed callback and `IWorkflowDiagramGenerator` implemented by `MermaidDiagramGenerator`; and
from `AddWorkflowEngine(configure)` with `WorkflowEngineOptions.PublishStateChanges == true`, a
singleton engine whose callback resolves all registered
`Action<StateChangeRecord, string, Guid>` services and invokes each of them per state change.
`DotDiagramGenerator` SHALL NOT be registered by either overload. A later call SHALL replace the earlier registrations, so
two calls leave one engine, the last one's (TASK-179, SH-L378), and a null `configure` is refused. Subscribers are resolved
from the root provider at each notification, so they must be registered as singletons or transients; a scoped one fails to
resolve, and that failure is recorded in `StateChangedSubscriberFailures` (SH-L379).

#### Scenario: Default registration

- **Given** an empty `IServiceCollection`
- **When** `AddWorkflowEngine()` is called and the provider is built
- **Then** `IWorkflowEngine` resolves to a singleton `WorkflowEngine` with no callback and `IWorkflowDiagramGenerator` resolves to `MermaidDiagramGenerator`

#### Scenario: Publishing state changes with registered callbacks

- **Given** two `Action<StateChangeRecord, string, Guid>` delegates registered in the container and `AddWorkflowEngine(o => o.PublishStateChanges = true)`
- **When** a transition succeeds on the resolved engine
- **Then** both delegates are invoked with the record, workflow name and instance id

#### Scenario: Publishing enabled with no callbacks registered

- **Given** `AddWorkflowEngine(o => o.PublishStateChanges = true)` and no `Action<StateChangeRecord, string, Guid>` registrations
- **When** a transition succeeds
- **Then** `GetServices` yields nothing, the loop body never runs, and the transition completes normally

#### Scenario: Options overload with publishing disabled

- **Given** `AddWorkflowEngine(o => { })`
- **When** the provider is built
- **Then** the registered engine is a plain `WorkflowEngine()` with no callback

### Requirement: Mermaid rendering emits a state diagram with generated state ids

The system SHALL emit, from `MermaidDiagramGenerator.Generate`, a `stateDiagram-v2` header, one
`state "{Name}" as s{n}` line per state in declaration order, an `[*] --> s{initial}` line, one `s{n} : {Description}`
line per state whose description is not blank, one `s{from} --> s{to} : {Trigger}` line per transition in declaration
order, and one `s{n} --> [*]` line per final state, with the result trailing-trimmed. Every label SHALL have CR/LF
collapsed to spaces, be trimmed, and carry a double quote as `#quot;` (TASK-179, SH-L380: names were the ids with spaces
turned into underscores, so two states merged and a name holding ':' or '-' broke the diagram; SH-L381: a blank
description emitted `Draft : `).

#### Scenario: Definition with a described state and a final state

- **Given** a definition `Order` with initial state `Draft`, `State("In Review").Description("Waiting for approver")`, `Transition("submit", "Draft", "In Review")` and a final `Closed`
- **When** `Generate(definition)` is called
- **Then** the output contains `state "Draft" as s0`, `state "In Review" as s1`, `[*] --> s0`, `s1 : Waiting for approver`, `s0 --> s1 : submit` and the final `Closed`'s `--> [*]`

#### Scenario: Multi-line description

- **Given** a state description containing `"line one\r\nline two"`
- **When** the diagram is generated
- **Then** the description is rendered on one line as `line one line two`, keeping the diagram statement valid

#### Scenario: Names differing only by a space stay two states

- **Given** two states named `"In Review"` and `"In_Review"`
- **When** the diagram is generated
- **Then** they are `s0` and `s1`, each labelled with its own name (TASK-179, SH-L380)

### Requirement: DOT rendering emits a left-to-right digraph with quoted, escaped labels

The system SHALL emit, from `DotDiagramGenerator.Generate`, a `digraph "{Name}"` block with
`rankdir=LR`, rounded rectangle node defaults, a `__start__` point node with an edge to the initial
state, one node line per state whose label is `Name` (or `Name\nDescription` when a description
exists) and which uses `shape=doublecircle` for final states, and one labelled edge per transition;
a backslash SHALL be escaped as `\\` and then a double quote as `\"`, and a line break collapsed to a space, each part of a
label escaped before the line break between name and description is added (TASK-179, SH-L382: only quotes were escaped,
so a trailing backslash left the DOT unterminated).

#### Scenario: Final state and described state

- **Given** a definition with `State("Closed").IsFinal()` and `State("Draft").Description("Editable")`
- **When** `Generate(definition)` is called
- **Then** the output contains `__start__ -> "Draft";`, `"Draft" [label="Draft\nEditable"];`, `"Closed" [label="Closed", shape=doublecircle];` and one `"From" -> "To" [label="trigger"];` line per transition

#### Scenario: Quoted state name

- **Given** a state named `He said "go"`
- **When** the diagram is generated
- **Then** the emitted identifier and label have their quotes escaped as `\"` so the DOT source stays parseable

### Requirement: Definitions are never persisted; only instances are

The system SHALL define persistence solely over instances via
`IWorkflowInstanceStore<TData>` — `SaveAsync(workflowName, instance)`, `LoadAsync(instanceId)`,
`DeleteAsync(instanceId)`, `FindByStateAsync(workflowName, state, limit)`,
`FindByStatusAsync(workflowName, status, limit)` and
`FindByWorkflowNameAsync(workflowName, limit)` — with the workflow name carried per save rather than
as a stored definition, because definitions hold `Func` delegates.

#### Scenario: Round-tripping an instance

- **Given** any backend the store factory serves and an instance advanced to `Submitted` with one history record
- **When** `SaveAsync("OrderApproval", instance)` then `LoadAsync(instance.InstanceGuid)` are awaited
- **Then** the loaded instance has the same `InstanceGuid`, `CurrentState`, `Status`, deserialized `Data` and one history record

#### Scenario: Rebuilding the definition is the caller's job

- **Given** a loaded instance
- **When** the caller wants to fire a trigger
- **Then** it must supply an `IWorkflowDefinition<TData>` built in code, since no definition was persisted

### Requirement: One store implementation persists instances on every backend through its store factory

The system SHALL implement `IWorkflowInstanceStore<TData>` once, as `FactoryWorkflowInstanceStore<TData>`
(Birko.Workflow.Stores), over the `IAsyncBulkStore<WorkflowInstanceModel>` that a backend's `IStoreFactory`
returns, so every backend with a store factory (SQL providers, MongoDB, RavenDB, Cosmos DB, Elasticsearch,
JSON, XML, InMemory) persists instances through the same code. After each write (create, update, delete) on a
store that implements `IAsyncRefreshableStore` (Elasticsearch), the system SHALL refresh it, so a find right
after a save sees the write.

#### Scenario: The same store on two backends

- **Given** an SQLite factory and a MongoDB factory
- **When** `new FactoryWorkflowInstanceStore<OrderData>(factory)` is built for each and the same instance is saved
- **Then** both persist it through the same `SaveAsync`, and both load it back whole

#### Scenario: A find straight after a save on Elasticsearch

- **Given** the Elasticsearch factory
- **When** `SaveAsync("OrderApproval", instance)` is awaited and then `FindByStateAsync("OrderApproval", instance.CurrentState)`
- **Then** the saved instance is found, because the store refreshed the index after the write

### Requirement: Save is an upsert keyed on the instance id, applied only over the version it was loaded with

The system SHALL, in `SaveAsync`, first read the persisted record whose `Guid`
equals `instance.InstanceGuid`; when found it SHALL call
`WorkflowInstanceOwnership.RequireSameWorkflow(existing.WorkflowName, workflowName, instanceId)`
before any mutation, then apply `UpdateFromInstance(instance)`, call the underlying store's update
and return the instance id; when not found it SHALL build a new model via
`FromInstance(workflowName, instance)` and return the underlying store's create result, throwing
`InvalidOperationException` when that result is `Guid.Empty` (a store that wrote nothing, such as one with no
connection, does not make a saved instance). The store never
reassigns `WorkflowName` on the update path.

Each record carries a `Version` (TASK-1093, the user's decision): a create stores 1, and an update SHALL be applied
only while the stored `Version` equals `instance.Version` — the version the instance was loaded or last saved with
(0 when never saved) — and SHALL store that version plus one. A stale save SHALL throw `WorkflowConcurrencyException`
(`ExpectedVersion`, `StoredVersion`) and write nothing; so SHALL a save with a version above 0 whose record is gone
(`StoredVersion` null: deleted since it was loaded, never recreated). `instance.Version` SHALL be the stored version
as soon as the write lands, before the refresh that follows it. Where the underlying store implements
`IAsyncConditionalUpdateStore` (SQL, MongoDB, RavenDB, Cosmos DB, Elasticsearch, InMemory) the save SHALL be one
`UpdateIfAsync` by id, with a read by id (a get, not a search) only to explain a refusal or to find that the row is
missing (then created); so of concurrent saves of one loaded version exactly one is applied. On the JSON and XML stores
the read, check and write run under a process-wide per-instance lock (64 stripes), atomic for one store object in one
process, every store object of any `TData` sharing one stripe array. The version is recorded on the instance when the
write returns, so after a transaction or unit of work rolls back the copy (state, data, history and version) is ahead of
the store and a save of it is refused: it is reloaded. A row with no version deleted between its load and its first save
is recreated by that save (it reads as version 0, like a new instance). Inside a unit of work whose writes wait for its commit, a save of a stored instance SHALL be decided now and enforced at
the commit (TASK-1096; the store opts in with `DeferredDecision.Allow`, which claims never do): a Cosmos DB batch by the item's ETag; a RavenDB cluster-wide unit of work by its atomic guard,
which catches a cluster-wide write in between but not a plain one (measured). The conflict surfaces at the commit as that
unit of work's exception. SQL transactions and MongoDB sessions decide in the statement; Elasticsearch's unit of work is a
bulk buffer the store does not join. `Version` is nullable: a row
with none (a SQL column added later; a MongoDB document written before the field) reads as version 0 and is matched by
a save at version 0. Of concurrent first saves of one new instance one creates it; the key's refusal of the others
(`StoreUniqueViolationException`) SHALL surface as `WorkflowConcurrencyException`, with the store's exception inner. A
table created before the `Version` column needs it added (`EnsureColumns`); schema-ensure does not alter it.

#### Scenario: First save inserts

- **Given** an instance never saved before
- **When** `SaveAsync("OrderApproval", instance)` is awaited
- **Then** a new record is created with `Guid == instance.InstanceGuid`, `CreatedAt` and `UpdatedAt` set to `DateTime.UtcNow`, and the create result is returned

#### Scenario: Second save under the same name updates in place

- **Given** an already-persisted instance and a save under the same `workflowName`
- **When** `SaveAsync("OrderApproval", instance)` is awaited
- **Then** `CurrentState`, `Status`, the serialized data/history and `UpdatedAt` are refreshed, `CreatedAt` and `WorkflowName` are left untouched, `Version` and `instance.Version` advance by one, and `instance.InstanceGuid` is returned

#### Scenario: A copy loaded before another save is refused

- **Given** two copies loaded at version 1, and the first saved (stored version 2)
- **When** the second is saved
- **Then** `WorkflowConcurrencyException` is thrown with `ExpectedVersion` 1 and `StoredVersion` 2, and the first save's data stands

#### Scenario: Concurrent saves of one loaded version

- **Given** eight copies loaded at the same version, saved at once
- **When** the saves complete
- **Then** exactly one is applied and the others throw `WorkflowConcurrencyException`, on every backend

### Requirement: A save aimed at another workflow's instance is refused, not applied

The system SHALL throw `WorkflowInstanceOwnershipException` — a `WorkflowException` carrying
`WorkflowName`, `PersistedWorkflowName` and `InstanceGuid` — from `SaveAsync` when
the persisted record's `WorkflowName` is not ordinally equal to the supplied one, and SHALL leave
that record completely unmodified. Because all workflows and all `TData` types share one
table/collection, an instance id identifies a row rather than a workflow; the rule is stated once in
`Birko.Workflow.Core.WorkflowInstanceOwnership` and called by the store.

#### Scenario: Saving onto a foreign instance leaves it intact

- **Given** an `InvoiceApproval` instance persisted in state `AwaitingSignature`
- **When** a store typed for `OrderData` awaits `SaveAsync("OrderApproval", instance)` with that instance's id
- **Then** a `WorkflowInstanceOwnershipException` is thrown, the record's `WorkflowName`, `CurrentState`, serialized payload, history and `UpdatedAt` are all unchanged, and no second record is created

#### Scenario: The refusal names a way forward

- **Given** any mismatched save
- **When** the exception is inspected
- **Then** its message names both workflows and points at deleting the instance and re-saving it, or relabelling the stored row through the backend store's own `Store` property

#### Scenario: An absent or empty persisted name is refused too

- **Given** a persisted record whose `WorkflowName` is null or empty
- **When** `SaveAsync("OrderApproval", instance)` is awaited
- **Then** the save is refused rather than silently adopting the record, since no code path writes an empty `WorkflowName`

#### Scenario: Concurrent first save

- **Given** two concurrent `SaveAsync` calls for the same brand-new instance
- **When** both observe no existing record and both create
- **Then** the outcome is the backend store's create for an existing `Guid` (a primary-key violation on SQL, a refused create on the stores that key documents by `Guid`), and an overlapping save can lose the first writer's changes; callers must serialize saves per instance id

### Requirement: Load returns null and Delete is a no-op for an unknown instance

The system SHALL return `null` from `LoadAsync` when no record matches the id, and SHALL, in
`DeleteAsync`, read the record first and only call the underlying store's delete when one was found —
deleting a non-existent instance therefore completes silently.

#### Scenario: Loading a missing instance

- **Given** an id that was never saved
- **When** `LoadAsync(id)` is awaited on any backend
- **Then** `null` is returned and no exception is thrown

#### Scenario: Deleting a missing instance

- **Given** an id that was never saved
- **When** `DeleteAsync(id)` is awaited
- **Then** the call completes without error and without touching the underlying store's delete path

#### Scenario: Deleting an existing instance

- **Given** a persisted instance
- **When** `DeleteAsync(instance.InstanceGuid)` is awaited and `LoadAsync` is retried
- **Then** the record is gone and `LoadAsync` returns `null`

### Requirement: Find queries order by UpdatedAt descending and cap at 100 by default

The system SHALL, in `FindByStateAsync`, `FindByStatusAsync` and
`FindByWorkflowNameAsync`, filter on `CurrentState`, on `Status` compared as the integer value of the
`WorkflowStatus` enum, and on `WorkflowName` respectively, order results by `UpdatedAt` descending,
and apply the `limit` argument whose default is `100`.

#### Scenario: Most recently updated first

- **Given** three persisted instances in state `Submitted` saved at different times
- **When** `FindByStateAsync("OrderApproval", "Submitted")` is awaited
- **Then** at most 100 instances are returned, ordered newest `UpdatedAt` first

#### Scenario: Status is matched as an integer

- **Given** instances with `Status` `Active` (1) and `Completed` (2)
- **When** `FindByStatusAsync("OrderApproval", WorkflowStatus.Completed)` is awaited
- **Then** the filter compares the persisted `Status` column/field against `2` and returns only the completed instances

#### Scenario: Explicit limit

- **Given** 500 persisted instances of one workflow
- **When** `FindByWorkflowNameAsync("OrderApproval", limit: 10)` is awaited
- **Then** at most 10 instances are returned

### Requirement: State and status queries are scoped to the workflow the caller names

The system SHALL require a `workflowName` argument on `FindByStateAsync` and `FindByStatusAsync`,
and SHALL filter on `WorkflowName == workflowName` in addition to the state or status
term. The store SHALL NOT hold a store-level workflow name: the name is a per-call argument on
`SaveAsync`, `FindByStateAsync`, `FindByStatusAsync` and `FindByWorkflowNameAsync` alike.

The scope is what makes the `WorkflowInstance<TData>` return type sound. All workflows and all
payload types share one table/collection, `TData` is fixed on the store, and `ToInstance<TData>()`
deserializes a foreign payload into a fully-defaulted `TData` rather than throwing — so an unscoped
query returns another workflow's rows as silently-empty instances of this one's type.

#### Scenario: A foreign workflow's rows are excluded

- **Given** two workflows `OrderApproval` and `InvoiceApproval` persisting to the same store, both with instances in state `Submitted`
- **When** `FindByStateAsync("OrderApproval", "Submitted")` is awaited on a store typed for `OrderData`
- **Then** only the `OrderApproval` instance is returned, with its payload intact

#### Scenario: Status queries are scoped the same way

- **Given** instances of two workflows that are all `Active`
- **When** `FindByStatusAsync("OrderApproval", WorkflowStatus.Active)` is awaited
- **Then** only `OrderApproval` instances are returned

#### Scenario: Find-by-name takes its name from the caller on every backend

- **Given** any backend
- **When** `FindByWorkflowNameAsync("InvoiceApproval")` is awaited
- **Then** `InvoiceApproval` records are returned regardless of which workflow the caller's other queries name, because no store holds a name of its own

### Requirement: A record missing its identity or payload is rejected on restore

The system SHALL throw `InvalidOperationException` from `WorkflowInstanceModel.ToInstance<TData>()` when
the persisted `Guid` is null, when the serialized payload `DataJson` is null, empty or whitespace, or when
deserializing that payload yields null — rather than
minting a replacement id or forcing a null payload into `Restore`.

#### Scenario: Record with no Guid

- **Given** a persisted record whose `Guid` is null
- **When** `ToInstance<OrderData>()` is called
- **Then** an `InvalidOperationException` is thrown reading "Workflow instance row has no Guid and cannot be restored (workflow '{name}')."

#### Scenario: Record with an empty payload

- **Given** a persisted record whose `DataJson` is `string.Empty` (the property default)
- **When** `ToInstance<OrderData>()` is called
- **Then** an `InvalidOperationException` "Workflow instance '{guid}' has empty DataJson and cannot be restored (workflow '{name}')." is thrown instead of an opaque deserializer error

#### Scenario: Payload deserializes to null

- **Given** a persisted record whose `DataJson` is the literal `null`
- **When** `ToInstance<OrderData>()` is called
- **Then** an `InvalidOperationException` "… DataJson deserialized to null and cannot be restored …" is thrown

### Requirement: History deserializing to null degrades to an empty history

The system SHALL substitute an empty history list when the persisted history payload is empty or whitespace (TASK-179,
SH-L370: a JsonException) or deserializes to null, so a record with an absent history still restores.

#### Scenario: Null history JSON

- **Given** a persisted record whose `HistoryJson` is the literal `null` and whose `DataJson` is valid
- **When** `ToInstance<OrderData>()` is called
- **Then** the instance restores with an empty `History` and no exception

#### Scenario: Default history value

- **Given** a record that was never written by `FromInstance`, so `HistoryJson` is its default `"[]"`
- **When** the record is restored
- **Then** `History` is empty

### Requirement: Status is persisted as the enum integer and validated on restore

The system SHALL store `Status` as `(int)instance.Status` and restore it as `(WorkflowStatus)Status`, refusing with
`InvalidOperationException` an integer that is not a `WorkflowStatus` and an empty `CurrentState` (TASK-179, SH-L371: an
undefined status restored and accepted triggers). Saving an instance whose `Data` is null SHALL be refused by name
(SH-L385: the serializer's `ArgumentNullException("value")`).

#### Scenario: Round-trip of a known status

- **Given** an instance whose `Status` is `WorkflowStatus.Completed`
- **When** it is saved and loaded
- **Then** the persisted integer is `2` and the restored `Status` is `WorkflowStatus.Completed`

#### Scenario: Out-of-range persisted status

- **Given** a record whose `Status` column holds `99`
- **When** `ToInstance<OrderData>()` is called
- **Then** `InvalidOperationException` names status 99; the row is not restored (TASK-179, SH-L371)

### Requirement: Payload and history serialization goes through an injectable serializer seam

The system SHALL route the model's payload/history (de)serialization through
`Birko.Serialization.ISerializer`, accepting an optional serializer on `ToInstance`, `FromInstance`
and `UpdateFromInstance` and defaulting to a shared static `SystemJsonSerializer` (camelCase), and
SHALL pass the serializer given to `FactoryWorkflowInstanceStore<TData>`'s constructor to all three.

#### Scenario: Default JSON wire format

- **Given** an instance with a payload property `OrderNumber`
- **When** it is saved with no serializer supplied
- **Then** the stored payload uses the camelCase default of `SystemJsonSerializer`

#### Scenario: Custom serializer supplied

- **Given** a caller-supplied `ISerializer`
- **When** `FromInstance(workflowName, instance, serializer)` and later `ToInstance<TData>(serializer)` are used
- **Then** that serializer performs both directions instead of the static default

### Requirement: One storage model maps to the same table on every backend

The system SHALL persist instances as `WorkflowInstanceModel`, carrying the BCL
`[Table("__WorkflowInstances")]` and `[Key]` on `Guid`, with properties `WorkflowName`, `CurrentState`,
`Status`, `DataJson`, `HistoryJson`, `CreatedAt`, `UpdatedAt`, and `[UtcTimestamps]`, so `CreatedAt` and
`UpdatedAt` are instants. SQL stores it in table `__WorkflowInstances` with a column per property named as
the property, the table and columns of the earlier SQL-only model, so such a table reads and updates as it
is; the document backends name the collection or index from the same `[Table]` name (`StorageName.Of`).

#### Scenario: SQL table and key

- **Given** a SQL backend's factory
- **When** the store is initialised
- **Then** the table is `__WorkflowInstances` and the instance id column is `Guid`, declared as the key

#### Scenario: A table written by the earlier SQL package

- **Given** a SQLite database holding a `__WorkflowInstances` row written by the deleted `Birko.Workflow.SQL` package
- **When** `LoadAsync`, `FindByStateAsync` and `SaveAsync` run over it through the factory store
- **Then** the instance loads whole, is found, and is updated in place

### Requirement: Schema is provisioned and dropped through the underlying store

The system SHALL expose `InitAsync` and `DestroyAsync` on `FactoryWorkflowInstanceStore<TData>`, delegating
to the underlying store's `InitAsync` / `DestroyAsync`.

#### Scenario: Provisioning

- **Given** any backend's factory
- **When** `InitAsync()` is awaited
- **Then** the underlying store creates the table, collection or index if the backend needs one

#### Scenario: Dropping

- **Given** any backend's factory
- **When** `DestroyAsync()` is awaited
- **Then** the underlying store's `DestroyAsync` removes the table/collection/index/file with every workflow's rows

### Requirement: The store is constructed from a store factory

The system SHALL construct `FactoryWorkflowInstanceStore<TData>` from an `IStoreFactory` and an optional
`ISerializer`, throwing `ArgumentNullException` naming `factory` when it is null, and SHALL expose the
factory's store for the model through a public `Store` property.

#### Scenario: Building the store

- **Given** a PostgreSQL store factory
- **When** `new FactoryWorkflowInstanceStore<OrderData>(factory)` is constructed
- **Then** the instance store uses the factory's `IAsyncBulkStore<WorkflowInstanceModel>`, exposed through `Store`

#### Scenario: Null factory argument

- **Given** a null factory
- **When** the constructor is invoked
- **Then** an `ArgumentNullException` naming `factory` is thrown

### Requirement: Instance persistence is generic over a reference-type payload

The system SHALL constrain `IWorkflowInstanceStore<TData>` and every implementation to `TData : class`, so a value-type
payload is refused at compile time through the interface too (TASK-179, SH-L386: only the implementations declared it).

#### Scenario: Reference-type payload

- **Given** a payload class `OrderData`
- **When** `FactoryWorkflowInstanceStore<OrderData>` is instantiated
- **Then** the store compiles and operates

#### Scenario: Value-type payload

- **Given** a payload `struct OrderData`
- **When** a shipped backend is instantiated with it
- **Then** the `where TData : class` constraint rejects it at compile time, on the interface as on the store
