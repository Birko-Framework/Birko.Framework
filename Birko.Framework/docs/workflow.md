# Workflow Engine

Birko.Workflow provides a trigger-based state machine engine for business process automation.

## Core Concepts

- **WorkflowDefinition** — Immutable blueprint: states, transitions, guards, actions
- **WorkflowInstance** — Mutable state holder: current state, status, history, data
- **WorkflowEngine** — Stateless executor: evaluates guards, runs actions, transitions state
- **Trigger** — Named event that causes a transition (e.g., `"approve"`, `"cancel"`)
- **Guard** — Condition that must be true for a transition to proceed
- **Action** — Async callback executed on state entry, exit, or during transition

## Defining a Workflow

```csharp
using Birko.Workflow.Definition;

var workflow = new WorkflowBuilder<ReservationData>("HotelReservation")
    .InitialState("Pending")
    .State("Pending").Description("Awaiting confirmation").And()
    .State("Confirmed")
        .OnEntry(async (inst, ct) => await SendConfirmationEmail(inst.Data))
        .And()
    .State("CheckedIn").And()
    .State("CheckedOut").IsFinal().And()
    .State("Cancelled").IsFinal().And()
    .Transition("confirm", "Pending", "Confirmed")
        .Guard(inst => inst.Data.PaymentReceived, "Payment required")
        .Action(async (inst, ct) => await ProcessPayment(inst.Data))
        .And()
    .Transition("checkIn", "Confirmed", "CheckedIn").And()
    .Transition("checkOut", "CheckedIn", "CheckedOut").And()
    .Transition("cancel", "Pending", "Cancelled").And()
    .Transition("cancel", "Confirmed", "Cancelled")
        .Action(async (inst, ct) => await RefundPayment(inst.Data))
        .And()
    .Build();
```

## Executing Transitions

```csharp
using Birko.Workflow.Execution;

var engine = new WorkflowEngine();
var instance = WorkflowInstance<ReservationData>.Create(workflow, data);

// Fire a trigger
var result = await engine.FireAsync(workflow, instance, "confirm");

if (result.IsSuccess)
{
    // Transitioned: result.FromState -> result.ToState
}
else if (result.IsDenied)
{
    // Guards failed: result.DenialReasons
}
else if (result.IsNotFound)
{
    // No transition for this trigger in current state
}
```

## Engine Flow

1. Find transition matching `(currentState, trigger)`
2. Evaluate all guards — collect denial reasons if any fail
3. Execute OnExit actions of the current state
4. Execute transition actions
5. Update `CurrentState` to the target state
6. Execute OnEntry actions of the new state
7. If the new state is final, set `Status = Completed`
8. Append `StateChangeRecord` to history
9. Invoke optional state change callback

If any action throws, the instance is set to `Faulted` and a `WorkflowActionException` is thrown.

## Guards

Guards are predicates with a reason string. All guards must pass for the transition to proceed.

```csharp
.Transition("approve", "Review", "Approved")
    .Guard(inst => inst.Data.Score >= 70, "Score must be at least 70")
    .Guard(inst => inst.Data.ReviewerApproved, "Reviewer approval required")
    .And()
```

If multiple guards fail, all failure reasons are returned in `TransitionResult.DenialReasons`.

## Actions

Actions are async callbacks with cancellation support:

```csharp
// State entry/exit actions
.State("Approved")
    .OnEntry(async (inst, ct) => await NotifyApplicant(inst.Data))
    .OnExit(async (inst, ct) => await LogStateExit(inst.Data))
    .And()

// Transition actions
.Transition("approve", "Review", "Approved")
    .Action(async (inst, ct) => await RecordApprovalTime(inst.Data))
    .And()
```

Execution order: OnExit (from) → Transition actions → state update → OnEntry (to).

## Workflow Status

| Status | Description |
|--------|-------------|
| `NotStarted` | Instance created but not yet used |
| `Active` | In progress, accepting triggers |
| `Completed` | Reached a final state |
| `Faulted` | An action threw an exception |

## Persistence

The engine is stateless — `WorkflowInstance` holds all mutable state. Use `IWorkflowInstanceStore<TData>` for persistence:

```csharp
using Birko.Workflow.Core;

// Save an instance
await store.SaveAsync("HotelReservation", instance);

// Load and continue
var instance = await store.LoadAsync(instanceId);
var result = await engine.FireAsync(workflow, instance!, "checkIn");
await store.SaveAsync("HotelReservation", instance);

// Query instances (the workflow name is required: every workflow shares one table, SH-H056)
var active = await store.FindByStatusAsync("HotelReservation", WorkflowStatus.Active);
var pending = await store.FindByStateAsync("HotelReservation", "Pending");
var reservations = await store.FindByWorkflowNameAsync("HotelReservation");
```

