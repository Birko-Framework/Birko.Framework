---
area: caching
generated-at: de2a35307559d1d923abdc28ce57b62777bc2885
generated-on: 2026-12-02
sources:
  - ../Birko.Caching.Hybrid/HybridCache.cs
  - ../Birko.Caching.Hybrid/HybridCacheL2Failure.cs
  - ../Birko.Caching.Hybrid/HybridCacheOptions.cs
  - ../Birko.Caching.Redis/Exceptions/WholeDatabaseDeleteException.cs
  - ../Birko.Caching.Redis/RedisCache.cs
  - ../Birko.Caching/Core/CacheEntryOptions.cs
  - ../Birko.Caching/Core/CacheRefusedException.cs
  - ../Birko.Caching/Core/CacheResult.cs
  - ../Birko.Caching/Core/ICache.cs
  - ../Birko.Caching/Memory/MemoryCache.cs
  - ../Birko.Caching/Memory/MemoryCacheEntry.cs
  - ../Birko.Caching/Serialization/CacheSerializer.cs
  - ../Birko.Data.SQL.Caching/Caching/SqlCacheKeyBuilder.cs
  - ../Birko.Data.SQL.Caching/Caching/SqlCacheOptions.cs
  - ../Birko.Data.SQL.Caching/Stores/CachedAsyncDataBaseBulkStore.cs
# source-commits: omitted — since the monorepo migration (TASK-457) every source above is inside this
# repo, so `generated-at` covers them (regen step 5c). The old per-sibling shas no longer resolve here.
shaped-by: []
# Evidence pass ran 2026-10-12 over 325 feature-linked tasks: 59 resolved, 266 did not —
# polyrepo-era `pr:` shas the history import rewrote, or no reachable commit whose subject leads with the
# task id; 9 of those are refused by the state gate (todo/cancelled). Earlier entries kept append-only.
# 2026-12-02 (TASK-206): a scoped regen of the HybridCache fallback requirement; the evidence pass was NOT re-run, so
# the two keys below are carried from before. TASK-206 has no feature, so it adds no shaped-by entry.
shaped-by-derived: true
shaped-by-unresolved: 266
---
# Cache abstraction, tiering and query-cache decoration

## Purpose

This capability gives the framework a single caching contract (`ICache`) with three interchangeable
implementations — an in-process `MemoryCache`, a distributed `RedisCache`, and a two-tier `HybridCache`
that layers a local L1 in front of a shared L2 — plus one consumer of that contract:
`CachedAsyncDataBaseBulkStore<DB, T>`, a drop-in SQL store subclass that transparently caches read
results and wipes its table's cache entries on every write. Anything in the framework that wants
memoisation, a distributed cache, or read-through query caching for a SQL store depends on this area.
The three backends deliberately do **not** behave identically for type mismatches, a stored null read
as another type, or `ClearAsync`, and those divergences are recorded below as first-class behaviour.

## Requirements

### Requirement: Unified cache contract

The system SHALL expose all cache backends through `ICache : IDisposable`, whose surface is exactly
`GetAsync<T>`, `SetAsync<T>`, `RemoveAsync`, `ExistsAsync`, `GetOrSetAsync<T>`, `RemoveByPrefixAsync`
and `ClearAsync`, every one taking an optional trailing `CancellationToken` defaulted to `default`, and
`SetAsync` / `GetOrSetAsync` taking an optional `CacheEntryOptions?` defaulted to `null`.

#### Scenario: Backend substitution

- **Given** consumer code typed against `Birko.Caching.ICache`
- **When** it is handed a `MemoryCache`, a `RedisCache` or a `HybridCache`
- **Then** it compiles and runs unchanged, because all three implement the same seven members plus `Dispose()`

#### Scenario: Options and cancellation are optional at every call site

- **Given** a caller invoking `SetAsync("k", value)` with no options and no token
- **When** the call is made
- **Then** it binds to `SetAsync<T>(string, T, CacheEntryOptions? = null, CancellationToken = default)` and the backend substitutes its own default expiration

### Requirement: Lookup results distinguish "absent" from "present but null"

The system SHALL return `CacheResult<T>` from every lookup, a readonly struct exposing `HasValue` and
`Value?`, constructible only via `CacheResult<T>.Hit(value)` (`HasValue == true`) and
`CacheResult<T>.Miss()` (`HasValue == false`, `Value == default`).

#### Scenario: Miss carries the default value

- **Given** a key that is not present in the cache
- **When** `GetAsync<string>(key)` is awaited
- **Then** the result has `HasValue == false` and `Value == null`

#### Scenario: A cached null is a hit, not a miss

- **Given** a `MemoryCache` where `SetAsync<Foo>("k", null)` has been called
- **When** `GetAsync<Foo>("k")` is awaited
- **Then** the result has `HasValue == true` and `Value == null` — the caller can tell "we looked and there is nothing" apart from "we never looked"

### Requirement: Expiration options model

The system SHALL express entry lifetime through `CacheEntryOptions` carrying a nullable
`AbsoluteExpiration`, a nullable `SlidingExpiration` and a `CachePriority Priority` defaulting to
`CachePriority.Normal`, with static factories `Absolute(ttl)`, `Sliding(window)`,
`AbsoluteAndSliding(ttl, sliding)` and `Default` (which is `Absolute(TimeSpan.FromMinutes(5))`).

A zero or negative absolute or sliding window SHALL be refused with `ArgumentOutOfRangeException`: by the
three factories at construction, and — because the properties stay settable — by
`CacheEntryOptions.Validate(options, paramName)`, which passes a null `options` through (it means the
backend default) and which `MemoryCache`, `RedisCache` and `HybridCache` call on the options of every
`SetAsync` and, before the cache is read or the factory runs, of every `GetOrSetAsync` (SH-L041, decided by
the user: a non-positive window used to be a silent already-expired entry on `MemoryCache` and a server error
on Redis).

#### Scenario: A non-positive window is refused at construction

- **Given** `CacheEntryOptions.Absolute(TimeSpan.Zero)`, `Sliding(TimeSpan.FromSeconds(-1))` or `AbsoluteAndSliding(1.Hour(), TimeSpan.Zero)`
- **When** the factory is called
- **Then** `ArgumentOutOfRangeException` is thrown, naming the offending parameter (`ttl`, `window` or `sliding`) (SH-L041)

#### Scenario: A non-positive window set afterwards is refused on every write

- **Given** `new CacheEntryOptions { AbsoluteExpiration = TimeSpan.Zero }`
- **When** it is passed to `SetAsync` or `GetOrSetAsync` on a `MemoryCache`, `RedisCache` or `HybridCache`
- **Then** `ArgumentOutOfRangeException` is thrown before anything is stored, and for `GetOrSetAsync` before the cache is read or the factory runs (SH-L041)

#### Scenario: Default options

- **Given** no explicit options
- **When** `CacheEntryOptions.Default` is read
- **Then** it yields `AbsoluteExpiration == 5 minutes`, `SlidingExpiration == null`, `Priority == Normal`

#### Scenario: Both windows can be set together

- **Given** `CacheEntryOptions.AbsoluteAndSliding(TimeSpan.FromHours(1), TimeSpan.FromMinutes(5))`
- **When** the options are inspected
- **Then** `AbsoluteExpiration == 1 hour` and `SlidingExpiration == 5 minutes` are both populated

#### Scenario: Priority enum values

- **Given** the `CachePriority` enum
- **When** its members are enumerated
- **Then** they are `Low`, `Normal`, `High`, `NeverRemove` in that order

### Requirement: MemoryCache expiry evaluation

The system SHALL treat a `MemoryCacheEntry` as expired when `AbsoluteExpiration` is set and the time
elapsed since its creation timestamp is **strictly greater** than it, or when `SlidingExpiration` is set
and the time elapsed since its last-access timestamp is strictly greater than it; an entry with neither
window set never expires. Both timestamps SHALL be the **monotonic** `TimeProvider.GetTimestamp()` of the
cache's clock, measured with `GetElapsedTime`, so a wall-clock step neither extends nor shortens an entry's
life; the clock is the optional last `MemoryCache` constructor parameter `TimeProvider? clock`, defaulting to
`TimeProvider.System`, through which a test drives expiry (SH-L052). The last-access timestamp is a `long`
read and written with `Volatile`.

#### Scenario: Expiry follows the injected clock

- **Given** `new MemoryCache(clock: fakeTimeProvider)` and `SetAsync("k", v, Absolute(1 minute))`
- **When** the fake clock is advanced by 61 seconds, with no real time passing
- **Then** `GetAsync("k")` returns `Miss()` (SH-L052)

#### Scenario: A wall-clock step does not change an entry's lifetime

- **Given** an entry stored with `Absolute(1 minute)` on a default `MemoryCache`, and a system wall-clock correction of an hour (forward or back) 10 seconds later
- **When** the entry is read
- **Then** it is still live, because `TimeProvider.System.GetTimestamp()` is the monotonic `Stopwatch` timestamp, not `UtcNow` (SH-L052)

#### Scenario: Absolute window elapsed

- **Given** an entry created at T0 with `Absolute(1 minute)`
- **When** `IsExpired()` is evaluated at T0 + 61 seconds
- **Then** it returns `true`

#### Scenario: Exactly at the boundary is still live

- **Given** an entry created at T0 with `Absolute(1 minute)`
- **When** `IsExpired()` is evaluated at exactly T0 + 60 seconds
- **Then** it returns `false`, because the comparison is `>` and not `>=`

#### Scenario: Entry with no expiration set

- **Given** `SetAsync("k", v, new CacheEntryOptions())` (both windows null)
- **When** `IsExpired()` is evaluated at any later time
- **Then** it returns `false` and the entry survives every eviction sweep

### Requirement: MemoryCache lazily removes expired entries on read

The system SHALL, on `MemoryCache.GetAsync` and `MemoryCache.ExistsAsync`, remove an entry it finds
expired from the backing `ConcurrentDictionary` and report `Miss()` / `false` respectively — **without
consulting `CachePriority`**, so a `NeverRemove` entry is still evicted by a read once its window has
elapsed. The removal SHALL go through `RemoveIfUnchanged(key, observed)`, the key/value
`TryRemove(KeyValuePair)` overload, so it removes only the entry the reader observed as expired and never
one a concurrent `SetAsync` wrote in between (SH-L042).

