# Birko Framework

Modular .NET framework with data access, communication, AI, and model infrastructure. General-purpose across enterprise back-office, e-commerce, presentation/CMS, desktop, IoT, and real-time domains.

See also:
- [CLAUDE-conventions.md](CLAUDE-conventions.md) — **the rulebook (67 rules with their measurements); § Conventions below indexes it and is not a substitute for it**
- [CLAUDE-projects.md](CLAUDE-projects.md) — Full project catalog
- [CLAUDE-maintenance.md](CLAUDE-maintenance.md) — Maintenance guidelines, new project checklist, solution registration
- [CHANGELOG.md](CHANGELOG.md) — Historical architectural changes
- [README.md](README.md) + [docs/](docs/) — User-facing documentation

Each project has its own `CLAUDE.md` at `Birko.{ProjectName}/CLAUDE.md` (tests: `tests/Birko.{ProjectName}.Tests/CLAUDE.md`) with project-specific details.

## How we work — feature lifecycle

Real work flows through a repeatable lifecycle so it stays **tracked, testable, reviewable, and visible to stakeholders** (the maintainers of the consumer solutions — Symbio, DraCode, FisData). Don't jump straight to code for anything non-trivial.

```
idea ─▶ prototype ─▶ decisions ─▶ tasks ─▶ human-test ─▶ review
```