### The store: any backend, through its store factory (Birko.Workflow.Stores)

One implementation, `FactoryWorkflowInstanceStore<TData>`, runs on every backend that has an `IStoreFactory`: SQLite,
PostgreSQL, MySQL, SQL Server, MongoDB, RavenDB, Cosmos DB, Elasticsearch, JSON, XML and InMemory (TASK-1032). It
replaced seven per-backend packages (`Birko.Workflow.SQL`, `.ElasticSearch`, `.MongoDB`, `.RavenDB`, `.JSON`, `.XML`,
`.CosmosDB`), which held the same logic over seven store types and had drifted apart.

```csharp
using Birko.Data.Stores;
using Birko.Workflow.Stores;

var factory = StoreFactory.Create("PostgreSQL", connectionString, p => p.AddPostgreSQL());
var store = new FactoryWorkflowInstanceStore<ReservationData>(factory);
await store.InitAsync();                       // creates __WorkflowInstances if missing
await store.SaveAsync("HotelReservation", instance);
```

- One model, `WorkflowInstanceModel`, table `__WorkflowInstances`: the old SQL package's table and columns, so a SQL
  table it wrote reads as is. `CreatedAt` / `UpdatedAt` are UTC instants (`[UtcTimestamps]`).
- **Data the deleted document-store packages wrote** (their own collection or index names, e.g. Elasticsearch's
  `workflow-instances`) is not read: no consumer had any (measured 2026-12-02, `IWorkflowInstanceStore` had no caller).
- On Elasticsearch each write is refreshed, so a lookup right after a save finds it.
- `SaveAsync` saves only over the version the instance was loaded with, and bumps it (TASK-1093). A copy loaded before
  someone else's save is refused with `WorkflowConcurrencyException` (nothing written): answer 409, or reload, fire the
  trigger again and save — guards then see the current state. A rerun runs the trigger's actions again, so keep side
  effects repeatable or put them in an outbox. After a transaction or unit of work rolls back, reload the instance: the
  copy (state, data, history, version) is ahead of the store. A table created before the `Version` column needs
  `EnsureColumns`.
- A save onto another workflow's instance id is refused (`WorkflowInstanceOwnershipException`, SH-H057).

### Manual Restore (without store)

```csharp
var instance = WorkflowInstance<MyData>.Restore(
    instanceId: savedId,
    currentState: "Confirmed",
    status: WorkflowStatus.Active,
    data: loadedData,
    history: savedHistory);

var result = await engine.FireAsync(workflow, instance, "checkIn");
```

## Visualization

### Mermaid

```csharp
var mermaid = new MermaidDiagramGenerator();
var diagram = mermaid.Generate(workflow);
// stateDiagram-v2
//     [*] --> Pending
//     Pending --> Confirmed : confirm
//     ...
```

### Graphviz DOT

```csharp
var dot = new DotDiagramGenerator();
var diagram = dot.Generate(workflow);
// digraph "HotelReservation" { ... }
```

## Dependency Injection

```csharp
// Basic registration
services.AddWorkflowEngine();

// With state change publishing
services.AddWorkflowEngine(options =>
{
    options.PublishStateChanges = true;
});
```

Registers `IWorkflowEngine` (singleton) and `IWorkflowDiagramGenerator` (MermaidDiagramGenerator).

## Querying Permitted Triggers

```csharp
var triggers = engine.GetPermittedTriggers(workflow, instance);
// Returns triggers available from the current state
// Empty for Completed/Faulted instances
```

## Exception Hierarchy

| Exception | When |
|-----------|------|
| `WorkflowCompletedException` | FireAsync on a Completed instance |
| `WorkflowFaultedException` | FireAsync on a Faulted instance |
| `WorkflowActionException` | An entry/exit/transition action threw (wraps inner exception) |

## Schema Management

Each provider includes a schema utility for table/index/collection management:

```csharp
// SQL: Create __WorkflowInstances table
await SqlWorkflowInstanceSchema.EnsureCreatedAsync<MSSqlConnector>(settings);

// ElasticSearch: Create workflow-instances index
await ElasticSearchWorkflowInstanceSchema.EnsureCreatedAsync(settings);

// MongoDB: Initialize WorkflowInstances collection
await MongoDBWorkflowInstanceSchema.EnsureCreatedAsync(settings);
```
