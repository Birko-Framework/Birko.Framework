---
id: TASK-138
parent: null
feature: null
status: done
priority: P2
assignee: ai
created: 2026-08-03
depends-on: []
blocks: []
related: [TASK-109]
pr: null
github-issue: null
jira-key: null
findings: [FIELD-002]
---

# `ReadAsync()` with no arguments does not compile — CS0121 between the read-all and filtered overloads

## Context

Hit while writing [[TASK-113]]'s regression suite (2026-08-03) and worked around in **six** call sites, then
raised again while planning [[TASK-109]].

`../Birko.Data.Stores/AbstractAsyncBulkStore.cs` declares two overloads that are **both callable with zero
arguments**, because every parameter of each has a default:

```csharp
public virtual async Task<IEnumerable<T>> ReadAsync(
    Expression<Func<T, bool>>? filter = null, OrderBy<T>? orderBy = null,
    int? limit = null, int? offset = null, CancellationToken ct = default)   // :50

public virtual async Task<IEnumerable<T>> ReadAsync(CancellationToken ct = default)   // :72
```

So the natural way to read everything — `await store.ReadAsync()` — is a **compile error**:

```
error CS0121: The call is ambiguous between ... ReadAsync(Expression<Func<T,bool>>?, OrderBy<T>?, int?, int?,
CancellationToken) and ... ReadAsync(CancellationToken)
```

The workaround is `ReadAsync(CancellationToken.None)`, which reads as "pass no cancellation" when the intent
is "read everything" — the token is incidental and the reader has to know it is only there to disambiguate.
The sync side has the same overload pair (`Read(filter = null, …)` `AbstractBulkStore.cs:31` and `Read()`
`:43`) but **no ambiguity**, because the read-all overload is genuinely parameterless — so this bites the
async path only.

Not a correctness defect: everything works once written the long way. It is a papercut on the single most
common call in the store API, in a base class **8 backends inherit** (CosmosDB, ElasticSearch, InMemory,
InfluxDB, JSON, MongoDB, RavenDB, XML), so every consumer of every one of them meets it.

## Prior decision this must not re-open

While planning TASK-109 a `ReadAll()` alias was **rejected on symmetry grounds** — it would have been a second
name for behaviour `Read()` already provides, added only so the destructive `DeleteAll()` / `UpdateAll()` API
would look symmetric. That reasoning still stands, and the naming asymmetry is deliberate (read-all is the
short parameterless overload because reading everything is harmless; a destructive all-rows operation gets the
louder `*All` name, and `Delete()` must never be spelled parameterless).

**This task has a different justification: the ambiguity, not the symmetry.** A fix that happens to be named
`ReadAllAsync` is acceptable *because it resolves CS0121*, not because it matches `DeleteAll`. Anyone revisiting
this should not conclude the symmetry argument was accepted after all.

## Approach — three options, none obviously right

1. **Add `ReadAllAsync(CancellationToken ct = default)`** as a thin, unambiguous alias delegating to
   `ReadAsync(ct)`. Non-breaking and additive. Cost: a third name in the read family, and the `ReadAsync()`
   ambiguity still exists for anyone who tries it — this adds a working door rather than fixing the broken one.
2. **Remove the default from the filtered overload's first parameter** (`filter` becomes required). Kills the
   ambiguity at the root and leaves exactly one way to say "read everything". **Breaking** for any caller
   writing `ReadAsync(orderBy: …)` or similar named-argument forms that rely on the `filter` default — needs a
   sweep of the framework, all 8 backends and the consumer solutions before it can be judged.
3. **Document it and move on.** `ReadAsync(CancellationToken.None)` works; the cost is one confusing line per
   call site and an XML-doc note. Legitimate if 1 and 2 both prove worse than the papercut.

Decide by measuring option 2's blast radius first — if nothing relies on the `filter` default, option 2 is
strictly the best answer and options 1 and 3 are unnecessary.

## Acceptance criteria

