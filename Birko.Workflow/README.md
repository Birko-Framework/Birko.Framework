# Birko.Workflow

State machine engine for business process automation in the Birko Framework. Provides trigger-based transitions, fluent builder API, guards, actions, and diagram visualization.

## Features

- **Fluent Builder API** — Define workflows with a readable, chainable syntax
- **Trigger-based Transitions** — Fire named triggers (`"approve"`, `"cancel"`) rather than direct state changes
- **Generic `WorkflowDefinition<TData>`** — Type-safe guards and actions on your workflow data
- **Guards** — Conditional transitions with denial reasons
- **Actions** — Async entry/exit/transition actions with cancellation support
- **State History** — Full transition audit trail via `StateChangeRecord`
- **Visualization** — Generate Mermaid and Graphviz DOT diagrams from definitions
- **DI Integration** — `AddWorkflowEngine()` for Microsoft.Extensions.DependencyInjection
- **Persistence** — `IWorkflowInstanceStore<TData>` with SQL, ElasticSearch, MongoDB, RavenDB, and JSON providers
- **Fault handling** — Automatic faulted state on action failures

## Quick Start

### Define a Workflow

```csharp
var workflow = new WorkflowBuilder<OrderData>("OrderProcessing")
    .InitialState("Pending")
    .State("Pending").Description("Awaiting payment").And()
    .State("Paid").OnEntry(async (inst, ct) => { /* send confirmation */ }).And()
    .State("Shipped").And()
    .State("Delivered").IsFinal().And()
    .State("Cancelled").IsFinal().And()
    .Transition("pay", "Pending", "Paid")
        .Guard(inst => inst.Data.PaymentReceived, "Payment required")
        .And()
    .Transition("ship", "Paid", "Shipped").And()
    .Transition("deliver", "Shipped", "Delivered").And()
    .Transition("cancel", "Pending", "Cancelled").And()
    .Transition("cancel", "Paid", "Cancelled").And()
    .Build();
```

### Execute Transitions

```csharp
var engine = new WorkflowEngine();
var instance = WorkflowInstance<OrderData>.Create(workflow, orderData);

var result = await engine.FireAsync(workflow, instance, "pay");

if (result.IsSuccess)
    Console.WriteLine($"Moved from {result.FromState} to {result.ToState}");
else if (result.IsDenied)
    Console.WriteLine($"Denied: {string.Join(", ", result.DenialReasons)}");
else if (result.IsNotFound)
    Console.WriteLine($"No transition for trigger '{result.Trigger}' in state '{result.FromState}'");
```

### Advance From Inside a Transition (Run-to-Completion)

An action or a state-changed subscriber never fires the instance directly — that would interrupt the transition still
running. It queues the next trigger with `Raise`, which runs as soon as the current transition completes, inside the
same `FireAsync` call:

```csharp
.State("Review").OnEntry((inst, ct) =>
{
    if (inst.Data.Amount < 100) engine.Raise(workflow, inst, "approve");
    return Task.CompletedTask;
})
```

The raised triggers' results are in `result.FollowUps`. If the transition that raised them fails, they are discarded.
Once your own trigger's transition has committed, `FireAsync` does not throw: a failed or cancelled follow-up is reported
in `FollowUps` — read it, and the instance's `Status`, when that matters. A state-changed subscriber is synchronous and
raises; it must not be an `async` lambda that fires the instance.

### Firing Another Instance From an Action

Fires of one instance take turns, so an action must never **await** a fire that could be waiting for the action's own
transition. That is the run-to-completion rule of UML/SCXML state machines and actor runtimes (send, don't wait):

- the action's **own** instance: `Raise` the trigger (above);
- **another** instance: start its fire without awaiting it, or fire it after your `FireAsync` returns — awaiting it
  deadlocks if that instance's action awaits a fire of yours;
- never await a fire of your own instance that runs on another thread (an in-process bus handler, a background queue).

Work a transition starts and does not await (a `Task.Run`, a timer) inherits it: while the transition runs, that work
advances the instance only with `Raise` — a `FireAsync` from it is refused, and a `Raise` after the transition ended is
refused too, so detached work should not depend on when it runs. Anything a running transition started counts as
inside it until it ends, so a chain that leads back (A's action fires B,
whose action fires A) is refused at once rather than deadlocking. A chain of raised triggers is capped at `MaxFollowUps`
(1000) per fire, so a raise cycle stops with a failed follow-up instead of running forever.

As a safety net for cycles between independent callers, give the engine a lock-wait timeout; a fire that would wait
longer fails with `WorkflowLockTimeoutException` instead of hanging:

```csharp
services.AddWorkflowEngine(o => o.LockWaitTimeout = TimeSpan.FromSeconds(30));
// or: new WorkflowEngine { LockWaitTimeout = TimeSpan.FromSeconds(30) }
```

### Query Permitted Triggers

```csharp
var triggers = engine.GetPermittedTriggers(workflow, instance);
// ["pay", "cancel"] when in "Pending" state
```

### Generate Diagrams

```csharp
var mermaid = new MermaidDiagramGenerator();
Console.WriteLine(mermaid.Generate(workflow));
// stateDiagram-v2
//     [*] --> Pending
//     Pending : Awaiting payment
//     Pending --> Paid : pay
//     ...

var dot = new DotDiagramGenerator();
Console.WriteLine(dot.Generate(workflow));
// digraph "OrderProcessing" { ... }
```

### Dependency Injection

```csharp
services.AddWorkflowEngine();

// With state change publishing
services.AddWorkflowEngine(options =>
{
    options.PublishStateChanges = true;
});
```

### Restore Instance (for persistence)

```csharp
var restored = WorkflowInstance<OrderData>.Restore(
    instanceId: savedId,
    currentState: "Paid",
    status: WorkflowStatus.Active,
    data: loadedData,
    history: savedHistory);
```

## Architecture

### Engine Flow

1. Find matching transition (currentState + trigger)
2. Evaluate guards — collect denial reasons
3. Execute OnExit actions → transition actions → set state → OnEntry actions
4. Mark as Completed if final state reached
5. Record history and invoke state change callback
6. On action failure: set Faulted status, throw `WorkflowActionException`

### Key Types

| Type | Purpose |
|------|---------|
| `WorkflowBuilder<TData>` | Fluent API to define workflows |
| `WorkflowDefinition<TData>` | Immutable workflow blueprint |
| `WorkflowInstance<TData>` | Mutable state holder |
| `WorkflowEngine` | Stateless transition executor |
| `TransitionResult` | Success/Denied/NotFound outcome |
| `MermaidDiagramGenerator` | Mermaid stateDiagram-v2 output |
| `DotDiagramGenerator` | Graphviz DOT output |

## License

MIT License - see [License.md](License.md)