#### Scenario: Expired entry is dropped by the reader

- **Given** a `MemoryCache` holding an entry whose absolute window has elapsed
- **When** `GetAsync<T>(key)` is awaited
- **Then** the result is a `Miss()` and the key is no longer in the dictionary

#### Scenario: NeverRemove does not survive a read after expiry

- **Given** an entry stored with `new CacheEntryOptions { AbsoluteExpiration = 1.Second(), Priority = CachePriority.NeverRemove }`
- **When** `ExistsAsync(key)` is awaited two seconds later
- **Then** it returns `false` and the entry has been removed, because the read path does not check `Priority`

#### Scenario: A fresh write racing an expiry removal survives

- **Given** a reader that has observed key `"k"`'s entry as expired, and a concurrent `SetAsync("k", v2)` (e.g. a `GetOrSetAsync` storing its factory result) that replaces it before the reader removes it
- **When** the reader removes the expired entry
- **Then** the key/value removal does not match the new entry and `v2` stays cached (SH-L042: removal by key alone deleted it)

### Requirement: MemoryCache background eviction removes every expired entry

The system SHALL run a `Timer`-driven `EvictExpired()` sweep at a configurable interval (constructor
parameter `cleanupInterval`, defaulting to 60 seconds) that removes every expired entry **whatever its
`Priority`**, `NeverRemove` included, each through `RemoveIfUnchanged` (SH-L042), returns immediately if the
cache has been disposed, and never touches the per-key lock map. SH-L039: the sweep used to keep an expired
`NeverRemove` entry that the read path had already stopped serving, so it was only retained memory.

#### Scenario: Sweep removes an ordinary expired entry

- **Given** a `MemoryCache(TimeSpan.FromMilliseconds(50))` holding an expired `Normal`-priority entry
- **When** the cleanup timer fires
- **Then** the entry is removed from `_entries`

#### Scenario: Sweep removes an expired NeverRemove entry too

- **Given** the same cache holding an expired `NeverRemove` entry
- **When** the cleanup timer fires
- **Then** the entry is removed from `_entries`, as a read would have removed it (SH-L039)

#### Scenario: Sweep after disposal is a no-op

- **Given** a `MemoryCache` on which `Dispose()` has been called
- **When** an in-flight timer callback reaches `EvictExpired()`
- **Then** the `_disposed` guard returns immediately and no dictionary is touched

### Requirement: MemoryCache sliding refresh happens only on GetAsync

The system SHALL update the entry's last-access timestamp (`MemoryCacheEntry.Touch()`, the clock's
current timestamp) only inside `MemoryCache.GetAsync` for a non-expired entry; `ExistsAsync`, `SetAsync` on a different key, and the
eviction sweep SHALL NOT extend a sliding window.

#### Scenario: Reads keep a sliding entry alive

- **Given** an entry stored with `Sliding(1 minute)`
- **When** `GetAsync` is called every 30 seconds
- **Then** the entry never expires, because each call rewrites the last-access timestamp

#### Scenario: Existence probes do not keep it alive

- **Given** the same entry
- **When** only `ExistsAsync` is called every 30 seconds
- **Then** the entry expires after 60 seconds without access, because `ExistsAsync` does not call `Touch()`

### Requirement: MemoryCache stores values untyped and degrades type mismatch to a miss

The system SHALL store `MemoryCacheEntry.Value` as `object?` together with `StoredType` — the `T` the value
was written with, the only type information a stored null has — and on read SHALL return `Hit(typed)` when
the stored value satisfies `is T`, and `Miss()` when it does not — never an `InvalidCastException`. A stored
`null` SHALL read as `CacheResult<T>.Hit(default!)` only when `typeof(T).IsAssignableFrom(StoredType)`, and
as `Miss()` otherwise (SH-M039: a null cached by a single-entity read used to answer a `List<T>` read of the
same key as "no rows"); the CR-L036 stored-null hit for the same type is kept.

#### Scenario: Wrong requested type reads as a miss

- **Given** `SetAsync<string>("k", "hello")` on a `MemoryCache`
- **When** `GetAsync<int>("k")` is awaited
- **Then** the result is `Miss()`, because `"hello" is int` is false

#### Scenario: Stored null hits only for a type it was stored as

- **Given** `SetAsync<Foo>("k", null)`
- **When** `GetAsync<Bar>("k")` is awaited for an unrelated `Bar`, and then `GetAsync<Foo>("k")`
- **Then** the first result is `Miss()`, because `Bar` is not assignable from the stored `Foo` (SH-M039), and the second is `Hit(default)` — a read as `object` or a base type of `Foo` hits as well

#### Scenario: GetOrSetAsync returns null for a cached null

- **Given** a `MemoryCache` where the key holds a stored `null`
- **When** `GetOrSetAsync<Foo>(key, factory)` is awaited
- **Then** the factory is never invoked and `null` is returned from a `Task<Foo>`-typed method (`result.Value!`) — documented on `ICache.GetOrSetAsync` rather than changed (SH-L047, decided by the user): a caller that may find a cached null asks for a nullable `T`; `RedisCache` and `HybridCache` behave the same since SH-L045

### Requirement: MemoryCache write applies default options when none are given

The system SHALL, in `MemoryCache.SetAsync`, construct the entry with `options ?? CacheEntryOptions.Default`
and unconditionally overwrite any existing entry for that key (indexer assignment, not `TryAdd`).

#### Scenario: No options means five minutes absolute

- **Given** `SetAsync("k", value)` with no options
- **When** the stored entry is inspected
- **Then** its options are `CacheEntryOptions.Default` — a 5-minute absolute window

#### Scenario: Re-set resets the creation time

- **Given** a key already holding an entry created at T0
- **When** `SetAsync` is called again for the same key at T1
- **Then** a brand-new `MemoryCacheEntry` replaces it with its creation timestamp taken at T1, restarting the absolute window

### Requirement: MemoryCache stampede protection via reference-counted per-key locks

The system SHALL guard `MemoryCache.GetOrSetAsync` with a per-key `SemaphoreSlim(1, 1)`: it performs an
unlocked read, then acquires a live (`!Removed`) `KeyLock` — looping to create a fresh one if the
instance it obtained is being retired — re-checks the cache after acquiring the semaphore, and only then
invokes the factory and stores the result. `Semaphore.WaitAsync(ct)` is awaited in its own `try`: when the
wait throws (cancelled, or a disposed semaphore) the caller SHALL give its reference back through
`ReleaseKeyLock` and rethrow, without releasing a semaphore it never acquired (SH-M038). Once acquired, the
semaphore is released and the refcount decremented in a `finally`; the last releaser (refcount reaching 0)
marks the lock `Removed`, removes the exact key/value pair from the map, and disposes the semaphore. The
eviction timer SHALL NOT remove locks.

#### Scenario: Concurrent callers run the factory once

- **Given** ten concurrent `GetOrSetAsync("k", factory)` calls on a cold key
- **When** all ten proceed
- **Then** the factory is invoked once, because nine callers find the value on the post-lock double-check

#### Scenario: A retiring lock is not handed out

- **Given** `AcquireKeyLock` obtains a `KeyLock` whose `Removed` flag is already `true` (a concurrent last releaser retired it)
- **When** the monitor is entered
- **Then** the refcount is not incremented and the `while (true)` loop retries `GetOrAdd`, yielding a fresh live lock

#### Scenario: Lock map does not grow unbounded

- **Given** `GetOrSetAsync` has been called for 10 000 distinct keys, some of whose callers completed and some of whose `WaitAsync` was cancelled while another caller held the key
- **When** every holder has finished and the internal `_locks` map is inspected
- **Then** it is empty, because each lock was retired by its last releaser — a cancelled waiter gives its reference back too (SH-M038)

#### Scenario: A different key is not serialised

- **Given** two concurrent `GetOrSetAsync` calls for keys `"a"` and `"b"`
- **When** both factories are slow
- **Then** they run in parallel, because each key gets its own semaphore

### Requirement: MemoryCache prefix removal and clear

The system SHALL remove every key that `StartsWith(prefix, StringComparison.Ordinal)` on
`RemoveByPrefixAsync`, and SHALL clear only the entry dictionary on `ClearAsync` — the per-key lock map
is left intact.

#### Scenario: Ordinal, case-sensitive prefix match

- **Given** keys `"sql:User:1"` and `"SQL:User:1"`
- **When** `RemoveByPrefixAsync("sql:")` is awaited
- **Then** only `"sql:User:1"` is removed

#### Scenario: Empty prefix removes everything

- **Given** a populated `MemoryCache`
- **When** `RemoveByPrefixAsync("")` is awaited
- **Then** every key is removed, because every string starts with the empty string

#### Scenario: Clear leaves in-flight stampede locks alone

- **Given** a `GetOrSetAsync` call currently holding a key lock
- **When** `ClearAsync` is awaited concurrently
- **Then** `_entries` is emptied but `_locks` is untouched, so the in-flight caller still completes and stores its value

### Requirement: MemoryCache cancellation checks

The system SHALL call `ct.ThrowIfCancellationRequested()` on entry to `GetAsync`, `SetAsync`,
`RemoveAsync`, `ExistsAsync`, `RemoveByPrefixAsync` and `ClearAsync`; `GetOrSetAsync` has no entry check
of its own but propagates the token into the inner `GetAsync`, `Semaphore.WaitAsync(ct)`, `factory(ct)`
and `SetAsync`.

#### Scenario: Pre-cancelled token throws

- **Given** an already-cancelled `CancellationToken`
- **When** `GetAsync<T>("k", ct)` is awaited
- **Then** an `OperationCanceledException` is thrown before the dictionary is consulted

#### Scenario: Cancellation while waiting for a stampede lock

