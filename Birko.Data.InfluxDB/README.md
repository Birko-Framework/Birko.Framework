# Birko.Data.InfluxDB

InfluxDB time-series database implementation for the Birko Framework.

## Features

- Time-series data storage with tags/fields model
- High-performance metrics ingestion (sync/async)
- Flux query language support
- Bulk write operations
- Configurable timestamp precision

## Installation

```bash
dotnet add package Birko.Data.InfluxDB
```

## Dependencies

- Birko.Data.Core (AbstractModel)
- Birko.Data.Stores (store interfaces, Settings)
- InfluxDB.Client (InfluxDB 2.x)

## Usage

```csharp
using Birko.Data.InfluxDB.Stores;

var settings = new InfluxDBSettings
{
    Url = "http://localhost:8086",
    Token = "your-token",
    Bucket = "my-bucket",
    Organization = "my-org"
};

var store = new InfluxDBStore<Metric>(settings);

// Write a point
var point = PointData.Measurement("temperature")
    .Tag("deviceId", "device-1")
    .Field("value", 23.5)
    .Timestamp(DateTime.UtcNow, WritePrecision.Ms);
```

### Request timeout

`Settings.RequestTimeout` (`TimeSpan?`) bounds every HTTP request a store or repository makes: a read, the read under an
aggregate, a write. Leave it `null` for the InfluxDB client's default of **10 seconds**, or for the `timeout` the
`Location` carries (`http://host:8086?timeout=60000`, in milliseconds). Setting both is refused when the store is
configured; zero, a negative value and anything over ~49.7 days are refused when set (`Timeout.InfiniteTimeSpan` means
no timeout).

```csharp
var settings = new Settings("http://localhost:8086", "my-bucket", "your-token", "my-org")
{
    RequestTimeout = TimeSpan.FromMinutes(2),
};
```

Large reads need it: every entity is its own series (each point carries its `Guid` as a tag), so reading ~100k points
takes 45–50 s on InfluxDB 2 (measured) and fails at the 10 s default — an aggregate too, since it reads every row. A
change of the point layout is TASK-910.

### Flux Query

```
from(bucket: "metrics")
  |> range(start: -1h)
  |> filter(fn: (r) => r._measurement == "temperature")
  |> aggregateWindow(every: 5m, fn: mean)
```

## Point layout: one series per entity, or opt in

By default a model is stored **one series per entity**: the id is a tag, every other property is a field, and the point's
time is the write time. Finding one entity is fast; reading or aggregating everything is slow, because every entity is a
series of its own.

A time-series model can **opt in** to a layout of its own by marking its timestamp, and its tags:

```csharp
public class Reading : AbstractModel
{
    [InfluxTimestamp] public DateTime At { get; set; }   // the point's time (UTC or local; a DateTimeOffset works too)
    [InfluxTag] public string? Sensor { get; set; }      // tags: string, enum, bool or Guid; few distinct values
    [InfluxTag] public Level Level { get; set; }
    public double Value { get; set; }                     // everything else, and the id, are fields
}
```

Measured through the store (TASK-1184, milliseconds):

| | 100k default | 100k opt-in | 1M opt-in |
|---|---|---|---|
| read everything | 137,572 | 3,285 | 24,789 |
| sum grouped by a tag | 123,869 | 2,094 | 21,438 |
| read / update / delete one entity by id | 200 / 9 / 976 | 899 / 803 / 840 | 8,665 / 7,834 / 7,850 |

An opted-in model's aggregate runs in InfluxDB itself (about 40 ms at 1M points) when it is a Count, the Sum or Avg of an
`int` / `long` field, or the Min or Max of an `int` / `long` / `double` field, grouped by tags, with no filter, time bucket,
ordering or paging. Everything else, a `double` Sum or Avg included, reads the rows and aggregates them in memory, so every
answer is the same either way.

Choose the opt-in layout for readings you read and aggregate in bulk, and keep the default for entities you mostly look up
by id.

**Rules of the opt-in layout:**
- **One point per tag set and instant.** Two entities with the same tag values and timestamp would be one point, and the
  second would silently replace the first. A bulk create or update holding two such items is refused before anything is
  written. A clash with a point already stored is **the caller's promise**: checking it would cost a query per write, and
  InfluxDB has no conditional write.
- **A `DateTime` of unspecified kind is refused**, because the instant it names is unknown.
- **An update that moves an entity** (a new time or tag) writes the new point and deletes the old one, so the entity keeps
  one point. An update of an id that is not stored throws `EntityNotFoundException`, as on every other backend.
- **A point that leaves a tag empty** cannot be deleted alone when another entity's point shares its time and its other
  tags, because a delete cannot say "tag absent". That delete is refused, and nothing changes.
- Invalid declarations are refused by name: two timestamps, a nullable or non-date timestamp, tags without a timestamp, a
  tag on the id, or a tag of another type.

## API Reference

### Stores

- **InfluxDBStore\<T\>** - Sync store
- **InfluxDBBulkStore\<T\>** - Bulk operations
- **AsyncInfluxDBStore\<T\>** - Async store
- **AsyncInfluxDBBulkStore\<T\>** - Async bulk store

### Repositories

- **InfluxDBRepository\<T\>** / **InfluxDBBulkRepository\<T\>**
- **AsyncInfluxDBRepository\<T\>** / **AsyncInfluxDBBulkRepository\<T\>**

## Related Projects

- [Birko.Data.Core](../Birko.Data.Core/) - Models and core types
- [Birko.Data.Stores](../Birko.Data.Stores/) - Store interfaces
- [Birko.Data.InfluxDB.ViewModel](../Birko.Data.InfluxDB.ViewModel/) - ViewModel repositories

## Filter-Based Bulk Operations

Supports filter-based update and delete via default read-modify-save pattern inherited from AbstractBulkStore.

## License

Part of the Birko Framework.
