# Birko.Telemetry

Thin instrumentation layer for the Birko framework, providing metrics and distributed tracing for store operations. Built on .NET built-in APIs (`System.Diagnostics.Metrics`, `System.Diagnostics.Activity`) with zero external NuGet dependencies.

## Features

- **Store Metrics** — Histogram for operation duration, counters for operation count and errors, with tags for store type, entity type, operation name, and bulk flag
- **Distributed Tracing** — Automatic `Activity` creation for every store operation with proper status codes
- **Store Wrappers** — Decorator wrappers for `IStore<T>`, `IBulkStore<T>`, `IAsyncStore<T>`, and `IAsyncBulkStore<T>`
- **Fluent API** — Extension methods to easily wrap any store with instrumentation

## Usage

### Wrapping a Store

```csharp
using Birko.Telemetry;

// Wrap a sync store
var instrumented = myStore.WithInstrumentation<MyStoreType, MyEntity>();

// Wrap a bulk store
var instrumentedBulk = myBulkStore.WithBulkInstrumentation<MyBulkStoreType, MyEntity>();

// Wrap an async store
var instrumentedAsync = myAsyncStore.WithAsyncInstrumentation<MyAsyncStoreType, MyEntity>();

// Wrap an async bulk store
var instrumentedAsyncBulk = myAsyncBulkStore.WithAsyncBulkInstrumentation<MyAsyncBulkStoreType, MyEntity>();
```

### ASP.NET Core: correlation ID

The correlation-ID middleware, its options, `AddBirkoTelemetry` and `UseBirkoCorrelationId` are in
[Birko.Telemetry.AspNetCore](../Birko.Telemetry.AspNetCore/README.md) (TASK-1062), so this project needs no ASP.NET Core
and a plain library or a single-file CLI can import it.

### Consuming Metrics

Use `MeterListener` or an OpenTelemetry exporter to consume metrics from the `Birko.Data.Store` meter:

- `birko.store.operation.duration` — Histogram (ms)
- `birko.store.operation.count` — Counter
- `birko.store.operation.errors` — Counter

## Conventions

All telemetry names are defined in `BirkoTelemetryConventions`:

| Constant | Value |
|----------|-------|
| MeterName | `Birko.Data.Store` |
| ActivitySourceName | `Birko.Data.Store` |
| OperationDurationMetric | `birko.store.operation.duration` |
| OperationCountMetric | `birko.store.operation.count` |
| OperationErrorMetric | `birko.store.operation.errors` |

## Dependencies

- Birko.Data.Core (AbstractModel)
- Birko.Data.Stores (IStore, IAsyncStore, IBulkStore, IAsyncBulkStore, IStoreWrapper)
- No external NuGet packages

## Filter-Based Bulk Operations

All filter-based bulk operations (`Update(filter, PropertyUpdate)`, `Update(filter, Action)`, `Delete(filter)`) are instrumented with metrics and tracing, tagged as bulk operations.

## License

This project is licensed under the MIT License - see the [License.md](License.md) file for details.