- **Given** a caller blocked in `GetOrSetAsync` on `Semaphore.WaitAsync(ct)`
- **When** the token is cancelled
- **Then** the `OperationCanceledException` propagates, `Release()` is not called (the semaphore was never acquired), and `ReleaseKeyLock` decrements the refcount `AcquireKeyLock` incremented — so once the current holder releases, the `KeyLock` is marked `Removed`, removed from `_locks` and its semaphore disposed (SH-M038; the same outcome `HybridCache` reaches with its `acquired` flag)

### Requirement: MemoryCache disposal

The system SHALL make `MemoryCache.Dispose()` idempotent via a `volatile bool _disposed` flag, dispose
the cleanup timer, and clear both the lock map and the entry map — **without** disposing the per-key
semaphores, each of which stays with its last releaser (SH-L044: disposing them made a `GetOrSetAsync` caller
inside its critical section throw `ObjectDisposedException` from its `Release()`; a semaphore never released
holds no wait handle, so nothing leaks). Every cache operation after disposal SHALL throw
`ObjectDisposedException` — `GetAsync`, `SetAsync`, `RemoveAsync`, `ExistsAsync`, `RemoveByPrefixAsync` and
`ClearAsync` check first, and `GetOrSetAsync` through its inner `GetAsync` (SH-L043: a disposed cache used to
go on accepting writes with no sweep left to expire them).

#### Scenario: Double dispose is safe

- **Given** a `MemoryCache`
- **When** `Dispose()` is called twice
- **Then** the second call returns immediately at the `_disposed` guard

#### Scenario: Disposal does not dispose a semaphore a caller still holds

- **Given** a `GetOrSetAsync` caller holding its key's semaphore while its factory runs
- **When** `Dispose()` is called and the caller's `finally` then runs
- **Then** its `Semaphore.Release()` succeeds, and the lock is retired and its semaphore disposed by `ReleaseKeyLock` as the last releaser (SH-L044) — though the caller's own `SetAsync` of the factory result, running after disposal, throws `ObjectDisposedException` (SH-L043)

#### Scenario: Operations after disposal throw

- **Given** a disposed `MemoryCache`
- **When** `GetAsync<T>("k")`, `SetAsync("k", v)` or any other operation is awaited
- **Then** `ObjectDisposedException` is thrown, before the cancellation check and before the dictionary is touched (SH-L043)

### Requirement: Redis cache key namespacing

The system SHALL prefix every Redis key with `"{RedisSettings.KeyPrefix}:"` when `KeyPrefix` is
non-null, and use the raw key otherwise; sliding-expiration metadata for a key SHALL live at
`"{fullKey}:__meta"`.

#### Scenario: Prefix applied

- **Given** `RedisSettings { KeyPrefix = "app" }`
- **When** `SetAsync("user:1", v)` is awaited
- **Then** the string is written to Redis key `"app:user:1"` and any metadata to `"app:user:1:__meta"`

#### Scenario: No prefix configured

- **Given** `RedisSettings` with `KeyPrefix == null` (the default)
- **When** `SetAsync("user:1", v)` is awaited
- **Then** the Redis key is exactly `"user:1"`

#### Scenario: Remove drops the metadata key too

- **Given** a sliding entry `"app:user:1"` with its `__meta` hash
- **When** `RemoveAsync("user:1")` is awaited
- **Then** a single `KeyDeleteAsync` deletes both `"app:user:1"` and `"app:user:1:__meta"`

### Requirement: Redis TTL selection

The system SHALL derive the Redis `StringSetAsync` expiry from `CacheEntryOptions` as: the
`AbsoluteExpiration` if set, otherwise the `SlidingExpiration` if set, otherwise `null` (no TTL); and
when no options are supplied SHALL substitute `new CacheEntryOptions { AbsoluteExpiration = _defaultExpiration }`,
where `_defaultExpiration` is the constructor argument or 5 minutes.

#### Scenario: Absolute beats sliding for the initial TTL

- **Given** `AbsoluteAndSliding(1 hour, 5 minutes)`
- **When** the value is written
- **Then** the Redis key is set with a 1-hour TTL and the sliding window is recorded in metadata only

#### Scenario: No options means the backend default

- **Given** `new RedisCache(settings)` (no `defaultExpiration` argument) and `SetAsync("k", v)`
- **When** the write occurs
- **Then** the key is set with a 5-minute TTL

#### Scenario: Neither window set means no TTL

- **Given** `SetAsync("k", v, new CacheEntryOptions())`
- **When** the write occurs
- **Then** `StringSetAsync` is called with a `null` expiry and the key persists indefinitely

### Requirement: Redis sliding expiration is capped by a fixed absolute deadline

The system SHALL, when `SlidingExpiration` is set, persist a `__meta` hash containing `sliding`
(seconds) and `absoluteDeadline` — a **fixed unix-seconds deadline** computed as
`UtcNow + AbsoluteExpiration`, or `-1` when there is no absolute window — and SHALL give that hash the
same TTL as the value. When `SlidingExpiration` is not set the system SHALL delete the key's `__meta` hash,
so the expiration policy belongs to the entry just written and an earlier sliding write's metadata cannot
go on governing it (SH-M040). On each `GetAsync` hit the system SHALL recompute the TTL as
`ComputeRefreshedTtl(sliding, deadline, now)` = the full sliding span when `deadline <= 0`,
`min(sliding, deadline - now)` when the deadline is in the future, and `null` when `deadline - now <= 0`;
on `null` it SHALL delete both the value and metadata keys instead of re-extending.

#### Scenario: Sliding without an absolute cap extends indefinitely

- **Given** `Sliding(5 minutes)` (so `absoluteDeadline == -1`)
- **When** the key is read
- **Then** `ComputeRefreshedTtl(300, -1, now)` returns 5 minutes and both keys are re-expired to 5 minutes

#### Scenario: Refresh is clamped to the remaining deadline budget

- **Given** `AbsoluteAndSliding(10 minutes, 5 minutes)` read 8 minutes after being written
- **When** the sliding refresh runs
- **Then** `ComputeRefreshedTtl(300, deadline, now)` returns 2 minutes — `min(sliding, remaining)` — so the entry cannot outlive the absolute deadline no matter how often it is read

#### Scenario: Reading past the deadline deletes the entry but still serves the value

- **Given** a key whose `absoluteDeadline` has already passed but which is still present in Redis
- **When** `GetAsync` is awaited
- **Then** `RefreshSlidingExpirationAsync` deletes both keys, and `GetAsync` nevertheless returns `Hit(value)` for the value it read before the refresh — one stale read is served

#### Scenario: Non-sliding entries skip the refresh round-trip

- **Given** a key written with `Absolute(5 minutes)` — a write that deleted any `__meta` hash an earlier sliding write left behind
- **When** `GetAsync` is awaited
- **Then** the `sliding` hash field has no value, `RefreshSlidingExpirationAsync` returns immediately, and the TTL is left alone

#### Scenario: A non-positive stored sliding value is ignored

- **Given** a `__meta` hash whose `sliding` field is `0`
- **When** the refresh runs
- **Then** it returns without changing any TTL

#### Scenario: A previous sliding write's metadata does not govern a later absolute-only write

- **Given** `SetAsync("k", v, Sliding(5 minutes))` followed by `SetAsync("k", v2, Absolute(1 hour))` on the same key
- **When** the key is read
- **Then** the second write has deleted `"k:__meta"`, so no refresh runs and the value keeps the 1-hour TTL the current write asked for (SH-M040)

#### Scenario: A stale past deadline does not delete the value just written

- **Given** a `__meta` left by an earlier `AbsoluteAndSliding` write whose `absoluteDeadline` has already passed, and a subsequent `SetAsync("k", v2, Absolute(1 hour))`
- **When** the key is read for the first time after that write
- **Then** it returns `Hit(v2)` and the value survives, because the non-sliding write removed the stale metadata (SH-M040)

### Requirement: Redis values are JSON-serialised through CacheSerializer