1. **Capture + grill the idea** — `/feature new`. The idea is interrogated until every branch is resolved; each branch becomes a *decision*.
2. **Prototype for stakeholders** — `/feature prototype`. A clickable HTML mockup, a markdown wireframe, or a code spike — whatever lets a stakeholder react to something concrete.
3. **Record decisions** — `/feature decide`. Every decision gets a state: **approved / deferred / changed / removed**, with rationale, date, and who decided. The ledger in `docs/features/FEATURE-NNN/decisions.md` is append-logged — we keep *why* things changed, not just the current value. This is for stakeholders to see the state of the work, not only for devs.
4. **Decompose into small tasks** — `/feature decompose` → `/tasks new`. Approved/changed decisions become atomic, independently-completable tasks under `tasks/`. Each task links back via `feature: FEATURE-NNN`. **This step comes before writing implementation code, always**.
4b. **Entering an existing feature** — `/feature pick FEATURE-NNN`. It resolves what stage the feature is really at and offers the verb that unblocks it: undecided rows → `/feature decide`; **approved rows with no tasks → `/feature decompose`**; all tasks done → `/feature review`. It hands off to `/tasks pick --feature FEATURE-NNN` only once real tasks exist — you never start implementing straight out of a feature folder.
5. **Make it testable** — every task carries a `## Human test plan` (in the TASK file). When unit/AI tests can't cover it (UI/UX, edge cases, system integrations), write concrete manual steps a tester can follow. Mark `N/A — fully covered by automated tests` only when that's genuinely true.
6. **Stakeholder status** — `/feature status` regenerates a plain-language rollup for the maintainers of the consumer solutions — Symbio, DraCode, FisData: decision counts, build progress, what's testable, where it stands.
7. **Review gate** — `/feature review`: a **completeness** check (every decision built + every task merged — code correctness was already reviewed *per task* at `/tasks close`, the merge gate) + verify every human-test plan was run + stakeholder sign-off. A feature is "done" only when all three pass; it's a completeness gate, not a wholesale code re-review. **Automated tests passing ≠ the feature works** — exercise the change in the real runtime (run the app / hit the endpoint / load the UI) before calling it done; if you only ran tests, say "verified headlessly, sign-off pending" rather than claiming it works.
8. **Changing something already shipped** — a later change to a `done`/signed-off feature is still a recorded **`changed`** decision, logged in the feature that *owns* the behavior (re-home if you hit it elsewhere), with the ripple traced (downstream constants, comments, other features' decisions). If the change has a **human-verifiable surface** (visual/UX/feel), **preview it first** — show a mockup or 2–3 options and get the user's pick before editing live files (a request that reads like "a small fix" is still a change to a stakeholder-facing surface) — then, when the change is already in the code, that feature reverts to `review` and its implementing task to `verify` until re-confirmed; when it is not built yet, the feature reverts to `idea`, the old task stays `done`, and the change arrives as new work through `/feature decompose`. A built **tests-only** change stays `done`. After the revert, run `/feature status FEATURE-NNN` — it touches four surfaces (`idea.md`, the task file(s), `status.md`, the features index) and isn't complete until all four agree. Never let an unverified change keep reading as done.
9. **Spec check at story close** — `docs/specs/` holds capability specs **generated from the code** (`/specs regen`), never hand-written. Closing a story (`/tasks close STORY-NNN`) offers a scoped `/specs regen` over the areas the story touched; the resulting spec **diff** is reviewed as a "was this behavioral change intended?" check. An unexpected spec diff at story close is a finding, not churn. (Needs `docs/specs/.map.yml` — run `/specs init` once the project has real code.)
10. **Production feedback re-enters the pipeline** — work flows back, not only forward. A field signal (user report, incident, monitoring alert) is triaged like any new work: a **regression** → a `tasks/` bug that ships **with a regression test** so it can't recur; a **missing capability** → a new feature; evidence that a `removed`/`deferred` **decision** was wrong → reopen it (`/feature decide` — a new `proposed` row linking the old). `done` is never the terminus; `done → field → triage → …` is the cycle.

**Ground truth & altitude — what gets recorded where.** `docs/BRIEF.md` stores the user's requests **verbatim**: the opening ask is **immutable**, and later requirement-changing requests are **appended verbatim** (dated, naming the feature they became). Every distilled doc (this file, `README.md`, each `idea.md`) reconciles *against* it — if they disagree, the brief wins (or the divergence is a logged decision). Record each change at the altitude that fits it:

| The change… | …is recorded in |
|---|---|
| introduces/alters a **requirement or scope** (what we build) | a `docs/BRIEF.md` amendment → new/changed feature |
| alters **how an already-requested feature looks/behaves** | that feature's `decisions.md` (a `changed` decision) |
| is a pure **implementation detail** (naming, data structure) | code / commits / `docs/architecture.md` |
| settles **what a word means here** | `docs/glossary.md` — vocabulary only, never decisions |
| settles **why we chose it**, for a choice that is hard to undo | a record under `docs/adr/` |

**The last two rows are `/domain`'s.** `docs/adr/` already holds its records; `docs/glossary.md` does not
exist yet and is written on the **first real term** — not scaffolded, because an empty glossary claims the vocabulary
was examined and found thin. Run `/domain` when you hit either; it decides whether a choice has earned a record, so
don't pre-judge that here.

Append to `BRIEF.md` **only** for the top row — a refinement of already-requested scope is a *decision*, not a brief amendment. Recognizing "this is new scope, not a tweak", and capturing the verbatim text *before* paraphrasing it into a feature, is the agent's job, not something to wait to be asked.

**Why this exists:** tracking must go beyond a changelog of code. We track *decisions and their reasoning*, decompose into small verifiable units, and keep stakeholders informed of state throughout — not just at the end.

## Architecture

### Store Hierarchy (Template Method Pattern)
```
AbstractStore -> AbstractBulkStore (sync)
AbstractAsyncStore -> AbstractAsyncBulkStore (async)
```

Stores use lazy-init: CRUD methods auto-call `Init()`/`InitAsync()` before first use (via `EnsureInitialized`/`EnsureInitializedAsync` with double-checked locking). Concrete stores override `*Core` methods (e.g., `CreateCoreAsync` instead of `CreateAsync`). Public methods are `virtual` on the base class.

### SQL Stores
```
DataBaseStore<DB,T> -> DataBaseBulkStore<DB,T> (sync)
AsyncDataBaseStore<DB,T> -> AsyncDataBaseBulkStore<DB,T> (async)
```

⚠ **This is a SEPARATE hierarchy — it does not derive from `AbstractBulkStore` / `AbstractAsyncBulkStore`
above.** `DataBaseStore<DB,T>` descends from `AbstractStore<T>` / `AbstractAsyncStore<T>`, but the *bulk*
tier implements `IBulkStore<T>` / `IAsyncBulkStore<T>` **directly** and carries its own copies of the
collection and filter-based overloads — which is why it also declares its own private `RequireFilter`. The
two diagrams sitting next to each other read as one chain and are not: anything wired "into the base bulk
store" reaches the portable backends (JSON, XML, InMemory, MongoDB, RavenDB, CosmosDB, InfluxDB) and
**not** the SQL ones. Measured cost of assuming otherwise: TASK-215's whole-table write guard was absent
from every SQL provider for a fortnight, so `Update(x => !empty.Contains(x.Name), action)` rewrote every
row of the table with no exception on the framework's default provider (TASK-329, § Conventions).

### Repository Hierarchy
```
AbstractRepository -> AbstractBulkRepository (sync)
AbstractAsyncRepository -> AbstractAsyncBulkRepository (async)
```

### Settings Chain (Birko.Configuration)
```
ISettings (GetId)
  -> Settings (Location, Name)
    -> PasswordSettings (+Password)
      -> RemoteSettings (+UserName, +Port, +UseSecure)
        -> SqlSettings (+CommandTimeout, +ConnectionTimeout, abstract GetConnectionString)
          -> MSSqlSettings (+MultipleActiveResultSets, +TrustServerCertificate)
          -> MySqlSettings (+BulkInsertBatchSize)
          -> PostgreSqlSettings (+UseBinaryImport)
          -> TimescaleDBSettings (+TimeColumn, +ChunkTimeInterval)
    -> SqLiteSettings (+CommandTimeout, Path, GetConnectionString) — extends PasswordSettings
    -> CosmosDB Settings (+PartitionKeyPath, +RequestTimeout, +AllowBulkExecution, GetCosmosClientOptions)
    -> RavenDB Settings (+RequestTimeout, CreateDocumentStore)
    -> MongoDB Settings (+AuthDatabase, +ReplicaSet, GetConnectionString) — already existed
    -> RedisSettings (+Database, +KeyPrefix, GetConnectionString) — already existed
```

### Dependency Flow

The full layering graph moved to [CLAUDE-projects.md](CLAUDE-projects.md) § Dependency Flow, beside
the catalog it describes — **that file is the one producer; edit the graph there, not here.** Consult
it before adding any project reference: the graph is what says whether an edge is legal, and a leaf
documented as "zero deps" is a promise consumer aggregators rely on.

### Reference Implementations
- **ElasticSearch** store — reference for async/bulk operations
- **JSON** store — reference for file-based storage
- **XML** store — reference for file-based storage with `System.Xml.Serialization` (note: no native `Dictionary` support — use wrapper types)
- **InMemory** store (`Birko.Data.InMemory`) — simplest possible store (thread-safe `ConcurrentDictionary`, no persistence); the canonical test double / prototyping backend

## Usage in Consumer Solutions

When using Birko.Framework projects in your solution, create **one or more aggregator library projects** that bundle the `Birko.*` shared projects you need (e.g. `FisData.Birko`, `Symbio.Birko`, or split by layer like `{Solution}.Birko.Core` + `{Solution}.Birko.Edge` + `{Solution}.Birko.Ai`). Your other projects reference the aggregator(s) instead of importing `.projitems` directly. Default to a single aggregator; split only when concrete pain shows up — bloated binaries, leaky transitive deps, or unused-heavy-dependency pull-ins (camera, AI, hardware). This avoids compilation and transitive reference issues that arise when multiple projects import overlapping sets of shared projects independently.

Use `$(BirkoSrc)` (resolved from a root `Directory.Build.props`) for all `Import Project="…\Birko.X\Birko.X.projitems"` paths instead of hard-coded absolutes. The property reads `/p:BirkoSrc=…` first, then the `BIRKO_SRC` environment variable, then defaults to the `Birko\Framework` checkout relative to the consumer repo (the recommended layout nests the framework under a `Birko\Framework` bucket with consumers under a sibling `Birko\Consumers`, so the default resolves `..\..\Framework`; flat-sibling checkouts would use `..`). TypeScript bundlers consuming `Birko.Web.*` sources resolve a **separate `Birko\Web` bucket** — the frontend libs (`Birko.Web.Core` / `.Components` / `.Shell`) live there, apart from the .NET `Birko\Framework`. **The two builds read two variables naming two different checkouts** (TASK-468): `BIRKO_SRC` is MSBuild's and names `Birko\Framework`; `BIRKO_WEB_SRC` names `Birko\Web` for `build.js`. A `build.js` reads `BIRKO_WEB_SRC`, else the `Web` bucket beside `BIRKO_SRC`, else walks up to `Birko\Web`, so one exported `BIRKO_SRC=…/Framework` serves both builds and a Framework value is never taken as the Web checkout. Every consumer carries its own copy of that resolver: it is what finds Birko.Web, so it cannot be imported from there. See [README — Usage in Consumer Solutions](README.md#usage-in-consumer-solutions) for the full pattern.

## Conventions

Day-to-day API conventions are below. **The rulebook proper — 67 rules, each with the measurement that
earned it — lives in [CLAUDE-conventions.md](CLAUDE-conventions.md).** The index after these bullets carries
each rule's opening statement so you can tell whether one applies; open that file for the reasoning,
the counter-examples and the measurements. They are not optional: every one exists because the defect
it describes shipped, and several because it shipped twice.

- A backend ships a sync store (`IStore` / `IBulkStore`) and an async store (`IAsyncStore` / `IAsyncBulkStore`) as **separate classes**: the two hierarchies share no root, and no store implements both (SH-L299)
- Likewise a backend's repositories: `IRepository` / `IBulkRepository` and `IAsyncRepository` / `IAsyncBulkRepository`
- Bulk stores support filter-based Update/Delete: `Update(filter, PropertyUpdate<T>)`, `Update(filter, Action<T>)`, `Delete(filter)`
- Use `PropertyUpdate<T>` for native platform operations (SQL SET, MongoDB $set/$inc, ES UpdateByQuery); use `Action<T>` for complex mutations. A counter is `Increment` / `Decrement`, never a read-modify-write `Action<T>`
- New platform stores should override `Update(filter, PropertyUpdate<T>)` and `Delete(filter)` for native performance — translating every `PropertyAssignment` through `Match(set, increment)`: an increment is `col = col + delta`, never a Set of the delta. A kind that must not be mishandled is a closed hierarchy reached through `Match`, not an enum beside a shared `Value` (TASK-498)
- On a bulk store, `Read(filter)` returns the **collection** (`IEnumerable<T>`), not a single entity: the bulk `Read(filter, orderBy, limit, offset)` overload hides the inherited single-result `Read(filter)` from member lookup (C# only considers the most-derived type that declares the method name). Use `ReadFirst(filter)` / `ReadFirstAsync(filter)` (on `IBulkReadStore<T>` / `IAsyncBulkReadStore<T>`) for a single result, or cast to `IReadStore<T>` / `IAsyncReadStore<T>`
- Concrete stores override `protected *Core` methods (e.g., `CreateCoreAsync`, `ReadCore`), **NOT** the public CRUD methods. The base class handles lazy-init in the public wrapper
- Use protected setters for properties that derived classes need to modify
- `RemoteSettings` should be passed via `base.SetSettings()`, not constructed inline

### The rulebook — index to [CLAUDE-conventions.md](CLAUDE-conventions.md)

Search that file for the phrase to reach the full rule.

1. A destructive all-rows operation is named `*All`; only reading everything gets the short name
2. That rule is not about SQL — it is about any write whose scope can silently become "everything", in any backend
3. A scope guard tests what the statement MEANS, never whether text was produced — and an always-true term is reduced away, never rendered
4. Fifth instance of the scope-guard family, and the first where the filter is DATA rather than a predicate: a migration's JSON filter
5. A nullable filter argument means "do not filter" or it means a value — decide once, and check what the backend's query language does with null, because one dialect will silently turn it into MATCH NOTHING
6. A write that opens its own connection cannot be inside anybody's transaction — and a boundary is only as wide as its NARROWEST participant
7. Schema-ensure PARTICIPATES in the caller's boundary, and a participating schema-ensure is not remembered — because "initialised" must mean "the schema is durably there", not "I ran the DDL once"
8. A blast radius is a measurement with an expiry date, and a stale one can argue for the wrong decision in either direction
9. An exception's TYPE is a contract three mechanisms select on, so rewrap only where the rewrap earns something — and enumerate the filters before you replace an exception in flight
10. A remedy is priced on the STEADY STATE, not on the reproduction that found the defect — and a knob may only offer what the mechanism can actually deliver
11. A load defect is reproduced by matching the CONCURRENCY SHAPE, not by turning the load up — and the shape that mattered here was several callers per table, not more tables at once
12. Bookkeeping a rule depends on goes in a NON-VIRTUAL wrapper around a `*Core` seam — putting it in the virtual method means it runs on exactly the providers that did not override
13. Ask the question of the ERROR, not of the statement — and when a justification says "a false positive is harmless here", check whether that is still true
14. A durability question must be asked while the thing that makes it durable is still in scope — and a rule enforced in a base class about state a derived class publishes and withdraws is a rule enforced at the wrong moment
15. An identifier that reaches interpolated SQL is resolved against table metadata, never validated as text — and the two sinks share one lookup
16. A name that one layer CREATES and another layer READS BACK has exactly one producer
17. Quote table identifiers; never quote column identifiers
18. A qualifier resolves against a bare ALIAS, not against a quoted table — and that is what makes the rule above total instead of per-sink
19. An identifier that reaches SQL as a string VALUE rather than as an identifier must be PRE-FOLDED — the parser's case-folding never runs on it, and that is the opposite of the quoting rule above
20. Those two treatments have ONE producer each, on the connector — and the escaping underneath them has one producer for the whole framework
21. A provider whose paging syntax has a precondition needs that precondition supplied where it is KNOWN, not where the clause is rendered — and a feature nobody tested is a feature nobody has
22. A WRITE that cannot be applied must never report success — and "recover and continue" is not a thing a handler can do if it neither repairs nor retries
23. A diagnostic that rides on a THROWN exception is blind on every path that answers instead of throwing — and the path that answers is where the wrong answer lives
24. A recovery branch is only as good as the state it can actually reach — and a promise made in one class about a flag owned by another is a promise nobody keeps
25. A diagnostic channel must survive its own subscriber — and the damage a throwing handler does is not where you look for it
26. A reader that answers an ERROR with an empty result is giving a wrong answer, so what it swallows must be exactly one thing
27. A decorator never writes to an object the inner store returned, and it never persists the caller's object with a value that belongs somewhere else — the two halves are one rule, and CAPTURE-AND-RESTORE satisfies neither
28. A value that a driver INFERS a type for and a value the framework types EXPLICITLY are two producers, and the inferring one fails quietly
29. A column has ONE meaning, so a type that can mean two things needs an opt-in — and the opt-in promises only what the weakest provider can keep
30. A query against another product's catalogue has an expiry date, and nothing in the type system says so — write the version down
31. A name a CALLER supplies may be qualified; a name the framework resolved never is — and quoting the whole string conflates them
32. Birko's OWN bookkeeping tables are dialect-rendered like anything else — and the bare-column rule two entries up does NOT extend to them
33. A bare-emitted identifier has no enclosure, so its containment is REFUSAL — the third mechanism, and the guard that provides it is separated from its sibling by the MESSAGE, not by the check
34. A parameter documented as "SQL" has no containment story, so the fix is the API's SHAPE, never a validator — and where the fix needs an open set, a validated IDENTIFIER contains it without closing it
35. A statement the server refuses inside a transaction is a provider limit the framework must ROUTE AROUND, and the statements in one family will not all need the same treatment — one may be fixable in place and its neighbour not at all
36. Per-caller, per-operation state never goes on a process-wide cached object — and when the last user of such a mechanism moves off it, the mechanism goes too
37. A column type is only correct for the operations the provider allows ON it — and where a key restricts the type, "is this column an index key" is resolved ONCE, never OR'd at a connector
38. An operation that can take its tenant from more than one source resolves it ONCE, and refuses rather than picking a winner
39. Scope the read, not just the write
40. Any middleware that resolves a tenant must publish it via `ResolvedTenant.Publish(context, guid, source)` (`Birko.Data.Tenant/Middleware/ResolvedTenant.cs`)
41. A mapper that cannot express something refuses; it never drops it quietly
42. A translator that cannot express a node REFUSES it, and "nothing was produced" is never a scope answer — because the same empty state also means "constrains nothing", which is a different thing
43. A collapse that unwraps a group must COMBINE the enclosing flags, not assign over them — and the destructive guard cannot help, because the clause it produces is non-empty and simply wrong
44. A sub-translation that fails must not leave a query that MEANS something else — and a guard on the top-level result cannot see it, because the result is non-null
45. A caller's value that reaches a query LANGUAGE is contained by choosing a query type with no grammar, not by escaping the grammar
46. Where a driver has no usable default, the framework picks one — once, at a funnel, with the consumer winning
47. A language-level overload change is a framework-wide event: normalise it ONCE, wire it where it actually breaks
48. Where two layers can each define an identity, ONE of them owns it — and the tell is a silently empty result, not an error
49. Lazy schema-ensure degrades and reports; an explicit schema call throws
50. TASK-204's degrade-and-report rule has a SECOND sink, and the test for "may I degrade this?" is whether anything DECLARED it — not whether it sounds important
51. A provider without a conditional form has to fake one, and the flag that turns it off has to be honourable everywhere — otherwise it is a silent no-op wearing a parameter's name
52. A provider-specific ceiling is fixed at the provider, and "the declaration is wrong" is a claim to measure before acting on it
53. A fallback branch nobody can reach is not a safety net — it is a second implementation that drifts, and it can invalidate the tests of the first
54. A hypothesis you cannot reproduce gets FALSIFIED or recorded — never quietly adopted, and never "confirmed" by a run of green
55. A builder whose every method returns `this` has a silent option at every step — so it must honour a declaration or refuse it, never accept one and do nothing
56. A deliberately-unfixed gap is closed by the measurement it was waiting for — and the test that recorded it is inverted, not deleted
57. A constraint whose SHAPE cannot express the rule must change shape — and the change is scoped to the declarations that are actually broken
58. A constraint whose scope is "some rows" has to be DECLARED, and where a provider cannot express it each polarity is answered separately, on measurement
59. State a host reads must be current state, keyed — not an append-only log
60. `IsNullOrEmpty` on a parameter whose `null` MEANS something converts a missing configuration value into a different behaviour — and the tell is that its neighbours fail loudly on the same input
61. A test teardown that reaches process-wide state damages a PARALLEL sibling, and the victim is never the file that caused it
62. A process-wide cached object keeps attracting per-caller state, and the only thing that stops the next instance is a test
63. A check that compares DECLARED against STORED asks the schema for the stored side, never the driver — and the declared side is the method that emits the DDL
64. DDL that names something only a registration provides makes every connection a participant — the connector is its one producer, and any other connection must register or it fails
65. A denied action answers 403 when the caller may read the resource and 404 when they may not — and "unauthenticated" is 401, decided before anything is looked up
66. A retry re-runs a write only when the server says it applied nothing, or when nothing was sent
67. In an ASP.NET host the client address is decided once, by `AddBirkoForwardedHeaders`, and nothing reads the forwarded headers a second time

## Task tracking — this directory is the monorepo's aggregator

The framework lives in **one git repo** (`Birko-Framework/Birko.Framework`): every `Birko.*`
shared project is a top-level directory, every `Birko.*.Tests` project sits under `tests/`, and
this directory (`Birko.Framework/`) is its **aggregator** — the `.slnx`, the shared CLAUDE docs,
and the plan. This is the aggregator override the generic `tasks` skill's shape detection defers to:

- **All tasks live in this directory's `tasks/`.** There is one repo, so the walk-up-to-`.git`
  rule lands every task here by construction. An EPIC still lists the projects it touches in
  `affects:` (e.g. `affects: [Birko.AI, Birko.Data.Core]`) — that is now a *scope* annotation for
  spec regeneration, not a routing instruction.
- `docs/features/` and `docs/specs/` likewise live here, family-wide.

> **This closes a contradiction the old model carried.** § Task tracking used to prescribe filing
> single-sub-project work "in that sub-repo's own `tasks/`" while **1 of 178** sub-projects
> actually had a `tasks/` folder, and `/tasks pick`, the dashboard and [[fix-next]] all ran from
> the aggregator — so the prescribed location was filed and scheduled by nothing (recorded at
> TASK-449, deliberately left as a convention decision). The monorepo removes the split rather
> than resolving it.

### Integration model — commit to `main`, one commit per repo

`tasks/.config.yml` sets `integration: single-branch`: **this family does not branch per task**, so
`/tasks pick` offers no `task/TASK-NNN` branch and `/tasks close` skips its merge step. **One fix is
ONE commit** — production change, regression suite and task file land together. The full rules, and
why atomicity is load-bearing rather than tidy, are in [CLAUDE-maintenance.md](CLAUDE-maintenance.md)
§ Integration model.

⚠ Three of them bite on *every* commit, so they stay here rather than one file away:

- **Stage explicitly. Never `git add -A`.**
- **No `Co-Authored-By:` trailer.** Standing preference; overrides the harness default. Don't copy it
  from older commits that carry it.
- **Do not split a fix from its test across commits.** `git bisect`, CI and `git revert` all break
  quietly when you do — see the maintenance file for the measurement.

## Skills shipped by this repo

`.claude/skills/` is the home of the Birko-specific skills. They **build on top of the generic
project-lifecycle-skills set** (never the reverse — the generic skills know only a "stack
scaffolder" hook, not Birko). Project-local ones (new-birko-subproject, new-store-backend,
verify-birko-conventions, roll-birko-changelog) are reachable only inside this repo — **and reachability
comes from a distinct name, not from shadowing.** Measured at TASK-267: a skill name present at both
`~/.claude/skills/` and this repo's `.claude/skills/` resolves **user-level first**, so the two that used
to share a generic name (`verify-conventions`, `roll-changelog`) never ran at all, and every close gate
silently linted with the generic skill while the repo believed otherwise. Project-local skills *are*
discovered — one with no user-level twin resolves here — so the defect was precedence, never discovery.
The gate is now wired the other way round: the generic `verify-conventions` **globs for
`.claude/skills/verify-*conventions*/SKILL.md`**, runs its own pass, hands off, and names the extension
on its report header — reporting a **blocker** if it finds one it did not run. So the Birko checks are
reachable through either door, and a run that skipped them says so instead of reporting a clean pass; the
consumer-facing ones (birko-new-project, new-birko-web-page, new-birko-web-component,
design-agent) are shared user-level via [install-skills.cs](install-skills.cs)
(`dotnet run install-skills.cs` — a junction on Windows, a symlink on Linux; edit here, live
immediately).

## Code Style
- **Guard clauses:** Use early returns instead of wrapping entire method bodies in if blocks. Prefer `if (x == null) return;` over `if (x != null) { ... }`.
- **No nullable warnings:** All new code must compile without CS8600–CS8605, CS8618, CS8625. Use proper null checks, `!` only when provably safe, or `?` annotations.

## Testing
- All test projects use **xUnit + FluentAssertions**
- **Tests live under `tests/` in the same repo:** `Birko.{Project}`'s tests are at
  `tests/Birko.{Project}.Tests/`, and import the project under test as
  `..\..\Birko.{Project}\Birko.{Project}.projitems`. A fix and its regression suite are **one
  commit** — see the integration model above. Run with `dotnet test --nologo` from the test project.
- Every new public functionality must have corresponding tests in `Birko.{ProjectName}.Tests`
- Test both success and failure cases; include edge cases and boundary conditions
- Each test project has its own `CLAUDE.md` describing scope and conventions
- See [CLAUDE-maintenance.md](CLAUDE-maintenance.md) for test requirements on new projects and health check patterns

## Commands

- **Build:** `dotnet build Birko.Framework.slnx --nologo`, from this directory — the command `build-and-test.yml` runs.
  `build-and-test.yml` and `wiki-snippets.yml` skip a push that touches only `tasks/`, `docs/` or `*.md` (TASK-810;
  `Birko.Xaml.Avalonia/PARITY.md` is read by a test and re-included). A test that starts reading a doc must be
  re-included in both triggers there, or its change will not be built.
- **Test one project:** `dotnet test --nologo` from `tests/Birko.{Project}.Tests/` (CI loops it over every `tests/*/`
  that has a `.csproj`).
- **Consumer smoke harness:** `dotnet run --nologo` from `Birko/Consumers/Birko.Sandbox` — the only check that the
  framework still composes through `$(BirkoSrc)` + `.projitems`.
- **Spec links:** `dotnet run spec-links.cs` from this directory after changing `docs/specs/.map.yml` or adding a project; `-- --check`
  only reports (TASK-226).
- **Live database suites:** set `BIRKO_PG_HOST`, `BIRKO_MSSQL_HOST`, `BIRKO_MYSQL_HOST` (and `BIRKO_REQUIRE_LIVE=1` to
  fail rather than skip) per `.github/workflows/live-tests.yml`.

## Recent Updates
### Store contract: locator eviction, layer lookup, one delegate name (2026-12-29)
[[TASK-182]] (19 low findings). `StoreLocator` refuses settings with an empty id and gains `Evict` / `Clear` (never Destroy);
`GetUnwrappedStore<T, TStore>` finds a decorator mid-chain, as `IsStoreOfType` does. Async members' `processDelegate` is now
`storeDelegate`, as everywhere else (named-argument callers: rename).
### Event sourcing: restore a version, undo a cause (2026-12-29)
[[TASK-1163]]–[[TASK-1166]] (FEATURE-025 D13). `RestoreAsync(id, version)`; `UndoCauseAsync(cause)` reverts its updates,
creates and deletes under its own cause; what changed since is a conflict, left alone. Cause runs have ids.
### Event sourcing: change history documented; EPIC-024 built (2026-12-29)
[[TASK-1089]] (FEATURE-025 D5). The README and docs/event-sourcing.md describe the modes, snapshots, the cause and the CQRS
step, ignore / mask and their limit, with an example of a consumer rule turning a diff into notices ("name changed").
### Event bus: diff events reach subscribers as stored, with typed readers (2026-12-29)
[[TASK-1088]] (EPIC-024, FEATURE-025 D14, the user's decision). `DomainEventPublished.GetMetadata()` (payload, operation,
cause), `ReadDiff()` and `ReadEntity<T>()`; the message is unchanged, and full-mode subscribers see nothing new.
### Birko.CQRS.EventSourcing: commands name their events (2026-12-29)
[[TASK-1087]] (EPIC-024, FEATURE-025 D8, D9), a new bridge project (the user's choice). `services.AddCommandCauses()` runs each
command inside a cause named after it, recording only its `[RecordInCause]` properties; queries pass through.
### Event sourcing: a named cause around a block of writes (2026-12-29)
[[TASK-1086]] (EPIC-024, FEATURE-025 D8, D11). `using (EventCauseScope.Begin("RPO import", parameters, context))`: every event
written inside is named after the cause and carries it, with the operation in metadata; across awaits, innermost wins;
outside a scope events are unchanged.
### Event sourcing: rebuild from diffs, with a snapshot every N updates (2026-12-29)
[[TASK-1085]] (EPIC-024, FEATURE-025 D2). `RebuildAsync(id, toVersion)` rebuilds full, change-mode and mixed streams from the
latest full state; in change mode every `SnapshotEvery`-th version (100) is a full snapshot. `Replay` is unchanged.
### Event sourcing: change mode in the store wrappers (2026-12-29)
[[TASK-1084]] (EPIC-024, FEATURE-025 D1, D3, D10). `EventSourcingOptions { Updates = UpdatePayload.Diff }`: every update path
(single, collection, filter + Action / PropertyUpdate, sync and async) reads or copies the old state and appends a diff; no
change, no event and no version move. The default stays full, byte for byte.
### Event sourcing: fields left out of events or masked (2026-12-29)
[[TASK-1083]] (EPIC-024, FEATURE-025 D9). `[EventIgnore]` / `[EventMask]`, or `EventSourcingOptions { Ignore, Mask }` where
the store is wrapped: an ignored field never reaches an event, a masked one only as changed. Full payloads are written from
a redacted copy; a rebuild leaves those fields at their default.
### Event sourcing: one event metadata shape (2026-12-29)
[[TASK-1082]] (EPIC-024, FEATURE-025 D7, D11). `EventMetadata.Write` / `Read`: payload (full, diff, snapshot), operation and
an optional cause, as fixed JSON; an event with no metadata reads as a full entity whose operation is its type; foreign
metadata is refused by name. Wrappers write it from TASK-1084 / TASK-1086.
### Event sourcing: a deep, identity-matched entity diff (2026-12-29)
[[TASK-1081]], the first of EPIC-024 (FEATURE-025 D6, D4). `EntityDiffer.Compute(before, after)` / `Apply(state, diff)`:
nested fields by path, list items by `Guid` or `[DiffKey]` (added, removed, changed, reordered), plain lists as sets,
`[DiffOrdered]` and unkeyed lists whole; bookkeeping fields never count. Not wired into the wrappers yet (TASK-1084).
### A desktop toast can carry an action (Undo), as the web's b-toast (2026-12-29)
[[TASK-1152]] (FEATURE-015 D20, for Latent). `IDialogService.Notify(message, NotifyAction)`: the button runs once and closes
the toast; 10 s, paused on hover or keyboard focus. A default interface member: older implementations compile, and refuse
the call by name.
### BRating: the desktop star rating, the web's b-rating (2026-12-29)
[[TASK-1151]] (FEATURE-015 D19, for Latent). `Value` 1–`Maximum` (up to 10) or 0, `IsReadOnly`, any `Icon`, Birko tokens and
the focus ring; the keys of a radio group (wrapping), click and hover; `ValueChanged` on user picks only. PARITY built.
### Birko.Security.Desktop: the OS per-user secret store for desktop apps (2026-12-29)
[[TASK-1156]], asked by Latent (the user's decisions). `DesktopSecretProvider.ForCurrentUser(app)` is an `ISecretProvider`
over Windows Credential Manager (advapi32, no package); keys ignore case, values up to 2560 bytes. Linux and macOS refuse by
name until [[TASK-1161]] / [[TASK-1162]]; never a plaintext fallback. Recipe for FieldCipher's master secret in docs.
### A locking read and named locks on the SQL stores (2026-12-29)
[[TASK-1157]], asked by FinStat (the user's decisions: both, SQL only). `ReadLockedAsync(filter, orderBy, limit,
Wait | SkipLocked)` locks the rows it returns until the transaction ends; `AcquireTransactionLockAsync` /
`AcquireSessionLockAsync` (+ `TryAcquire…`) lock a name. PostgreSQL, MySQL (session only), SQL Server; SQLite refuses.
### Several statements on one connection and transaction: RunInTransactionAsync (2026-12-29)
[[TASK-1154]], asked by FinStat. `AbstractConnector.RunInTransactionAsync(ctx => …)` gives a body one connection and
transaction (a temporary table lives across its statements): it joins an open `SqlUnitOfWork`, else commits on return
and rolls back on a throw; same-settings stores join it.
### A SQL store creates an async stream of entities in chunks (2026-12-29)
[[TASK-1153]], asked by FinStat. `AsyncDataBaseBulkStore.CreateAsync(IAsyncEnumerable<T>)` streams through
`AbstractConnector.BulkInsertAsync(Type, IAsyncEnumerable<object>)`: chunks of 5000 through each provider's native bulk
insert (COPY, multi-row INSERT, SqlBulkCopy), one transaction, never retried; nothing is held whole.
### A server view averages a decimal exactly; an integral average sums as C# does (2026-12-29)
[[TASK-898]] (the user's decision). On PostgreSQL, MySQL and SQL Server a view's decimal AVG is one `"sum|count"` column the
view reader divides in C# decimal; it was refused. An integral AVG (views and store aggregates) is the exact `long`
sum over the count, not `AVG` over doubles. A connector-less migration view refuses decimal aggregates.
### OAuth codes are narrowed to the user's scopes; device codes are single use — breaking (2026-12-24)
[[TASK-1148]], [[TASK-1149]], from DraCode. A device code is decided once and exchanged once (`Redeemed`), through
`IDeviceCodeStore.TryUpdateIfStatusAsync`. Device `ApproveAsync` and `HandleAuthorizeAsync` / `HandleConsentAsync` take
the user's scopes and narrow the code to them; `ResolveUserScopes` supplies them, and while unset both routes refuse.
### An agent's command sandbox reaches every run tool, and a tool's own is never erased (2026-12-23)
[[TASK-1124]], [[TASK-1125]], from the spec regen. A `run_command` tool added with `AddTool` after `CommandSandbox` was set
ran unconfined, and a rebuild overwrote a tool's own sandbox with the agent's (null by default). A tool now runs under
`EffectiveSandbox`: the agent's while set, else its own. DraCode was not exposed and needs no change.
### Danger and warning badges have a full-hue edge; the desktop badge gains those variants (2026-12-23)
[[TASK-1118]] (the user's decision after a preview: a border, no glyph). `--b-badge-{danger,warning}-border` =
`var(--b-color-danger / -warning)` in tokens.json, so each theme gets its own hue. Web: an inset ring on the badges, the
sync chips and `b-stat`'s negative chip. Desktop: `BBadgeDanger` / `BBadgeWarning` on `BBadge`, same size.
### BIRKO_WEB_SRC names the Web checkout; BIRKO_SRC stays the Framework one (2026-12-22)
[[TASK-468]] (the user's call: every repo now). A frontend `build.js` reads `BIRKO_WEB_SRC`, else the `Web` bucket beside
`BIRKO_SRC`, else walks up; a Framework path is never taken as Web, so one exported `BIRKO_SRC=…/Framework` serves both
builds. Six identical resolver copies (Playground, DraCode, gameshow-app, Presenter, Symbio, WorkoutTracker).
### BLevelMeter: a segmented level meter with adjustable zones (2026-12-22)
[[TASK-672]] (the user's decision, FEATURE-015 D18: of BardStudio's DJ controls only the meter moves in). `Level` /
`PeakLevel` 0–1, `SegmentCount`, `Orientation`; `Zones` of `LevelZone { Start, Brush }`, any number (default green /
yellow / red from the theme). Read as a read-only level. The web has it too: `b-level-meter` ([[TASK-1114]]).
### Every focusable Birko.Xaml control shows the keyboard focus ring (2026-12-22)
[[TASK-103]] (the user's decision, FEATURE-015 D17). The web's ring (`BFocusRing`, now generated to AXAML) drawn 2px
outside the control via `FocusAdorner`: keyboard focus only, nothing moves, readable on a filled button. The ribbon uses it
too (its border swap removed); its own focus moves follow the last input. The web gets the gap in [[TASK-1113]].
### Birko.Xaml is on Avalonia 12 and .NET 10 — breaking (2026-12-22)
[[TASK-092]]. `Birko.Xaml.Core` / `.Avalonia` / `.Shell` target `net10.0`; Avalonia 12.2.2 (DataGrid 12.1.2), LiveCharts
2.2.0, the tests on xunit v3. A consumer must move to Avalonia 12 itself (TASK-096: Gallery, BardStudio, Latent; not
Symbio). 66 of 68 screenshot baselines matched; two Fluent 12 template changes re-baselined. Kanban drag-drop uses `DataTransfer`.
### The Avalonia screenshot tests compare against committed baselines (2026-12-20)
[[TASK-095]], before the Avalonia 12 bump. All 37 captures go through `ScreenshotBaseline.Check`: 68 baselines
(Avalonia 11.3.23), a channel tolerance of 24 and at most 0.1% of pixels; a miss writes `.actual` and `.diff` PNGs.
`BIRKO_REBASELINE=1` re-baselines. Windows only (skipped, and refused, off Windows); the chart and palette frames now settle.
### A tool call with broken JSON arguments is answered, not run or fatal (2026-12-19)
[[TASK-1107]], from DraCode. Every provider builds calls through `ContentBlock.ToolUse`: arguments that are not a JSON
object mark the call (`InputError`, `RawInput`) instead of failing the reply or running the tool empty or with `_raw`.
The agent answers it with an error asking for the call again and runs the reply's other calls; hooks see `InputError`.
The rolling per-change log now lives entirely in [CHANGELOG.md](CHANGELOG.md) (newest-first). Add new architectural / behavioral change notes here as `### Title (YYYY-MM-DD)` entries; **roll the oldest into CHANGELOG.md whenever the ENTRIES exceed ~10 KB** — measure it, do not eyeball it:

```sh
awk '/^## Recent Updates/{s=1} s&&/^### /{f=1} f&&/^The rolling per-change log/{exit} f' CLAUDE.md | wc -c
```

The project-local `/roll-birko-changelog` skill performs the roll; mind the name, because the generic `/roll-changelog` resolves user-level first (§ Skills) and does not know this file. Granular code-review-remediation progress is tracked in `tasks/EPIC-014-code-review-remediation`, not here.

⚠ **The budget counts BYTES OF ENTRIES, and both halves of that were earned.** The rule it replaces said "past ~5–8 entries" — measured 2026-09-19, **7 entries, inside that limit, were 31 KB: 52% of this file**, because an entry had grown from a paragraph to a 36–59 line essay since the rule was written. A file *just* cut from 408 KB to 50 KB (`68b26b5b`, the rulebook split) was back to 59.6 KB four commits later, reporting itself compliant the whole way — and the monorepo migration, which got the blame, had changed it by **24 bytes**. Then the first byte budget written here measured the whole **section**, counted this very paragraph as log content, and tripped on itself the moment it was saved. The fix that followed still read to the end of the file, so it counted the ~1.5 KB of this text after the entries (10.7 KB reported, 9.2 KB of entries, 2026-12-06); the command now stops at the paragraph above. **A threshold counts the thing that grows — not the thing that is easy to count, and not itself.**