- [x] `await store.ReadAsync()` either compiles and reads everything, or the chosen alternative is documented
      on both overloads' XML docs so the next caller does not rediscover CS0121
- [x] Option 2's blast radius is **measured and recorded as a number** — how many call sites across the
      framework, the 8 inheriting backends and the consumer solutions rely on the `filter` default — before
      the option is chosen or dismissed
- [x] Whichever option lands, the sync/async read-all pair stays consistent in *naming*, and the
      read-vs-destructive naming asymmetry recorded by [[TASK-109]] is preserved (this task must not
      re-introduce a `*All` read alias as a symmetry play)
- [x] No behaviour change to what a read-all returns, on any backend
- [x] The six `ReadAsync(CancellationToken.None)` workarounds in
      `Birko.Data.Sync.Tenant.Tests/TenantSyncScopeTests.cs` are simplified if the fix allows it — they are
      the motivating call sites
- [x] Tests covering the chosen form on at least the InMemory backend (the canonical test double)

## Out of scope

- Adding a `ReadAll()` alias for API symmetry with `DeleteAll()` — explicitly rejected, see above.
- Any change to what a null filter *means* on a read (read-everything is a documented API; [[TASK-109]]
  criterion 6 pins it).
- The destructive-path guards — that is [[TASK-109]].

## Human test plan

N/A — covered by automated tests, and the compiler is the primary oracle: if `ReadAsync()` compiles, the
ambiguity is gone.

## Evidence 2026-11-28

- **Measured first (option 2's blast radius):** 2 call sites relied on the `filter` default, both framework tests
  (`AsyncLocalizedFilterIntegrationTests`, `ReadAsync(orderBy: …)`); none in the 8 backends or any consumer. 137 call
  sites used the `ReadAsync(CancellationToken.None)` workaround: 133 in the framework's tests, 4 in DraCode.
- **Chosen (the user, 2026-11-28): option 2, and clean every framework workaround.** The `= null` default is removed
  from the filter of the 15 async multi-row `ReadAsync(filter, orderBy, limit, offset, ct)` declarations (the
  `IAsyncBulkReadStore` / `IAsyncBulkStore` / `IAsyncBulkRepository` interfaces, the store and repository bases, SQL's
  `AsyncDataBaseBulkStore`, and the bulk decorators: Audit, Default, Sluggable, SoftDelete, Timestamp, Tenant,
  Localization, EventSourcing, Telemetry, Validation). `AsyncLocalizedBulkStoreWrapper` also declares the single-row
  `ReadAsync(filter, ct)` publicly beside read-all, so its filter default went too (else `ReadAsync()` was ambiguous
  again); every other single-row declaration is in a class without read-all and is unchanged. The sync pair was never
  ambiguous and is unchanged, so the read-all name is `ReadAsync()` / `Read()` on both sides (no `*All` alias).
- **Call sites:** the 2 named-argument calls pass `filter: null`; 133 workarounds in 42 test files are `ReadAsync()`,
  the six in `TenantSyncScopeTests` among them. DraCode's 4 are its own to simplify.
- **Red:** `Task138ReadAllTests` did not compile (CS0121 on the class and through `IAsyncBulkReadStore`). **Green:** 3/3;
  a null filter still reads everything.
- **No behaviour change:** the solution builds (0 errors); InMemory 469, Localization 304, Patterns 166, Repositories 27,
  Sync.Tenant 41, Data 335, Tenant 94, Telemetry 64, Validation 139, EventSourcing 54, SQLite 3254, StoreFactory 26,
  OAuth StoreFactory 264, live CosmosDB 613, MongoDB 545, MongoDB.Views 42, RavenDB 478, InfluxDB 88, TimescaleDB 251,
  PostgreSQL 2654, MySQL 2676, SQL Server 2710, Elasticsearch 746 (its reindex timing test failed once and passed 3
  reruns; the file is untouched). DraCode.Birko and Symbio.Birko build.