The system SHALL serialise and deserialise distributed cache payloads with `CacheSerializer`, a static
facade over a private static `SystemJsonSerializer` configured with `JsonNamingPolicy.CamelCase`,
`JsonIgnoreCondition.WhenWritingNull` and `WriteIndented = false`. The format is fixed: nothing can plug in
another `ISerializer` (SH-L046: the type's documentation used to claim pluggable format support). A `null`
value SHALL be a value (SH-L045, decided by the user — a stored null is a hit on every backend, as
`MemoryCache`'s CR-L036): `Serialize` / `SerializeToString` write the JSON `null` without reaching the
underlying serializer (which refuses null), and `Deserialize` / `DeserializeFromString` read exactly the JSON
`null` back as `default`.

#### Scenario: Property names are camel-cased on the wire

- **Given** a POCO with a `FirstName` property
- **When** it is cached in Redis and read back
- **Then** the stored JSON uses `firstName` and the round-trip restores the value

#### Scenario: Null properties are omitted

- **Given** a POCO whose `Description` is null
- **When** it is serialised
- **Then** the `description` member is absent from the JSON payload

#### Scenario: A cached null is stored and read back as a hit

- **Given** a `RedisCache`
- **When** `SetAsync<Foo>("k", null)` is awaited and then `GetAsync<Foo>("k")`
- **Then** the key holds the JSON `null`, and the read returns `Hit(null)` — `HasValue == true`, as on `MemoryCache` (SH-L045); it used to throw `ArgumentNullException` from the underlying serializer

#### Scenario: A stored null hits for any requested type on Redis

- **Given** a `RedisCache` key holding the JSON `null` written as `Foo`
- **When** `GetAsync<Bar>("k")` is awaited for an unrelated `Bar`
- **Then** it returns `Hit(default)`, because the JSON `null` carries no type — where `MemoryCache` returns `Miss()` for a type not assignable from the stored one (SH-M039)

#### Scenario: Reading a payload of the wrong shape throws

- **Given** a Redis key holding a serialised JSON array (e.g. written by a `GetAsync<List<T>>` path)
- **When** `GetAsync<T>(key)` is awaited for a non-collection `T`
- **Then** `JsonSerializer.Deserialize<T>` throws a `JsonException` — where `MemoryCache` would have returned `Miss()`

### Requirement: Redis stampede protection uses a best-effort SET NX lock

The system SHALL, in `RedisCache.GetOrSetAsync`, read first, then attempt `StringSetAsync(lockKey, token,
TimeSpan.FromSeconds(30), When.NotExists)` on `GetFullKey("__lock:{key}")`, where `token` is a fresh
per-call `Guid` (SH-L048). The acquirer SHALL run the factory, store the result, and in a `finally` release
the lock with a Lua compare-and-delete (`if GET == token then DEL`), so it deletes the lock only while it
still holds its own token. A caller that fails to acquire the lock SHALL `Task.Delay(50, ct)`, re-read once,
and if still a miss SHALL run the factory anyway; such a caller SHALL NOT release the lock.

SH-L048: the lock value used to be the constant `"1"` and the release an unconditional `DEL`, so a factory
running past the 30-second expiry let a second caller take the lock and the first caller's release then
deleted the second caller's lock.

#### Scenario: The lock holder populates the cache

- **Given** a cold key and a single caller
- **When** `GetOrSetAsync` is awaited
- **Then** the lock is acquired with the caller's token, the factory runs once, the value is stored with the supplied options, and the compare-and-delete removes the lock key

#### Scenario: An expired holder does not release its successor's lock

- **Given** a lock holder whose factory outlives the 30-second lock expiry, and a second caller that has since acquired the lock with its own token
- **When** the first caller's `finally` runs the release script
- **Then** the lock holds the second caller's token, so the script deletes nothing and the second caller's lock survives (SH-L048)

#### Scenario: A loser that finds the value avoids the factory

- **Given** two callers, the second losing the `SET NX` race, and the winner completing within 50 ms
- **When** the loser re-reads after its delay
- **Then** it returns the cached value and never invokes the factory

#### Scenario: A slow lock holder does not prevent duplicate factory work

- **Given** a factory that takes 2 seconds and a second caller that loses the lock race
- **When** the second caller's 50 ms delay elapses and the re-read still misses
- **Then** it invokes the factory itself and writes the result — the lock is advisory only, so N concurrent callers can perform N-1 duplicate factory runs

#### Scenario: A loser never releases someone else's lock

- **Given** a caller whose `lockAcquired` is `false`
- **When** its `finally` block runs
- **Then** the release script is not run, so the real holder's lock survives

### Requirement: Redis prefix removal scans and deletes in batches

The system SHALL implement `RemoveByPrefixAsync` by enumerating, on **every connected primary** that
`RedisConnectionManager.GetServers()` returns (replicas are skipped), `server.KeysAsync(pattern:
"{fullPrefix}*", database: GetDatabase().Database)` — the same database index the data operations use —
buffering matched keys and issuing `KeyDeleteAsync(RedisKey[])` per 512 keys plus a final partial batch,
checking `ct.ThrowIfCancellationRequested()` once per enumerated key. On a cluster server a batch SHALL be
split into one `KeyDeleteAsync` per hash slot, because a multi-key `DEL` across slots is refused with
`CROSSSLOT`. SH-M042: the scan used to address `settings.Database`, which the shared-manager constructor
allows to differ from the index the values were written to, so it deleted nothing and reported success.
SH-M043: it used to scan one endpoint only, leaving the keys on every other cluster shard in place. The pattern SHALL be resolved through
`ResolveOwnedKeyPattern`, so a call whose effective prefix is empty — no `KeyPrefix` **and** no
caller-supplied prefix, the same whole-database delete `ClearAsync` refuses — throws
`WholeDatabaseDeleteException` instead of scanning `"*"`. The literal prefix SHALL be glob-escaped
(`\ * ? [ ]`) before the trailing `*` is appended, so a prefix cannot act as a pattern.

#### Scenario: A glob metacharacter in the prefix is matched literally

- **Given** `RedisSettings` with `KeyPrefix == null` and `RemoveByPrefixAsync("*")`
- **When** the pattern is resolved
- **Then** it is `"\\**"` — keys literally beginning with `*` — and **not** `"**"`, which would match every key in the database and pass the emptiness guard unnoticed

#### Scenario: A glob metacharacter in the KeyPrefix does not widen ClearAsync

- **Given** `RedisSettings { KeyPrefix = "*" }`
- **When** `ClearAsync()` is awaited
- **Then** the pattern is `"\\*:*"`, matching only keys written as `"*:{key}"` — not `"*:*"`, which would reach every colon-containing key including every sibling component's

#### Scenario: Escaping keeps the read and delete sides in agreement

- **Given** a `KeyPrefix` containing `*`, `?`, `[` or `]`
- **When** a key is written via `GetFullKey` and later removed by prefix
- **Then** both address the same key, because `GetFullKey` writes metacharacters as literals and the scan now matches them as literals

#### Scenario: An unprefixed cache refuses an empty prefix

- **Given** `RedisSettings` with `KeyPrefix == null` and `RemoveByPrefixAsync("")`
- **When** it is awaited
- **Then** `WholeDatabaseDeleteException` is thrown, because the pattern would have been `"*"` — this is the second door onto the same delete, not a separate case

#### Scenario: A caller-supplied prefix bounds the pattern without a KeyPrefix

- **Given** `RedisSettings` with `KeyPrefix == null` and `RemoveByPrefixAsync("user:")`
- **When** it is awaited
- **Then** the scan proceeds over `"user:*"` — ownership is not in question, so the guard does not fire

#### Scenario: Batched deletion

- **Given** 1 300 keys matching the prefix on a standalone (non-cluster) server
- **When** `RemoveByPrefixAsync(prefix)` is awaited
- **Then** three `KeyDeleteAsync` calls are made — 512, 512 and 276 keys — rather than 1 300 individual round-trips

#### Scenario: Every cluster primary is swept, one hash slot per delete

- **Given** a Redis cluster whose matching keys are spread across several primaries, each with replicas
- **When** `RemoveByPrefixAsync(prefix)` (or `ClearAsync`) is awaited
- **Then** each primary is scanned and its matches deleted with one `KeyDeleteAsync` per hash slot within each batch, replicas are not addressed, and no key is left on a shard other than the first (SH-M043)

#### Scenario: Metadata keys are swept with their values

- **Given** sliding entries under the prefix, each with a `"{fullKey}:__meta"` hash
- **When** the prefix is removed
- **Then** the metadata keys also match `"{fullPrefix}*"` and are deleted in the same pass

#### Scenario: Cancellation mid-scan

- **Given** a token cancelled while the SCAN enumeration is in progress
- **When** the next key is yielded
- **Then** `OperationCanceledException` is thrown and any keys already buffered in the current partial batch are **not** deleted

### Requirement: Redis ClearAsync refuses when it cannot scope itself

The system SHALL, in `RedisCache.ClearAsync`, resolve the owned key pattern through
`ResolveOwnedKeyPattern(settings.KeyPrefix, "")` and delete by it; and SHALL throw
`WholeDatabaseDeleteException` when that resolution yields `null` — i.e. when no `KeyPrefix` gives the cache
a namespace of its own, so the pattern would be `"*"`. The refusal SHALL precede any use of the connection,
and SHALL name both deliberate routes in order of applicability: configure `RedisSettings.KeyPrefix` (works on
every configuration), or call `RedisCache.FlushDatabaseAsync` (additionally requires `allowAdmin=true`).

#### Scenario: Prefixed cache clears only its own namespace

- **Given** `RedisSettings { KeyPrefix = "app" }`
- **When** `ClearAsync()` is awaited
- **Then** only keys matching `"app:*"` are deleted and unrelated keys in the same database survive

#### Scenario: Unprefixed cache refuses rather than targeting the database

- **Given** `RedisSettings` with `KeyPrefix == null` (the default) sharing database 0 with other framework components
- **When** `ClearAsync()` is awaited
- **Then** `WholeDatabaseDeleteException` is thrown, no command is sent, and every key in database 0 — including those written by `Birko.MessageQueue.Redis` and `Birko.BackgroundJobs.Redis` — survives

#### Scenario: The refusal happens before the connection is opened

- **Given** an unprefixed `RedisCache` pointed at an unreachable server
- **When** `ClearAsync()` is awaited
- **Then** `WholeDatabaseDeleteException` is thrown rather than a `RedisConnectionException`, because the scope check precedes `GetServers()`

#### Scenario: A cancelled token still wins over the scope check

- **Given** an unprefixed `RedisCache` and a pre-cancelled token
- **When** `ClearAsync(token)` is awaited
- **Then** `OperationCanceledException` is thrown, not `WholeDatabaseDeleteException` — the cancellation check is first

#### Scenario: An empty KeyPrefix is a namespace, not the absence of one

- **Given** `RedisSettings { KeyPrefix = "" }`
- **When** `ClearAsync()` is awaited
- **Then** the pattern is `":*"` and the clear proceeds, because the caller did set a prefix and keys are written as `":{key}"`

### Requirement: FLUSHDB is reachable only through an explicitly named door off the ICache surface

The system SHALL expose `RedisCache.FlushDatabaseAsync(CancellationToken)`, which calls
`server.FlushDatabaseAsync(GetDatabase().Database)` on every connected primary `GetServers()` returns — the
index the cache writes to, on every shard (SH-M042, SH-M043) — and destroys every key in that logical
database; and SHALL NOT
declare it on `ICache`, so reaching it requires holding the concrete `RedisCache` type. Because
StackExchange.Redis gates `FLUSHDB` behind `allowAdmin=true` and `RedisSettings.GetConnectionString()` never
emits it, this door SHALL be documented — and named in `WholeDatabaseDeleteException`'s message — as
additionally requiring a connection built with admin mode.

#### Scenario: Deliberate whole-database flush on an admin-enabled connection

- **Given** a caller holding a concrete `RedisCache` whose `RedisSettings.RawConnectionString` carries `allowAdmin=true`
- **When** `FlushDatabaseAsync()` is awaited
- **Then** `FLUSHDB` is issued on every primary against the database index the cache's data operations use, destroying keys the cache never wrote — which is what the method's name says

#### Scenario: The flush door is admin-gated on a settings-built connection

- **Given** a `RedisCache` built from `RedisSettings` without a `RawConnectionString`
- **When** `FlushDatabaseAsync()` is awaited
- **Then** StackExchange.Redis raises `RedisCommandException` ("not available unless admin mode is enabled"), because `GetConnectionString()` emits no `allowAdmin=true` — so the refusal message names `KeyPrefix` first, as the opt-out that works on every configuration

#### Scenario: A cache-typed consumer cannot empty the database

- **Given** consumer code typed against `ICache`
- **When** it attempts to flush the database
- **Then** no member of the interface can do so; `ClearAsync` is namespace-scoped or refuses, so a `FLUSHDB` in a Redis log means somebody named the operation

### Requirement: Redis connection ownership

The system SHALL create and own a `RedisConnectionManager` when constructed from `RedisSettings`, and
SHALL NOT own one when constructed from an externally supplied `RedisConnectionManager`; `Dispose()`
SHALL run once however many threads call it — an `Interlocked.Exchange` on an `int _disposed` — and dispose
the manager only in the owning case, and every operation after disposal (each `ICache` member and
`FlushDatabaseAsync`) SHALL throw `ObjectDisposedException` before anything else (SH-L043). Every data operation
SHALL address the database index the connection manager captured at *its* construction
(`GetDatabase()`), and `RemoveByPrefixAsync`'s and `ClearAsync`'s SCAN and `FlushDatabaseAsync`'s
`FLUSHDB` SHALL address that same index (`GetDatabase().Database`), not `RedisSettings.Database` from the
settings handed to the cache — which the shared-manager constructor allows to name a different one (SH-M042).

#### Scenario: Owned connection is disposed

- **Given** `new RedisCache(settings)`
- **When** `Dispose()` is called
- **Then** the internally created `RedisConnectionManager` is disposed

#### Scenario: Shared connection survives cache disposal

- **Given** `new RedisCache(sharedManager, settings)`
- **When** `Dispose()` is called
- **Then** `sharedManager` is left open for its other users

#### Scenario: Null arguments are rejected

- **Given** a null `settings` or a null `connectionManager`
- **When** either constructor is invoked
- **Then** an `ArgumentNullException` is thrown for the offending parameter

#### Scenario: The SCAN/FLUSHDB index follows the read/write index

- **Given** `new RedisCache(sharedManager, settings)` where `sharedManager` was built from settings naming database 0 and `settings.Database` is 3
- **When** entries are written and then `RemoveByPrefixAsync(prefix)` is awaited
- **Then** the values were written to database 0 and `KeysAsync(..., database: 0)` enumerates database 0, so they are deleted — and `FlushDatabaseAsync` would `FLUSHDB` database 0, the one this cache writes to, leaving database 3 alone (SH-M042)

#### Scenario: Concurrent disposal disposes the connection once

- **Given** two threads calling `Dispose()` on the same owning `RedisCache` simultaneously
- **When** both reach the guard
- **Then** only the thread whose `Interlocked.Exchange` saw 0 disposes the `RedisConnectionManager` (SH-L043)

#### Scenario: Operations after disposal throw

- **Given** a disposed `RedisCache`
- **When** `GetAsync`, `SetAsync`, `ClearAsync`, `FlushDatabaseAsync` or any other operation is awaited
- **Then** `ObjectDisposedException` is thrown before the cancellation check and before the connection is used (SH-L043)

### Requirement: CachePriority is carried but honoured by no backend

The system SHALL carry `CacheEntryOptions.Priority` without acting on it: no backend evicts under memory
pressure or has a size limit, every backend removes an expired entry whatever its priority
(`MemoryCache`'s sweep included, since SH-L039), `RedisCache` does not store it, and
`HybridCache.GetL1Options` merely copies it onto the derived L1 options. It is kept for source
compatibility and for a backend that may honour it (SH-L040).

#### Scenario: NeverRemove has no effect in Redis

- **Given** `SetAsync("k", v, new CacheEntryOptions { AbsoluteExpiration = 1.Minute(), Priority = CachePriority.NeverRemove })` on a `RedisCache`
- **When** the minute elapses
- **Then** Redis expires the key as normal — the priority never reaches the server

#### Scenario: Priority is carried into derived L1 options

- **Given** a `HybridCache` with `L1MaxExpiration` set and requested options with `Priority == High`
- **When** `GetL1Options(requested)` builds the L1 options
- **Then** the returned `CacheEntryOptions.Priority` is `High`

### Requirement: HybridCache read path checks L1 then L2 and backfills L1

The system SHALL, in `HybridCache.GetAsync`, return an L1 hit immediately; otherwise consult L2, return
`Miss()` if L2 misses, and on an L2 hit write the value into L1 using `GetL1Options(null)` — i.e.
`Absolute(min(L1DefaultExpiration, L1MaxExpiration))` (SH-L038) — before returning the L2 result. The backfill (here and in
`GetOrSetAsync`) SHALL be conditional on no removal having run since the read began: see "HybridCache
removal is not undone by a concurrent read" (SH-M048).

#### Scenario: L1 hit short-circuits

- **Given** a key present in L1
- **When** `GetAsync` is awaited
- **Then** L2 is never contacted and the L1 result is returned verbatim

#### Scenario: L2 hit warms L1 with the default L1 window, not the entry's options

- **Given** a key absent from L1 but present in L2, and `HybridCacheOptions { L1DefaultExpiration = 30s }`
- **When** `GetAsync` is awaited
- **Then** the value is written to L1 with `Absolute(30 seconds)` regardless of the TTL the entry has in L2

#### Scenario: The two read paths can give the same key different L1 TTLs

- **Given** the same key fetched once via `GetAsync` and once via `GetOrSetAsync(key, factory, options)` with a non-null `options`
- **When** each backfills L1 after an L2 hit
- **Then** `GetAsync` uses `GetL1Options(null)` while `GetOrSetAsync` uses `GetL1Options(options)`, so the resulting L1 windows differ

### Requirement: HybridCache derives capped L1 entry options

The system SHALL compute L1 options in `GetL1Options(requested)` as follows: when `requested == null`,
return `Absolute(L1DefaultExpiration)` capped by `L1MaxExpiration` when one is set (SH-L038: this L2-backfill
branch used to return before the cap, so L1 entries could exceed the documented hard cap); when `L1MaxExpiration == null`, return the
`requested` instance itself; otherwise return a new `CacheEntryOptions` whose `AbsoluteExpiration` is
`min(requested.AbsoluteExpiration, L1MaxExpiration)` if the request set one and
`min(L1MaxExpiration, L1DefaultExpiration)` if it did not, whose `SlidingExpiration` is
`min(requested.SlidingExpiration, L1MaxExpiration)` if the request set one and `null` if it did not, and
whose `Priority` is copied from the request.

#### Scenario: Requested absolute is capped

- **Given** `L1MaxExpiration = 5 minutes` and `requested = Absolute(1 hour)`
- **When** `GetL1Options(requested)` runs
- **Then** the result has `AbsoluteExpiration == 5 minutes`

#### Scenario: Requested absolute below the cap is preserved

- **Given** `L1MaxExpiration = 5 minutes` and `requested = Absolute(10 seconds)`
- **When** `GetL1Options(requested)` runs
- **Then** the result has `AbsoluteExpiration == 10 seconds`

#### Scenario: A sliding-only request gains an absolute window in L1

- **Given** `L1MaxExpiration = 5 minutes`, `L1DefaultExpiration = 30 seconds` and `requested = Sliding(2 minutes)`
- **When** `GetL1Options(requested)` runs
- **Then** the result has `SlidingExpiration == 2 minutes` **and** `AbsoluteExpiration == 30 seconds` — `min(cap, default)` — even though the caller asked for no absolute bound

#### Scenario: Cap disabled passes the caller's own object through

- **Given** `L1MaxExpiration = null`
- **When** `GetL1Options(requested)` runs
- **Then** the exact `requested` instance is returned, so L1 and L2 share one mutable options object

#### Scenario: Null request is capped too

- **Given** `L1DefaultExpiration = 10 minutes` and `L1MaxExpiration = 5 minutes`
- **When** `GetL1Options(null)` runs
- **Then** it returns `Absolute(5 minutes)`, so an L2 backfill cannot exceed `L1MaxExpiration` (SH-L038); with `L1MaxExpiration = null` it returns `Absolute(10 minutes)`

### Requirement: HybridCache write ordering is configurable

The system SHALL, when `HybridCacheOptions.WriteThrough` is `true` (the default), start the L1 write
first, await the L2 write inside a `try`, and always await the L1 task in a `finally` so it is never
left unobserved; and when `WriteThrough` is `false`, await the L2 write first (rethrowing when
`FallbackToL1OnL2Failure` is false) and only then write L1. L2 receives the caller's original options;
L1 receives `GetL1Options(options)`. In both modes, once the L2 write has completed (or been absorbed), the
system SHALL bump the key's invalidation generation and then write L1 — in write-through mode a second L1
write, after the bump (TASK-184, extending SH-M048; see "HybridCache removal is not undone by a concurrent
read").

#### Scenario: Write-through writes both tiers

- **Given** default options and `SetAsync("k", v, Absolute(1 hour))`
- **When** the call completes
- **Then** L2 holds the entry with a 1-hour window and L1 holds it with the capped `GetL1Options` window

#### Scenario: L1 write is observed even when L2 faults hard

- **Given** `WriteThrough = true`, `FallbackToL1OnL2Failure = false`, and an L2 that throws
- **When** `SetAsync` is awaited
- **Then** the L2 exception propagates, but the `finally` has already awaited the L1 task so it is not an unobserved faulted task

#### Scenario: L2-first ordering tolerates an L2 failure when fallback is on

- **Given** `WriteThrough = false`, `FallbackToL1OnL2Failure = true`, and an L2 that throws
- **When** `SetAsync` is awaited
- **Then** the exception is swallowed and L1 is still populated

#### Scenario: L2-first ordering propagates when fallback is off

- **Given** `WriteThrough = false`, `FallbackToL1OnL2Failure = false`, and an L2 that throws
- **When** `SetAsync` is awaited
- **Then** the exception propagates, because the `catch when (IsL2FailureToAbsorb(ex, ct))` filter does not match it, and L1 is **not** written

### Requirement: HybridCache tolerates L2 failures according to FallbackToL1OnL2Failure

The system SHALL wrap every L2 interaction in `catch when (IsL2FailureToAbsorb(ex, ct))`, which absorbs
the failure when `_options.FallbackToL1OnL2Failure` is `true` (the default), degrading `GetAsync` to
`Miss()`, `ExistsAsync` to `false`, `GetOrSetAsync` to the factory path, and `RemoveAsync` /
`RemoveByPrefixAsync` / `ClearAsync` to the L1 removal only. When the flag is `false` the L2 exception
propagates. An `OperationCanceledException` raised while the **caller's** token is cancelled SHALL NOT be
absorbed under either setting: it propagates (SH-M037 — absorbed, a cancelled read looked like a miss and a
cancelled Remove or Clear reported success without having run). `RemoveAsync`, `RemoveByPrefixAsync` and
`ClearAsync` SHALL always clear L1, from a `finally` and with `CancellationToken.None`, whether L2
succeeded, was absorbed or propagated.

A refusal SHALL NOT be absorbed under either setting either (TASK-206): a `CacheRefusedException` (the base of
`RedisCache`'s `WholeDatabaseDeleteException`), an `ArgumentException` or a `NotSupportedException` propagates,
because it is a misconfiguration or a misuse that no retry fixes. Every failure that IS absorbed SHALL be reported
as a `HybridCacheL2Failure(Operation, Key, Exception)` to `HybridCacheOptions.OnL2Failure`, or as a `Trace` warning
when no handler is set; a handler that throws SHALL NOT fail the cache call.

#### Scenario: Unreachable L2 degrades reads to a miss

- **Given** default options and an L2 whose `GetAsync` throws `RedisConnectionException`
- **When** `HybridCache.GetAsync` is awaited for a key absent from L1
- **Then** it returns `Miss()` and the caller sees no exception

#### Scenario: Fallback disabled surfaces the L2 fault

- **Given** `FallbackToL1OnL2Failure = false` and the same failing L2
- **When** `GetAsync` is awaited
- **Then** the `RedisConnectionException` propagates to the caller

#### Scenario: The caller's cancellation is not swallowed as a miss

- **Given** default options and a token cancelled while the L2 `GetAsync` is in flight
- **When** the `OperationCanceledException` reaches the filter
- **Then** it is not absorbed and propagates to the caller, rather than `Miss()` being returned (SH-M037); an `OperationCanceledException` from L2 while the caller's token is *not* cancelled (e.g. an L2-internal timeout) is still absorbed as an ordinary L2 failure

#### Scenario: A cancelled removal does not report success

- **Given** default options and a token cancelled while the L2 `RemoveAsync` (or `RemoveByPrefixAsync` / `ClearAsync`) is in flight
- **When** the call is awaited
- **Then** the `OperationCanceledException` propagates, and L1 has still been cleared of the key by the uncancellable L1 removal in the `finally` (SH-M037)

#### Scenario: A refusing L2 clear is not absorbed

- **Given** default options and an L2 `RedisCache` with no `KeyPrefix`, whose `ClearAsync` throws `WholeDatabaseDeleteException`
- **When** `HybridCache.ClearAsync` is awaited
- **Then** the exception propagates to the caller and L1 has still been cleared by the `finally`; before TASK-206 it was absorbed, so only L1 was cleared, the L2 entries remained and the caller saw a successful clear

#### Scenario: An absorbed outage is reported

- **Given** default options with an `OnL2Failure` handler, and an L2 whose operations throw a connection or timeout exception
- **When** `GetAsync` (a key not in L1), `SetAsync`, `RemoveAsync`, `ExistsAsync`, `GetOrSetAsync`, `RemoveByPrefixAsync` and `ClearAsync` are awaited
- **Then** each degrades as above and the handler receives one report per absorbed L2 failure, naming the operation and the key (the prefix for `RemoveByPrefix`, none for `Clear`); `GetOrSetAsync` reports its read and the write of the value its factory made

#### Scenario: A misuse is not absorbed

- **Given** default options and an L2 that throws `ArgumentException` or `NotSupportedException`
- **When** a cache call reaches it
- **Then** the exception propagates and nothing is reported

#### Scenario: Removal keeps L1 consistent when L2 is down

- **Given** default options and an L2 whose `RemoveAsync` throws
- **When** `HybridCache.RemoveAsync(key)` is awaited
- **Then** the L1 removal is awaited and completes, and no exception escapes — so L1 no longer serves the stale value even though L2 may still hold it

### Requirement: HybridCache removal is not undone by a concurrent read

The system SHALL, in `RemoveAsync`, remove the key from L2 first, then increment the key's invalidation
generation (one of 256 stripes chosen by key hash), then remove it from L1; and in `RemoveByPrefixAsync`
and `ClearAsync` follow the same order with a single `_epoch` counter standing in for every stripe.
`SetAsync` SHALL follow it too: write L2, increment the key's generation, then write L1 (TASK-184), so a read
that fetched the **old** value from L2 either sees the bump and withdraws its backfill, or backfilled before
the bump and is overwritten by the L1 write after it. A read
that backfills L1 from an L2 hit (`GetAsync`, `GetOrSetAsync`) SHALL capture `(epoch, stripe generation)`
before reading L2, skip the backfill if it has changed by the time it would write, and remove its own
backfill from L1 if it changed while writing.

SH-M048: removing both tiers at once let a concurrent read miss the cleared L1, read the value still in L2
and write it back into L1 for `L1DefaultExpiration`. A stripe collision only costs a skipped backfill — the
next read goes to L2 — never a stale one.

#### Scenario: A read that started before a removal does not backfill L1

- **Given** a key absent from L1 and present in L2, and a `GetAsync` that has captured the generation and is reading L2 when `RemoveAsync(key)` runs to completion
- **When** the read's L2 hit returns
- **Then** the generation has moved, so the value is not written into L1 (or is removed again if the write raced the check), and the next read misses both tiers

#### Scenario: Prefix removal and clear invalidate every in-flight backfill

- **Given** in-flight reads for several keys under one prefix, each between its L2 read and its L1 backfill
- **When** `RemoveByPrefixAsync(prefix)` or `ClearAsync()` completes
- **Then** the `_epoch` bump makes every one of those reads skip or withdraw its backfill, whichever stripe its key hashes to

#### Scenario: A read that got the old L2 value does not overwrite a concurrent write in L1

- **Given** a key absent from L1 and holding `v1` in L2, and a `GetAsync` that has captured the generation and read `v1` from L2 when `SetAsync(key, v2)` runs
- **When** the read's backfill and the write interleave in either order
- **Then** L1 ends holding `v2`: a backfill after the write's generation bump is skipped or withdrawn, and one before it is overwritten by the write's L1 write after the bump — before TASK-184 the read could leave `v1` in L1 over the write for `L1DefaultExpiration`

### Requirement: HybridCache existence probe is an OR across tiers

The system SHALL return `true` from `ExistsAsync` if L1 reports the key present, otherwise return L2's
answer (or `false` if L2 fails and fallback is enabled).

#### Scenario: L1 presence is sufficient

- **Given** a key in L1 only
- **When** `ExistsAsync` is awaited
- **Then** it returns `true` without contacting L2

#### Scenario: L2-only presence is reported

- **Given** a key in L2 only
- **When** `ExistsAsync` is awaited
- **Then** it returns `true` and, unlike `GetAsync`, L1 is **not** backfilled

### Requirement: HybridCache stampede protection with reference-counted locks

The system SHALL guard `HybridCache.GetOrSetAsync` with a per-key `SemaphoreSlim(1, 1)` held in a plain
`Dictionary` behind a `_locksGate` monitor, incrementing `RefCount` on entry and, in the `finally`,
releasing the semaphore **only if it was actually acquired** and disposing/removing the lock when
`--RefCount == 0`. After acquiring the lock it SHALL re-check **L1 only** before invoking the factory,
then store the value via its own `SetAsync` (writing both tiers).

#### Scenario: Concurrent callers run the factory once

- **Given** ten concurrent `GetOrSetAsync` calls on a key absent from both tiers
- **When** all ten proceed
- **Then** the first runs the factory and writes through to L1 and L2, and the other nine return the value found by the post-lock L1 re-check

#### Scenario: Cancellation before acquisition does not over-release

- **Given** a caller whose `Semaphore.WaitAsync(ct)` throws because the token was cancelled
- **When** the `finally` runs
- **Then** `acquired` is `false` so `Release()` is skipped, and only the refcount bookkeeping happens

#### Scenario: Lock map is bounded

- **Given** `GetOrSetAsync` has been called for many distinct keys, all completed
- **When** `_locks` is inspected
- **Then** it is empty, because the last releaser for each key removes and disposes the lock

#### Scenario: Post-lock re-check does not consult L2

- **Given** another node populated L2 for this key between this caller's pre-lock L2 probe and its acquisition of the lock
- **When** the post-lock re-check runs
- **Then** only L1 is examined, the re-check misses, and the factory runs even though L2 now holds a value

### Requirement: HybridCache does not own its tiers

The system SHALL reject null `l1` or `l2` at construction with `ArgumentNullException`, default
`options` to `new HybridCacheOptions()`, and in `Dispose()` only mark itself disposed (an
`Interlocked.Exchange` on an `int _disposed`) — disposing **neither** L1 nor L2, whose lifetime belongs to
the caller, **nor** its key semaphores, each of which is disposed by its last releaser (SH-L044: disposing them
made a caller inside `GetOrSetAsync` throw `ObjectDisposedException` from its `Release()`). Every operation
after disposal SHALL throw `ObjectDisposedException` before touching either tier (SH-L043).

#### Scenario: Tiers survive the hybrid's disposal

- **Given** a `HybridCache` over a shared `MemoryCache` L1 and `RedisCache` L2
- **When** the hybrid is disposed
- **Then** both tiers remain usable by other holders

#### Scenario: Null tier rejected

- **Given** `new HybridCache(null, l2)`
- **When** the constructor runs
- **Then** an `ArgumentNullException` naming `l1` is thrown

#### Scenario: Disposal is idempotent

- **Given** a `HybridCache`
- **When** `Dispose()` is called twice, sequentially or concurrently
- **Then** both calls only set the `_disposed` flag, so there is nothing to dispose twice (SH-L043)

#### Scenario: Operations after disposal throw

- **Given** a disposed `HybridCache`
- **When** `GetAsync`, `SetAsync`, `GetOrSetAsync` or any other operation is awaited
- **Then** `ObjectDisposedException` is thrown before L1 or L2 is consulted (SH-L043)

#### Scenario: Disposal does not dispose a semaphore a caller still holds

- **Given** a `GetOrSetAsync` caller holding its key's semaphore while its factory runs
- **When** `Dispose()` is called and the caller's `finally` then runs
- **Then** its `Release()` succeeds and the last releaser removes and disposes the lock (SH-L044) — though the caller's own `SetAsync` of the factory result, running after disposal, throws `ObjectDisposedException` (SH-L043)

### Requirement: SQL query cache keys are deterministic, database-scoped and table-scoped

The system SHALL build SQL query cache keys as
`"sql:{scopeHash}:{tableName}:{typeSegment}{filterHash}:{orderHash}:{limit}:{offset}"`, where each hash is the first
8 bytes of the SHA-256 of the corresponding string rendered as 16 lowercase hex characters, and where a
null or empty filter string, order string, limit or offset is rendered as the literal `"_"`. The
`typeSegment` SHALL be `"t{typeHash}:"` — the hash of the entity type's `AssemblyQualifiedName` (falling back
to `FullName`, then `Name`) — when `BuildKey`'s optional trailing `Type? entityType` is given, and empty when
it is null (SH-L053: two types mapped to one table read the same rows into different shapes, and a key
without the type served one type the other's payload). The segment sits **after** the table prefix, so a
write through either type still invalidates both. The
invalidation prefix for a table SHALL be `"sql:{scopeHash}:{tableName}:"`. A **single-result** read SHALL
be keyed by `BuildSingleKey(scope, tableName, filterString, entityType = null)` =
`"sql:{scopeHash}:{tableName}:{typeSegment}{filterHash}:one"`
— under the same table prefix, so invalidation reaches it, and with a shape (one segment after the filter,
not four) that no `BuildKey` result can produce (SH-M036).

The `scope` SHALL be the identity of the database the query runs against — the store supplies
`Connector.Settings.GetId()` — and SHALL be hashed rather than inlined, both because `GetId()` is itself
colon-delimited (`Location:Name:UserName:Port`) and would make the key's segments ambiguous, and because
a cache key is often visible in a log or a Redis keyspace where a host and user name do not belong. The
table name SHALL remain in clear, so a key is recognisable by eye.

SH-H005: keys were previously table-relative only, so two stores pointed at different databases but
sharing one `ICache` computed byte-identical keys and each served the other's rows. The scope narrows the
invalidation prefix as well as the lookup, and the two SHALL move together: a scoped key under an
unscoped prefix merely over-invalidates, but an unscoped key under a scoped prefix would leave entries
that nothing ever removes.

#### Scenario: All components absent

- **Given** `BuildKey("host:db", "User", null, null, null, null)`
- **When** the key is built
- **Then** it is `"sql:{scopeHash}:User:_:_:_:_"`, where `scopeHash` is 16 lowercase hex characters

#### Scenario: Same inputs, same key

- **Given** two calls with identical scope, table, filter string, order string, limit and offset
- **When** both keys are built
- **Then** they are byte-identical, because SHA-256 is deterministic and no salt or timestamp is involved

#### Scenario: Two databases do not collide

- **Given** two stores over one `ICache`, one on `"hostA:appdb"` and one on `"hostB:appdb"`, both querying table `"User"`
- **When** each builds a key for the same query
- **Then** the keys differ, and so do their invalidation prefixes

#### Scenario: Prefix covers every key for a table in that database

- **Given** any key produced by `BuildKey(scope, "User", ...)`
- **When** it is tested against `GetTablePrefix(scope, "User")`
- **Then** it starts with that prefix, so a single `RemoveByPrefixAsync` invalidates all of that table's cached queries **in that database only**

#### Scenario: Table names sharing a prefix are not isolated

- **Given** tables `"User"` and `"UserRole"`
- **When** `GetTablePrefix(scope, "User")` is used for invalidation
- **Then** `"sql:{scopeHash}:UserRole:..."` keys do **not** match, because the prefix ends with the `:` separator

#### Scenario: Two entity types over one table do not share a key

- **Given** two cached stores over one `ICache` and one database, for entity types `UserSummary` and `UserDetail` both mapped to table `"User"`
- **When** each issues the same filtered read
- **Then** the keys carry different `t{typeHash}:` segments, so neither type is served the other's cached payload (SH-L053)

#### Scenario: A write through either type invalidates both

- **Given** cached reads of table `"User"` through both `UserSummary` and `UserDetail`
- **When** either store writes
- **Then** `GetTablePrefix(scope, "User")` matches both types' keys, because the type segment follows the table prefix, and both are removed (SH-L053)

### Requirement: A filter that cannot be described by value is not cached

The system SHALL, in `SqlCacheKeyBuilder.TryDescribeFilter`, produce the filter description a key is
built from, by funcletizing the expression through `Birko.Data.Expressions.ExpressionNormalizer` and then
**checking** the rendering: a description containing the `"value("` marker SHALL be rejected, and a
rejected filter SHALL cause the caller to bypass the cache entirely — neither reading from it nor writing
to it. A null filter SHALL be accepted, describing the query "everything".

SH-H004: the store previously keyed on `filter.ToString()` of the raw expression. A closure-captured
local renders as `value(<>c__DisplayClass…).field` — the same text for every captured value — so
`x => x.TenantGuid == tenant` produced one key for all tenants and the first tenant's rows were served
to every other. Funcletization alone is insufficient: a collection constant renders as its type name, so
a set-membership filter would still collide across different sets. Refusing costs a cache miss, which is
always correct; sharing a key costs one caller another caller's rows.

#### Scenario: Two captured values produce different keys

- **Given** `x => x.TenantGuid == tenant` built twice from different captured `Guid`s
- **When** each is described and keyed
- **Then** the descriptions differ, because funcletization folded the captured local to its value, and the keys differ

#### Scenario: A set-membership filter is refused

- **Given** `x => ids.Contains(x.N)` for a captured `List<int>`
- **When** it is described
- **Then** the attempt fails and no description is produced, because the folded collection constant renders as its type name and would not distinguish one set from another

#### Scenario: A refused filter reads correctly

- **Given** a cached store and a set-membership filter
- **When** the same read is issued twice with an out-of-band deletion in between
- **Then** the second read observes the deletion, because such a query is never cached

### Requirement: Cached SQL store memoises both read paths

The system SHALL override both `ReadCoreAsync` overloads of `AsyncDataBaseBulkStore<DB, T>` in
`CachedAsyncDataBaseBulkStore<DB, T>`. Both SHALL obtain the filter description from
`TryDescribeFilter` and, when it reports the filter cannot be described, SHALL delegate to the base
overload without touching the cache. Otherwise the single-result overload keys on
`BuildSingleKey(scope, table, description, typeof(T))` (SH-M036, SH-L053), and the collection overload keys on
`BuildKey(scope, table, description, orderString, limit, offset, typeof(T))` — where `orderString` is
`orderBy?.ToDictionary()` joined as `"{key}:{value}"` pairs separated by commas, or null — and
materialises the base result with `ToList()`. Both SHALL cache a **JSON string copy** of the result
(`GetAsync<string>` / `SetAsync<string>`), serialised with the store's own `JsonSerializerOptions` (the
`System.Text.Json` defaults, so a null property is written rather than omitted as `CacheSerializer` would),
and SHALL deserialise a fresh `T` / `List<T>` on every hit, so the cache never holds an object a caller was
handed and no two callers share one (SH-M047). A hit whose string is `null` is treated as a miss. Both write
with `CacheEntryOptions.Absolute(SqlCacheOptions.DefaultExpiration)` (5 minutes by default).

The cache SHALL be bypassed entirely — neither read nor filled — for a type whose mapped columns do not all
have a public getter and setter, or that `TryLoadTable` cannot map at all, since such a property would come
out of the JSON copy silently reset (SH-M047; computed lazily, once). It SHALL likewise be bypassed for a
read inside a transaction on this store's database — the store's own `TransactionContext`, or an ambient
`AmbientSqlTransaction` found for `Connector.Settings.GetId()` — because such a read can see uncommitted rows
and the key carries no session identity (SH-M044).

The `scope` SHALL be read lazily from `Connector.Settings.GetId()` rather than captured in the
constructor: the table name depends only on `T`'s mapping and is resolved before `SetSettings`
(CR-L177), but the database identity does not exist until `SetSettings` has produced a connector.

#### Scenario: Second identical read is served from cache

- **Given** a `CachedAsyncDataBaseBulkStore` over a `MemoryCache`
- **When** `ReadAsync(x => x.Active, orderBy, 10, 0)` is awaited twice with no intervening write
- **Then** the second call returns a `List<T>` deserialised from the cached JSON and the database is queried once

#### Scenario: A caller's mutation does not reach the cache

- **Given** a cached store and an entity returned by a read
- **When** the caller mutates that entity and the same read is issued again with no intervening write
- **Then** the second read returns a new instance carrying the database's values, because the cache holds JSON, not the entity (SH-M047)

#### Scenario: A type that cannot round-trip is not cached

- **Given** `T` with a mapped column whose property has no public setter
- **When** the same read is issued twice with an out-of-band change in between
- **Then** the second read observes the change, because such a type's reads go straight to the database

#### Scenario: A read inside a transaction neither reads nor fills the cache

- **Given** a cached store, a cached result for a filter, and an open transaction on the store's database (the store's `TransactionContext` or an ambient `SqlUnitOfWork`) that has inserted a matching row
- **When** the read is issued inside the transaction, and then again outside it after a rollback
- **Then** the first read queries the database (seeing the uncommitted row) without touching the cache, and the second is served from the cache without the rolled-back row (SH-M044)

#### Scenario: Order clause participates in the key

- **Given** the same filter, limit and offset but two different `OrderBy<T>` instances
- **When** both reads run
- **Then** they produce different `orderHash` components and are cached separately

#### Scenario: A cached null list degrades to an empty sequence

- **Given** a cache hit whose JSON string is `"null"`
- **When** the collection overload returns
- **Then** it yields an empty `List<T>` rather than null — whereas a hit whose string itself is null is treated as a miss and re-queried

#### Scenario: Single-read and limit-1 collection read use distinct keys

- **Given** `ReadCoreAsync(filter)` (single) and `ReadCoreAsync(filter, orderBy: null, limit: 1, offset: null)` (collection) for the same filter
- **When** both keys are built
- **Then** the single read's key is `"sql:{scopeHash}:{table}:t{typeHash}:{filterHash}:one"` and the collection read's is `"sql:{scopeHash}:{table}:t{typeHash}:{filterHash}:_:1:_"`, so neither path overwrites the other's entry (SH-M036)

### Requirement: Cached SQL store caches negative single-result reads

The system SHALL store the result of the single-result `ReadCoreAsync` even when the base store returned
`null`, as the JSON string `"null"`, so a not-found row is cached as a hit on every backend and the read
never throws for caching it (SH-M035; `RedisCache` refused a null value until SH-L045, and the store
still caches the non-null string, so a hit whose string is null remains a miss).

#### Scenario: Miss is remembered on a memory-backed cache

- **Given** a `CachedAsyncDataBaseBulkStore` over a `MemoryCache` and a filter matching no row
- **When** the single-result read is awaited twice
- **Then** the `"null"` string is cached as a hit, the second call returns null without querying the database, and the negative result persists for the configured expiration

#### Scenario: Miss is remembered on a Redis-backed cache

- **Given** the same store over a `RedisCache` and a filter matching no row
- **When** the single-result read is awaited twice
- **Then** the base read returns null, `SetAsync<string>` stores the non-null string `"null"`, no exception escapes `ReadCoreAsync`, and the second call returns null without querying the database (SH-M035)

### Requirement: A read-then-write filter update reads past the cache

The system SHALL override `UpdateAsync(Expression<Func<T, bool>>, Action<T>)` in
`CachedAsyncDataBaseBulkStore<DB, T>` so that the read inside it does not come from the cache. The
override SHALL delegate to the base implementation — preserving its filter guard and its per-item update
loop — inside a flow-scoped scope that both `ReadCoreAsync` overloads honour by delegating straight to
the base store. The scope SHALL be an `AsyncLocal` instance field restored to its previous value on
dispose, so it is per call flow and per store and cannot be left set by an exception.

SH-H007: `AsyncDataBaseBulkStore`'s implementation is `ReadAsync(filter, …)` followed by a per-item
`UpdateAsync(item)`, and `UpdateCoreAsync` writes **every mapped column**. With that read served from
the cache, the loop mutated a snapshot up to `DefaultExpiration` old and wrote it back whole, silently
reverting any column another writer had changed. Shortening the expiration does not fix it: any non-zero
window is a lost update.

#### Scenario: A concurrent writer's column survives a filter update

- **Given** a cached store, a row cached by a prior read, and another writer that has since changed a column the update action does not touch
- **When** `UpdateAsync(filter, action)` is awaited
- **Then** the other writer's value is still in the database, because the loop read the current row rather than the cached snapshot

#### Scenario: Caching resumes after the update flow

- **Given** a filter update has just completed
- **When** an ordinary read is issued and then repeated with an out-of-band deletion in between
- **Then** the second read is served from the cache, because the bypass was scoped to the update flow and restored on exit

### Requirement: Cached SQL store invalidates the whole table on every write

The system SHALL invalidate by calling `_cache.RemoveByPrefixAsync(SqlCacheKeyBuilder.GetTablePrefix(scope, table), CancellationToken.None)`
after the base call in each of: `CreateCoreAsync(T)`, `UpdateCoreAsync(T)`, `DeleteCoreAsync(T)`,
`CreateCoreAsync(IEnumerable<T>)`, `UpdateCoreAsync(IEnumerable<T>)`, `DeleteCoreAsync(IEnumerable<T>)`,
`DestroyCoreAsync` (SH-M046: a dropped table's rows used to stay cached), and — because they bypass the
`*Core` template and issue SQL straight through the connector — the public
`UpdateAsync(Expression<Func<T,bool>>, PropertyUpdate<T>)` and `DeleteAsync(Expression<Func<T,bool>>)`
overrides. The invalidation SHALL NOT take the caller's token (SH-M045: a token cancelled after the row was
written skipped it, and the cached reads served the pre-write rows until they expired). It SHALL also run
when the base write threw, since a failed write may still have changed rows; an invalidation failure there
is swallowed so the write's own exception reaches the caller.

Inside a transaction that invalidation runs when the write statement completes, before the commit, so a reader
outside the transaction could re-cache the pre-commit rows in between. The store SHALL therefore also register,
on the boundary's transaction (`AmbientSqlTransaction.OnCommitted`, keyed per store instance), a second
invalidation that the boundary's owner runs once after a successful commit and drops on rollback (TASK-669). A
`DbTransaction` the caller commits itself, without a `SqlUnitOfWork`, has no owner to run it.

#### Scenario: A single-entity create clears cached queries

- **Given** cached results for three different filters on table `User`
- **When** `CreateAsync(user)` is awaited
- **Then** all three entries are removed by the `"sql:{scopeHash}:User:"` prefix sweep and the next read re-queries the database

#### Scenario: A native filter update also invalidates

- **Given** cached results for table `User`
- **When** `UpdateAsync(x => x.Active, new PropertyUpdate<T>(...))` is awaited
- **Then** the override runs the base native `UPDATE ... SET` and then invalidates the table prefix, so no stale read survives to TTL expiry

#### Scenario: A write that throws still invalidates

- **Given** cached results for table `User` and a base write that throws (e.g. a bulk write that failed part-way outside a transaction)
- **When** the override awaits it
- **Then** the table prefix is invalidated and the write's exception propagates — and if the invalidation itself throws, that failure is swallowed and the write's exception is the one the caller sees

#### Scenario: A cancellation after the write does not skip invalidation

- **Given** cached results for table `User` and a caller token cancelled once the row has been written
- **When** the write override completes
- **Then** `RemoveByPrefixAsync` is called with `CancellationToken.None` and the cached reads are removed (SH-M045)

#### Scenario: Destroying the table invalidates

- **Given** cached results for table `User`
- **When** `DestroyAsync()` drops the table
- **Then** the table prefix is invalidated and no read is served the dropped rows (SH-M046)

#### Scenario: A transactional write invalidates again after its commit

- **Given** a write inside a `SqlUnitOfWork` (ambient, or through `SetTransactionContext`) and a reader outside it that cached the pre-commit rows
- **When** the unit of work commits
- **Then** the table prefix is invalidated again and the next outside read returns the committed rows (TASK-669)

#### Scenario: A rolled-back write runs no after-commit invalidation

- **Given** a write inside a `SqlUnitOfWork`
- **When** the unit of work rolls back
- **Then** the registered invalidation is dropped, and the cached pre-write rows remain correct

#### Scenario: Many writes in one boundary invalidate once after the commit

- **Given** three writes through one store inside one `SqlUnitOfWork`
- **When** it commits
- **Then** exactly one after-commit invalidation runs

#### Scenario: Invalidation is coarse

- **Given** a cached read filtered to `TenantGuid == A` and an update touching only tenant B's rows
- **When** the update completes
- **Then** tenant A's cached entry is removed as well, because invalidation is per-table and never per-key

### Requirement: SQL caching can be disabled at runtime

The system SHALL, when `SqlCacheOptions.Enabled` is `false`, delegate both `ReadCoreAsync` overloads
straight to `base` without touching the cache, and SHALL still invalidate the table prefix on every write
exactly as an enabled store does (SH-L054: `InvalidateCacheAsync` used to return early when disabled, so a
store with caching off left another store sharing the cache and table serving the rows it changed).

#### Scenario: Disabled reads bypass the cache entirely

- **Given** `new SqlCacheOptions { Enabled = false }`
- **When** any read is awaited
- **Then** no key is built, `_cache` is not read or written, and the base store's result is returned directly

#### Scenario: Disabled writes still invalidate a shared cache

- **Given** two stores over the same `ICache` and the same table, one with `Enabled = false` and one with `Enabled = true` holding cached reads
- **When** the disabled store performs a write
- **Then** the table prefix is removed from the cache, so the enabled store's next read re-queries the database and sees the write (SH-L054)

### Requirement: Cached SQL store resolves its table name once at construction

The system SHALL resolve `_tableName` in the constructor via `SQL.DataBase.TryLoadTable(typeof(T))` — the
non-throwing lookup, since `LoadTable` throws `TableAttributeException` for an unmapped type — falling
back to `typeof(T).Name` when no table is found or its `Name` is empty, and SHALL reject a null
`cache` argument with `ArgumentNullException` while defaulting a null `options` to
`new SqlCacheOptions()`.

#### Scenario: Mapped table name is used

- **Given** `T` decorated with a table attribute naming `"tbl_user"`
- **When** the store is constructed
- **Then** cache keys and the invalidation prefix use `"tbl_user"`

#### Scenario: Unmapped type falls back to the CLR type name

- **Given** `TryLoadTable(typeof(T))` returns null (no `[Table]` or registered name, or no mapped columns)
- **When** the store is constructed
- **Then** `_tableName` is `typeof(T).Name`

#### Scenario: Null cache rejected

- **Given** `new CachedAsyncDataBaseBulkStore<DB, T>(null)`
- **When** the constructor runs
- **Then** an `ArgumentNullException` naming `cache` is thrown
