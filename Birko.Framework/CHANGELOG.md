# Birko Framework — Changelog

Newest-first record of architectural and behavioral changes that preserve design context. New notes may land first in the short `Recent Updates` section of [CLAUDE.md](CLAUDE.md) and roll here once that section grows (via the project-local `/roll-birko-changelog` skill — the generic `/roll-changelog` resolves user-level first and does not know these files). The definitive change history is `git log`; this file is a summarized narrative for architecture-level decisions that would be hard to reconstruct from commit-level diffs.

---

## 2026-12-30 — Migrations: CreateTables joins the transaction, versions re-record, dead settings removed

[[TASK-178]]. `CreateTablesMigration` runs inside the runner's transaction; recording a SQL version twice replaces its row;
`SqlMigrationSettings.TransactionTimeout` and `ElasticSearchMigrationSettings.UseAliases` (never read) are removed; Raven
`DropIndex` refuses an index over another collection; initialization runs the store once under concurrency.

---

## 2026-12-30 — Workflow: guard failures named, NotStarted becomes Active, diagrams keep states apart

[[TASK-179]]. A throwing guard is a `WorkflowGuardException` and the instance is untouched; a transition makes a
`NotStarted` instance `Active`; a transition out of a final state is refused; `AddWorkflowEngine` replaces, not adds;
Mermaid labels generated state ids with the names.

---

## 2026-12-30 — Views: one paging answer, deep pages and unread intervals refused

[[TASK-180]]. Every view store refuses a negative limit or offset (`ViewPaging.Require`) and answers a limit of 0 with no
rows (MongoDB returned all); an Elasticsearch page past the result window is refused; `ToSqlInterval` refuses text it
cannot parse; a repeated sort property keeps its first direction; a view property written twice is refused.

---

## 2026-12-30 — Rules and validation: unsupported rules refused, context reaches rules

[[TASK-181]]. A custom `IRule` is refused by both engines; fields resolve past a hidden base property; `true` no longer
matches an enum member; `CustomRule<T>` refuses another type; `ValidateWithContext` and a context `Must` reach `Items`.

---

## 2026-12-30 — Settings: honoured, or refused by name

[[TASK-183]]. A SQL connector for one settings id with other values (password, timeout) is refused; command timeouts,
`UseBinaryImport` and default ports are honoured; a SQLite settings without a Name is refused; string defaults are empty.

---

## 2026-12-30 — Tagging: timestamps stamped, inputs refused by name, one registration

[[TASK-186]]. `TagServiceBase` stamps tag `CreatedAt` / `UpdatedAt` (and `PrevUpdatedAt` on update); null inputs and a
search limit below 1 are refused; an entity's duplicate links read their tag once; `AddTagService` uses `TryAddScoped`.

---

## 2026-12-30 — Repositories destroy their store once

[[TASK-193]]. Twenty backend repositories (MongoDB, InfluxDB, RavenDB, Cosmos DB, the SQL providers) destroyed their store a
second time after the base had; their overrides are gone. `RepositoryLocator.Destroy` with null settings now finds what it
created.

---

## 2026-12-30 — Schema: index and column mis-declarations refused by name

[[TASK-192]]. One index named by both `[IndexedField]` and `[CompositeIndex]`, or two properties on one column, fail table
load naming them. A text, geo or hashed index field is refused (SQL; geo and hashed on Elasticsearch), never built plain.

---

## 2026-12-30 — Serialization: XML settings copied safely, Protobuf takes a type model

[[TASK-191]]. Caller `XmlWriterSettings` can no longer bring back a BOM or close your stream. `ProtobufBinarySerializer(model)`
serializes with your `TypeModel`, leaving protobuf-net's shared default alone. YAML's lenient reader is now documented.

---

## 2026-12-30 — Specifications and paging: composites compose, page size capped at 1000

[[TASK-188]]. `And` / `Or` / `Not` return `Specification<T>`; null operands and null `ToExpression()` refused. The paging
wrappers cap the page size (`maxPageSize`, default 1000, the user's decision); `PagedResult` copies its items.

---

## 2026-12-30 — Decorators: stored PrevUpdatedAt, AuditPrincipalScope, TimestampImportScope

[[TASK-187]] (the user's decisions). `PrevUpdatedAt` is the stored `UpdatedAt`, read before the write. `AuditPrincipalScope`
keeps a caller's `CreatedBy` / `UpdatedBy` (a job's system principal); `TimestampImportScope` keeps an import's times on
create. Outside them nothing changes; `AuditSuppression` still stamps creates.

---

## 2026-12-30 — Filter translation: ModelsByGuid refuses null, no side effects at normalization

[[TASK-189]] (13 low findings). `ModelsByGuid(null)` throws (it meant every row). The normalizer no longer evaluates a
discarded ternary branch; cancellation propagates there and from Elasticsearch's `ParseFilterQuery`. Raw ORDER BY keys in
the public `CreateSelectCommand`: [[TASK-1168]].

---

## 2026-12-30 — Bulk filter operations: null updates refused, setter-less properties refused, SQL methods virtual

[[TASK-190]] (13 low findings). A null `PropertyUpdate` throws `ArgumentNullException` at every entry; `Set` / `Increment` /
`Compute` refuse a property with no setter (SQL used to write it, portable stores threw). The SQL bulk stores' `Aggregate`
and collection methods are virtual.

---

## 2026-12-29 — Store contract: locator eviction, layer lookup, one delegate name

[[TASK-182]] (19 low findings). `StoreLocator` refuses settings with an empty id and gains `Evict` / `Clear` (never Destroy);
`GetUnwrappedStore<T, TStore>` finds a decorator mid-chain, as `IsStoreOfType` does. Async members' `processDelegate` is now
`storeDelegate`, as everywhere else (named-argument callers: rename).

---

## 2026-12-29 — Event sourcing: restore a version, undo a cause

[[TASK-1163]]–[[TASK-1166]] (FEATURE-025 D13). `RestoreAsync(id, version)`; `UndoCauseAsync(cause)` reverts its updates,
creates and deletes under its own cause; what changed since is a conflict, left alone. Cause runs have ids.

---

## 2026-12-29 — Event sourcing: change history documented; EPIC-024 built

[[TASK-1089]] (FEATURE-025 D5). The README and docs/event-sourcing.md describe the modes, snapshots, the cause and the CQRS
step, ignore / mask and their limit, with an example of a consumer rule turning a diff into notices ("name changed").

---

## 2026-12-29 — Event bus: diff events reach subscribers as stored, with typed readers

[[TASK-1088]] (EPIC-024, FEATURE-025 D14, the user's decision). `DomainEventPublished.GetMetadata()` (payload, operation,
cause), `ReadDiff()` and `ReadEntity<T>()`; the message is unchanged, and full-mode subscribers see nothing new.

---

## 2026-12-29 — Birko.CQRS.EventSourcing: commands name their events

[[TASK-1087]] (EPIC-024, FEATURE-025 D8, D9), a new bridge project (the user's choice). `services.AddCommandCauses()` runs each
command inside a cause named after it, recording only its `[RecordInCause]` properties; queries pass through.

---

## 2026-12-29 — Event sourcing: a named cause around a block of writes

[[TASK-1086]] (EPIC-024, FEATURE-025 D8, D11). `using (EventCauseScope.Begin("RPO import", parameters, context))`: every event
written inside is named after the cause and carries it, with the operation in metadata; across awaits, innermost wins;
outside a scope events are unchanged.

---

## 2026-12-29 — Event sourcing: rebuild from diffs, with a snapshot every N updates

[[TASK-1085]] (EPIC-024, FEATURE-025 D2). `RebuildAsync(id, toVersion)` rebuilds full, change-mode and mixed streams from the
latest full state; in change mode every `SnapshotEvery`-th version (100) is a full snapshot. `Replay` is unchanged.

---

## 2026-12-29 — Event sourcing: change mode in the store wrappers

[[TASK-1084]] (EPIC-024, FEATURE-025 D1, D3, D10). `EventSourcingOptions { Updates = UpdatePayload.Diff }`: every update path
(single, collection, filter + Action / PropertyUpdate, sync and async) reads or copies the old state and appends a diff; no
change, no event and no version move. The default stays full, byte for byte.

---

## 2026-12-29 — Event sourcing: fields left out of events or masked

[[TASK-1083]] (EPIC-024, FEATURE-025 D9). `[EventIgnore]` / `[EventMask]`, or `EventSourcingOptions { Ignore, Mask }` where
the store is wrapped: an ignored field never reaches an event, a masked one only as changed. Full payloads are written from
a redacted copy; a rebuild leaves those fields at their default.

---

## 2026-12-29 — Event sourcing: one event metadata shape

[[TASK-1082]] (EPIC-024, FEATURE-025 D7, D11). `EventMetadata.Write` / `Read`: payload (full, diff, snapshot), operation and
an optional cause, as fixed JSON; an event with no metadata reads as a full entity whose operation is its type; foreign
metadata is refused by name. Wrappers write it from TASK-1084 / TASK-1086.

---

## 2026-12-29 — Event sourcing: a deep, identity-matched entity diff

[[TASK-1081]], the first of EPIC-024 (FEATURE-025 D6, D4). `EntityDiffer.Compute(before, after)` / `Apply(state, diff)`:
nested fields by path, list items by `Guid` or `[DiffKey]` (added, removed, changed, reordered), plain lists as sets,
`[DiffOrdered]` and unkeyed lists whole; bookkeeping fields never count. Not wired into the wrappers yet (TASK-1084).

---

## 2026-12-29 — A desktop toast can carry an action (Undo), as the web's b-toast

[[TASK-1152]] (FEATURE-015 D20, for Latent). `IDialogService.Notify(message, NotifyAction)`: the button runs once and closes
the toast; 10 s, paused on hover or keyboard focus. A default interface member: older implementations compile, and refuse
the call by name.

---

## 2026-12-29 — BRating: the desktop star rating, the web's b-rating

[[TASK-1151]] (FEATURE-015 D19, for Latent). `Value` 1–`Maximum` (up to 10) or 0, `IsReadOnly`, any `Icon`, Birko tokens and
the focus ring; the keys of a radio group (wrapping), click and hover; `ValueChanged` on user picks only. PARITY built.

---

## 2026-12-29 — Birko.Security.Desktop: the OS per-user secret store for desktop apps

[[TASK-1156]], asked by Latent (the user's decisions). `DesktopSecretProvider.ForCurrentUser(app)` is an `ISecretProvider`
over Windows Credential Manager (advapi32, no package); keys ignore case, values up to 2560 bytes. Linux and macOS refuse by
name until [[TASK-1161]] / [[TASK-1162]]; never a plaintext fallback. Recipe for FieldCipher's master secret in docs.

---

## 2026-12-29 — A locking read and named locks on the SQL stores

[[TASK-1157]], asked by FinStat (the user's decisions: both, SQL only). `ReadLockedAsync(filter, orderBy, limit,
Wait | SkipLocked)` locks the rows it returns until the transaction ends; `AcquireTransactionLockAsync` /
`AcquireSessionLockAsync` (+ `TryAcquire…`) lock a name. PostgreSQL, MySQL (session only), SQL Server; SQLite refuses.

---

## 2026-12-29 — Several statements on one connection and transaction: RunInTransactionAsync

[[TASK-1154]], asked by FinStat. `AbstractConnector.RunInTransactionAsync(ctx => …)` gives a body one connection and
transaction (a temporary table lives across its statements): it joins an open `SqlUnitOfWork`, else commits on return
and rolls back on a throw; same-settings stores join it.

---

## 2026-12-29 — A SQL store creates an async stream of entities in chunks

[[TASK-1153]], asked by FinStat. `AsyncDataBaseBulkStore.CreateAsync(IAsyncEnumerable<T>)` streams through
`AbstractConnector.BulkInsertAsync(Type, IAsyncEnumerable<object>)`: chunks of 5000 through each provider's native bulk
insert (COPY, multi-row INSERT, SqlBulkCopy), one transaction, never retried; nothing is held whole.

---

## 2026-12-29 — A server view averages a decimal exactly; an integral average sums as C# does

[[TASK-898]] (the user's decision). On PostgreSQL, MySQL and SQL Server a view's decimal AVG is one `"sum|count"` column the
view reader divides in C# decimal; it was refused. An integral AVG (views and store aggregates) is the exact `long`
sum over the count, not `AVG` over doubles. A connector-less migration view refuses decimal aggregates.

---

## 2026-12-24 — OAuth codes are narrowed to the user's scopes; device codes are single use — breaking

[[TASK-1148]], [[TASK-1149]], from DraCode. A device code is decided once and exchanged once (`Redeemed`), through
`IDeviceCodeStore.TryUpdateIfStatusAsync`. Device `ApproveAsync` and `HandleAuthorizeAsync` / `HandleConsentAsync` take
the user's scopes and narrow the code to them; `ResolveUserScopes` supplies them, and while unset both routes refuse.

---

## 2026-12-23 — An agent's command sandbox reaches every run tool, and a tool's own is never erased

[[TASK-1124]], [[TASK-1125]], from the spec regen. A `run_command` tool added with `AddTool` after `CommandSandbox` was set
ran unconfined, and a rebuild overwrote a tool's own sandbox with the agent's (null by default). A tool now runs under
`EffectiveSandbox`: the agent's while set, else its own. DraCode was not exposed and needs no change.

---

## 2026-12-23 — Danger and warning badges have a full-hue edge; the desktop badge gains those variants

[[TASK-1118]] (the user's decision after a preview: a border, no glyph). `--b-badge-{danger,warning}-border` =
`var(--b-color-danger / -warning)` in tokens.json, so each theme gets its own hue. Web: an inset ring on the badges, the
sync chips and `b-stat`'s negative chip. Desktop: `BBadgeDanger` / `BBadgeWarning` on `BBadge`, same size.

---

## 2026-12-22 — BIRKO_WEB_SRC names the Web checkout; BIRKO_SRC stays the Framework one

[[TASK-468]] (the user's call: every repo now). A frontend `build.js` reads `BIRKO_WEB_SRC`, else the `Web` bucket beside
`BIRKO_SRC`, else walks up; a Framework path is never taken as Web, so one exported `BIRKO_SRC=…/Framework` serves both
builds. Six identical resolver copies (Playground, DraCode, gameshow-app, Presenter, Symbio, WorkoutTracker).

---

## 2026-12-22 — BLevelMeter: a segmented level meter with adjustable zones

[[TASK-672]] (the user's decision, FEATURE-015 D18: of BardStudio's DJ controls only the meter moves in). `Level` /
`PeakLevel` 0–1, `SegmentCount`, `Orientation`; `Zones` of `LevelZone { Start, Brush }`, any number (default green /
yellow / red from the theme). Read as a read-only level. The web has it too: `b-level-meter` ([[TASK-1114]]).

---

## 2026-12-22 — Every focusable Birko.Xaml control shows the keyboard focus ring

[[TASK-103]] (the user's decision, FEATURE-015 D17). The web's ring (`BFocusRing`, now generated to AXAML) drawn 2px
outside the control via `FocusAdorner`: keyboard focus only, nothing moves, readable on a filled button. The ribbon uses it
too (its border swap removed); its own focus moves follow the last input. The web gets the gap in [[TASK-1113]].

---

## 2026-12-22 — Birko.Xaml is on Avalonia 12 and .NET 10 — breaking

[[TASK-092]]. `Birko.Xaml.Core` / `.Avalonia` / `.Shell` target `net10.0`; Avalonia 12.2.2 (DataGrid 12.1.2), LiveCharts
2.2.0, the tests on xunit v3. A consumer must move to Avalonia 12 itself (TASK-096: Gallery, BardStudio, Latent; not
Symbio). 66 of 68 screenshot baselines matched; two Fluent 12 template changes re-baselined. Kanban drag-drop uses `DataTransfer`.

---

## 2026-12-20 — The Avalonia screenshot tests compare against committed baselines

[[TASK-095]], before the Avalonia 12 bump. All 37 captures go through `ScreenshotBaseline.Check`: 68 baselines
(Avalonia 11.3.23), a channel tolerance of 24 and at most 0.1% of pixels; a miss writes `.actual` and `.diff` PNGs.
`BIRKO_REBASELINE=1` re-baselines. Windows only (skipped, and refused, off Windows); the chart and palette frames now settle.

---

## 2026-12-19 — A tool call with broken JSON arguments is answered, not run or fatal

[[TASK-1107]], from DraCode. Every provider builds calls through `ContentBlock.ToolUse`: arguments that are not a JSON
object mark the call (`InputError`, `RawInput`) instead of failing the reply or running the tool empty or with `_raw`.
The agent answers it with an error asking for the call again and runs the reply's other calls; hooks see `InputError`.

---

## 2026-12-19 — A path check asks the disk whether two spellings are the same folder

[[TASK-1106]] (the user's decision, on measurement). `PathHelper.IsUnderDirectory` / `IsPathSafe` ignored case
everywhere, so on Linux a sibling `/home/u/WS` passed as inside `/home/u/ws` (every AI file tool, `PathValidator`). Now
a case-only difference counts when `IsSameEntry` finds one entry on disk: right on NTFS, case-sensitive folders, ext4.

---

## 2026-12-19 — An agent's conversation can have a size budget; a too-long request has its own failure kind

[[TASK-1105]], from DraCode (the user's decisions). `AgentOptions.MaxConversationCharacters` (default 0, off, as Symbio
and DraCode asked): each call sends a `ConversationWindow` copy, the first message, a note carrying left-out user text,
a tail from an assistant turn. `LlmFailureKind.ContextWindowExceeded` (12): codes, then documented phrases; never retried.

---

## 2026-12-19 — Agents can delete and move files and run a shell line; edit_file misses stay short

[[TASK-1101]]..[[TASK-1104]], TASK-1100's follow-ups (the user's decisions). `delete_file` / `move_file` (files and
directories; never a root or `.git`) join the default set; `run_command`'s `command_line` runs through the shell. An
`edit_file` miss shows the closest lines; an LF/CRLF-only difference is applied. `FileModificationValidator.Slack` (2 s).

---

## 2026-12-18 — An agent is offered only the tools someone can answer; tool results are capped

[[TASK-1100]], for DraCode (the user's decisions). `ask_user` / `display_text` are offered per call only when a person can
answer (`Agent.OfferedTools`). Results cap at `MaxToolResultCharacters` (30,000) with a note; `read_file` pages;
`list_files` / `search_code` skip `IgnoredDirectories`. `write_file`: missing `content` and an existing file are errors.

---

## 2026-12-18 — A conditional update can be enforced at a unit of work's commit, by opting in

[[TASK-1096]] (the user's decisions). `DeferredDecision.Allow()`: inside a Cosmos DB batch (ETag) or a RavenDB session
`UpdateIfAsync` decides now and is enforced at commit; RavenDB's cluster-wide unit of work catches only cluster-wide
writers. Without it, it refuses as before; claims never opt in. The workflow save opts in.

---

## 2026-12-18 — Claude's non-streamed reply drops a tool call the token limit cut off

[[TASK-1098]], from DraCode (FIELD-1093). Streamed or not, a reply cut off by `max_tokens` or
`model_context_window_exceeded` returns no `tool_use` block (the docs call it incomplete; its input may still parse), and
a short note if nothing else is left. DraCode's `Kobold.WithoutCutToolCalls` is now redundant (it stays harmless).

---

## 2026-12-18 — The JSON and XML stores hand out copies, survive a failed write, and are safe to share

[[TASK-1097]] (the user's decisions). Reads hand out copies and writes keep copies, as the in-memory store does: changing a
read result changes nothing without `Update`. A failed write re-reads the files (a doubtful read-back keeps the cache).
Every call on a store takes turns, so the filtered update and `Increment` land under concurrency. Symbio's Affiliate.Import unaffected.

---

## 2026-12-18 — A stale workflow save is refused: instances carry a version — breaking

[[TASK-1093]] (the user's decisions). `SaveAsync` writes only over the version the instance was loaded with and bumps it;
otherwise `WorkflowConcurrencyException`, nothing written (answer 409, or reload and fire again). A `Restore` without its
version cannot overwrite a stored row; an existing SQL table needs `EnsureColumns` for `Version`. No consumer affected.

---

## 2026-12-17 — A [JsonField] property is a JSON column on every SQL provider

[[TASK-1094]], asked by the FinStat session (the user's decisions). `JSONB` (PostgreSQL, bound as jsonb), `JSON` (MySQL),
`TEXT` (SQLite), `NVARCHAR(MAX)` + `CHECK (ISJSON(col) = 1)` (SQL Server). A string is stored as text, any other type
serialized (camelCase). It holds an object or array only; not a key, unique or indexed; filters cannot compare it.

---

## 2026-12-16 — Workflows run to completion: actions Raise the next trigger — breaking

[[TASK-172]], the medium `workflow-state-machine` findings (the user's decisions). `IWorkflowEngine.Raise` queues a
trigger that runs after the current transition, results in `TransitionResult.FollowUps`; `FireAsync` from inside a
transition is refused. Fires on one instance take turns (optional `LockWaitTimeout`); the first
passing guard fires; a cancel is undone; a throwing subscriber is recorded; duplicate states fail `Build`.

---

## 2026-12-15 — Settings identities include what changes the target; base-typed copies keep provider fields

[[TASK-164]], the medium `settings-configuration-chain` findings. `GetId` now includes the Elastic index mapping, the
Cosmos partition key path, the Mongo auth database, replica set and TLS, and the Redis key prefix and raw connection string
(hashed), so two such configurations get two cached stores. Redis, Timescale, Influx and Elastic copy their own fields
through `LoadFrom(Settings)`; the SQL connectors keep a `SqlSettings`'s timeouts; `LoadFrom` stays a copy (the user's decision).

---

## 2026-12-15 — The six serializers answer null, empty, encoding and async alike

[[TASK-167]], the medium `serialization` findings (the user's decisions). A null graph is written in its format's null
form (Protobuf refuses); text is UTF-8 without a BOM, read strictly; Newtonsoft and
YAML refuse an empty payload (a 0-byte JSON store file fails to load with them, as with the default System.Text.Json);
Newtonsoft writes nulls; async members throw only a null argument at the call. MessagePack defaults to `UntrustedData`
(nesting capped at 500) except for custom-key collections; new `ISerializer.StringContentType` (`…+base64`) is the
message-queue header.

---

## 2026-12-14 — Tags are ITenant with unique indexes; ITenant moved to Birko.Data.Core

[[TASK-166]], the medium `entity-tagging` findings (the user's decisions). `Tag` / `EntityTag` implement `ITenant`
(new `TenantName` column: an existing table needs it added), and `TagIndexes` declares the unique (TenantGuid, Name) and
link indexes the consumer creates. `ITenant` lives in Data.Core now, same namespace. A rename to a taken name is
`DuplicateTagNameException`; a blank name or entity type is refused; set adds before it removes.

## 2026-12-14 — A missing required tenant is a 400; tenant bulk create stamps before the inner store

[[TASK-185]], the low `tenant-isolation` findings. `TenantMiddleware` with `RequireTenant` answers 400, not 401 (the
user's decision; no consumer sets it). Bulk create stamps every item before the inner store sees the batch, so a Strict
refusal comes first; a null create is `ArgumentNullException`. `TenantSyncQueue.CurrentTenantGuid` is `Guid?` (null, not
`Guid.Empty`, with no tenant).

## 2026-12-12 — GitService commits as a configured identity, also where git has none

[[TASK-1091]], for DraCode's TASK-270 (the user's decisions). `GitServiceOptions.CommitterName` / `CommitterEmail`, else
`AuthorName` / `AuthorEmail`: every commit and `--no-ff` merge runs with `-c user.name / user.email`, always when set, so
a server user with no git config no longer fails with "Committer identity unknown". Neither set: git decides, as before.

## 2026-12-12 — A sandboxed command no longer dies when the thread that started it ends

[[TASK-1080]], found in CI. `bwrap --die-with-parent` kills the command when the *thread* that started it exits, and
`ProcessRunner` started processes on the caller's thread, so a sandboxed command could exit 137 at once (50 of 50 when
that thread ended mid-run). Every child is now started from one long-lived thread, so the sandbox still dies with its
host process and never with a thread.

## 2026-12-08 — What a task has spent, and a task budget the host reads

[[TASK-1078]], for DraCode's TASK-027. `IUsageRepository.GetTaskSpendAsync(projectId, taskId)` (a database aggregate in
`StoreUsageRepository`) and `CostTrackingService.GetTaskSpendAsync` give one task's spend. `Budget.TaskBudgetUsd` is
information for the host: `CheckBudgetAsync` does not enforce it.

## 2026-12-08 — A command an agent runs can get a clean environment and a bubblewrap sandbox

[[TASK-1076]], for DraCode's TASK-245. `ProcessRunRequest.InheritEnvironment = false` starts a child with only the
request's variables, so the host's secrets are not readable by it. `ICommandSandbox` prepares what `RunCommandTool`
runs; `Agent.CommandSandbox` sets it (on the agent, not `AgentOptions`: the user's decision). `BubblewrapSandbox` wraps a
command in `bwrap` on Linux (binds, no network, fresh `/tmp`); `IsAvailable()` says whether it can run.

## 2026-12-08 — The SQL stores get UpdateAll(Action), and every refusal names a door its caller has

[[TASK-330]], the user's decision (EPIC-014). `DataBaseBulkStore.UpdateAll(Action<T>)` and the async
`UpdateAllAsync(Action<T>, ct)` join the PropertyUpdate form, as on the portable bases. A code-block update's refusal
now names `UpdateAll(updateAction)` (it named the PropertyUpdate door); the default and validating wrappers, which have
no all-rows method, no longer name one.

## 2026-12-08 — LoadFrom's source is nullable, as it always behaved

[[TASK-326]], the user's decision (EPIC-014). `AbstractModel.LoadFrom(IGuidEntity? data)` (and `AbstractLogModel`'s and
`MongoDBLogModel`'s overloads) ignored null but declared it not allowed. No runtime change; an override still written
`LoadFrom(IGuidEntity data)` gets CS8765 until it adds `?` (DraCode 13, told; FisData.Stock.Core 2).

---

## 2026-12-07 — SqlUnitOfWork moved to Birko.Data.SQL.UnitOfWork — breaking

[[TASK-327]], the user's decision (EPIC-014). `SqlUnitOfWork` sat in the global namespace; it now lives beside its
siblings, so code naming it needs `using Birko.Data.SQL.UnitOfWork;` (Symbio: one alias line, told). Also
`SqlTransactionContext` refuses a null connection or transaction with `ArgumentNullException`.

---

## 2026-12-07 — A migration can no longer declare a column default, which nothing emitted — breaking

[[TASK-298]], the user's decision (EPIC-014). `WithField(..., defaultValue: x)` was accepted by all six schema builders
and silently dropped, and no model declares a default either. The `defaultValue` parameter and
`FieldDescriptor.DefaultValue` are removed, so setting one no longer compiles; set the value in a data step. No consumer
used it.

---

## 2026-12-07 — An escalation names the agent type the worker suggests

[[TASK-1073]], for DraCode's TASK-258 (asked by its session). `EscalationAlert.SuggestedAgentType` (`string?`): for a
`WrongAgentType` escalation, the agent type the worker suggests should take the task. It is stored with the plan's
`Escalations`, so it survives a reload; a plan written before it reads it as null.

---

## 2026-12-07 — An HTML-only mail's inline image is related to the HTML, so cid: resolves

[[TASK-587]], found at TASK-585. With HTML and no plain body, `SmtpEmailSender` put an inline `ContentId` image beside
the HTML in `multipart/mixed`, where `cid:` has no defined resolution (some clients show a broken image plus an
attachment). The HTML now goes out as the one view carrying the image: `multipart/related`. Without an inline image an
HTML-only mail is still one `text/html` part.

---

## 2026-12-06 — Grants list a resource's pending invitations and describe a link without redeeming it

[[TASK-1046]], for Presenter's TASK-062 (the user's decisions). `IInvitationService.ListPendingForResourceAsync` lists the
pending invitations on a resource or type-wide, in tenant scope, and checks no caller, like `ListGranteesAsync`.
`DescribeAsync(token)` returns the state (pending, expired, redeemed, revoked) and what is offered, never the email or
inviter. New index `IX_BirkoInvitations_Resource`; `Invitation.ResourceType` is now `[MaxLength(255)]` (SQL Server and
MySQL could not index it). Tested on all nine backends. Presenter to be told.

---

## 2026-12-05 — On Linux the file tools take an absolute path as absolute

[[TASK-1067]], for DraCode's TASK-008 (the user's decision). A leading `/` meant "relative to the workspace", so on Linux
every absolute path was re-rooted into it: an allowed external path was unreachable, and `/etc/passwd` read as a missing
workspace file instead of being refused. `WorkspacePath.Resolve`: absolute when it lands in the workspace or an allowed
path; relative when its first segment exists in the workspace (`/src/a.ts`); absolute when it exists at the root (then
refused); else relative (`/newdir/a.ts`). `list_files` and `search_code` now resolve paths the same way.

---

## 2026-12-04 — Store spans and metrics carry readable names

[[TASK-1064]], for DraCode's TASK-124 (the user's decision). A store wrapped through its interface named its span
`IAsyncBulkStore`1[[…, Version=1.0.0.0, …]].Read`. Spans are now `"{Entity}.{Operation}"` (`Order.Read`), and
`birko.store.type` is the inner store's runtime type, short (`AsyncInMemoryStore<Order>`), in spans and metrics alike.
Dashboards keyed on the old names need the new ones (Symbio told).

---

## 2026-12-04 — Birko.AI traces and measures every LLM call; providers implement *CoreAsync

[[TASK-1063]], for DraCode's TASK-124 (the user's decision). Every `LlmProviderBase` call is one `chat {model}` span
(source `Birko.AI`, retries included, a stream until it ends) with OpenTelemetry GenAI tags (provider, model, tokens,
`error.type`), plus duration, token and error metrics (meter `Birko.AI`); never prompt or response text.
`AddBirkoOpenTelemetry` collects them. The public send methods are now non-virtual: a provider overrides
`SendMessageCoreAsync` / `SendMessageStreamingCoreAsync` (no consumer derived from the base).

---

## 2026-12-04 — Birko.Telemetry needs no ASP.NET Core; the correlation-ID middleware moved — breaking

[[TASK-1062]], for DraCode's TASK-124 (the user's decision). `CorrelationIdMiddleware`, `BirkoTelemetryOptions`,
`AddBirkoTelemetry` and `UseBirkoCorrelationId` moved to the new Birko.Telemetry.AspNetCore, same namespace. Birko.Telemetry
(store metrics, tracing, wrappers) now has no dependency, so a plain library or a single-file CLI can import it. A host
calling either method imports the new projitems: Symbio (told).

---

## 2026-12-04 — The WebSocket proxy can forward named client query parameters

[[TASK-1061]], for DraCode's TASK-140 (the user's decision). `WebSocketProxyOptions.ForwardQueryParameters` (empty by
default) names client query parameters `MapWebSocketProxy` passes upstream: non-empty values, URL-encoded, after the
upstream URI's own query; absent or empty ones are left out. Under the QueryString transport the credential's own name is
refused at startup, so a client cannot send a second token.

---

## 2026-12-03 — RavenDB compares a string exactly, like every other backend

[[TASK-1054]], the user's decision. Measured on all eleven backends: only RavenDB ignored case, so `x.Code == "abc"` also
matched `ABC`, `!=` missed it and a list's `Contains` matched it. Every RavenDB query (`RavenFilterRewriter.Apply`) now
runs with exact matching, as C# and SQL (TASK-873) compare; a case-insensitive match is no longer expressible there.
`StringExactContract` runs on all eleven backends. Symbio can run on RavenDB (told).

---

## 2026-12-03 — An ordering of two nullable columns matches no null row on MongoDB and Cosmos DB

[[TASK-1053]], found by TASK-1025. In C#, `x.A > x.B` is false when either is null. MongoDB ranks null below every value,
so it matched the rows whose `B` is null (and `!(x.A > x.B)` missed them), for ints and chars alike; Cosmos DB's `>=` /
`<=` matched a row where both are null. `NullOrderingFold` (TASK-867) now guards each operand that can be null
(`x.A != null && x.B != null && x.A > x.B`) before the filter reaches MongoDB, Cosmos DB, Elasticsearch or RavenDB.

---

## 2026-12-03 — A filter comparing a char answers what C# answers on every backend

[[TASK-1025]], the user's decisions. C# compiles `x.Letter == 'h'` as an int comparison: SQL refused it, and Elasticsearch,
RavenDB and Cosmos DB matched nothing (`!= 'h'` every row), with no error. `CharComparison` (Birko.Data.Core) narrows an
equality back to the characters, and it matches the exact character everywhere: on SQL Server, MySQL and RavenDB a list
of chars' `Contains` no longer matches the other case. A char ordering (`<`, `>`) is refused by name on the seven backends
that store a char as text; MongoDB and the in-memory and file stores answer it. No model in any consumer has a char.

---

## 2026-12-02 — GitService can merge with uncommitted local changes, as an opt-in

[[TASK-1051]], for DraCode, whose project folder always holds changing tracked files. `GitServiceOptions.
MergeWithLocalChanges` (off by default) lets git judge them: unrelated changes stay, and a change the merge or the target's
checkout would overwrite is refused by git with nothing changed (`GitCommandException`). A failed merge is aborted only
when one is in progress.

---

## 2026-12-02 — Birko.VersionControl.Git reviews branches, and its merge tool takes an after-merge hook

[[TASK-1049]], for DraCode's Git tab. `GitService.ListBranchesAsync` gives each branch's ahead / behind and last commit;
`GetBranchFilesAsync` its changes against the merge base, per file with line counts and a capped patch (null for an
unknown branch). `GitMergeTool`'s optional `afterMerge` runs only after a successful merge; its note is appended to the
reply, and a throwing hook is reported there, not thrown.

---

## 2026-12-02 — [UtcField] moved to Birko.Data.Models; AI usage queries and UTC times for DraCode

[[TASK-1047]], the user's decisions. `[UtcField]` is now `Birko.Data.Models.UtcFieldAttribute`, backend-neutral, same name
and SQL meaning; the loader's mark is the internal `UtcInstantField`. Code naming the type writes `UtcFieldAttribute`.
`IUsageRepository` gains `GetSpendByProjectAsync`, `GetUsageByProviderAndProjectAsync` and `GetProjectRecordsAsync`
(defaults refuse). The AI resilience models' times read back as UTC; existing PostgreSQL / SQL Server tables need
`PlanRepair`'s type change.

---

## 2026-12-02 — HybridCache absorbs an L2 outage, not a refusal, and reports what it absorbs

[[TASK-206]], the user's decision. `FallbackToL1OnL2Failure` absorbed every L2 exception, so a Redis L2 refusing an
unprefixed clear looked like a successful clear (L1 cleared, L2 not). A `CacheRefusedException` (new in Birko.Caching;
Redis's `WholeDatabaseDeleteException` derives from it), `ArgumentException` or `NotSupportedException` now propagates.
An outage is still absorbed and reported to `HybridCacheOptions.OnL2Failure` (default a `Trace` warning).

---

## 2026-12-02 — MongoDB stores an unspecified DateTime as the clock reading given

[[TASK-1045]], the user's decisions. The driver took an `Unspecified` value as the machine's local time, so off UTC
10:00 was stored and read back as 09:00 (08:00 in summer); the other ten backends keep 10:00 (measured). Birko's MongoDB
setup now puts `BirkoDateTimeSerializer` on every `DateTime` member: `Unspecified` stored as given, `Local` converted,
`Utc` kept, all read back `Utc` as before. Anything written from `UtcNow`, or on a UTC machine, is unchanged. CI's
MongoDB job runs on `TZ=Europe/Bratislava`.

---

## 2026-12-02 — The outbox on any backend, in the business transaction where it can be; Birko.EventBus.Outbox.SQL replaced — breaking

[[TASK-1043]], the user's decisions. `services.AddOutbox(factory)` (new Birko.EventBus.Outbox.Stores) builds a
`FactoryOutboxStore` whose claims and marks are the store's compare-and-set. Measured by a rollback test: on SQL, MongoDB
and RavenDB the outbox entry rolls back with the business write in one unit of work. Cosmos DB, Elasticsearch and
InMemory cannot, so they need `allowNonTransactional: true`. JSON and XML are refused. The `__Outbox` table reads as it
is. Symbio (the only user) migrates in its own session; until then it does not build.

---

## 2026-12-02 — Grants on any backend that can claim atomically; Birko.Security.Grants.SQL replaced — breaking

[[TASK-1042]], the user's decisions. `FactoryResourceGrantStore` / `FactoryInvitationStore` (new
Birko.Security.Grants.Stores) run over `IStoreFactory`; `GrantStoreIndexes.EnsureAsync(factory)` makes the indexes.
Invitations are now claimed through the store's compare-and-set (`UpdateIfAsync`), so single use holds on SQL, MongoDB,
RavenDB, Cosmos DB, Elasticsearch and InMemory (measured, 8 of 8). JSON and XML are refused. Old SQL tables read as
they are. Presenter (the only user) migrated.

---

## 2026-12-02 — One sync knowledge store over the store factory replaces seven packages — breaking

[[TASK-1041]], the user's decisions (replace; async only). `AsyncSyncKnowledgeStore(IStoreFactory)` with one
`SyncKnowledgeItem` model (Birko.Data.Sync) keeps sync knowledge on every factory backend. **Removed:**
`Birko.Data.Sync.{Sql,ElasticSearch,MongoDb,RavenDB,Json,Xml,CosmosDB}` and their tests, sync stores included; no
consumer used them. An old SQL `SyncKnowledge` table reads as is; drop its `Id` column to write. Live on all eleven
backends. Found on the way: MongoDB shifts a wall-clock `DateTime` by the machine offset ([[TASK-1045]]).

---

## 2026-12-02 — One workflow instance store over the store factory replaces seven packages — breaking

[[TASK-1032]], the user's decision. `FactoryWorkflowInstanceStore<TData>(IStoreFactory)` (new Birko.Workflow.Stores)
persists workflow instances on every factory backend, SQLite included. **Removed:** `Birko.Workflow.{SQL,JSON,XML,
MongoDB,RavenDB,ElasticSearch,CosmosDB}` and their tests; no consumer called `IWorkflowInstanceStore`. A SQL
`__WorkflowInstances` table they wrote reads as is (tested); their document-store data is not read. TASK-446's contract
passes on all eleven backends, live.

---

## 2026-12-02 — Birko.Logging.File: a size-rolling file logger

[[TASK-1044]], asked for by DraCode for a daemon with no console. New project, zero Birko dependencies.
`builder.Logging.AddBirkoRollingFile(path, o => { o.MaxFileBytes = …; o.RetainedFiles = 3; })` writes one line per entry
(UTC timestamp, level, category, message, then any exception) and rolls the file by size, keeping `RetainedFiles`
generations. One writer per file per process, each line flushed. A file it cannot write drops the line and is reported
once (`OnWriteError`, else `Trace`); the host keeps running. Filtered by `Logging:LogLevel` (alias `BirkoRollingFile`).

---

## 2026-12-02 — An Elasticsearch view reads the index its store writes

[[TASK-1036]] (CR-M276). An on-the-fly or Auto `ElasticSearchViewStore` named its source index itself (the bare storage
name), while every store prefixes it with `Settings.Name`, so over a Birko store it read an index nobody wrote. Construct
it with the store's settings, `new ElasticSearchViewStore<TView>(client, definition, storeSettings)`: it names the index
through `Settings.IndexNameFor(type)`, the store's own producer. The two-argument constructor is `[Obsolete]`. Persistent
named views are unchanged. Symbio's `ViewStoreFactory` uses the old constructor (told).

---

## 2026-12-02 — The framework's domain models store their CreatedAt / UpdatedAt as UTC instants

[[TASK-1037]], from the FlowerFur deploy; the user's choices: both routes, all domains. The Users, Tagging, Customers,
Inventory, Pricing and Product models (33) derive from the plain `AbstractLogModel`, so TASK-1027 missed them. They carry
the new backend-neutral `[UtcTimestamps]` (Birko.Data.Core), which the SQL loader maps as `[UtcField]`, and so do the
Birko.Models bases (`AbstractTree`, `AbstractPercentage`, `ValueData`, so their SQL subclasses and consumers' models on
them) and `OAuthClientEntity`; a fluent `IsUtc()` marks any `DateTime` a mapping names. Other models are unchanged.
Existing tables read correctly and need `PlanRepair`'s type change: Symbio's 11 Users and Tagging tables (Users,
UserLogins, UserProfiles, UserSessions, UserTenants, UserRoles, Roles, RolePermissions, Tenants, Tags, EntityTags) and
DraCode's `oauth_clients`.

---

## 2026-12-01 — search_code and list_files judge every link they meet, not just their starting folder

[[TASK-1039]] (P1), found at TASK-1038's review. Both tools checked only the folder they were given, then read and listed
what the enumeration yielded, so a file link or a folder link pointing outside the workspace still leaked through them.
They now walk the tree through one producer, `SandboxedFiles` (Birko.AI): a link is judged by `IsPathSafe` and skipped
when refused, a folder link pointing inside is walked, and a link back to a folder on the way is a cycle and not walked.
Red first on Windows (junctions) and Linux (file and folder symlinks).

---

## 2026-12-01 — The AI file tools' sandbox check follows symlinks and junctions

[[TASK-1038]] (P1), from DraCode's report. `PathHelper.IsPathSafe` compared `GetFullPath` text, so a link inside the
workspace pointing outside it (`workspace/escape -> C:\Windows`) read as safe, and Birko.AI's read, write, edit, append,
list and search tools reached outside their sandbox. It now judges the path `ResolveLinks` gives: every link on the way
followed, a not-yet-existing file by its resolved parent, `..` applied as the OS does. Red first on Windows
(junctions) and Linux (symlinks).

---

## 2026-12-01 — The OAuth factory stores index what they look up, through a new store-factory capability

[[TASK-1023]], the user's choice of a factory capability. `IIndexingStoreFactory.EnsureIndexesAsync(type, indexes)`
(Birko.Data.Patterns) creates missing indexes on a type's table or collection, returning failures rather than throwing;
the SQL providers' and MongoDB's factories implement it. The OAuth stores ensure their eight lookup indexes on first use
and report a failure to `AddOAuthServerStores(factory, onIndexFailure)`; `OAuthServerStoreIndexes.EnsureAsync` throws.
OAuth.Server now imports Birko.Data.Patterns (its consumers already did). The code, device and consent strings are
`[MaxLength(200)]`, so SQL Server and MySQL can index them.

---

## 2026-12-01 — MongoDB, Cosmos DB and Elasticsearch name a [Table] type by its table name, as SQL does — breaking

[[TASK-1024]], the user's choice: on by default. A type carrying the BCL `[Table("name")]` is stored under that name on
MongoDB, Cosmos DB and Elasticsearch (`{prefix}_name`), not its class name, so a model has one name on every backend (the
OAuth stores: `oauth_clients`). One resolver, `Birko.Data.Models.StorageName.Of`, serves the stores, views and index
helpers; a schema gives `schema.name`; an explicit name (Mongo collection, Cosmos container, ES `IndexSettings`) wins. **Breaking:** data a
`[Table]` type wrote earlier under its class name reads as empty; no consumer has such data (checked). RavenDB unchanged.

---

## 2026-12-01 — The OAuth server can log out one session by its refresh token

[[TASK-678]], for DraCode's `/auth/logout`. `TokenEndpointHandler.RevokeRefreshTokenAsync(clientId, refreshToken)` ends
that one session, hashing the token itself, and leaves the user's other sessions alone (`RevokeFamilyAsync` signs out
every device). It claims and then deletes the record (the user's choice), so a stale copy refreshed later is a plain
invalid grant, not a replay that signs out everywhere. Returns whether a live session ended. Trusted host call.

---

## 2026-12-01 — A string owner is matched against the user's subject, so GitHub and API-key users own their data

[[TASK-1035]], from DraCode's report. `user.CanAccess(string owner)` compared `UserGuid?.ToString("D")`, which is null for
a subject that is not a Guid, so every GitHub sign-in (`github:4242`) and API key (`service:ci`) was answered 404 on its
own resources. It now matches the new `ICurrentUser.Subject` (the configured user-id claim, raw) or `UserGuid` in "D"
form, so owners stored raw (DraCode) and as "D" Guids (Symbio) both match. `Subject`'s default body is `UserGuid` only,
so another `ICurrentUser` compiles and guesses no claim. The Guid overload is unchanged; nothing in the framework or
Symbio used the string one.

---

## 2026-12-01 — WithAllTenants with a tenant in scope widens reads only, writes included

[[TASK-127]], the user's decisions (2026-10-15, filtered writes 2026-12-01). Inside `WithAllTenants` with a tenant also
set (from a request), reads span every tenant and no write leaves that tenant. `PreserveStoredTenant` skipped there, so
an owner could re-home a row into another tenant; it no longer does. The bulk wrappers' filtered `Update` / `Delete`
shared the read filter and reached every tenant; they now throw `AmbiguousTenantWriteException` there (the user chose
refusing over narrowing, so `Count(x)` and `Delete(x)` in one block cannot disagree). With no tenant set (background
jobs) nothing changes; no consumer use was found that changes. To write into a tenant, nest `WithTenant(target, …)`.

## 2026-12-01 — The live broadcaster takes the key from the event, and can adopt an unwatched key

[[TASK-1033]], asked for by DraCode (TASK-131 / TASK-184). `KeyedEventBroadcaster` takes an optional `keyOf` selector
(`keyOf: e => e.RunId`) for a new `Publish(event)`, which throws `InvalidOperationException` without one. A new
`Unwatched` hook (`Action<TKey, TEvent>?`) is called, outside the locks, when an event's key has no subscriber; if it
subscribes, that same event is delivered (sequence 1 with one publisher per key), so a registry can adopt a run at its
start event. Its exceptions
are swallowed, a same-key `Publish` from inside it does not call it again, and `Publish` still never waits, so two first
publishes may both call it: it must subscribe at most once (a `Lazy` inside `GetOrAdd`; the factory alone can run twice).
Swallowed failures are counted in `UnwatchedFailures`.

## 2026-11-29 — The touch-target token is 44px under the shipped reset

[[TASK-601]], from Reps. `--b-control-min-height-lg` was `2.75rem`, documented as 44px, but `reset.css` sets a 14px root,
so it computed 38.5px. It is `max(2.75rem, 44px)` in `Birko.DesignTokens/tokens.json` now (the user's choice: still rem,
44px as a floor); `-sm` and the default keep their values with true comments (24.5px / 33.25px). The AXAML emitter
resolves `max()` of lengths to its largest part, so `BControlMinHeightLg` stays 44 in the Avalonia themes instead of
being dropped. Ships as Birko.Web v0.5.12. `b-button` is not sized from these tokens; its floor is [[TASK-139]].

## 2026-11-29 — The log model's CreatedAt / UpdatedAt read back as UTC

[[TASK-1027]], from DraCode's report. `AbstractDatabaseLogModel.CreatedAt` / `UpdatedAt` / `PrevUpdatedAt` are stamped
from `DateTime.UtcNow` but were wall clocks, so they read back `Unspecified`, and DraCode's stats shifted them with
`ToUniversalTime()`. They are `[UtcField]` now: `Kind=Utc` on every provider. A plain `DateTime` stays a wall clock (the
user's decision). A table created before keeps its old column type until the consumer runs `PlanRepair`'s new type change
(PostgreSQL `TIMESTAMPTZ USING … AT TIME ZONE 'UTC'`, SQL Server `DATETIMEOFFSET`; MySQL and SQLite need none), and reads
correctly meanwhile (it threw on PostgreSQL and SQL Server, measured). On a non-UTC PostgreSQL run the change before
writing (the user's choice of a deployment rule over a guard; the guard is [[TASK-1028]]). Symbio (237 tables, its
production measured UTC) and DraCode (13) have their scripts; BardStudio (8, SQLite) needs none.

## 2026-11-28 — A write that is not an edit leaves UpdatedBy / UpdatedAt alone

[[TASK-677]], from Symbio TASK-814 (a redirect hit counter overwrote who last edited the redirect). The Audit and
Timestamp decorators, sync and async, now skip their stamp for: a filtered `PropertyUpdate` touching only
`[NotAuditedField]` properties; an update marked `PropertyUpdate<T>.NotAnEdit()`; and every update inside an
`AuditSuppression.Begin()` scope (creates are still stamped). The update still goes through tenant scoping and soft
delete. An update that also sets an ordinary column is stamped. Symbio TASK-814 can mark `HitCount` `[NotAuditedField]`.

## 2026-11-28 — `await store.ReadAsync()` reads everything

[[TASK-138]], the user's choice. It did not compile (CS0121): the read-all `ReadAsync(ct)` and the filtered
`ReadAsync(filter = null, orderBy, limit, offset, ct)` both took no arguments. The filtered overload's `filter` has no
default now, on the 15 async bulk declarations (interfaces, store and repository bases, SQL, the decorators). Breaking
only for a call that skipped `filter` by name (`ReadAsync(orderBy: …)`): 2 in the framework's tests, none in a
consumer; pass `filter: null`. The 133 `ReadAsync(CancellationToken.None)` workarounds in the tests are `ReadAsync()`.

## 2026-11-28 — TimeOnly columns are 8 characters, and a CharField refuses a null length

[[TASK-268]]. A `TimeOnly` column (fixed `HH:mm:ss` text) is declared `VARCHAR(8)` / SQL Server `NVARCHAR(8)` instead of
unbounded text (SQLite keeps `TEXT`), so it can be indexed and orders as time, live on all four providers; providers
read the length from the new `AbstractField.TextLength`. A table created before keeps its column: the drift check
reports it as a type mismatch with no generated ALTER, so Symbio's two `DeviceAutomations` TimeOnly columns need one
`ALTER COLUMN … TYPE VARCHAR(8)` each (the user's decision; Symbio told). `new CharField(…, lenght: null)` rendered
`VARCHAR()`; it is refused at construction now.

## 2026-11-28 — SQL stores map TimeSpan and char?

[[TASK-150]], the user's decisions. A `TimeSpan` / `TimeSpan?` property is a BIGINT column of ticks on every provider
(`TimeSpanField`): exact for every value, ordered and compared as the `TimeSpan`, and filter values and `PropertyUpdate`
sets bind as ticks. A `char?` is a nullable one-character column. Both failed table load before; Symbio kept a ticks
shadow property beside a `[NotMapped]` `TimeSpan?`, which can now go. `DateTimeOffset` stays unmapped (no consumer
persists one; opt out with `[NotMapped]`). A filter comparing a char column with a char is still refused: [[TASK-1025]].

## 2026-11-28 — A NOT around a constant comparison is kept by the SQL parser

[[TASK-1014]], found at TASK-1008's spec pass. `DataBase.ParseConditionExpression` given an expression that is not a
lambda (so the normalizer does not fold it) parsed `!(1 == 1)`, which matches no row, as "no condition": every row, and
a whole-table write to the guard. The constant comparison's `true` now goes through `AlwaysTrue(parent)`, as TASK-1012
did for the other constant branches. The stores always pass a lambda and were not affected.

## 2026-11-28 — `Update(Table, values)` sets only the columns it is given

[[TASK-217]]. The connector overload `Update(Tables.Table, values, conditions)` and its async twin built the SET list from
every column of the table while binding only the caller's values, so a partial update threw on an unbound placeholder
(measured: SQLite; PostgreSQL `42703`). Both now build the SET list and its parameters from `values` alone, each key (a
property or column name) resolved against the table's metadata; an unknown key, or two keys for one column, is refused
by name before anything runs. No caller in the framework or the consumers used it.

## 2026-11-28 — A SQL list Contains with OrdinalIgnoreCase matches what C# matches

[[TASK-1017]], found at TASK-1008's spec pass. `list.Contains(x.Col, StringComparer.OrdinalIgnoreCase)` dropped the
comparer and matched exactly, so reads, counts, filtered updates and deletes touched too few rows with no exception
(measured on SQLite, PostgreSQL, MySQL and SQL Server). It now renders one exact case-insensitive match per value (the
form `string.Equals(…, OrdinalIgnoreCase)` uses); `StringComparer.Ordinal` stays the exact `IN`, and a culture or custom
comparer is refused by name. A list past the parameter limit is split with duplicates dropped ignoring case.

## 2026-11-28 — A SQLite read off WAL no longer answers empty for a table with rows

[[TASK-942]], from DraCode's report. On the rollback journal (`JournalMode = "DELETE"` or null, or where WAL does not
engage), a pooled handle with a stale schema image reported "no such table" for a table with rows while another
connection held the lock, and reads and counts answered empty / 0 (measured, sync and async). Outside a transaction
they now run once more on an unpooled connection (`CreateSchemaFreshConnection`, SQLite only) and answer empty only
when the table is missing there too. WAL, the default, was never affected.

## 2026-11-28 — OAuth server stores over any store factory, with a one-winner update on every backend

[[TASK-1013]], asked for by DraCode. `services.AddOAuthServerStores(factory)` builds the five OAuth stores over any
`IStoreFactory` backend; the SQLite OAuth package is deleted (DraCode switched; its databases are read as is). Code redemption and refresh-token
rotation claim through a new store capability, `IAsyncConditionalUpdateStore<T>.UpdateIfAsync` (SQL, MongoDB, RavenDB,
Cosmos DB, Elasticsearch, InMemory; JSON and XML are refused): of 16 concurrent claims exactly one wins, live on all nine
backends (read-check-write let up to 14 of 16 win). Elasticsearch refreshes after each OAuth write
(`IAsyncRefreshableStore`), so a code is found the moment it is issued. Clients answer a lookup by name.

## 2026-11-27 — The two whole-table reductions are pinned to one corpus, which found two bugs

[[TASK-1002]], with [[TASK-1011]] and [[TASK-1012]] it found. One corpus of 40 labelled filters is asked of both scope
reductions (`PredicateScope` for portable stores, the parsed condition tree for SQL). **TASK-1011 (P1):** C# 14 binds an
array's `Contains` to `MemoryExtensions`, where a null array is an empty span, so `!none.Contains(x.A)` is every row; the
portable guard assumed null throws, and InMemory's `Delete` removed 6 of 6 rows with no exception. It now refuses.
**TASK-1012:** the SQL parser dropped a NOT around an always-true group, so `!(x.A > 3 || true)` read every row (SQLite 6
of 6, C# 0); writes were refused. The NOT is kept now.

## 2026-11-27 — The SQLite store factory refuses an in-memory database

[[TASK-1006]], the user's decision. `:memory:` became the path `<working directory>/:memory:`, and the first operation
failed with "unable to open database file" (measured on Windows). An in-memory SQLite database lives as long as one
connection, and the connector opens one per operation, so `FromConnectionString` now refuses it at once, naming the
InMemory backend and a file path instead. The SQLite README and CLAUDE.md had advertised it.

---

## 2026-11-27 — RavenDB start-up retries only the race, and the async store waits without a thread

[[TASK-1004]], [[TASK-1005]], found at the 2026-11-27 spec regen. TASK-996's database-create retry caught every exception,
so a create that could never succeed took 30 s to fail. It now retries only the two refusals a racing create gets
(measured: `DatabaseDisabledException` and `ConcurrencyException`), and a refused name fails in 30 ms (was 31 s). The
async store ran the sync walk, which slept on the caller's thread: its first call returned after 31 s. It now awaits an
async walk and returns at once. The caller's token still does not stop init, by design (TASK-324).

---

## 2026-11-27 — An unconfigured store's aggregate refuses, like its other reads

[[TASK-1003]], found at the 2026-11-27 spec regen. TASK-812 made every read of a store with no settings refuse, but
`Aggregate` / `AggregateAsync` on InfluxDB and MongoDB, and the async JSON and XML stores, still answered an empty list
(measured). They now pass the same gate and throw `InvalidOperationException`. The shared `UnconfiguredContract` calls
an aggregate too, so every backend that runs it is checked.

---

## 2026-11-27 — SQL bulk updates and deletes bind like every other write

[[TASK-1007]], found at the 2026-11-27 spec regen. MySQL, PostgreSQL and SQLite's native `BulkUpdate` / `BulkDelete`
assigned `.Value` to placeholders, skipping `ConvertParameterValue`, as SQL Server's did before TASK-854. On PostgreSQL a
bulk delete with an enum in its key threw (measured); MySQL and SQLite gave no wrong result. All three now bind through
`AddParameter`; PostgreSQL stopped preparing those statements, because a parameter replaced after `Prepare()` matched no
row (measured). A shared `BulkBindingContract` runs on all four providers.

---

## 2026-11-27 — One store factory per SQL provider

[[TASK-1001]], the user's decision. Each SQL provider had two factories: the TASK-988 `{Provider}SqlStoreFactory` (an
`ISqlStoreFactory`) and an older `{Provider}StoreFactory` with its own options class and `Add*Stores` DI extension,
outside the factory pattern. No consumer used the older ones (measured); they are deleted. Gone with them: SQLite's
`BaseDirectory` option (combine the path yourself), the sync `GetStore<T>()` (construct `SQLiteStore<T>`) and the DI
extensions (register the factory yourself). Folder creation is kept: `SqLiteSqlStoreFactory` does it.

---

## 2026-11-27 — A batch of events cut short by a crash is never read

[[TASK-1000]], the user's ask after TASK-995. The default event store (Elasticsearch, standalone MongoDB, InMemory) writes
a batch one event at a time, so a process that died partway left the batch's first events readable (measured on all
three). Each record of a batch of two or more now carries its batch id and size; reads show a batch only when it is
whole, and the next append clears an incomplete one older than `AbandonedBatchLease` (30 s), behind an abort marker
that excludes the writer's own last event. A single event is still one write; a 5-event batch on Elasticsearch costs
about 16 ms more (one refresh, one check).

---

## 2026-11-27 — One event store for every backend, from the store factory

[[TASK-995]], asked for by DraCode. `factory.GetEventStore(o => o.AddSql().AddMongoDB())` returns an `IAsyncEventStore`
for the configured backend. It follows the store pattern: `AbstractAsyncEventStore` (the contract over `*Core` seams),
the default `AsyncStoreEventStore` over any store, and native versions in `Birko.Data.EventSourcing.{SQL, MongoDB,
RavenDB, CosmosDB, ElasticSearch}`. A record id derived from (aggregate, version) makes every backend refuse a second
writer (measured); SQL, RavenDB, MongoDB (replica set) and Cosmos DB (container partitioned by aggregate) write a batch
atomically. JSON and XML are refused. One shared contract suite, live on every backend. Found: [[TASK-998]].

---

## 2026-11-27 — RavenDB and Elasticsearch stores starting together on a new database all start

[[TASK-996]], [[TASK-997]], found at TASK-995. Two app instances starting at once on a fresh RavenDB database or
Elasticsearch index failed: the second create threw, and a store that found the other's half-created database or index
failed its first query. Init now retries a refused database create and waits until the database or index answers (30 s).

---

## 2026-11-25 — One store factory for SQL and NoSQL backends, chosen by configuration

[[TASK-990]], the user's widening of TASK-988. `StoreFactory.Create(backend, connectionString, p => p.AddInMemory().AddSqLite().AddMongoDB())`
returns an `IStoreFactory` (Birko.Data.Stores) handing out `IAsyncBulkStore<T>`; `GetAsyncRepository<T>()` comes from
Birko.Data.Repositories. Backends: InMemory, JSON, XML, the four SQL providers (an `ISqlStoreFactory` is now an
`IStoreFactory` and an `ISchemaStoreFactory`), MongoDB, Elasticsearch, RavenDB, Cosmos DB; InfluxDB waits (TASK-910).
Each parses its own string into its `Settings` and refuses unknown keys; `Create(settings, …)` picks by settings type.
Non-SQL factories keep one store per type (the store holds the data or its own client).

---

## 2026-11-25 — One SQL store factory for any provider, chosen by configuration

[[TASK-988]], asked for by DraCode. `SqlStoreFactory.Create(provider, connectionString, p => p.AddSqLite().AddPostgreSQL())`
returns an `ISqlStoreFactory` handing out async stores (`IAsyncSqlBulkStore<T>`: bulk, aggregation, connector),
repositories (`AsyncSqlModelRepository<T>`), the connector and `CreateSchemaAsync`, so the same code runs on SQLite and
PostgreSQL (MySQL, SQL Server too). `Birko.Data.SQL` references no provider and no DI; each provider registers itself and
parses its own connection string, refusing any key its settings cannot carry. SQLite paths are made absolute (one file,
one connector) and keep WAL. SQL only; the per-provider factories stay.

---

## 2026-11-25 — Streamed OpenAI-compatible calls record their token usage

[[TASK-987]], found by DraCode. Streaming requests on `OpenAiCompatibleProviderBase` (vLLM, SGLang, llama.cpp, LM Studio,
Groq, DeepSeek, Mistral) and `OpenAiProvider` never asked for `stream_options.include_usage`, so the server sent no
usage chunk and every streamed call was missing from cost tracking and token rate limits. They now ask; Groq's
`x_groq.usage` is read too; OpenRouter (deprecated option, always sends usage) opts out via `RequestStreamUsage`. Azure
stays off: its pinned api-version predates the option.

---

## 2026-11-25 — Tracked LLM providers can key usage and rate limits on a configured name

[[TASK-984]], asked for by DraCode. `TrackedLlmProvider` keyed usage records, pricing and every rate-limiter call on the
client's display name, so two vLLM providers both recorded under "vLLM (finstat)" and a limit configured under
`finstat` never matched (never applied; seen in DraCode's test). New optional `ProviderName` (init) is what they key on
when set; null keeps `Name`; blank throws. `Name` stays the display name.

---

## 2026-11-19 — SQLite on plain PasswordSettings gets WAL too

[[TASK-941]], reported by DraCode. TASK-296's WAL default was applied only when a store got `SqLiteSettings`; with
plain `PasswordSettings` the file stayed on the rollback journal, and a read could answer empty for a table that had
rows (DraCode reproduced it deterministically). The connector now applies `SqLiteSettings.DefaultJournalMode` for plain
settings too. Filed: [[TASK-942]] (a SQLite read still answers empty for a stale "no such table" off WAL).

---

## 2026-11-17 — A fresh async XML store loads before its first write

[[TASK-939]], found at TASK-931. `AsyncXmlSeparateStore` never loaded in Init, so a fresh async XML separate or batch
store whose first call was a write saw an empty store: a batch create left 1 of 6 entities (batch 0 rewritten, every
other batch file deleted), an update threw not-found and a delete did nothing (measured). Init now loads, as
`AsyncXmlStore` does. All ten XML and JSON store kinds are tested with each write as the first call.

---

## 2026-11-17 — XML batch stores keep every entity in its batch file

[[TASK-931]]. The XML batch stores loaded their files in `Directory.GetFiles` order (`items-10` before `items-2` on
Windows, file-system order on Linux) and renumbered the batches by it on the next save, so a save that failed partway
lost an entity (measured: 11 of 12) and the TASK-721 test was flaky on Linux CI. They now load in batch order
(`RecordFiles.ListByIndex`). Found: [[TASK-939]] (P1, a fresh async XML batch store that writes first wipes the others).

---

## 2026-11-17 — A locked SQLite database makes a write wait one timeout, not three

[[TASK-938]] (the user's decision). Microsoft.Data.Sqlite already waits on a locked database until the command timeout,
and TASK-305's retry then repeated that whole wait twice: Symbio measured a write failing after 90 432 ms (3 x 30 s;
red test: 3.45 s at a 1 s timeout). A busy error after the full wait is no longer retried (`WaitedOutLockTimeout`); an
early one still is. A lock held past `CommandTimeout` now fails after one timeout; a longer timeout is the knob.

---

## 2026-11-15 — SQL views work without the provider View package

[[TASK-917]]. Every consumer runs the base view code, which rendered `CREATE OR REPLACE VIEW` everywhere (SQLite and SQL
Server rejected it) and probed by selecting from the name: a same-named TABLE answered "view exists" on all four
providers, and inside a PostgreSQL transaction the swallowed error aborted it (`25P02`; all measured). The connector's
dialect now renders the DDL and a catalogue probe per provider; the View packages keep only their extra features.

---

## 2026-11-15 — Tagging refuses a foreign or missing tag on attach

[[TASK-147]] (the user's decision). `AttachTagAsync` / `SetEntityTagsAsync` stored a link to any tag id, so another
tenant's tag or a nonexistent one was accepted and every later read of that entity's tags threw. Both now refuse it
before writing (`CrossTenantTagAccessException` / `InvalidOperationException`), the set path with one tag listing per
call (CR-M172's per-tag saving kept). Symbio's tag endpoints pass a client-supplied id through these.

---

## 2026-11-15 — Cosmos DB nested Sum / Average / Min / Max skip nulls as C# does

[[TASK-920]] (the user's decision). A filter like `x.Items.Sum(i => i.Score) > x.A` answered wrongly on every plan path
when an element held null: Cosmos SUM / AVG of [10, null] are undefined and MIN is null (4 of 12 shapes wrong, measured).
Only the non-null values are aggregated now. On the gateway query plan (Linux) the emulator still cannot plan an
aggregate subquery and the read throws; it never answers wrong, and Cosmos has no aggregate-free form to rewrite to.

---

## 2026-11-11 — Cosmos DB queries answer the same on Linux; culture-pinned fold contract

[[TASK-919]]. CI (Linux) failed tests that passed on Windows. Cosmos SDK builds query plans locally only on Windows x64
and asks the gateway on Linux, where TASK-907's astral check counted 0 (a mixed MIN/MAX group was answered, not refused)
and TASK-899's nested `Count(p)` threw; both now render forms the gateway path reads correctly. The SQL case-fold contract
assumed the machine's culture and is pinned to sk-SK. Found: [[TASK-920]] (P1, nested SUM/AVG/MAX on the gateway path).

---

## 2026-11-11 — Live SQL test runs get their own database
[[TASK-883]]. Two concurrent runs of a live SQL suite against one server failed ~1570 of 2602 tests each (shared fixed
table names; measured), and MySQL classes that drop tables raw failed 3 of 8 runs through the shared cached connector.
Each test process now creates and drops its own database (`tests/Shared/TestSupport/LiveDatabase.cs`, one producer);
interfering classes take a dedicated one. Concurrent pairs pass on PostgreSQL, MySQL, SQL Server and TimescaleDB.

## 2026-11-11 — SQL view probe answers "missing"; type-keyed bulk writes refuse reserved columns
[[TASK-901]]. Without the provider View package (how every consumer runs), `ViewExists` threw on a missing view, so Auto
mode failed instead of reading on the fly, and answered `false` when the database was unreachable; the connector's
type-keyed `BulkUpdate` / `BulkDelete` with a key column named like `User` rewrote or deleted every row (measured, all
four providers). The probe now answers missing and reports real errors; the bulk paths run TASK-872's check; Auto mode
forgets a view a read reports dropped. Found: [[TASK-917]] (base `CREATE OR REPLACE VIEW` fails on SQLite and SQL Server).

## 2026-11-11 — Rules give one answer for null, `Like` and enum/Guid values, wherever they run
[[TASK-882]] (the user's decisions). A rule comparing a non-nullable column with null, a `Like`, or an enum/Guid value
given as text answered differently in memory, compiled and in SQL (up to 331 of 693 measured cases per provider). All
three now give the C# answer; rule string operators ignore case exactly (`OrdinalIgnoreCase`) on every runner, SQL
included; a `Like` with an interior `%` is refused by name ([[TASK-915]] to support it).

## 2026-11-11 — InfluxDB request timeout is a setting
[[TASK-908]] (the user's decision). Every InfluxDB read or aggregate over ~100k points failed at the client's fixed 10 s
timeout (measured: 10.05 s); reading 100k points takes ~50 s because each entity is its own series ([[TASK-910]]). New
`Settings.RequestTimeout` (default: the URL's `timeout`, else 10 s; the consumer's value wins), applied at one funnel;
a value that breaks the client, or one set alongside a URL timeout, is refused.

## 2026-11-11 — SQL GROUP BY on a string makes the groups C# makes
[[TASK-911]]. SQL Server and MySQL grouped strings by collation, silently merging keys C# keeps apart (`Zebra`/`zebra`,
`ß`/`ss`, `"a "`/`"a"`; 20 keys became 13 and 14, counts and sums added across them; measured), in store aggregates and
SQL views. GROUP BY now adds the exact form of each string key on every SQL provider, so each group returns its own text.
Cost: an indexed SQL Server key went from ~20 to ~170 ms on 100k rows. **Breaking:** the migrations `ViewSqlGenerator`
refuses a string-grouped aggregating view without a connector.

## 2026-11-11 — Aggregate rows ordered by a string are ordinal on every provider
[[TASK-909]] (the user's decision). Ordering aggregate results by a string group key or string MIN/MAX followed the
machine's culture in memory and the collation on SQL: 28–56 of 56 cases wrong per provider (measured; `apple` before
`Banana`, PostgreSQL NULL last). It now follows `AggregateQuery.StringComparison` (default `Ordinal`) everywhere, also in
SQL views; SQL refuses other orders by name. MongoDB aggregates ignore a collection's default collation. Found:
[[TASK-911]] (P1, SQL Server and MySQL GROUP BY merges string keys).

## 2026-11-10 — Aggregate string MIN/MAX are ordinal on every provider
[[TASK-907]] (the user's decision). String MIN/MAX followed each database's collation and the in-memory oracle the
machine's culture: 22–30 of 32 cases differed per provider (measured; `apple` vs `Banana`, ß = ss, `a` = `a `). New
`AggregateQuery.StringComparison`, default `Ordinal`, answered exactly by every provider (Elasticsearch and Cosmos no
longer refuse); any other order works in memory and is refused by name elsewhere. MongoDB enums stored as text now take
MIN/MAX by value. Migration-generated SQL views render through the connector's dialect.

## 2026-11-10 — Cosmos DB `TimeSpan` filters answer as C#; one DateTime key producer
[[TASK-905]]. Cosmos compared a TimeSpan's stored text (`"1.02:03:04"` < `"23:00:00"`, `"-00:00:01"` < `"-00:00:02"`),
so 60–68 of 124 filter shapes per path answered other rows than C# (measured). Orderings now compare the sign and a
fixed-width magnitude key; equality keeps its index. TimeSpan sorts, members (`Ticks`) and arithmetic on a member are
refused by name. The DateTime wall-clock key used by filters and aggregates now has one producer.

## 2026-11-10 — RavenDB view, MongoDB and InfluxDB aggregates answer as LINQ
[[TASK-906]]. RavenDB view MIN/AVG did not skip nulls (MIN of {3, null} was null) and a negative value next to a null
broke the index; the MongoDB store aggregate ignored ordering, paging and time buckets (36 of 38 cases wrong); the
InfluxDB native Flux aggregate was wrong in 24 of 27 cases (one row per stored point, buckets on write time). Raven and
Mongo now follow LINQ; InfluxDB aggregates through `AggregateHelper` (no server-side aggregation).

## 2026-11-10 — Aggregates answer the same edge cases on every provider
[[TASK-886]] (the user's decisions). An ungrouped aggregate over no rows now returns one row with Count 0 everywhere
(before: no row on InMemory, MongoDB, RavenDB, Elasticsearch; RavenDB and ES threw on an empty store), and SUM over only
NULLs is 0 everywhere, like LINQ's `Sum` (MIN / MAX / AVG stay null). An empty `AggregateQuery` is refused by name
(five providers gave five answers). **Breaking:** `SqlValueFragmentDialect.Aggregate` lost its last parameter.

## 2026-11-10 — Cosmos DB `DateTime` filters and sorts answer as C#
[[TASK-902]]. Cosmos compared the stored ISO text, whose fraction length varies, so inside one second `…00.5Z` sorted
before `…00Z`: 76 of 88 filter shapes and 62 of 120 sorted pages were wrong (measured), e.g. `x.T > 10:00:00Z` missed
the 10:00:00.5 document. Comparisons now use a wall-clock key behind the plain text range (index still used), and sorts
re-order rows that share a second. DateTimeOffset comparisons and members like `T.Year` are refused by name.

## 2026-11-10 — SQL `OnException` subscribers run; migrations and job locks reach `OnExecute`
[[TASK-894]]. A consumer's `OnException` subscriber was never called on any provider: each provider subscribed an
always-throwing handler first (measured). The provider's handling is now an override that runs before every subscriber,
subscribers are contained (rule 25), and the caller still gets the same exception, so retry and missing-table filters
match. Statements sent by migrations, view migrations, the TimescaleDB migration and the job lock provider are now
announced. **Breaking for connector subclasses:** `InitException` is no longer virtual.

## 2026-11-10 — Long string IN lists split; rules and view joins compare strings exactly
[[TASK-895]] (the user's decisions). A string IN list past the parameter limit is now split like other lists, since
TASK-873 made string IN exact. SQL rules compared strings by collation (MySQL 30, SQL Server 36 of 42 shapes wrong) and
`RuleEvaluator` ignored case; both are now ordinal, like lambdas. String view joins returned extra case- and
space-twin pairs on MySQL and SQL Server; they are exact and keep the index. `string.Equals(.., Ordinal)` renders like
`==`.

## 2026-11-10 — SQL integer arithmetic fails where checked C# would, on every provider
[[TASK-890]]. MySQL computed `int` arithmetic in BIGINT, so overflowing filters matched rows and a SET stored the
unwrapped value, silently; PostgreSQL and SQL Server dropped widening casts and failed `(long)x.Hits * 2` where C#
succeeds; `Math.Abs` at the minimum answered (measured). Every provider now fails a statement exactly where checked C#
would. A narrowing SET translates on SQLite, and a fold works on a persistent view. **Breaking:**
`StoresIntegerOverflowLoudly` is replaced by `NarrowedInteger`.

## 2026-11-10 — Cosmos DB: missing members read as their default, nested predicates and long null lists work
[[TASK-899]]. A non-nullable member missing from a document failed `A == 0`, `!Del` and 32 more shapes (C# reads the
default), `All(..)` threw and `Any(..)` skipped null members, and a long `Contains` list holding null was refused
(measured). Each now matches C#. View aggregates got the store's decimal and DateTime rules; a view decimal AVG and a
sort by a DateTime group key are refused by name. Found: `DateTime` filters compare stored text ([[TASK-902]], P1).

## 2026-11-10 — SQL and MongoDB job queues stamp a claim when they write it
[[TASK-900]]. As on RavenDB and Elasticsearch (TASK-879, TASK-884), the claim carried the dequeue's start time, so a
candidate read slower than the claim timeout made a fresh claim look abandoned and the next dequeue handed the same job
out again (reproduced on SQLite, PostgreSQL, MySQL, SQL Server and MongoDB). Symbio's 30-minute default made it rare.

## 2026-11-10 — A SQL view read over a missing view throws; table-name overloads refuse reserved columns
[[TASK-891]]. A view read over a view or source table that did not exist answered 0 rows on all four providers while
its count threw (rule 26, measured): the reader's missing-table swallow, meant for tables a store heals, applied to
views, which nothing heals. Only table reads keep it now. The migrations view generator and the connector's `Table` /
table-name overloads now run TASK-872's reserved-column check; before, they read the database function or rewrote
every row.

## 2026-11-10 — Cosmos DB aggregates answer in LINQ's types and names
[[TASK-897]]. All 15 measured store shapes differed from `AggregateHelper`: numbers came back as long/double, Guid and
DateTime as text, DateTime MIN/MAX sorted as text (`…00.5Z` before `…00Z`), a lower-case name read nothing, and a
string SUM ran. Names now resolve in any case, results convert to LINQ's types, DateTime MIN/MAX compare the stored wall
clock, and what Cosmos cannot answer exactly is refused by name. **Breaking:** result types (COUNT is `int`).

## 2026-11-10 — Elasticsearch job queue stamps a claim when it writes it
[[TASK-884]]. As on RavenDB (TASK-879), the claim carried the dequeue's start time, so a slow candidate search made a
fresh claim look abandoned and the next dequeue handed the same job out again (reproduced offline and live). The claim
is now stamped inside the conditional write. SQL and MongoDB have the same defect ([[TASK-900]]).

## 2026-11-10 — Cosmos DB filters answer null and missing members the way C# does
[[TASK-896]]. 53 of 93 measured filter shapes returned other rows than C#, silently, on reads, counts, aggregates and
writes: `x.Score.HasValue` matched stored nulls, every negated ordering dropped null rows, and a member missing from
the JSON failed `== null` and `!=`. One pre-pass shared by store and view now renders "has a value" and "null"
explicitly. **Breaking:** culture string comparisons and `IsNullOrWhiteSpace` are refused by name.

## 2026-11-10 — SQL store aggregates answer what LINQ answers
[[TASK-892]]. The store `Aggregate` differed from `AggregateHelper` on 54–106 of 164 cases per provider (measured):
PostgreSQL named the group key `kind` so every grouped key read null, SQL Server truncated integral AVG, SQLite summed
decimals as REAL, and result types were the driver's. Store and view aggregates now render through one dialect hook and
read through one conversion; a store decimal AVG divides in C#. **Breaking:** a view's decimal AVG is refused on the
servers, and a view SUM over only NULLs is 0 (the store's stays NULL; decision in [[TASK-886]]).

## 2026-11-10 — Cosmos DB aggregates skip nulls and apply the time bucket
[[TASK-885]]. SUM/AVG/MIN over a member holding a null returned undefined or null where LINQ skips the nulls, in stores
and grouped views, and `TimeBucketInterval` was ignored (measured: 24 of 26 cases wrong). Aggregates now skip nulls, a
SUM of no values is null as in LINQ, and the time bucket is grouped in wall-clock time or refused by name. Found on the
way: Cosmos store reads match every row for `x.Score.HasValue` ([[TASK-896]], P1).

## 2026-11-10 — `RuleEvaluator` answers NULL the way C# does
[[TASK-881]]. In memory, a rule ordered NULL below every value (`Score LessThan 5` matched NULL rows), never matched NULL
from an `In` list and matched every row for `GreaterThan null`: 21 of TASK-864's 117 shapes differed from the compiled
rule and from SQL (measured). One comparison now returns no answer on NULL, so a rule gives one result in memory, as an
expression and in SQL. Symbio's IoT rules use non-null values and are unchanged.

## 2026-11-09 — SQL string `==` and IN are exact on every provider — BREAKING
[[TASK-873]] (the user's decision: the default is exact). MySQL and SQL Server compared strings by collation: 97 and 113
of 134 shapes differed from C# (case, MySQL accents, `ß` = `ss`, SQL Server ignoring trailing spaces; measured).
`==` / IN now render `(col = @p AND <exact>)`, so the index still seeks, and `!=` / NOT IN negate that; SQLite and
PostgreSQL return the same rows as before. On MySQL and SQL Server, lookups like `UserName == login` become
case-sensitive. Rules and hand-built conditions are unchanged ([[TASK-895]]).

## 2026-11-09 — A throwing `OnExecute` subscriber no longer fails the statement; bulk writes are announced
[[TASK-875]]. A logging subscriber that threw failed 21 operations on all four SQL providers and stopped later
subscribers (rule 25, measured). Bulk inserts, COPY, `SqlBulkCopy` and the index manager never reached `OnExecute`.
Each subscriber now runs contained, failures are recorded on `SubscriberFailures`, every connector statement is
announced, and an `ExecuteReader` error carries its statement like any other.

## 2026-11-09 — A division by zero in a SQL filter or SET fails on every provider
[[TASK-888]] (the user's decision: every provider throws). SQLite answered NULL on every path, so a Delete or Update with
such a filter silently skipped rows and a SET stored NULL; MySQL answered NULL on reads (measured). SQLite and MySQL now
guard the divisor so a zero fails the statement, as PostgreSQL and SQL Server already did. A `double` divided by zero
fails too: C#'s Infinity/NaN has no SQL form.

## 2026-11-09 — RavenDB single-field aggregates run
[[TASK-877]] (the user's decision: LINQ fallback). `Aggregate` with one GROUP BY field sent a facet query that RavenDB
refuses against a collection, so it failed for every filter (measured: 72 of 88 cases). Every GROUP BY shape now reads
the filtered documents and aggregates them in LINQ, as several fields already did. **Breaking:** the public
`FacetAggregationHelper` is gone (no caller).

## 2026-11-09 — Grouped SQL views read every aggregate type
[[TASK-887]]. A grouped view's SUM/MAX of a `long`, `short` or `double` column, and an AVG into a `double` or integer,
threw a cast error on all four providers: the reader was chosen from the function name and a closed list of source
types, not from what the server returns. COUNT of a group with a NULL key answered 0, silently. One reading rule now
converts the server's value exactly to the view property's type, an integer AVG renders as a fraction (SQL Server
truncated it), and COUNT counts the key column. The SELECT and the reader share one column sequence.

## 2026-11-09 — Direct connector calls and persistent views refuse reserved column names too
[[TASK-872]]. TASK-862's check ran only through store init. A direct `connector.Delete(type, x => x.User == …)` on a table
Birko did not build compared the database's current user, not the column, and deleted every row, on all four providers
(measured). A persistent view's own column named `User` read the function the same way. Every typed connector entry point
now resolves the table through one checking funnel, and persistent view DDL and reads check their columns.

## 2026-11-09 — SQL translation leftovers: SQLite folds and overflow, exact decimal division, `.Date` and `Replace` in SET
[[TASK-870]]. Measured against C# on all four providers, and fixed:
- **SQLite:** `ToLower` / `ToUpper` folded ASCII only; they now run C#'s fold. `SET Hits = Hits + 1` past `int.MaxValue`
  stored silently and broke every later read of the row; integer arithmetic now fails on overflow.
- **Decimal `/`:** a constant divisor like `2m`, `4m`, `2.5m` becomes an exact product everywhere; any other decimal
  division (`/ 3m`, a column) is refused by name on the servers, in filters and SET. **Breaking.**
- **SET:** `.Date` works on SQLite (was silently wrong) and SQL Server (failed). `Replace` follows C#: a null new value
  removes, an empty old value throws, SQL Server compares case-sensitively.

## 2026-11-09 — A SQL Server read reports a server error instead of returning no rows
[[TASK-880]]. A read whose filter failed on the server (divide by zero, overflow, a SUM overflow in a grouped view)
returned 0 rows on SQL Server while the count threw (measured on all read paths). The reader loops stopped on
`HasRows == false` and never read the error. They now read until the end, so the error reaches the caller (rule 26).
PostgreSQL, MySQL and SQLite already threw. Found on the way: grouped views over one table fail ([[TASK-887]], P1).

## 2026-11-09 — Elasticsearch store aggregates answer what LINQ answers
[[TASK-878]]. 93 of 99 measured aggregate shapes were wrong, mostly silently: property names were sent verbatim and ES
answers an unmapped field with nothing, grouped metrics were never sent (NEST drops sub-aggregations on the explicit
container form), and Count counted a field's values, not rows. Names now resolve through the sort lookup, one composite
aggregation pages through every group, and unsupported shapes are refused by name. No consumer used it.

## 2026-11-09 — Cosmos DB `Aggregate` applies its filter
[[TASK-876]]. `Aggregate` / `AggregateAsync` ignored the filter and aggregated the whole container, silently (measured:
22 of 22 filtered cases wrong; `A > 3` counted 6 rows, not 3). The filter now goes through the reads' own translator,
null-ordering fold included; a shape it cannot place is refused by name. **Breaking:** the public
`CosmosAggregationHelper.BuildAggregateSql<T>` is gone. Nullable SUM/MIN are still wrong ([[TASK-885]]).

## 2026-11-09 — RavenDB job queue stamps a claim when it writes it
[[TASK-879]]. `RavenDBJobQueue` stamped a claim with the time its dequeue started, before the candidate query. Under
load the query outran a short claim timeout, so a fresh claim looked abandoned and was reclaimed at once (measured: the
TASK-664 live test failed 2 of 3 suite runs). The claim is now stamped inside the conditional write. Elasticsearch has
the same shape ([[TASK-884]]).

## 2026-11-09 — A SQL rule answers NULL the way C# does
[[TASK-864]]. `RuleConditionConverter` built conditions without TASK-859's NULL handling: 53 of 117 rule shapes on NULL
rows returned different rows than the compiled rule, on all four providers (measured). Negated and NotIn rules lost the
NULL rows, and `NotIn` with a null set matched every row. Rule leaves over nullable columns are now marked and run
through TASK-859's pass, so a rule and a lambda render NULL alike. `RuleEvaluator` in memory still differs
([[TASK-881]]).

## 2026-11-09 — A SQL filter's group next to a constant `bool` keeps its AND/OR
[[TASK-866]]. When `&&` / `||` had a constant operand beside a group, the parser's collapse overwrote the group's own
separator, so an OR group rendered as AND and the reverse, silently, on all four providers since 2026-03 (measured: 7 of
9 shapes). `!((x.A == 10 || x.A == 20) && flag)` rendered `NOT (A = 10 AND A = 20)`, and its Delete removed every row
without the whole-table guard firing. The surviving group now keeps its separator (rule 43).

## 2026-11-09 — SQL Server refuses a LIKE term past its 4000-character limit
[[TASK-874]]. A plain `Contains` / `StartsWith` / `EndsWith` whose pattern passed 4000 characters failed count, update
and delete with Msg 8152, and the read returned no rows, silently (measured). It is now refused by name before anything
runs, through the same limit TASK-869 set. The silent empty read is a reader-loop defect of its own ([[TASK-880]], P1).

## 2026-11-09 — RavenDB index helpers and aggregates, and MongoDB aggregates, fold null orderings too
[[TASK-868]]. TASK-867's fold missed these paths (measured live): RavenDB's map-reduce helpers and store aggregates
counted `Score > nul` as every non-null row and threw on `ids.Contains(x.Code)`; MongoDB's `Aggregate` and the public
`Aggregate().Match(...)` matched null rows. They now take the stores' own pre-pass. Found on the way: Cosmos DB's
`Aggregate` ignores the filter entirely ([[TASK-876]], P1).

## 2026-11-09 — `OnExecute` gets the values on reads too
[[TASK-871]]. A SQL connector's `OnExecute` received the text with values for writes and counts, but the raw text with
`@name` placeholders for reads, view reads and the SELECT before `Update(filter, Action)` (measured on all four
providers). Every statement now goes through one producer, `AnnounceCommand`. **Breaking for subclasses:**
`InvokeOnExecute(string)` is gone.

## 2026-11-08 — A SQL `Contains` / `StartsWith` / `EndsWith` / `Equals` honours an explicit `StringComparison`
[[TASK-869]] (the user's decision: option A). The comparison argument used to be ignored, so the column collation
decided: case-insensitive on SQLite (ASCII only), MySQL and SQL Server, accent-insensitive on MySQL (measured: 49–113 of
240 cases off). `Ordinal` and `OrdinalIgnoreCase` now give C#'s answer on all four providers; `UPPER` and `ILIKE` could
not, because each server groups case differently from .NET. Other comparisons are refused by name. Without a
comparison nothing changes: the collation decides, now documented per provider.

## 2026-11-08 — A SQL column named like a reserved word is refused by name
[[TASK-862]] (the user's decision: refuse, keep column names unquoted per rule 17). `Order`, `Group` or `Select` broke
CREATE TABLE on every provider, `Rank` on MySQL, `User` on PostgreSQL and SQL Server. On SQLite a column named
`CURRENT_DATE` was created, and a filtered delete on it then matched no rows, silently (measured). Each provider now
holds the list its server rejects, measured live, and the table build refuses such a column with
`NotSupportedException` naming it, before any SQL is sent. Map it with `[NamedField]` or `HasColumnName`.

## 2026-11-08 — SQL view filters with computed values run again; persistent views refuse them by name
[[TASK-858]]. Since TASK-857, every on-the-fly `SqlViewStore` filter with arithmetic, COALESCE, CASE, Round or a
column-vs-column comparison threw "Cannot translate operand", on all four providers (reproduced). Its re-render looked
the view's columns up again after their scope had closed. The parse now records them once (`FragmentResolution`). A
persistent view used to fail with an error naming something else. It now refuses a computed filter by name, before
anything runs.

## 2026-11-08 — A SQL filter refuses a call or cast it cannot translate — BREAKING
[[TASK-860]]. The SQL parser used to drop a call or conversion it did not know and compare its operand: wrong rows on
all four providers, no error (measured: 80–83 of 125 contract cases).
- **Refused by name** (`NotSupportedException`, before anything runs): string calls other than the LIKE family and
  `ToLower`/`ToUpper` (`Substring`, `Trim`, `Length`, `string.Compare`, `ToString`…), `Convert.*`, narrowing or lossy
  casts, `DateTime` members and methods, bitwise operators; in an update's SET value also `~`, `!` and bitwise ones.
- **Translated:** `GetValueOrDefault` (as `??`), `Equals` (as `==`), a `bool` XOR, a char pattern, a unary minus in SET.
  An integer cast to a fraction is an explicit SQL cast, and MySQL's integer division is `DIV`. A narrowing SET
  (`(short)(x.Sh + 1)`) runs where overflow fails loudly; SQLite stores it silently and refuses it.

## 2026-11-08 — An ordering against null matches nothing on every document store
[[TASK-867]]. In C#, `x.Score > nul` with `nul == null` is false. RavenDB matched every non-null Score, Cosmos DB missed
rows under NOT, MongoDB's `$gte: null` matched the null rows, and Elasticsearch refused, on reads, views and the writes
the guard allows (measured live). One fold, `NullOrderingFold` (Birko.Data.Core), now replaces such an ordering with
`false` before each translator renders. A filter that folds to false is answered without a query on RavenDB, and
rendered as match_none on Elasticsearch. Index and aggregation helpers: [[TASK-868]].

## 2026-11-08 — A SQL filter comparing a boolean with `false` is no longer inverted
[[TASK-863]]. 34 of 75 boolean shapes returned wrong rows on all four SQL providers (measured): `x.N.HasValue == false`
rendered `IS NOT NULL`, `(x.A == x.B) == false` rendered the equality, `StartsWith(..) == true` bound `true` as the LIKE
value, and `x.Opt.HasValue && x.Opt.Value` rendered `Opt = NULL`. On a delete, that removed the rows meant to be kept.
One rewrite (`RewriteBooleanComparisons`) now turns `e == false` into `!e` and `.Value` on a `bool?` into
`Opt == true` before parsing, so every shape matches C#. Plain column comparisons render unchanged.

## 2026-11-08 — Every store refuses a write whose filter negates a null ordering
[[TASK-865]]. In C#, `x.Score > null` is always false, so `!(x.Score > nul)` matches every row. On InMemory, JSON and
XML such a Delete or Update wrote 6 of 6 rows, and MongoDB, RavenDB and Cosmos DB wrote part of the table, all
silently (measured). `PredicateScope` now treats a lifted ordering against null as always false, so the whole-table
guard refuses it with `WholeTableWriteException`; `==` / `!=` null are unchanged. RavenDB and Cosmos DB still translate
such orderings differently from C# ([[TASK-867]]).

## 2026-11-08 — A SQL write whose filter can only be true is refused
[[TASK-861]]. A negated group holding an always-false term made the filter always true: `!(empty.Contains(x.A) &&
x.A > 0)` and, since TASK-859, `!(x.Score > nul && …)` with `nul == null` deleted or updated every row, silently
(measured on all four SQL providers). The guard and the renderer now share one three-valued reduction
(`ConstantTruth`), so such a Delete or Update throws `WholeTableWriteException`; `Update(filter, Action)` checks the same
tree. Reads are unchanged. The non-SQL guard has the same gap for null orderings ([[TASK-865]]).

## 2026-11-07 — SQL filters treat NULL the way C# does — BREAKING
[[TASK-859]] (the user's decision: always, no flag). Measured on all four SQL providers: 34 of 61 nullable shapes
returned different rows than the C# expression. `x.Score != 5` missed the NULL rows, and `{null, 10}.Contains(x.Score)`
never matched NULL.
- **Now:** `!=`, `!Contains` and negated comparisons include NULL rows; `Contains` with `null` matches NULL; an ordering
  against a null variable matches nothing. Deletes and updates with these filters affect those rows too.
- The rendered SQL gains `OR col IS NULL` legs only where SQL and C# would differ; non-nullable columns are unchanged.
- A split IN list keeps the IS NULL leg in its first chunk only, so the chunks stay disjoint.

## 2026-11-07 — Cosmos DB view names are quoted; a failing mapping names itself
- [[TASK-844]]: a Cosmos DB view property named like a keyword (`Value`, `Inner`) failed every query with SC1001. Aliases
  are now quoted (`AS "Value"`), and so are paths (`c["Sub"]["Value"]`), measured.
- [[TASK-848]]: sorting a grouped Cosmos DB view by an aggregate is refused by name before the request; Cosmos rejects
  every form. Sorting by a group key works.
- [[TASK-846]], [[TASK-847]]: a mapping that throws while the registries scan an assembly arrives as
  `InvalidOperationException` naming the mapping and stage, with the original inside. It used to arrive as
  `TargetInvocationException` (the user's decision over rule 9's keep-the-type default).

## 2026-11-07 — A view that projects a nested member reads it, on every provider
[[TASK-843]]. `ViewDefinitionBuilder` kept only the last member name, so `Select(r => r.Sub.X, …)` read the top-level
`X` on SQLite, Cosmos DB, MongoDB, RavenDB and Elasticsearch, silently (reproduced on each).
- The builder now records the full path (`FieldSelector.SourcePath`), and each provider renders it.
- **Refused by name:** SQL views refuse a nested projection, since a table has no nested member; so do nested join,
  group and aggregate keys.
- **Breaking:** `c => c.Guid!.Value` is recorded as `Guid`, not `Value`.
- The fluent SQL mapping had the same flaw and now refuses a nested member by name ([[TASK-845]]): `map.Property(x => x.Sub.Code)` had renamed and indexed the top-level `Code` (reproduced).

## 2026-11-07 — Cosmos DB: nested view paths read the right field; string lists split
- [[TASK-840]]: a view filter on `v.Child.X` rendered `c.X` and read the wrong field, silently (reproduced). It renders
  the full path now. The projection side is [[TASK-843]].
- [[TASK-841]]: Cosmos DB compares strings exactly (measured: case, trailing space, Unicode composition), so a string
  list past the limit is split too, in the base store and in views. SQL keeps its refusal.

## 2026-11-07 — View stores handle a long IN list; Cosmos DB views support Contains
- **SQL views** ([[TASK-837]]): they ran no planner, and a view read with 33,000 ids threw "too many SQL variables"
  (measured). They now split and refuse through TASK-833's planner. An on-the-fly aggregate view refuses past the
  limit.
- **Cosmos DB views:** they render their own SQL, not LINQ.
  - **Before:** `v.Tags.Contains(x)` rendered `CONTAINS()` and matched nothing, silently.
  - **Now** ([[TASK-839]]): `ids.Contains(v.Key)` and `v.Tags.Contains(x)` render as `ARRAY_CONTAINS` with the list
    as one parameter.
  - **Still split:** the parameter counts toward the 524,288-character limit (13,795 Guids pass, measured), so past
    it a plain AND list is split through TASK-834's planner. Negated, `||` and grouped forms refuse.
  - **Refused by name:** other collection shapes.

## 2026-11-07 — Rendering SQL parameters is linear
[[TASK-836]]. `AddParameter` looked every name up in the command's parameter collection, which is a linear scan, so a
4000-value IN list took 341 ms to render; it now takes 23–28 ms.
- A name the builder just generated is unique by construction, so it skips the lookup (`AddUniqueParameter`).
- A re-added name still overwrites its value, which the multi-row insert relies on.
- **Breaking for subclasses:** `AddParameter` is non-virtual (rule 12). Providers override
  `ConvertParameterValue` / `CreateParameter`.

## 2026-11-07 — A SQL IN list past the provider's parameter limit is split
[[TASK-833]] (FIELD-051, Symbio).
- **Split:** `ids.Contains(x.Col)` past 1000 values becomes several statements: reads streamed, counts summed,
  deletes and updates each guarded and all in one transaction.
- **Limits:** SQLite 32766, SQL Server 2098 (2099 fails, measured live), PostgreSQL and MySQL 65535, all parameters
  counted.
- **Refused past the limit** (`NotSupportedException` before anything runs, the user's decisions): NOT IN, OR, string
  lists, sort and paging, and an update that writes the filtered column. The review caught that last case incrementing
  twice. Below the limit nothing changes.
- **Breaking for subclasses:** `SelectCount(Async)` and `Update(Async)` are wrappers over `…Core` (rule 12).

## 2026-11-07 — Cosmos DB splits a Contains list past its query-text limit
[[TASK-834]] (FIELD-051).
- **The limit, measured:** the SDK writes `ids.Contains(x.Col)` into the query text, and past 13,105 Guids (524,288
  characters) Cosmos DB answers 400 SC3020.
- **Split, in chunks of 1000:** reads, counts, and filtered updates and deletes, when the list is a plain AND conjunct
  of non-string values with no sort or paging (the user's decision).
- **Refused:** any other shape past the limit gets `NotSupportedException` before any request.
- **Writes are not atomic across chunks:** a later chunk's failure throws `CosmosChunkedWriteException` naming the
  chunks applied.

## 2026-11-07 — Elasticsearch takes a Contains list past 65,536 terms
[[TASK-835]] (FIELD-051). Elasticsearch refuses a terms query past `index.max_terms_count`; measured, 65,537 ids gave
HTTP 400. A longer list is now a bool `should` of terms queries, each within `ElasticSearch.MaxTermsCount` (default
65,536), in the same request, so it stays correct under `||` and `!`.

## 2026-11-07 — A SQL read with a long IN list is linear again
[[TASK-832]], reported by Symbio (FIELD-051). Every SQL read builds `DataBase.GetGeneratedQuery`, the diagnostic SQL
with values filled in, and it ran one `StringBuilder.Replace` per parameter. For `ids.Contains(x.Guid)` on SQLite that
was 6.5 s of a 6.8 s read at 2,000 ids, and 87 s at 4,000 (measured, Release). It is one pass now: 130 ms and 289 ms. A
value containing a parameter name is no longer rewritten. Chunking a list past a provider's parameter limit is
[[TASK-833]].

## 2026-11-07 — A token binding matches an IPv4-mapped client
[[TASK-831]]. A binding's `AllowedIps` were compared with the client address as text. Kestrel bound to `[::]` reports
an IPv4 client as `::ffff:127.0.0.1` (measured), so a binding listing `127.0.0.1` refused it. Both sides are now parsed
addresses, IPv4-mapped reduced to IPv4. An entry that is not an address is skipped and logged; it used to match a client
spelled the same way.

## 2026-11-07 — A bad TrustedProxies entry refuses at construction
[[TASK-830]]. **Breaking:** `AuthenticationService` (REST, SOAP, SSE and WebSocket token auth) now refuses an entry
that is not an address or a CIDR network, an unset `${VAR}`, `0.0.0.0/0`, or a short or bracketed address. It throws
`InvalidOperationException` naming the configuration type. Such an entry used to be skipped, so its proxy stayed
untrusted and every request read as coming from the proxy. `AuthenticationConfiguration.TrustedProxyParsing = Lenient`
opts back in. The static `GetClientIpAddress` takes a mode, `Lenient` by default (the user's decisions). A WebSocket
list refuses when its endpoint is mapped.

## 2026-11-07 — One trusted-proxy list behind a reverse proxy
[[TASK-829]]. New `AddBirkoForwardedHeaders(section)` (Birko.Security.AspNetCore, `Birko:ForwardedHeaders`): the host's one
list of trusted proxies, registered as `TrustedProxySettings`. There is no `Use…` call; a startup filter puts ASP.NET's
forwarded headers first. An empty list trusts nobody, even through a manual `UseForwardedHeaders()`, and a bad entry stops
the host. The WebSocket token binding takes the address those headers produced, and refuses a list of its own that
differs. The loopback bypass refuses to start behind a trusted proxy. The forwarded values it leaves unread are removed, so a
second `UseForwardedHeaders()` cannot believe a client-written hop (rule 67, measured). One parser, `TrustedProxyList`,
for every list (the user's decisions). Presenter, Symbio and Affiliate replace their own copies (notes in the task).

## 2026-11-07 — RavenDB increments and sets run on the server
[[TASK-827]]. `PropertyUpdate` on RavenDB was read-modify-save, so parallel increments lost some (measured). Exact
kinds are now patched on the server in one transaction: sets of non-floating values, `short` / `int` / `long` increments
(range-checked; a `long` past 2^53 is refused). Patch JavaScript holds numbers as doubles (measured), so decimal and
floating values, `Compute`, and updates inside a unit of work stay on the exact C# path (the user's decision).

## 2026-11-07 — RavenDB writes wait for the indexes, so a query after a write sees it
[[TASK-828]], found by the TASK-826 contract. Under load, an update applied to all 6 documents while a query on the value it
wrote returned 5 (stale index, measured). Every store session and the unit of work now save with
`WaitForIndexesAfterSaveChanges` (15 s, no throw: an applied write is never reported failed), the user's decision. The cost
is write latency.

## 2026-11-07 — A decimal column can be computed from the same row in one write
[[TASK-826]], requested by Symbio (TASK-1063: recompute net prices when a tax rate changes, without read-modify-write).
`PropertyUpdate.Compute(x => x.Net, x => Math.Round(x.Gross / 1.2m, 2, MidpointRounding.ToEven))`: `+ - * /` over
`decimal` columns and constants, `Math.Round` only with an explicit mode (C# and MongoDB default to half-even, SQL to
half-away). Every provider stores C#'s cents, checked at midpoints in both modes on all 13 (the user's decision): one
statement on SQL and MongoDB, Painless on Elasticsearch, C# read-modify-save elsewhere. **Breaking:** `PropertyAssignment.Match`
takes a third (`computed`) branch. A RavenDB server-side patch is [[TASK-827]].

## 2026-11-07 — A fluent mapping's indexes are on the table before anyone can read it
[[TASK-825]], reported by Symbio, whose gate twice created `EntityTranslations` without its unique index. Each
`ApplyToDatabase` evicted the cached table, `LoadTable` published the rebuild bare, and the fluent indexes were written
onto it afterwards (84% of loads racing a re-apply saw none, measured); a later eviction lost them for good. The fluent
part now runs inside the build (`DataBase.RegisterTableConfigurator`), and re-applying unchanged mappings or table names
evicts nothing.

## 2026-11-06 — Security low findings: 23 verified and fixed
[[TASK-176]]. Behaviour a consumer can notice: `AddBirkoJwtBearer` refuses a secret under 32 characters and both JWT
paths accept HS256 only; `WildcardPermissionEnabled = false` now disables a `"*"` from the host's claims or resolver
everywhere, grants admin included, while the admin grant and the loopback bypass keep theirs, the bypass now under `UseResolvedPermissions` too ([[TASK-824]]; it got 403) ([[TASK-823]], the user's
decision; new marker `IAppliesWildcardOption`); `TokenServiceAdapter` writes
`sub` / `email`. **New interface members:** `IPasswordHasher.NeedsRehash`, `IEncryptionProvider.CreateKey`. Also: fixed-time
static tokens, BCrypt `$2y$` and a stored-cost ceiling, Vault client disposal, a per-endpoint single-flight JWKS cache.

## 2026-11-06 — Birko.Xaml themes the five `needs-theme` parity rows
[[TASK-822]]. `NumericUpDown` and `Carousel` take Birko tokens; `BPre` / `BCodeBlock` are keyed `SelectableTextBlock`
themes. `ColorPicker` (new package reference) needs `Controls/ColorPickerStyles.axaml` as a `StyleInclude`, like DataGrid.

## 2026-11-06 — Every project's CLAUDE.md names the specs that cover it
[[TASK-226]]. Specs stay in `docs/specs/` (the user's decision); each project and test `CLAUDE.md` now carries a Specs
block under its title, generated by `dotnet run spec-links.cs` from the `sources:` globs in `.map.yml` (matched by git,
as `/specs` does): 191 of 303 name areas, 112 say "none yet". Never edit a block: change the map and re-run. CI's
`helper-scripts` runs `--check`.

## 2026-11-06 — A soft delete keeps every column of the stored row
[[TASK-821]]. `SoftDeleteStoreWrapper.Delete` (sync, async, bulk) stamped and wrote the instance it was given, so
deleting through a view-model repository, which passes a model carrying only what `MapToModel` assigns, blanked every
unmapped column (measured) and a `Restore` brought the row back without them. It now stamps a copy of the stored row
(`SoftDeleteFilter.ToWrite`); with no stored row the store still reports the missing key.

## 2026-11-06 — ViewModel repositories skip an unchanged save; `ReadMode` and the hash are gone
[[TASK-453]]. An update that changes nothing against the row it just read no longer reaches the store, single or
bulk (`IsUnchanged`; the user's decision). It writes no audit stamp, `UpdatedAt` or event, accepted in writing. The
SHA-256 tracker, which hashed every model on every read and gated nothing, is deleted. **Breaking:** `ReadMode` is
removed with it, write guard included; Affiliate and FisData.Stock.Core stop compiling until their calls go.
[[TASK-454]]: a view-model update of a soft-deleted row is refused (`EntityNotFoundException`), pinned.

## 2026-11-06 — Concurrent first table builds publish one consistent table
[[TASK-276]]. A table build writes into the cached field objects every build of the type shares (`field.Table`,
`IsPrimary`, `IsIndexed`), so two concurrent first `LoadTable` calls published a table whose fields pointed at the losing
build's copy (measured: 3,997 of 4,000 rounds with 8 threads). Builds now run under one re-entrant lock, taken only on a
cache miss. No answer was wrong before (flags and indexes matched; the one reader reads the shared fields). The flaky
test the task was opened for never recurred in 200 loaded runs and stays unexplained.

## 2026-11-05 — SQL writes retry what the server did not apply
[[TASK-305]]. The SQL connectors' retry policy defaulted to `None`, so a SQL Server deadlock victim failed the write
(measured live, as on PostgreSQL). It is now two retries, 50 then 100 ms with jitter (the user's decision), and only of
a failure that applied nothing: before the statement was sent, or a deadlock / serialization failure / lock wait /
SQLite busy (new `IsNotAppliedException`, per provider). A timeout or a connection lost mid-write is not retried: the
write may have applied. A bulk store write's own BEGIN retries too (`OpenOwnedTransaction`), which is where SQLite
reports busy; before, it failed whatever the connector did. Rule 66.

## 2026-11-04 — The harvest's smaller findings, confirmed or closed
[[TASK-724]], the last of EPIC-023. The async `CreateTableAsync` was a second copy without the composite key or the
created-table record, and its own `IF NOT EXISTS` failed on SQL Server; it is the sync path now. The schema-drift check
answers `Degraded`, never `Unhealthy`. A cancelled async insert stops waiting for the write gate. RavenDB refuses
credentials it never used; InfluxDB retries by status, not message text; a string `MIN` of NULLs reads null; the
instrumented wrappers forward aggregation. Four stale comments corrected; two findings recorded, one already fixed.

## 2026-11-04 — A store with no settings refuses reads and writes
[[TASK-812]]. An unconfigured MongoDB, RavenDB, Cosmos DB or InfluxDB store returned `Guid.Empty` from `Create`, nothing
from `Update` / `Delete`, and empty reads; JSON and XML refused writes but answered reads empty (measured by a new
contract on every provider). Each now refuses every operation with `InvalidOperationException` naming `SetSettings`, at
`InitCore`, as SQL and Elasticsearch already did. **Reads refuse too** (the user's decision; it reverses TASK-464).

## 2026-11-04 — JSON and XML file stores: one folder, and only their own files
[[TASK-811]]. The sync `JsonSeparateStore` and `JsonBatchStore` kept their files in `Location/Name/`, every other separate
or batch store in `Location/`, so sync and async stores on one settings missed each other's records (measured). All use
`Location/` now (the user's decision). In a shared folder a store named `items` also read and destroyed the files of one
named `items-archive`; a file is a store's only when the key in its name is exactly one Guid (or batch number), through
the new `Birko.Helpers.RecordFiles`.

## 2026-11-04 — Cosmos serializer hands a stream over open; MongoDBLogModel is a log entity
[[TASK-723]]. `CosmosGuidIdSerializer.FromStream<Stream>` returned the stream disposed (measured). `MongoDBLogModel`
implements `ILogEntity` now, so the timestamp decorator stamps it, and a copy or load between two Mongo log models keeps
the timestamps (both lost them, measured).

## 2026-11-04 — Migration edges: Cosmos patch names, the InfluxDB delete range
[[TASK-722]]. A Cosmos `RenameField` of a field named `a/b` copied it instead of moving it (the unescaped path was
nested), and escaping it did not help: the emulator kept `a~1b` literally. Patch-based steps now refuse a name holding
`/` or `~`. The InfluxDB "delete everything" stopped at now, so future-dated points survived; it covers every storable
time. `MongoMigrationRunner(null)` is `ArgumentNullException`. TimescaleDB introspection without a transaction: harmless.

## 2026-11-04 — InfluxDB reads page after filtering and keep UTC dates
[[TASK-720]]. The InfluxDB stores sent `limit` / `offset` to the server and filtered what came back, so a filtered page
held the wrong rows; a sort took the first field's direction for all; a UTC `DateTime` came back local; `Read(Guid)`
skipped lazy-init and wrapped a cancellation (measured against a stand-in query API). New `InfluxReadPlan` decides
what runs where for both stores. A duplicate create is still accepted (a decision left open).

## 2026-11-04 — Store write edges agree across providers
[[TASK-719]]. A new store contract (`WriteEdgeContract`, all 12 providers, live) found: Cosmos DB and Elasticsearch
threw on a delete of a key that is not stored (now a no-op); Cosmos DB's and RavenDB's `SaveAsync` gave the delegate a
Guid-less entity; Elasticsearch, the async JSON and XML stores and a Cosmos DB batch skipped a bulk-update item with no
Guid (now `EntityNotFoundException`, as elsewhere); a MongoDB `SaveAsync` unique collision was the driver's exception
(now `StoreUniqueViolationException`). Unconfigured stores answering success, SQL included, are [[TASK-812]].

## 2026-11-04 — SQL unit of work reads its own rollback mark; a failed savepoint release is not a failed write
[[TASK-718]]. `SqlUnitOfWork.CommitAsync` looked for a participant's rollback mark in the calling flow, so an owner
committed from a flow without its cell committed over the rollback (measured on SQLite); it now reads the entry it
published (new `AmbientSqlTransaction.Enter(…, out entry)`). A `SqlSavepoint` release that threw after the write
applied reported the write as failed, inviting a retry to repeat it; it no longer does.

## 2026-11-04 — SQL views are created and replaced on every provider
[[TASK-717]]. A migration's `CreateView` sent `CREATE OR REPLACE VIEW`, which SQLite refuses (measured); it now drops,
then creates. SQLite's connector `CreateView` kept an old definition with no error; it now replaces it. On SQL Server a
bool join constant (`TRUE`) and every indexed view's clustered index (it named `[Table].[Column]`) were refused.
PostgreSQL's and SQL Server's `ViewExistsAsync` answered true for a same-named table and false for a cancelled token,
and async view reads checked existence synchronously. PostgreSQL still refuses a replace that changes the columns
(`RecreateView`).

## 2026-11-04 — LLM providers read tool calls, errors and usage they dropped
[[TASK-716]]. Every Ollama tool call failed: `/api/chat` sends `arguments` as an object, read as a string (measured).
Gemini let a text part after a function call end the turn, and a blocked stream had no message; Claude's stream ignored
an `error` event and kept a tool call cut off by `max_tokens`. `OpenAiCompatibleProviderBase` now parses with
`ParseOpenAiStyleResponse`, so `"error": null`, `finish_reason` and `usage` are read. A failed Copilot sign-in is an
error reply, not an exception. `OrchestratorAgent.ExtractTextFromContent` gives a single non-text block no text.

## 2026-11-04 — AI budgets check every scope; every request counts against the rate limit
[[TASK-715]]. `CostTrackingService.CheckBudgetAsync` returned at a daily warning, so an exceeded monthly or project budget
let the call through; it now answers the first exceeded budget, then the first warning. `TrackedLlmProvider` counted a
request only when the reply carried usage, which the OpenAI-compatible providers never send (measured: a 1/minute limit
let two calls through); every request now counts, a stream's tokens at its end (new `RecordTokens`).
`AgentRegistration.Create` no longer writes into the caller's config.

## 2026-11-04 — A store delegate keeps the entity's key; a null entity is refused
[[TASK-714]]. A store delegate returning a copy with its own Guid made a SQL update rewrite the original row's key
(measured on SQLite); `StoreDelegates.Apply` now refuses it on every store. A null `Create` / `Update` is
`ArgumentNullException` on every provider (async SQL answered `Guid.Empty`, sync threw NRE). SQL bulk writes skip a null
element as the other stores do. A refused in-memory bulk create stores nothing and leaves the caller's Guids alone;
`GetUnwrappedStore` refuses a wrapper cycle (it hung).

## 2026-11-04 — Event-sourced filtered writes refuse every-row filters; events carry their version and user
[[TASK-713]]. The event-sourcing wrappers' filtered update and delete took a null filter, or one reducing to every row,
and rewrote or deleted every row (measured); they now refuse both (`x => true` stays the explicit all-rows filter).
`EventData` carried the previous `Version`; a bulk update holding an item without a Guid appended its siblings' events
before the store refused it. **Breaking:** the settable `CurrentUserGuid` is gone; pass `currentUser` (a `Func<Guid?>`).
`StoreWrapperBuilder` passes its `IAuditContext`'s user, which events never had.

## 2026-11-04 — Fluent IsUnique, IsRequired and Ignore act as the attributes do
[[TASK-712]]. A fluent `IsUnique` on a nullable column got no `ux_` index, so SQLite took a duplicate, and `Ignore()`
left the property a column (measured). Both, with `IsRequired`, are now registered before the table loads
(`DataBase.RegisterColumnFlags`), as lengths are. A flag or `HasColumnName` on a property that is no column is refused
instead of skipped; a second `Property()` call reuses the member's descriptor, so one index declared twice is refused;
`RegisterPrecision(…, null, null)` removes a registration.

## 2026-11-04 — REST, SSE and SOAP read tokens by one rule
[[TASK-709]]. REST passed a `Basic …` `Authorization` value whole as the token, and SSE stopped at one, so a valid
`?token=` was refused (measured). An `Authorization` header now yields a token only under its scheme (default `Bearer`),
and otherwise the next source is tried. The query-token name matches exactly on all three (SSE matched any case). New
`AuthenticationService.TokenFromAuthorizationHeader` / `TokenFromQueryString` hold both rules. `SoapAuthenticationService`
is `IDisposable`.

## 2026-11-04 — JSON and XML stores write atomically and destroy only their own files
[[TASK-721]]. A failed JSON save left an empty file (measured on the single, separate and batch stores), and an XML batch
save deleted every batch before writing any. Each file is now written through the new `Birko.Helpers.AtomicFile` (temp
file, then move). A separate or batch store's `Destroy` threw `IOException` when anything else was in its directory; it
now leaves that, and the directory. Loaders skip a null record (six threw), and the async JSON stores read the disk
once, not on every call while empty. Found: sync and async JSON separate stores use different directories ([[TASK-811]]).

## 2026-11-03 — MQTT sends work on the default 3.1.1 connection
[[TASK-711]]. Every `SendAsync` on an MQTT 3.1.1 connection, the default, threw `Feature UserProperties requires MQTT
version 5.0.0` (measured against MQTTnet's broker; Symbio's device commands among them): the headers always went as a
user property. On 3.1.1 none is sent now; a `CorrelationId`, `ReplyTo`, `GroupId`, `Custom` header or foreign
`ContentType`, which only one could carry, is refused. Before `ConnectAsync` the settings' protocol decides a
`TimeToLive`, and a null message is `ArgumentNullException`.

## 2026-11-03 — Outbox marks carry the claim; a stale reclaim is won once
[[TASK-710]]. Two processors reclaiming one stale SQL outbox row both published it, and a slow processor whose
entry was reclaimed put it back to `Pending` under the new holder or a `Published` row back to `Pending`
(measured). Each claim and mark is now one guarded update. **Breaking:** `MarkPublishedAsync(OutboxEntry)` and
`MarkFailedAsync(OutboxEntry, …)` take the claimed entry (it carries the new `ClaimToken`), and
`GetPendingAsync(batchSize, maxAttempts)` takes `OutboxOptions.MaxAttempts`, so reclaims count against it.
Measured on SQLite, PostgreSQL and SQL Server.

## 2026-11-03 — Tenant middleware clears the tenant in a finally
[[TASK-708]]. `Birko.Data.Tenant`'s `TenantMiddleware` cleared the tenant after the pipeline with no `finally`, and
cleared it even when it had set none. On an `ITenantContext` that is not `AsyncLocal`-backed, a downstream throw
left the tenant set and a no-tenant request discarded an outer one (measured; `TenantContext` showed neither). It
now clears what it set, in a `finally`.

## 2026-11-03 — Redis and MongoDB credentials reach the server whole
[[TASK-707]]. A comma in a Redis password started a new option (measured: `x,allowAdmin=true` turned admin mode on),
and a MongoDB password `p@ss/w?rd` made the server `ss` and the database `w`. `RedisConnectionManager` now connects
with the new `RedisSettings.GetConfigurationOptions()`; `GetConnectionString()` refuses a `,` in the password, user or
client name, which a connection string cannot carry. MongoDB percent-encodes user name, password, database,
`authSource` and `replicaSet`. Measured live on both.

## 2026-11-03 — SQL aggregates refuse names that are not columns
[[TASK-706]]. An aggregate query's group-by field, source, time column and ORDER BY key reached the SQL text as
written when they named no property (measured on SQLite: `SUM(length(Name))` and `ORDER BY random()` ran), and an
interval that did not parse went into `time_bucket('…')` as written (measured live on TimescaleDB). Each is now
resolved against the table's columns or refused with `ArgumentException`; the interval is parsed and rendered as seconds.
Time buckets are TimescaleDB's: other SQL providers refuse them with `NotSupportedException` (they failed at the
database). One of `TimeBucketInterval` / `TimeColumn` alone is refused, as the in-memory aggregation already did.

## 2026-11-02 — Login sessions: a row per signed-in device
[[TASK-805]], for Symbio TASK-1035. `UserLogin` held one refresh token, so every sign-in, refresh or tenant switch
signed the other devices out, and the token was stored in plain text. New `UserSession` (Birko.Models.Users) and
`UserSessionService`: SHA-256 of the token on the row, rotation on every refresh as a claim (two tabs at once: one wins,
nothing revoked), a rotated token presented again revokes the session, the tenant kept on the row while the user is a
member and the app's hook agrees. Logout of one device or everywhere. An old `UserLogin.RefreshToken` is redeemed once
onto a session; nobody is signed out at the upgrade. `UserSessionMapping` in Birko.Models.Users.SQL. Birko.Models.Users
now imports Birko.Data.Stores (every consumer aggregator already does). Measured on SQLite.

## 2026-10-30 — Birko.Xaml keeps a parity list with Birko.Web
[[TASK-793]], [[TASK-794]] (FEATURE-021). New `Birko.Xaml.Avalonia/PARITY.md`: one row per Birko.Web component and per
Birko.Web.Shell file, saying where it
stands on the desktop (built, themed, form field only, needs a theme, missing, or skipped with the reason). A test
fails when a web component has no row, when a row's component is gone, or when a skip gives no reason; another
([[TASK-795]]) fails when a desktop control the list names does not exist, or a "needs a theme" one already has one. Without the
Birko\Web checkout it skips. Eight components are skipped on purpose (tour, gallery, segmented, button group, toolbar,
empty, skeleton, stale banner); chat stays missing, as a desktop agent chat may want it.

## 2026-10-28 — GraphQL compiles beside WebSocket
[[TASK-780]]. An aggregator importing both `Birko.Communication.GraphQL` and `Birko.Communication.WebSocket` failed
with CS0118: a bare `WebSocket` in the GraphQL namespace bound to the sibling `Birko.Communication.WebSocket`
namespace. Now written `System.Net.WebSockets.WebSocket`; a test-side namespace probe keeps it from coming back.

## 2026-10-28 — OpenID Connect sign-in with Google and Microsoft
[[TASK-778]], for Presenter. New `Birko.Communication.OAuth.OpenIdConnect`: `OpenIdSignIn` runs the sign-in (PKCE,
nonce, a state bound to the browser) and returns a status. `IdTokenValidator` checks the `id_token` against the
provider's published keys. Google and Microsoft factories. The framework now owns OIDC sign-in (EPIC-020's boundary,
moved by the user); who may sign in stays in the app. New package `Microsoft.IdentityModel.JsonWebTokens` 8.*: CPM
consumers add it. [[TASK-779]]: a PKCE code exchange now also sends the client secret, which Google and Microsoft require.

## 2026-10-26 — The Birko.Xaml diff viewer is framed as on the web
[[TASK-776]] (FEATURE-020 D6, changed). `JsonDiffViewer` now sits in `b-json-diff`'s card: a bordered, rounded card, a
header bar with a line under it, a padded body; side-by-side panes stay a gap apart. On by default; `IsFramed = false`
turns it off for a host that frames the viewer itself. Asked for by the FinStat desktop tester. Signed off in the Gallery and the tester.

## 2026-10-26 — Birko text boxes mask passwords, show placeholders and selections
[[TASK-768]]. The Birko Avalonia `TextBox` template passed its presenter only the text, so every password field showed
its value (the FinStat tester's "Private Key"), no placeholder showed, selections were not drawn, and a long value ran
out of the box. It now passes what Avalonia's own template does, with a watermark and a scroll viewer.

## 2026-10-26 — Birko.Xaml compares JSON and XML as the web does
[[TASK-770]] (FEATURE-020). New `Birko.Xaml.Core.Diff`: `JsonDiff.Diff(a, b, options)` ports Birko.Web.Core's `diffJson`
for the FinStat desktop tester: changes by path, a merged tree and counts, with ignore, normalize and array pairing.
Both engines run one set of shared vectors (`Birko.Web.Core/src/diff/diff-vectors.json`,
[[TASK-769]]); all 39 JSON cases pass on both. New `diff-parity.yml` runs the C# side in CI.
`XmlTree.ToTree` / `ToLines` read XML as the web does ([[TASK-771]], 37 cases). Birko.Xaml.Avalonia's new `JsonDiffViewer`
shows the result as `b-json-diff`'s tree or side by side ([[TASK-772]], [[TASK-773]]); new `TagInput` ports `b-tag-input`, and the
Form's Tags field uses it, so a duplicate tag is refused ([[TASK-774]]). `Expander` takes `b-accordion`'s look ([[TASK-775]]). Signed off in the Gallery.

## 2026-10-24 — A translation model can derive from a log model
[[TASK-767]]. `IEntityTranslation.UpdatedAt` is now `DateTime`, as on `AbstractLogModel` (decided by the user), so a
model on a log model implements it by inheritance (Symbio's `TenantEntity`). **Breaking:** `EntityTranslationModel` and
your own models declare `DateTime`. An older SQL table reports `UpdatedAt` nullability drift, and a NULL there fails the
read (measured on MySQL); fill it with an `UPDATE` (README). Measured on all four SQL providers.

## 2026-10-24 — RegisterFromAssembly skips open generic mappings
[[TASK-766]]. `ModelMapRegistry.RegisterFromAssembly` threw on any assembly holding `EntityTranslationMapping<TTranslation>`:
it instantiated every `IModelMapping<>` type, and an open generic cannot be. A consumer compiling
Birko.Data.Localization.SQL into its own assembly could not boot (Symbio). Open generics are now skipped; register them
closed with `LocalizationSqlMappings.Register<TTranslation>(registry, table)`.

## 2026-10-21 — SMTP sends keep their timeout and say whether to retry
[[TASK-675]]. `SmtpEmailSender` ignored `EmailSettings.Timeout` on async sends (Symbio measured 2000 ms taking 4096 ms).
The whole send now returns at the deadline as a `Transient` failure; the caller's cancellation still throws. New
`MessageResult.FailureKind` (Transient / Permanent / Unknown), set from the SMTP reply code and inner exception.
Measured with a real `SmtpClient` against a stub server. Symbio can drop its linked-CTS and reclassification workarounds.

## 2026-10-21 — A decorator's retry no longer poisons the caller's unit
[[TASK-697]]. A slug decorator over a localized store with `SqlLocalizedWriteBoundary`, in your `SqlUnitOfWork`, retried
a refused write successfully, yet your commit threw `TransactionRollbackOnlyException`. Measured on PostgreSQL and SQL
Server. A write declared retried (`RetryableWrite.IsDeclared`) now runs in a savepoint: a failure is undone and your
unit stays committable. New `SqlSavepoint`. MongoDB and RavenDB have no savepoints and still refuse the commit.

## 2026-10-21 — The 500-GUID chunk budget is measured off SQL

[[TASK-701]]. A broad match on a translated field (2 200 of 3 300 entities) was counted, paged and deleted live on
MongoDB, ElasticSearch, RavenDB and Cosmos DB. Each also took 10 000 GUIDs in one query. The budget stays 500
everywhere: nothing refuses it, and a chunk query costs 4–181 ms of operations taking 0.3–2.6 s. New shared
`BroadMatchContract`. EPIC-022 is done.

## 2026-10-21 — ElasticSearch runs filters on translated fields

[[TASK-703]]. Every filter on a translated field threw `NotSupportedException` on ElasticSearch: the localized wrappers
render `x.Guid != null && guids.Contains(x.Guid.Value)`, and the translator refused the nullable `.Value`. It now reads
`x.Nullable.Value` on the entity's own member as that member's field. Measured live; found by [[TASK-701]].

## 2026-10-20 — RavenDB: localized writes in one session, and stores join a unit of work

[[TASK-700]]. New `RavenLocalizedWriteBoundary.For(entityStore, translationStore)` (Birko.Data.Localization.RavenDB):
on one database, both stores write into one cluster-wide session, so a failed translation write discards the entity
write. A `RavenDbUnitOfWork` now publishes its session; an async store on its database in the same flow joins it. A
race surfaces at save and is re-run once. Measured on RavenDB 7.2. Cosmos DB stays best effort: a batch holds one
container's partition.

## 2026-10-20 — RavenDB: updates inside a unit of work work on cluster-written documents

[[TASK-702]]. An update inside a `RavenDbUnitOfWork` of a document a unit of work had written failed at commit with
`ClusterTransactionConcurrencyException`. The stores evicted the loaded document and stored yours, which lost its
cluster guard. They now copy your values onto the loaded document: public fields and properties with any setter.
Measured on RavenDB 7.2, async and sync, single and collection. Found while building [[TASK-700]]'s RavenDB boundary.

## 2026-10-20 — MongoDB: localized writes in one transaction, and stores join a unit of work

[[TASK-700]]. New `MongoLocalizedWriteBoundary.For(entityStore, translationStore)` (Birko.Data.Localization.MongoDB):
on one database of a replica set, a failed translation write rolls the entity write back. A `MongoDbUnitOfWork` now
publishes its session, so a store on its database in the same flow joins it, as on SQL. A failed joined write makes
`CommitAsync` throw `TransactionRollbackOnlyException`. Measured: a race inside a transaction is a write conflict, never
a duplicate key, and is re-run once. New `AmbientSession<TSession>` and `IMongoConnectedStore`. RavenDB follows.

## 2026-10-20 — Birko.Data.Localization.MongoDB: the translation indexes

[[TASK-699]]. New project. `LocalizationMongoIndexes.EnsureAsync(store)` creates the unique key over `(EntityGuid,
EntityType, FieldName, Culture)` and the `ValueHash` index, idempotently. Measured live: a value lookup went from a
`COLLSCAN` to an `IXSCAN`. A race against a writer that does not derive the key Guid (TASK-698) left two rows without
the key index and one with it. A collection already holding a duplicate is refused. Async store only.

## 2026-10-20 — Translation races leave one row on every provider

[[TASK-698]]. A new translation row's Guid is derived from its key (`LocalizedTranslationRows.KeyGuid`), so a racing
writer's create is refused and retried as an update on every store, not only behind SQL's unique key. Measured live on
InMemory, JSON, XML, MongoDB, ElasticSearch, RavenDB and Cosmos DB, where a race used to store two rows. ElasticSearch
and RavenDB re-read by Guid through the new `IAsyncRealtimeReadStore`. Old rows are untouched. **Breaking:** a soft-delete-wrapped
translation store is refused, and so is a tenant-scoped one over shared entities. `ISoftDeleteStoreWrapper` moved to the
`Birko.Data.Stores` namespace.

## 2026-10-20 — PostgreSQL retries a unique refusal inside a caller's transaction

[[TASK-694]]. The slug and default decorators and the translation upsert run the write they retry through
`RetryableWrite`. Beneath them, a SQL store runs it in a savepoint where a refusal aborts the transaction
(`AbortsTransactionOnError`, PostgreSQL), so the re-check and the retry run in it. Measured live: PostgreSQL now retries
in place, as SQL Server does, and MySQL still refuses. Other writes take no savepoint (decided by the user): one doubled
a write's cost inside a transaction.

## 2026-10-20 — Fluent HasPrecision / HasScale reach a decimal, and are refused on a string

[[TASK-692]]. Both were accepted and dropped: a decimal got `(22,6)`, and a string's `HasPrecision(n)` stayed `LONGTEXT` /
`NVARCHAR(MAX)`. Now a decimal gets them, and any other type is refused. **Breaking:** a string's length is `HasMaxLength(n)`,
and `ApplyToDatabase` throws on a string `HasPrecision`. The framework's 74 such calls were converted, so those columns get
their declared length; existing tables report drift until altered. WorkoutTracker converted; FisData.Stock skipped (decided
by the user). Measured on MySQL.

## 2026-10-20 — Grants.SQL's lookup indexes are buildable on MySQL and SQL Server

[[TASK-693]]. `GrantSqlIndexes.EnsureAsync` threw on both: the indexed `ResourceType` and `Email` were `LONGTEXT` /
`NVARCHAR(MAX)`, which neither can index. The mappings now declare the three indexes, so schema-ensure creates them and
bounds those columns at 255. Measured live on PostgreSQL, MySQL and SQL Server. An older MySQL or SQL Server table must
have the two columns altered first (README).

## 2026-10-20 — A fluent column can belong to several indexes

[[TASK-695]]. Call `HasIndex` / `HasUniqueIndex` once per index, and a column joins each with its own order and
uniqueness. Before, a second call replaced the first silently, and `HasUniqueIndex` made a later index on the column
UNIQUE. One index twice on a column is refused. New `FieldDescriptor.Indexes`; `IndexName` and the rest read the first.
Split from [[TASK-693]], which needs `ResourceType` in two Grants.SQL indexes.

## 2026-10-20 — Broad matches on translated fields run in chunks

[[TASK-686]]. A filter on a translated field matching more than 500 entities in its translation sets runs as several
queries over at most 500 GUIDs each. It used to be one `IN` / `NOT IN` list, refused by SQL Server past about 2 100
parameters. Reads concatenate, counts sum, ordered pages sort in memory, and updates and deletes cover every chunk. A
plain `IStore` inner store keeps one query up to 2 000 GUIDs and refuses beyond. Measured with a 2 200-entity match on
all four providers. **Breaking:** the wrappers' `RewriteFilter` is no longer visible to subclasses.

## 2026-10-20 — A unique refusal inside a caller's transaction stays typed

[[TASK-685]]. Inside a `SqlUnitOfWork` on PostgreSQL, a slug or default decorator's refused write threw the raw
`25P02` error: the refusal aborts the transaction, so the re-check failed. The re-check now runs through
`StoreException.ProbeAfterRefusal(Async)`, and the caller gets `StoreUniqueViolationException` naming the failure.
Measured live: SQL Server retries in place; MySQL's snapshot hides the other commit, so the refusal stands. Savepoints
that would let PostgreSQL retry are [[TASK-694]]. Sync decorators that swallowed a failed re-check now surface it the
same way.

## 2026-10-20 — MySQL holds the translation key

[[TASK-684]]. `EntityTranslationMapping` bounds `EntityType` and `FieldName` to 128 and `Culture` to 85, through the
fluent length [[TASK-691]] made work. The key is 1 508 bytes on MySQL utf8mb4, so MySQL now creates it. Measured live on
all four providers. Inside a caller's transaction a MySQL key race surfaces the typed violation. Tables made before
this keep 255-character columns and are reported; the README has the `ALTER` remedy.

## 2026-10-20 — Fluent HasMaxLength reaches the DDL

[[TASK-691]]. `ModelMapRegistry.ApplyToDatabase` applies `HasMaxLength`. It was accepted and dropped. A string
becomes the bounded column `[MaxLengthField]` gives, and the fluent value wins. A `byte[]` is bounded likewise, and any
other type is refused. An index-key column keeps its declared length instead of 255. New
`DataBase.RegisterMaxLength`. Groundwork for [[TASK-684]]. `HasPrecision`/`HasScale` followed in [[TASK-692]].

## 2026-10-20 — Localized writes: the entity and its translations in one transaction

[[TASK-683]]. Wrappers and `EntityTranslations` take an optional `ILocalizedWriteBoundary`. With
`SqlLocalizedWriteBoundary.For(entityStore, translationStore)` and both stores on one SQL database, a failed
translation write rolls the entity write back. It joins your `SqlUnitOfWork`, and in its own transaction re-runs a
write once after a key race (PostgreSQL). Measured on SQLite, PostgreSQL, SQL Server and MySQL. Other pairings are best
effort. A failed delete cleanup throws `TranslationCleanupException` listing the GUIDs. New `ISqlConnectedStore`.

## 2026-10-20 — IEntityTranslations: explicit, batched translations

[[TASK-682]]. New `IEntityTranslations<T>`, with `AddEntityTranslations<T>()`, works on a given culture rather than the
ambient one. Get one language for a list, every language of one entity, set, remove, find an entity by value, check
uniqueness (`exceptEntityGuid`) and localize loaded entities. Lookups use the wrappers' fallback: an untranslated
product is found by its base slug, and `ExistsAsync` counts it. The default culture is refused by `SetAsync`. Build it
on the unlocalized entity store; a localized wrapper is refused. Measured on SQLite, PostgreSQL, SQL Server and MySQL.

## 2026-10-20 — Translation writes are batched

[[TASK-690]]. Saving translations costs one read of the existing rows per 500 entities, then at most one bulk delete,
update and create. It used to be a read and a write per field, per entity: a collection create of 3 products with 2
fields made 6 reads and 6 creates. Deletes by a list or filter are one filter delete per 500 entities, and a filter
update reads the matched translations once. If the unique key refuses the batch, the keys are re-read once and another
writer's rows are updated. A filter update that fails part way keeps the translations it wrote (decided by the user).
Measured on SQLite, PostgreSQL, SQL Server and MySQL. Groundwork for [[TASK-682]].

## 2026-10-19 — Filters on translated fields fall back to the base value and look up by hash

[[TASK-681]]. On a non-default culture, an entity with a translation matches on it, and one without matches on its base
value (SH-M070). `==` and `IN` read only matching rows through an indexed `ValueHash` (SHA-256, SH-M082), and
`values.Contains(x.Field)` is now supported. Measured on SQLite, PostgreSQL, SQL Server and MySQL. On SQL Server and
MySQL the fallback follows the collation. **Breaking:** `IEntityTranslation.ValueHash`, and table names are now at most 50
characters. The large `IN` list is [[TASK-686]].

## 2026-10-19 — Translations can be any model, with a unique key on SQL

[[TASK-680]]. The localization wrappers take any `IEntityTranslation` model, such as a tenant entity. The two-parameter
names still mean `EntityTranslationModel`. New `Birko.Data.Localization.SQL` maps the table with a unique key on
`(EntityGuid, EntityType, FieldName, Culture)`. A save refused by the key is retried as an update. Measured live: one row
on SQLite, PostgreSQL and SQL Server. In a PostgreSQL transaction the refusal aborts it, and the typed exception surfaces.
MySQL cannot hold the key ([[TASK-684]]). The value index moved to [[TASK-681]] (decided by the user). TASK-679's batch is
now measured.

## 2026-10-19 — Localized list reads fetch translations in batches

[[TASK-679]]. A list read on a non-default culture costs one translation read per 500 entities, not one per entity.
A page of 48 products cost 48 extra queries. `LocalizedTranslationRows.ReadMany` + `Apply` serve list reads, the
in-memory sort and single reads. Sorting by a translated field still loads the whole matching set (stated limit). The
batch size is unmeasured on SQL until [[TASK-680]] maps the translation model.

## 2026-10-19 — Localization low triage: declarations validated, the four-part key, Destroy cleans up

[[TASK-194]]. 10 low findings: 8 confirmed, 2 narrower; SH-L087 handed to [[TASK-681]]. Decided by the user:
- A localizable field must be a public read/write string property. Anything else throws when the wrapper is built.
  TASK-498's increment refusal could no longer fire and was removed.
- Translation rows match on `(EntityGuid, EntityType, FieldName, Culture)`, so another type's row is left alone.
- An unknown order-by property throws on the in-memory path, as `OrderByHelper` does.

`Destroy` also deletes this type's translation rows, `Init` initialises the translation store, and negative paging throws.

## 2026-10-19 — Localization triage: untranslatable filters refused, translations saved after the write

[[TASK-168]]. 14 medium findings, all confirmed (SH-M076 narrower); 4 handed to EPIC-021, SH-M083 spawned as [[TASK-683]].
- A filter that reads a translated field in a form the analyzer cannot translate (`||`, `!`, chained or static calls,
  column-to-column) throws `NotSupportedException`. It used to test the default-culture column silently.
- `Update(filter, Action)` shows the action the translated values and writes only the fields it changed, after the
  inner write. Measured: an update of a non-localized field overwrote the Slovak translations with English text.
- A `null` field removes its translation. Rows are stamped `typeof(T).Name`, keyed by the GUID the store returned.
  `StringComparison` is honoured, and in-memory sorting collates with the current culture.

## 2026-10-18 — The SQL cached store invalidates again after a transaction commits

[[TASK-669]]. During a transaction, a reader outside it could cache the pre-commit rows until they expired. New
`AmbientSqlTransaction.OnCommitted` registers work on a transaction. `SqlUnitOfWork` and the bulk stores' own
transactions run it once after the commit and drop it on rollback. A failing callback is recorded in
`SubscriberFailures` (`AfterCommit`), never thrown. A transaction committed by its caller has no owner to run it.

## 2026-10-18 — An agent run reports how it ended

[[TASK-660]]. New `RunWithOutcomeAsync` / `ContinueWithOutcomeAsync` / `ResumeWithOutcomeAsync` return an `AgentRunResult`.
Its outcome is Completed, LlmFailed (with the classified `LlmFailure`), NotConfigured, MaxIterationsReached, Truncated,
MissingToolCall, StoppedByHook or UnexpectedStop, so callers no longer match `"Error:"` text. `RunAsync` and the other
two old methods are unchanged (decided by the user).

## 2026-10-18 — Messaging options TASK-174 refused are honoured where a transport can

[[TASK-668]].
- TimeToLive works in memory and on MQTT 5 (new `MqttSettings.ProtocolVersion`).
- PrefetchCount is Redis's read batch and in-memory's handlers in flight; MQTT still refuses it.
- The distributed bus applies `RetryPolicy` and `DeadLetterOptions` through the new `IRedeliveryCapability`: a re-send in
  memory, a reclaim on Redis. MQTT refuses them, and Priority stays refused (decided by the user).

## 2026-10-18 — OwnerAccess: one owner-or-admin rule; Security.AspNetCore imports Communication.AspNetCore

[[TASK-541]]. `OwnerAccess.CanAccess(caller, owner, seesEverything)` covers Guid and string owners; a missing identity
never matches, and a denial is 404. `OwnedCrudResults` decides through it, and `ICurrentUser.CanAccess(owner, viewAll)`
wraps it. **Breaking for aggregators:** importing Birko.Security.AspNetCore now also needs Birko.Communication.AspNetCore
(decided by the user). Symbio, DraCode, FisData.Stock.Angular and GrantsSmoke must add it.

## 2026-10-18 — The WebSocket proxy forwards sub-protocols

[[TASK-569]]. `MapWebSocketProxy` offers the client's requested sub-protocols upstream, in the client's order, and
accepts the client with the upstream's choice. Measured: a client asking for one (`graphql-transport-ws`, `mqtt`) was
accepted with none, and refused the handshake.

## 2026-10-18 — Birko.Communication.SSE.AspNetCore: SSE results with heartbeat and terminal stop

[[TASK-540]]. New project. `SseResults.Stream` streams a `ChannelReader` or `IAsyncEnumerable` as SSE. It sends
proxy-friendly headers and a `: heartbeat` when idle, and stops after a terminal item. A disconnect ends it, and an owned
subscription is always disposed. Frames come from `SseEvent`, and `KeyedEventBroadcaster` feeds it directly.

## 2026-10-18 — Opt-in loopback-only auth bypass

[[TASK-522]]. `BirkoSecurityOptions.LoopbackBypass` with `UseBirkoLoopbackBypass()` lets local tools call a loopback-only
server without a token. It decides from the addresses Kestrel actually bound. Measured: DraCode's rule, read from the
configured URLs, bypassed while bound to `[::]`. Unknown or wildcard binds enforce, and the host refuses to start if the
bypass is enabled without its middleware.

## 2026-10-18 — GitHub web sign-in helpers; OAuthClient survives GitHub's 200 errors

[[TASK-521]]. New `IOAuthStateStore` (single-use, expiring, browser-bound sign-in state), `IOAuthCodeExchanger`,
GitHub web-flow settings and `GitHubUserClient`. Measured: GitHub answers errors with HTTP 200, so `OAuthClient` threw
`KeyNotFoundException` on a bad code and on the first device-flow poll (Copilot sign-in). It now asks for JSON and reads
a 2xx `error` as an error, and a borrowed HttpClient is no longer reconfigured.

## 2026-10-18 — client_credentials tokens can be shaped; a scope claim reads as permissions

[[TASK-520]]. `TokenEndpointHandler.ShapeClientCredentialsToken` sets a service account's subject and extra claims
without replacing the grant; registered claims are refused. `ClaimsCurrentUser` splits a `scope` permission claim on
spaces too (RFC 6749 §3.3), so `"a b"` reads as two permissions. Commas still work, and other claims are unchanged.

## 2026-10-18 — Birko.Security.OAuth.Server.AspNetCore: MapOAuthServer

[[TASK-519]]. New project, from DraCode's `OAuthEndpoints.cs`. `MapOAuthServer()` maps `/token`, `/device_authorization`,
`/device/approve`, `/authorize` and an opt-in `/register`. They take form or Basic client credentials and return RFC 6749
errors, and `GrantHandlers` lets the app take over a grant. Fixed against DraCode: no `no-store`, `invalid_client` sent
as 400, Basic not form-decoded or a malformed one ignored, and `/register` refusing its own `client_type`.

## 2026-10-18 — WebSocketCommandRouter: the server half of WsClient.request

[[TASK-539]]. New in Birko.Communication.WebSocket. It routes `{ type, id, data }` to a handler by command name and
replies `response` or `error`. Every reply carries the request id, including errors (DraCode's dropped it, so clients
timed out). `RunAsync` handles requests concurrently over the capped receive. An exception's message is not sent
unless `ExposeExceptionMessages`.

## 2026-10-18 — OAuth server stores ship, and single use is enforced by the store

[[TASK-518]]. New `Birko.Security.OAuth.Server.InMemory` and `.SqLite` provide all five stores and a DI extension.
SQLite keeps client lists and refresh claims as JSON columns. Measured: concurrent redemptions of one code or one refresh
token each issued several pairs. New `TryRedeemAsync` / `TryRevokeAsync` claim atomically in the shipped stores; custom
stores keep a read-check-write default. A lost rotation fails only that request (decided by the user).

## 2026-10-18 — OAuth server issues tokens for a federated sign-in

[[TASK-517]]. `TokenEndpointHandler.IssueForSubjectAsync(clientId, subject, scope, claims)` gives a subject who signed in
elsewhere (e.g. `github:42`) the server's own token pair. The refresh token renews through the normal grant, with
rotation and reuse detection. Extra claims ride on `RefreshTokenRecord.Claims` (new; stores must persist it), so every
refresh re-issues them. Registered claims are refused.

## 2026-10-18 — Caching low triage: TTLs validated, nulls on Redis, a fenced lock

[[TASK-184]]. 17 low findings: 16 confirmed (2 already fixed by TASK-169), 1 narrower. Decided by the user:

- A zero or negative TTL is refused on every backend (`CacheEntryOptions.Validate`).
- Redis stores a null and returns it as a hit, as MemoryCache does.

Every cache throws after `Dispose`. MemoryCache takes an optional `TimeProvider`. The Redis stampede lock releases
only its own token. SQL cache keys name the entity type.

## 2026-10-18 — Caching triage: the SQL cache hands out copies; Redis and Hybrid fixes

[[TASK-169]]. 14 medium findings: 13 confirmed, 1 found fixed. One half was spawned as [[TASK-669]].

- `CachedAsyncDataBaseBulkStore` caches a JSON copy and caches a not-found row on Redis too.
- Reads inside a transaction bypass that cache, and every write, including `DestroyAsync`, invalidates even when
  cancelled. Invalidating after the commit is TASK-669.
- HybridCache lets the caller's cancellation through, and a removed key is not backfilled from L2.
- Redis scans its own database on every primary (`RedisConnectionManager.GetServers()`).

## 2026-10-18 — Event bus and messaging low triage: unused options refused until implemented

[[TASK-174]]. 29 low findings. **Decided by the user:** options no transport honours are refused
(`NotSupportedException`, through the new `Birko.MessageQueue.TransportSupport`) and will be implemented in
[[TASK-668]]: `QueueMessage.TimeToLive` on MQTT and in-memory (Redis honours it), a non-zero `QueueMessage.Priority`
anywhere, a non-default `ConsumerOptions.PrefetchCount` anywhere, and `DistributedEventBusOptions.RetryPolicy` /
`DeadLetterOptions` (now `null` by default; the bus constructor refuses a value). No consumer repo set any of them.

**Breaking, compile-time:** `DistributedEventBusOptions.RetryPolicy` and `DeadLetterOptions` are nullable.
**Behaviour:** `AddDistributedEventBus` always registers its hosted service (it reads `AutoSubscribe` at start); a
redelivery now carries `x-delivery-count` (Redis reclaim, in-memory requeue), so `EventContext.DeliveryCount` is real;
`RedisConsumer.PollError` is public; MQTT handlers each get a copy of the message; `ICorrelatedEvent` lets any event
carry correlation; `InMemoryOutboxStore` / `OutboxEventBus` take an optional clock.

## 2026-10-18 — Event bus and messaging triage: transports refuse what they cannot honour, dedup is at-least-once

[[TASK-155]]. 24 medium findings in `event-bus-and-messaging`. Four decisions by the user change what consumers see:

- **A new Redis consumer group starts at the stream's tail** unless `ConsumerOptions.FromBeginning` (it started at
  `0-0` and replayed the whole stream). A message published before the group exists is not delivered to it: set
  `FromBeginning` for a group that must see the backlog.
- **Transports refuse what they cannot honour** (`NotSupportedException`): MQTT `ManualAck`, `FromBeginning`,
  `GroupId` and `RejectAsync(requeue: true)`; a `QueueMessage.Delay` on MQTT and Redis (it was published at once).
- **The distributed bus retries an unknown event type** (the callback throws, so the transport redelivers it), and
  reports a corrupt message through the new `DistributedEventBus.MessageDropped` before acking it.
- **Deduplication is at-least-once:** a handler failure releases the reservation, so a redelivery runs again.

**Breaking, compile-time:**

| Member | Old | New |
|--------|-----|-----|
| `IDeduplicationStore` | `Exists`, `MarkProcessed`, `TryMarkProcessed` | + required `ReleaseAsync(Guid, CancellationToken)` |
| `DistributedEventBusHostedService` ctor | `(IEventBus, IServiceProvider, options)` | `(DistributedEventBus, IServiceProvider, options)` |

**Also:** the outbox composed over the distributed bus starts (it threw at startup); the distributed consume path
applies `IEventScopeAccessor`; a publish with no handlers runs the pipeline; an outbox shutdown is not a failed
attempt; `EventStoreEventBus` puts the appended-but-unpublished events in the exception's
`Data[UnpublishedEventsKey]`; Redis reclaims on a busy stream, retries a setup blip, acks every entry of a repeated
message id; MQTT keeps several handlers per filter and releases them properly, and a throwing connection-event
subscriber no longer stops reconnect; the in-memory transport keeps a failed ManualAck message requeueable, removes a
disposed consumer's handlers, and a delayed send outlives the caller's token (an already-cancelled call now throws).

## 2026-10-18 — Background-jobs low triage: Delay honoured, opt-in purge, PostgreSQL lock waits

[[TASK-175]]. 24 low findings: 19 confirmed, 3 narrower, 2 refuted; 21 fixed or covered, 2 waived in part.
- `Delay` on an enqueued job is honoured on every backend (it ran at once), and the in-memory queue refuses a duplicate
  id and hands out copies.
- **Opt-in purge, decided by the user:** `JobQueueOptions.PurgeInterval` (null = off) purges by `RetentionPeriod`.
- Executor and scheduler: the executor checks a stored job type before building it, and a sub-second recurring job
  fires at its rate.
- PostgreSQL locks wait for the timeout, and a derived connector (e.g. TimescaleDB) now locks.

## 2026-10-18 — Elasticsearch job queue records an outcome reported right after the claim

[[TASK-667]]. **Regression from TASK-158**, measured live: its guarded transitions were `update_by_query` calls, which
match the search index, so a job completed or failed within ~1 s of its claim was still indexed Pending and the outcome
was dropped; Cancel cancelled a running job. `AsyncElasticSearchStore.UpdateIfAsync` (realtime GET, write conditioned
on `_seq_no`) now carries the claim and every transition, and `GetAsync` reads realtime.

## 2026-10-18 — A SQL view built concurrently keeps its aggregates

[[TASK-666]]. Seen on CI: a view loaded by several threads at once could render `COUNT(Orders.Guid) AS OrderCount` as
`"Orders".Guid AS CustomerId`, because a build took a field from the cache by source column name while another build
had just filled it. Every build now comes from the view's attributes alone.

## 2026-10-18 — Every job queue reclaims a job its worker abandoned

[[TASK-664]]. Only SQL did: on the eight other backends a worker that died between dequeue and complete left the job
Processing forever. Each queue now takes a `claimTimeout` (default 30 min, `JobReclaim.DefaultClaimTimeout`) and offers
such a job again, to one worker, or buries it as Dead when its attempts are spent. On Redis claimed jobs are kept in a
`processing:{queue}` set for this.

## 2026-10-18 — RavenDB job queue claims each job once; the store gains a compare-and-set

[[TASK-665]]. Measured live: a cancel racing a claim let both win (3 of 3 runs), and a job was claimed twice. The
RavenDB store has no native filtered update, so TASK-158's "guarded" update ran as a possibly stale index query and an
unconditional write. `AsyncRavenDBStore.UpdateIfAsync` loads by id and saves with optimistic concurrency; the queue's
claim and transitions use it, as Cosmos does since TASK-661.

## 2026-10-18 — Redis job queue: every transition is one script, and priority dominates

[[TASK-663]]. Measured live: a Cancelled, Completed or Dead descriptor was dequeued and run, a cancel raced a claim
and both won (5 of 5 runs), racing Complete / Fail left a job in two status sets, and priority spanned under 1 ms of
score. Enqueue, dequeue, Complete, Fail and Cancel are each one guarded Lua script; due jobs move to a ready set ranked
by priority, then age (decided by the user: as on every backend). Jobs stored before are still served.

## 2026-10-18 — Cosmos DB job queue claims each job once; the store gains a compare-and-set

[[TASK-661]]. Measured on the emulator: 6 concurrent dequeuers claimed 6 jobs 24 times (4 distinct), Cancel cancelled a
running or completed job and answered true, and Fail rescheduled an unclaimed job. `AsyncCosmosDBStore.UpdateIfAsync`
is a compare-and-set on the item's ETag (a lost race re-reads and re-checks); claim, Complete, Fail and Cancel use it.

## 2026-10-18 — BREAKING: a job's MaxRetries is nullable; 0 means no retries everywhere

[[TASK-662]]. `JobDescriptor.MaxRetries` is `int?`: `null` = the queue's `RetryPolicy`, `0` = no retry, on all nine
backends (0 used to mean "the policy" on InMemory, JSON and RavenDB). An old SQL `MaxRetries NOT NULL` column refuses a
null budget and is reported as drift. Fixed on the way: a MongoDB `$set` of a `Guid` threw, so the MongoDB job queue
could not claim on a real server. Details: CHANGELOG.

## 2026-10-18 — BREAKING: JobDescriptor.MaxRetries is nullable; 0 means no retries everywhere

[[TASK-662]] (SH-M003, decided by the user 2026-10-18). A job's `MaxRetries` of `0` meant "use the queue's
`RetryPolicy`" on InMemory, JSON and RavenDB and "no retries" on SQL, MongoDB, Elasticsearch, XML, Cosmos DB and Redis.
It is now `int?`: `null` = the queue's policy, `0` = no retry (dead on the first failure), `n` = `n` attempts, on all
nine backends, the SQL reclaim included. `RetryPolicy.MaxRetriesFor(int?)` is the one producer every queue asks.

| Member | Old | New |
|--------|-----|-----|
| `JobDescriptor.MaxRetries` | `int`, default `3` | `int?`, default `3` |
| backend models' `MaxRetries` | `int`, default `3` | `int?`, no default (a stored null reads back as null) |
| `RetryPolicy.MaxRetriesFor(int?)` | — | new |

**Behaviour change:** a job enqueued with `MaxRetries = 0` on InMemory, JSON or RavenDB used to follow the policy; it is
now dead on its first failure. Use `null` for the policy. Code reading `descriptor.MaxRetries` as an `int` needs `?? `.

**SQL column:** a `__BackgroundJobs` table created earlier has `MaxRetries NOT NULL`. It still takes every non-null
budget, refuses a null one, and `DetectDrift` reports it as `NullabilityMismatch` (measured on SQLite). Making it
nullable is the operator's step: SQL Server `ALTER COLUMN MaxRetries INT NULL`, MySQL `MODIFY MaxRetries INT NULL`,
PostgreSQL / TimescaleDB `ALTER COLUMN "MaxRetries" DROP NOT NULL`, SQLite a table rebuild.

**Fixed on the way (MongoDB):** `PropertyUpdate.Set` of a `Guid` threw "System.Guid cannot be mapped to a BsonValue"
under driver 3.x, so the MongoDB job queue could not claim a job on a real server (its tests ran on an in-memory
double). A set value is now written with the member's own serializer; a null is `BsonNull`. Measured live.

## 2026-10-18 — Background-jobs triage: guarded transitions, loops that survive, one lock per provider

[[TASK-158]]. 21 medium findings: 12 fixed and 9 spawned ([[TASK-661]] Cosmos, [[TASK-662]] nullable `MaxRetries`,
[[TASK-663]] Redis, [[TASK-664]] reclaim).
- `CompleteAsync` / `FailAsync` now act only on a claimed job, as guarded updates.
- A stopped processor still records a finished job, and one failed enqueue no longer kills the scheduler.
- Lock providers refuse a second name, and SQL unlocks on dispose (a pooled MySQL session kept the lock).

## 2026-10-18 — Birko.BackgroundJobs.Hosting: AddBackgroundJobs and the hosted services

[[TASK-538]]. New project, from Symbio's version. `AddBackgroundJobs` is idempotent and keyed on the processor, so a
durable queue registered first is kept. `AddRecurringJob<TJob>` reaches the scheduler that runs. A follower node still
runs its loop and takes over. Each job resolves from its own DI scope, and shutdown waits only as long as the host
allows. Symbio's three lessons are tests.

## 2026-10-18 — LLM provider and agent low-finding triage

[[TASK-173]]. 31 low findings: 27 confirmed, 4 refuted; 22 fixed, 3 already fixed, 1 spawned ([[TASK-660]]: telling a
run's outcomes apart).
- SSE parsing follows the grammar, and a negative retry count still sends once.
- The agent refuses zero iterations and counts a response once.
- Tools resolve paths one way, report no matches explicitly, and keep a timed-out command's output.

## 2026-10-18 — LLM provider and agent triage: robust parsers, honest tool failures

[[TASK-160]]. 20 medium findings: 19 confirmed and 1 narrower. Each was reproduced red, and 18 are fixed here.
- OpenAI-style parsers survive `null` error, tool-call and usage fields, and read `finish_reason`. A `length` stop is
  `max_tokens` and does not run a truncated tool call.
- Every built-in tool's failure starts with `Error:`. `run_command` reports a non-zero exit, `search_code` honours
  allowed paths and times out a runaway regex, and `ask_user` lets cancellation through.
- `AgentFactory` is thread-safe. `AgentOptions.Merge` copies only what the other instance set.

## 2026-10-18 — Conversation checkpoints restore what the agent built; a trim keeps tool pairs

[[TASK-535]]. `ConversationCheckpoint` saves a conversation and restores it in the agent's in-memory shapes, so
`ResumeAsync` sends it as it would a live one. `ConversationTrimmer` keeps the first user message and never orphans a
tool_result. Measured: `MessageText.From` read a `JsonElement` content (a plain deserializer's output) as ""; it reads it now.

## 2026-10-17 — One process runner; Birko.VersionControl.Git with agent git tools

[[TASK-534]]. `Birko.Helpers.ProcessRunner` drains stdout and stderr together and kills the process tree on a timeout.
The caller's cancellation throws. `RunCommandTool` uses it, and a cancelled command no longer reports "timed out". New
`Birko.VersionControl.Git`: `GitService` and the git agent tools. Its merge check (`git merge-tree`, git 2.38+) never
touches the working tree, as DraCode's trial merge did.

## 2026-10-17 — KeyedEventBroadcaster: live per-key event streams

[[TASK-533]]. New in Birko.EventBus, for streaming a run's events to SSE and WebSocket clients. `Publish` never blocks.
Each subscriber has a bounded drop-oldest buffer and counts what it dropped, and every event carries a per-key sequence.
Measured: DraCode's version could deliver sequence 6 before 5 under concurrent publishers (red 3/3); it now writes
under the lock.

## 2026-10-17 — FieldCipher and InMemorySecretProvider in Birko.Security

[[TASK-532]]. `FieldCipher` encrypts a stored value with an HKDF-derived key. Its envelope names the key id, so masters
rotate, and it authenticates the caller's associated data, so a value moved to another row does not decrypt. A missing
or short master throws at construction. `InMemorySecretProvider` serves local and configuration-seeded secrets.

## 2026-10-17 — A failed LLM call says why, and a cancelled one throws

[[TASK-531]]. `LlmResponse.Failure` carries the kind, HTTP status, Retry-After and `IsTransient`. The provider base
classifies it once, on every provider, from the status, never the text. Measured: a cancelled call came back as an
error response; it now throws `OperationCanceledException`. **Breaking:** `ErrorCategory` on plan steps and task
records is an enum. Copilot's streaming 401 refresh now runs.

## 2026-10-17 — A failed LLM call says why: LlmResponse.Failure, classified once

[[TASK-531]]. `LlmResponse.Failure` (`LlmFailure`: kind, HTTP status, Retry-After, `IsTransient`, `Category`) is set on
every error response, by `LlmProviderBase` from the status and the exception type, on every HTTP provider, sync and
streaming. It replaces matching the error text: DraCode's `ErrorClassifier` matched `"500"` and `"timeout"` in
unrelated text and called an exhausted quota transient. A 429 with `insufficient_quota` is `Billing`, permanent.

**Behaviour change — a cancelled call throws.** Measured on Ollama and Z.AI: a provider answered the caller's
cancellation with `StopReason = "error"` and "A task was canceled", so an agent appended an empty assistant turn and a
retry policy saw an error. Every provider now lets `OperationCanceledException` propagate when the caller's token is
cancelled; `HttpClient`'s own timeout is still an error response (`Timeout`, transient).

**Fixed on the way:** `GitHubCopilotProvider`'s streaming 401 refresh never ran (it tested a response the streaming
connect never returns for a non-success status); it now refreshes once and retries.

**Breaking — `ErrorCategory` is typed (Birko.AI.Orchestration).**

| Member | Old | New |
|--------|-----|-----|
| `AgentTaskRecord.ErrorCategory` | `string?` | `Birko.AI.Models.ErrorCategory?` |
| `ImplementationStep.ErrorCategory` | `string?` | `Birko.AI.Models.ErrorCategory?` |
| `ImplementationStep.Fail` | `(string? error = null, string? errorCategory = null)` | `(string? error = null, ErrorCategory? errorCategory = null)` |
| `ImplementationStep.RetryOrFail` | `(string? error, string? errorCategory, bool retryable)` | `(string? error, ErrorCategory? errorCategory, bool retryable)`, plus `RetryOrFail(string? error, LlmFailure failure)` |

Migration: the compiler points at every assignment of a string (CS0029) and every string argument (CS1503). Pass
`ErrorCategory.Transient` / `.Permanent`, or `response.Failure` to the new overload. `ErrorCategory` has DraCode's
names and order (`Transient = 0`, `Permanent = 1`), so a value stored by name or by number reads back. Birko.AI.Orchestration
now imports Birko.AI.Contracts, as the dependency graph already drew it; every consumer importing it already does.
Source-compatible additions: `LlmResponse.Error(message, failure = null)`, an optional `HttpMessageHandler` on the
Claude, OpenAI, Azure OpenAI, Gemini, GitHub Copilot and OpenAI-compatible providers (a test seam, as Ollama and Z.AI had).

## 2026-10-17 — Birko.AI.Resilience.Data: breaker state and LLM usage persist on any store

[[TASK-530]]. New project. `StoreCircuitBreakerStore` and `StoreUsageRepository` implement the two resilience interfaces
over any `IAsyncBulkStore<T>`. Nothing implemented them before, so every restart closed an open circuit. Usage totals are
computed by `AggregateAsync`, and a store that cannot aggregate is refused. A breaker `Reset` now persists. **Breaking:**
both interfaces take a `CancellationToken`, and `GetTotalSpendAsync` adds a provider filter (CHANGELOG lists the signatures).

## 2026-10-17 — Birko.AI.Resilience.Data: circuit breaker state and usage persist on any store

[[TASK-530]]. New project. `StoreCircuitBreakerStore` and `StoreUsageRepository` implement `ICircuitBreakerStore` and
`IUsageRepository` over any `IAsyncBulkStore<T>`; nothing implemented either before, so DraCode's breaker ran with no
store and every restart closed an open circuit. Usage totals are one `AggregateAsync` each, and a store that does not
aggregate is refused at construction. `ProviderCircuitBreaker.Reset` / `ResetAll` now persist (measured: with a store,
a reset circuit came back Open on the next `LoadPersistedStateAsync`).

**Breaking — `ICircuitBreakerStore` and `IUsageRepository` (Birko.AI.Resilience) take a `CancellationToken`.**

| Member | Old | New |
|--------|-----|-----|
| `ICircuitBreakerStore.LoadAllAsync` | `()` | `(CancellationToken ct = default)` |
| `ICircuitBreakerStore.SaveAsync` | `(CircuitBreakerState state)` | `(CircuitBreakerState state, CancellationToken ct = default)` |
| `IUsageRepository.RecordUsageAsync` | `(UsageRecordEntity entity)` | `(UsageRecordEntity entity, CancellationToken ct = default)` |
| `IUsageRepository.GetTotalSpendAsync` | `(DateTime from, DateTime to)` | `(DateTime from, DateTime to, string? provider = null, CancellationToken ct = default)` |
| `IUsageRepository.GetProjectSpendAsync` | `(string projectId)` | `(string projectId, CancellationToken ct = default)` |
| `IUsageRepository.GetUsageByProviderAsync` | `(DateTime from, DateTime to)` | `(DateTime from, DateTime to, CancellationToken ct = default)` |
| `IUsageRepository.GetUsageByProjectAsync` | `(string projectId, DateTime from, DateTime to)` | `(..., CancellationToken ct = default)` |

Migration: an implementer adds the parameters; the compiler points at every implementation (CS0535, or CS0539 for an
explicit one such as DraCode's `SqlUsageRepository`), or the implementation is replaced by `StoreUsageRepository`
(DraCode TASK-128). Callers compile unchanged. `ProviderCircuitBreaker.LoadPersistedStateAsync` and
`CostTrackingService.RecordUsageAsync` / `CheckBudgetAsync` / `GetUsageSummaryAsync` / `GetProjectUsageAsync` gained an
optional `CancellationToken` (source-compatible).

## 2026-10-17 — Cosmos migrations work on any client serializer

[[TASK-659]]. Measured live: on a plain `CosmosClient` (the SDK's Newtonsoft serializer), `RenameField`, `UpdateDocuments`,
`DeleteDocuments` and `CopyData` threw on their first read, because they typed results as `JsonElement`. Reads now stream and
parse with System.Text.Json. `CopyData` upserts each document's raw JSON (exact, and checked), and a renamed value is
written as plain values. Birko's own client was unaffected.

## 2026-10-17 — A failed RavenDB commit ends the unit of work

[[TASK-658]]. Measured live: after a cluster-wide conflict the unit of work stayed active and every retry hit the same
conflict, and after a cancelled commit a retry wrote the changes late. A failed commit now releases the session, and the
rollback after it is a no-op, as on every other backend (TASK-325, TASK-578). To retry, begin again.

## 2026-10-17 — Birko.Health.Security.Grants: a health check for grants that grant nothing

[[TASK-654]]. New project. `StaleGrantHealthCheck(store, table)` reports the stored grants whose role or resource type the
`GrantRoleTable` no longer declares. Since TASK-641 they grant nothing, so a role renamed in configuration quietly removed
access. Degraded with the count and up to 50 descriptions, Degraded when the store cannot be read, Healthy with none,
never Unhealthy. The admin grant is ignored; nothing is revoked.

## 2026-10-17 — A DateTime keeps its sub-second digits on MySQL and SQL Server

[[TASK-656]]. Measured live: MySQL stored a `DateTime` to the second (`DATETIME`), and SQL Server rounded it to ~3.33 ms
because SqlClient infers a `datetime` parameter, though the column was `DATETIME2`. Exact-value filters matched nothing and
writes within a second tied. MySQL columns are now `DATETIME(6)`, and SQL Server binds `DATETIME2`. An existing MySQL
`DATETIME` column is reported as drift; widening it with `ALTER … MODIFY … DATETIME(6)` is the operator's step.

## 2026-10-17 — A migration's DropField drops the field; a DropIndex that cannot drop refuses

[[TASK-655]]. Measured live: on MongoDB, RavenDB, Cosmos DB and ElasticSearch `DropField` left every document carrying the
field, and ElasticSearch and Cosmos `DropIndex` did nothing, yet the migration was recorded. `DropField` now removes the field
from every document (on ElasticSearch the mapping keeps it until a reindex). Cosmos `DropIndex` drops by name; ElasticSearch
and InfluxDB `DropIndex` refuse, as their `CreateIndex` does. Cosmos `RenameField` on a plain client: [[TASK-659]].

## 2026-10-17 — SQL connection strings quote their credentials on every provider

[[TASK-653]]. **Security.** Measured live: on SQL Server, MySQL, PostgreSQL and TimescaleDB a password ending `;Server=evil`
moved the connection to that host, `;Encrypt=False` dropped TLS, and a `;` or quote broke the connection. Every provider
now composes through its driver's builder, with one producer shared by the settings type and the connector's
`RemoteSettings` path. Key spellings follow the builders (`Data Source`, `Connect Timeout`, MySQL `SSL Mode`).

## 2026-10-17 — MongoDB, Cosmos DB and InfluxDB units of work end the boundary on every outcome

[[TASK-578]]. Measured live: MongoDB never disposed its session after a commit or rollback, a refused Cosmos batch threw
`InvalidOperationException` and a throwing one stayed active, and a failed InfluxDB write kept its points for a retry to
re-send. Each now releases what it holds, a refused Cosmos batch is a `UnitOfWorkException`, and the rollback after a
failed commit is a no-op, as on SQL and Elasticsearch. RavenDB: [[TASK-658]].

## 2026-10-17 — The async SQL model repository takes its connector type

[[TASK-576]]. **Signature change:** `AsyncDataBaseModelRepository<T>` is now `AsyncDataBaseModelRepository<TConnector, T>`,
as the sync one is. Measured: it checked for `AsyncDataBaseBulkStore<AbstractConnector, T>`, which by generic invariance no
provider store is, so it refused every store (no caller could have used it). It now exposes `Connector` and the init hooks.

## 2026-10-17 — The distributed event bus gives each message its own DI scope

[[TASK-566]]. Measured: a handler with a scoped dependency threw on every delivery under `ValidateScopes`, and at startup
in `AutoSubscriber`; otherwise every message shared one root-owned dependency that was never disposed. Each delivered
message now resolves its handlers from its own scope, disposed after dispatch, as `InProcessEventBus` does (TASK-565).
Discovery asks `IServiceProviderIsService` and builds no handler.

## 2026-10-17 — Spec-regen cleanup: ambiguous fields, address headers, index settings

[[TASK-651]]. Fixed from the 2026-10-16 spec regeneration. A `DictionaryRuleContext` field matching two keys only ignoring case now throws instead of taking the first. `RuleSet.Rules` copies the list it is given, and `RuleGroup.Rules = null` is refused. `GetClientIpAddress` returns only a parsed address: `unknown` in X-Forwarded-For had been returned as the IP. An ES `CopyData` with `{}` is a plain copy. `ByName("guid")` is the Guid key. ES index settings refuse negative numbers. Mongo text-index fields compare as a set. `[ViewField]` is not a column on a mapped model.

## 2026-10-17 — A partial index is declared through IndexDefinition

[[TASK-636]]. `IndexDefinition.WhereNotNull` / `WhereNull` declare a partial index. MongoDB creates it, reads it back
and compares it for drift; on MongoDB, `IDefaultMarker`'s unique index no longer has to be created by hand. SQL carries
the predicates; RavenDB, Cosmos DB and ElasticSearch refuse them. Drift reports `PredicateDiffers`.

## 2026-10-17 — Tenant sync refuses an unscopable TenantGuid; Cosmos partition path and index verbs agree

[[TASK-650]]. Measured: a run scoped to one tenant read every tenant's rows when `TenantGuid` was not a `Guid`; it now
refuses. Cosmos treats an empty `PartitionKeyPath` as `/id` at creation too. Its index verbs agree on an unregistered
name, and a read no longer creates the registry container. The ElasticSearch Init NRE was refuted (unreachable).

## 2026-10-17 — Save of a soft-deleted entity is refused; Restore brings it back

[[TASK-649]]. Measured: `Save` fell through to a create of the same Guid, which InMemory, SQLite and PostgreSQL refused as
a duplicate key ("use Update or Save"). It now throws `EntitySoftDeletedException`, and `Restore` / `RestoreAsync` on the
soft-delete wrapper is the explicit way back.

## 2026-10-17 — An ElasticSearch reindex reports a cancellation as one

[[TASK-648]]. Measured: NEST answers a cancelled request with an invalid response, so every cancelled reindex came back
`Failed`. `IndexManager` and the reindex calls now rethrow the cancellation. An alias reindex cancelled before the swap
removes its new index; one cancelled after it succeeds with a `CleanupError`.

## 2026-10-17 — Sync versions a written side as stored, asks Custom without a pair, reports a failure once

[[TASK-647]]. Measured: every SQL provider and MongoDB read `UpdatedAt` back with another precision or Kind, so an item
written by sync read as changed next run, and the lossy copy overwrote the precise source. Written sides are now read
back before their version is recorded. Custom is asked about an item with no recorded pair. Every failure reaches
`result.Errors` and `OnError` once. MySQL / SQL Server precision itself is [[TASK-656]].

## 2026-10-17 — Rule `Between` and `In` no longer round a fractional value

[[TASK-645]]. Measured: `Qty Between 10.5..20` selected Qty 10 at the store and `Qty In [10.6]` selected 11, while
the in-memory evaluator compared exactly. Each bound and candidate now goes through the comparison TASK-171 fixed,
so both engines agree.

## 2026-10-17 — ElasticSearch refuses a comparison it cannot translate instead of testing existence

[[TASK-644]]. Measured: `x.Text == x.Text.Trim()` and `x.Owner.Name == x.Text` ran as "Text is missing", because an
untranslatable operand looked like `null`. Only an operand that refers to no parameter is a null comparison now;
anything else throws `NotSupportedException`.

## 2026-10-17 — InfluxDB field renames and ElasticSearch index checks no longer report false success

[[TASK-642]], [[TASK-643]]. Measured: an InfluxDB migration calling `RenameField` or `DropField` was recorded as
applied having changed nothing; both now refuse. The ElasticSearch schema builder read an unreachable cluster as
"index absent" and never checked its create or delete; it now throws. Other backends' `DropField` is [[TASK-655]].

## 2026-10-17 — Repository gaps TASK-162 left

[[TASK-646]]. Measured: an async repository's `UpdateAsync` / `DeleteAsync` with no store reported success, while
every other call refuses. `AddRepository<TRepository>(store)` threw unless given a lifetime, because its default was
`Scoped`, which it refuses; the default is now `Singleton`. The sync bulk ViewModel delete now prunes its hashes.

## 2026-10-17 — A grant whose role was retired grants nothing instead of throwing

[[TASK-641]]. Measured: one stored grant with a retired role made the user's checks of that resource, every check of
the type for a type-wide grant, and every listing of the type throw. It now grants nothing (fail closed). Owners may
replace or remove it. `StaleGrantDetector.FindAsync` lists such grants; a health check over it is [[TASK-654]].

## 2026-10-17 — RavenDB migrations cannot rewrite their RQL through a name

[[TASK-640]]. Measured live: `DropCollection("Accounts' WHERE Name = 'b")` deleted only `b`, and an update key or
`RenameField` name could write another field. A collection now reaches RQL as one escaped literal, so `O'Brien` works,
and a field name must be a plain dotted path, as filter fields already were.

## 2026-10-17 — A filter on a Persistent or Auto SQL view works

[[TASK-639]]. Measured on all four SQL providers: every filtered read and count of a Persistent view, and of an Auto view
once it existed, failed. The WHERE named the source column (`Persons.Name`), which the view does not have; the attribute
`[View]` path too. `DataBase.ResolveViewConditions` now renames conditions to the view's columns in the view funnels,
beside the sort-key resolution.

## 2026-10-17 — A soft-deleted row no longer blocks the next default or slug

[[TASK-638]]. Measured on all four SQL providers: after a soft delete, the next promotion and the next create of the same
slug were refused (`StoreUniqueViolationException`), because the deleted row kept its marker and slug while every probe read
through SoftDelete. A soft delete now retires a default (`IsDefault` false, marker null) on every path. A slug stays
reserved until hard delete: the probe asks beneath SoftDelete, so the new row gets `widget-2`.

## 2026-10-16 — ObjectTree can hide null members

[[TASK-652]]. A model class shared by several API products showed the fields a product does not return as `null`
leaves, which read as if the API had sent them. `ObjectTree.HideNullMembers` (default off) leaves out null object
properties, dictionary entries and JSON fields; array items stay, since `[i]` is their identity. Header counts match
what is shown. The nodes stay the real objects, so `SelectedValue` still serializes.

## 2026-10-16 — Migrations take a model's property names on PostgreSQL

[[TASK-637]]. The data migrator and `RenameField` quoted column names, so on PostgreSQL `"Name"` missed the folded column
`name` (42703), and a `[NamedField]` property failed everywhere. Columns are now bare, resolved through the loaded model
(`DataBase.MigrationColumn`), and a name that is not a plain identifier is refused.

## 2026-10-16 — An entity can live in a database schema

[[TASK-272]]. `[Table("Events", Schema = "reporting")]` (also DataAnnotations and `ToTable(name, schema)`), and settings
`Schema` as the connection default. PostgreSQL, TimescaleDB and SQL Server store `reporting.Events`; MySQL and SQLite store
`reporting__Events`. Every statement goes through `TableIdentifier`, the one producer; without a schema the SQL is
unchanged. View names and the migrations history table stay in the default schema.

## 2026-10-16 — Concurrent slug and default writers: the storage refuses, the decorator retries

[[TASK-632]]. Measured: two concurrent creates of "widget" ended in an unhandled duplicate, and two promotions left two
defaults. A unique refusal is now `StoreUniqueViolationException` (a `StoreException`) on create and update, on every
provider. The slug wrappers retry with the next suffix. A model opting in with `IDefaultMarker` gets one default; the
last writer wins. Stores without unique indexes stay best effort. MongoDB partial indexes: [[TASK-636]].

## 2026-10-16 — An ElasticSearch reindex started without waiting is pending, not a success

[[TASK-560]]. `Reindex(…, waitForCompletion: false)` reported `Successful` with 0 documents for a copy that had only
started, and refreshed a target still being written. It now returns `IsPending` with the `TaskId` to follow
(`GET _tasks/{id}`), and `Success` is false. A start answered with no task id is a failure.

## 2026-10-16 — Views answer in the view's names on every backend, and count their rows

[[TASK-151]]. Measured: RavenDB view indexes read an empty collection, and a join index did not compile. An
ElasticSearch grouped view returned no rows. Cosmos DB and ElasticSearch left renamed fields null, and grouped counts
counted documents. Filters, sorts and keys now use view properties everywhere. Refused: RavenDB OnTheFly, Cosmos DB
Persistent, joins on Cosmos DB and ElasticSearch, and filters on aggregates. A SQL offset without a limit now skips.

## 2026-10-15 — A composed store chain keeps aggregation, transactions and settings

[[TASK-631]]. A store wrapped by `StoreWrapperBuilder` lost every interface but `IAsyncBulkStore<T>`, and `GetInnerStore()`
skipped soft-delete and tenant scope. Every decorator now forwards aggregates with its own scope. A transaction context
and settings reach the raw store through `StoreChain.SetTransactionContext` / `SetSettings`.

## 2026-10-15 — SQL joins: a condition is never dropped, a `[View]` without `connect:` is an inner join

[[TASK-626]]. A CROSS join's ON was not rendered, and Cross was the default, so `Join.Create(a, b, cond)` and every
`[View]` declared without `connect:` returned the cartesian product. A conditionless join was skipped. A join given
conditions is now Inner by default; Cross with conditions, and Inner/Left without, are refused.

## 2026-10-15 — Migrations: back-dated migrations run, filters refuse what they cannot express, nothing reports false success

[[TASK-152]]. A migration added below the current version never ran; a rollback ran `Down` for unapplied ones. `$in` was
equality and null matched nothing on SQL. Every backend now shares one filter reader, refuses unknown operators, and
reads null as MongoDB does. InfluxDB, ES, RavenDB and Cosmos report what they cannot do. RavenDB/Cosmos indexes are built.

## 2026-10-15 — Index drift on MongoDB, RavenDB and Cosmos DB, and a health check for it

[[TASK-635]]. `IndexDeclarationDriftDetector` compares the `IndexDefinition`s a host declares with a store's index manager:
`Missing`, `ColumnsDiffer`, `UniquenessDiffers`, or not compared. `IndexDeclarationDriftHealthCheck` is in the new
`Birko.Health.Data.IndexManagement`. Fixed on the way: a MongoDB text index read as fields `_fts`, `_ftsx`, and a RavenDB
lookup of an absent index threw instead of answering null.

## 2026-10-15 — Cosmos DB index manager: indexes answer by their name; Unique refused

[[TASK-628]]. A Cosmos policy has no index names, so `ExistsAsync("IX_Code")` was false for the index just created, and a
composite could never be dropped. Names now live in a `__birko_indexes` registry container; the policy stays the truth.
`Unique` is refused, as are `Sparse` and `ExpireAfter`. Measured: on `/id` partitioning, a unique key rejects nothing.

## 2026-10-15 — A migration that forgets `Build()` fails instead of being recorded

[[TASK-627]]. `CreateIndex(...).WithField(...)` without `Build()` emitted nothing, and the runner recorded the migration
as applied. Every runner now fails it with a `MigrationException` naming each unbuilt chain, before recording. The rule
holds on all six providers, for collections too, even where `CreateCollection` creates eagerly.

## 2026-10-15 — Security: forwarding headers from trusted proxies only; `?token=` only where a header cannot be set

[[TASK-165]]. **BREAKING behind a proxy:** a token binding's address came from `X-Forwarded-For` written by anyone; set
`TrustedProxies`. `?token=` was read on every request; it is now WebSocket, `text/event-stream` and
`QueryTokenPathPrefixes`. JWT validation always checks iss/aud and accepts repeated claims. Vault and Key Vault keys
cannot leave their path; Key Vault lists every page.

## 2026-10-15 — ElasticSearch mapping drift produces its repair

[[TASK-634]]. `store.PlanMappingRepairAsync()` turns mapping drift into requests a host sends: one `PUT _mapping` adding
the declared fields the index lacks; type changes (a reindex) and undeclared fields are listed. Measured: old documents
read the new fields as defaults. MongoDB and RavenDB need no plan; an old document reads new properties as defaults.

## 2026-10-15 — Rules and validation: exact numbers, safe rule reloads, validated filtered updates

[[TASK-156]]. In memory, distinct longs and decimals compared equal through double, and "007" equalled "7". Editing a
`RuleSet` while it was evaluated threw; `Rules` is now a copy-on-write `RuleList`. `Range(-50, 150)` on a double threw,
a nested `RuleFor` threw on a null parent, and the validating bulk store skipped validation on filtered updates.

## 2026-10-15 — One rule-to-LINQ translator

[[TASK-144]]. `RuleSpecification` had its own copy of `RuleExpressionConverter`, and the two drifted both ways. The
converter is now the only one, with the specification's safety rules and its own nested fields. String `Equal` is plain
`==` (what stores translate), so it is case-sensitive at the store and case-insensitive in memory. A typed entity's
unknown or unreachable field now matches nothing in memory too (`IRuleContext.HasFixedFields`).

## 2026-10-15 — Schema drift produces its repair SQL

[[TASK-633]]. `connector.PlanRepair(typeof(T))` turns a drift report into statements a host reviews and runs itself:
`EnsureColumns`' own ADD for a missing column (its `DEFAULT` fills the existing rows), a rename for a case-only mismatch,
and every other drift listed with why. `Requirements` says what the connection needs: a SQLite decimal ADD needs
`SqLiteDecimal.Register` (the `sqlite3` CLI refuses it). Prerequisite of Symbio TASK-932.

## 2026-10-15 — BREAKING: the tenant sync provider runs the shared sync engine

[[TASK-630]]. `TenantSyncProvider` was a 1,107-line copy of the engine that had drifted in eleven ways. It is now
`TenantSyncProvider<TStore, T, TKnowledge>`: tenant resolution and predicates, over `AsyncSyncProvider`. Each tenant's
knowledge is kept apart by a tenant-qualified scope, in any knowledge store. The RavenDB and CosmosDB knowledge stores
now implement the engine's interface (RavenDB verified live); their tenant API and `ISyncKnowledgeStore` are gone.

## 2026-10-15 — Sync: deletions propagate, unchanged items are skipped; Mongo and ES knowledge work

[[TASK-157]]. Measured: a deletion after a synced round was re-created, and a first-sync local item was deleted by
the second run. The engine now decides on a recorded pair and compares versions. The Mongo knowledge store could not
run at all (two `_id`s), and over ElasticSearch the engine never found its knowledge. Interface-bound filter members
now keep their mapping. **Migration:** drop a pre-TASK-219 `MongoSyncKnowledgeItem` collection.

## 2026-10-15 — Store decorators: soft-deleted rows are not found, one default per filtered write

[[TASK-159]]. An update could resurrect a soft-deleted row, and a filtered soft delete checked no filter, so a null
soft-deleted every row. A `PropertyUpdate` setting `IsDefault` over N rows left N defaults. The slug probe could keep a
slug another row held. A versioned update of a missing row was a conflict, not not-found, so `Save` threw. `StoreWrapperBuilder`
now refuses `IVersioned`. An interface member's `[NamedField]` is honoured in a SQL SET. Races: [[TASK-632]].

## 2026-10-15 — A SQL bulk write commits all of its items or none

[[TASK-629]]. Outside a transaction, `Create` / `Update` / `Delete` of a collection committed item by item, so a failure
at item k left items 0..k-1 written. It is now one transaction, rolled back on any failure or cancellation. Inside an
existing boundary it joins, as before. A collection update still writes its stored items and reports the missing ones.

## 2026-10-15 — Repositories: no store, no silent success; the locator keeps one store per key

[[TASK-162]]. A repository with no store answered every call as if it had worked. It now throws (plain and ViewModel).
The locator's default key never matched its `Destroy`, ignored a second store on a cache hit, and destroyed the store
under a sibling. `AddRepository(store, lifetime)` takes only Singleton. ViewModel paged reads are ordered.

## 2026-10-15 — Tenant isolation: tenant-scoped bulk writes check the caller's filter; the header guard is enforced

[[TASK-161]]. Through the tenant bulk wrapper, a null filter deleted every row of the tenant. Tenant repository
registration always built the non-bulk wrapper, and its async form accepted no async repository. **BREAKING:**
`AddBirkoSecurity` now refuses to start without `UseBirkoTenantHeaderGuard()`, unless `RequireTenantHeaderMatchesClaim =
false`. The tenant sync provider's 11 divergences are [[TASK-630]].

## 2026-10-15 — Rule specifications agree with the in-memory evaluator; paging orders totally

[[TASK-171]]. A `RuleSpecification` threw for `IsNull` on an `int` or `>` on a string, matched nothing for a Guid or
enum given as text, parsed numbers in the host's culture, and rounded `10.7` to `11`. A null `Contains` matched every
row. Composites now evaluate through their operands. Paging sorts by the caller's order, then `Guid`, and never sends
a negative offset. Three engine divergences are now [[TASK-144]].

## 2026-10-15 — Filtered bulk writes: an unconfigured SQL store refuses, a vanished row is skipped

[[TASK-170]]. A SQL store with no settings answered every delete, update and read as done; it now throws on first
use. An empty `PropertyUpdate` rewrote every matched row on the portable path. A row deleted mid-`Update(filter,
action)` aborted the loop halfway; it is skipped. Two `Set`s of one property are last-wins on SQL too, and a nested
`Set` is refused. Atomic bulk writes by default are [[TASK-629]].

## 2026-10-15 — Schema and index metadata: 19 medium defects fixed

[[TASK-154]]. A `char` or `byte`-enum column threw on every read or write, and a get-only property broke every read.
An inherited `[IndexedField]` created the index on one table only. The index managers misreported uniqueness,
direction and other schemas. `LoadTable` returns no null (throws; `TryLoadTable` for null), and ElasticSearch index
management no longer reads a failed request as "absent". Spawned [[TASK-627]] and [[TASK-628]].

## 2026-10-15 — Filter translation: 18 medium defects fixed on SQL and ElasticSearch

[[TASK-153]]. `25 > x.Age` returned the other rows, `IsNullOrEmpty` matched nothing, `StartsWith("A_1")` matched
`A21`, and a `Between` rule lost its upper bound. All are measured against real databases and fixed. Every LIKE now
declares `ESCAPE '!'`. A CASE bool test is `(col = '1')`, the form all four providers accept. An ElasticSearch store
given foreign settings throws instead of answering empty. Join rendering is [[TASK-626]].

## 2026-10-15 — The event-tenant bridge refuses a tenant context it cannot see

[[TASK-328]]. With `AddTenantContext*`, the bridge read `Tenant.Current` while the app set its tenant on a separate
`TenantContext`, so every tenant event was dispatched across ALL tenants, silently. The first resolve of the bridge now
throws unless the app's `ITenantContext` is the same object. `AddBirkoSecurity` (scoped `_ => Tenant.Current`) passes.
`AllTenantsDispatches` records each all-tenants dispatch by event source. System events still widen.

## 2026-10-15 — SQL attributes from another assembly keep their values

[[TASK-577]]. In the split-aggregator layout, attributes from a second compilation of `Birko.Data.SQL` are rebuilt by
name. The rebuild read `MaxLength`, `Precision` and `Scale` as properties, though they are fields, so a
`[MaxLengthField(64)]` column was unbounded and `decimal(18,4)` lost its precision. It also skipped `[UtcField]`, making
an instant a wall clock. All values are now read, and an attribute the build cannot rebuild throws.

## 2026-10-15 — A SQL filter comparing two columns finds its rows

[[TASK-574]]. `x.A == x.B` (any operator) parsed both sides into one condition, the right overwriting the left with no
value bound: `B = NULL`, zero rows, no error, on every SQL provider. `x.A.Date == x.B.Date` did the same as `DATE(B) =
NULL`, and on SQL Server failed outright. Both operands are now rendered; `==` / `!=` between nullable columns are
null-safe, as C# is. A `.Date` of one column against another throws `NotSupportedException`: no portable SQL form.

## 2026-10-15 — A stale SQL job is reclaimed by exactly one worker

[[TASK-575]]. A reclaim updated `WHERE Status = Processing`, the status it writes, so two workers could both reclaim and
run one job, and the Dead burial overwrote a job its slow worker had completed (both measured). Reclaim and burial now
also require `LastAttemptAt < staleBefore`.

## 2026-10-15 — Birko.Health.Data.ElasticSearch: a health check for mapping drift

[[TASK-624]]. New project. `ElasticSearchMappingDriftHealthCheck` runs one `DetectMappingDriftAsync` probe per store
([[TASK-621]]): Degraded on drift or on a store it could not ask, Healthy only for what it verified. Its own project
because `Birko.Health.Data` stays dependency-free.

## 2026-10-15 — Schema drift reports a declared index the table lacks

[[TASK-622]]. Drift compared columns only. Measured on all four SQL providers: a dropped index, or a unique one made plain,
read clean. `SchemaDriftReport.IndexDrifts` now reports `Missing` / `ColumnsDiffer` / `UniquenessDiffers`, read through
each provider's index manager. The health check counts them separately. Also fixed: `MSSqlIndexManager.ListAsync`
always threw on SQL Server (a `tinyint` read with `GetInt32`).

## 2026-10-15 — BREAKING: Create never overwrites; a key-less SQL model is keyed by its Guid

[[TASK-567]]. SQL stored a second row with the same Guid, RavenDB overwrote, and JSON/XML bulk upserted. Every provider
now refuses a create of a stored Guid with `StoreException` ([[TASK-625]] unified MongoDB, CosmosDB and ES). A
key-less SQL model's `Guid` is its `PRIMARY KEY`. A fluent key replaces it, and declared composites are untouched.
On a TimescaleDB hypertable it is left out (user decision). **Migration** for existing tables: CHANGELOG (drift reports `KeyMismatch`).

## 2026-10-15 — ElasticSearch stores report mapping drift

[[TASK-621]]. An index is mapped once and never revisited, so a model changed later queries an index mapped for the
old one. Measured: a member made `[Keyword]` over a `text` index matched nothing, silently. `DetectMappingDriftAsync()` /
`DetectMappingDrift()` compare the store's index descriptor (the one it creates the index with) against the live mapping:
`Missing`, `Unexpected`, `TypeMismatch`. The health check is [[TASK-624]].

## 2026-10-15 — Schema drift reports a column whose nullability differs from the model

[[TASK-620]]. `DetectDrift` compared types only. Measured on all four SQL providers: a column made nullable where the
model says NOT NULL, or the reverse, read clean. It is now `ColumnDriftKind.NullabilityMismatch`, read from each catalogue
(`birko_nullable`) against `IsNotNull`. Key columns are skipped. **Expect new drift** on tables created by hand, or
altered with a `MODIFY` / `ALTER COLUMN` that dropped `NOT NULL`.

## 2026-10-15 — An ElasticSearch `PropertyUpdate` Set of null stores null

[[TASK-501]]. The update script bound a null as `""`, so a string stored `""`, and a nullable number or date failed the
mapping: a 400 that, before [[TASK-502]], silently dropped the whole update. A null is now a literal `null`. The script
resolves its field through `StoredFieldName`, so a mapped member is written where it is read. A non-property selector
throws `ArgumentException`.

## 2026-10-14 — ElasticSearch filtered writes throw instead of reporting a partial write

[[TASK-502]]. `Update(filter, PropertyUpdate)` and `Delete(filter)` discarded the by-query response. Measured: three
concurrent increments over 3,000 documents all "succeeded" and left 1,000 increments of 9,000, and a racing delete left
2,432 rows. A version conflict now throws `StoreConcurrencyException` (`Applied`, `Conflicts`). Another failure or a
timeout throws `StoreException`. The job queue treats a conflicted claim as a lost race.

## 2026-10-14 — InfluxDB `RemoveMigration` removes the record

[[TASK-618]]. The delete predicate named the tag `name`, a keyword in InfluxDB's delete grammar (a 400). The client's
`Delete` Task was never awaited, and a catch swallowed the error besides, so every downgrade reported success and left
the migration recorded as applied. The key is quoted, the call awaited, and a refused delete now throws.

## 2026-10-14 — InfluxDB migrations can record what they apply

[[TASK-617]]. The bookkeeping bucket was `_migrations`, and InfluxDB 2 refuses names starting with `_`, so
`InfluxMigrationStore.Initialize()` failed on every fresh server. It is now `birko_migrations`, overridable through the
store and runner constructors, and a name starting with `_` is refused up front. No migration needed, because no
InfluxDB 2 database can hold the old name.

## 2026-10-14 — On a case-sensitive SQL Server database, a column differing only in case is drift

[[TASK-611]]. TASK-610's fix for PostgreSQL, extended. SQL Server resolves columns by the database collation, so under
`Latin1_General_CS_AS` a column renamed `suppliervatin` is unreachable ("Invalid column name") but drift reported it
clean. The MSSQL connector now asks the database (`'a' = 'A'`, once per connector) and matches exactly when it is
case-sensitive. The default `CI` collation is unchanged.

## 2026-10-14 — BREAKING: CosmosDB refuses a `PartitionKeyPath` other than `/id`

[[TASK-614]]. The stores address every document by its Guid as the partition key, but accepted any path (the docs
showed `/tenantId`), created the container on it, and every write then failed. A non-`/id` path now throws
`NotSupportedException` when settings are applied. **Migration:** none for a working setup; a setting other than `/id`
never worked.

## 2026-10-14 — InfluxDB migrations find the bucket they name, and only in their organization

[[TASK-612]]. Bucket names are case-sensitive, but the migration lookups matched them case-insensitively, read one
page of 20 buckets and ignored the organization. So `DropCollection("Metrics")` deleted `metrics`, and another org's
bucket counted as ours. Bucket creation also passed the org name as an ID (a 400). All of it now goes through
`InfluxBucketLookup`. The bookkeeping bucket `_migrations` is a name InfluxDB 2 refuses ([[TASK-617]]).

## 2026-10-14 — ElasticSearch job dequeue hands out the job it claims

[[TASK-616]]. `ElasticSearchJobQueue.DequeueAsync` verified its claim with a search, which does not see a write until
the next refresh. Measured live, one dequeue claimed every eligible job, left them all in Processing and returned none.
The claim is now read back with the new `AsyncElasticSearchStore.ReadRealtimeAsync(guid)`, a realtime GET whose
`ReadRealtimeCoreAsync` is the seam a test double overrides.

## 2026-10-14 — Every ElasticSearch `orderBy` was a 400; sorts now name the stored field

[[TASK-615]]. The sync, async and view stores sent `OrderBy` keys verbatim (`UpdatedAt`), while NEST stores `updatedAt`,
so any sorted read failed with "No mapping found … to sort on". Every workflow `Find*` and job dequeue threw. Sorts now
resolve through `ElasticSearch.Sorts`, the producer the filter translator uses: the attribute's `Name` or camelCase,
`.keyword` for dynamic strings, and an `ArgumentException` for an unknown key. Job dequeue still returns nothing
([[TASK-616]]).

## 2026-10-14 — An ElasticSearch filter on a `[Keyword]` member finds its rows

[[TASK-613]]. The filter translator appended `.keyword` to every string member, but a `[Keyword]` member has no such
sub-field, so `x.Scope == s` matched nothing and raised no error. The sync store's `GetLastSyncTimeAsync` answered
"never synced", and workflow and job lookups by name were empty. Field names now come from one producer that honours
the mapping attribute's `Name`, and an exact match on a `[Text]` member throws. Workflow `Find*` also hit the
PascalCase `orderBy` sort ([[TASK-615]]).

## 2026-10-14 — On PostgreSQL, a column differing only in case is drift

[[TASK-610]]. `DetectDrift` matched stored columns case-insensitively, but PostgreSQL folds the bare `SupplierVatin`
the connector emits to `suppliervatin`, so a column created quoted as `"SupplierVatin"` reported clean while every
query on it failed (`42703`). It is now `ColumnDriftKind.CaseMismatch` (`ColumnDrift.StoredColumn` carries the stored
spelling), and `EnsureColumns` never adds a second column beside it. The match follows the connector's new
`StoredColumnName` / `StoredColumnNameComparer`. SQLite, MySQL and MSSQL still match case-insensitively.

---

## 2026-10-14 — A fluent `HasIndex` creates the index; `HasUniqueIndex` declares a unique composite

[[TASK-595]]. `ModelMapRegistry.ApplyToDatabase` ignored `HasIndex`, so every `Birko.Models.Users.SQL` table had zero
indexes, `UserLogins (Provider, ProviderKey)` included. It now writes fluent indexes into the table's declarations,
marks their columns `IsIndexed` (rule 37), and `HasUniqueIndex` makes `UX_UserLogin_Provider_ProviderKey` unique.
**Migration:** existing duplicate logins block that index; it is reported in `IndexCreationFailures` until resolved.

---

## 2026-10-14 — A SQL query binds values in the column's stored form, so `[UtcField]` filters match

[[TASK-596]]. A filtered `PropertyUpdate` Set and a filter's compared value were bound raw, skipping `ToStorage`. On
SQLite a `[UtcField]` column then held offset-less text beside entity-written `…+00:00`, and `r.At == instant` matched no
row an entity had written. Both now go through `AbstractField.ToStoredValue`. **Migration:** a row whose UTC column was
set by `PropertyUpdate` before this fix still reads back fine but won't match a filter until it is re-saved.
[[TASK-606]]: an `IN` list (`values.Contains(x.At)`) is bound the same way; it matched nothing before.

---

## 2026-10-15 — BREAKING: Create means a new entity on every provider; a key-less SQL model is keyed by its Guid

[[TASK-567]]. Measured with the shared contract on all 12 providers: SQL (SQLite, PostgreSQL, MySQL, SQL Server,
TimescaleDB) stored a second row with the same Guid, RavenDB's `Store` overwrote, and JSON bulk create and the XML
batch store upserted. All of them now refuse a create of a stored Guid and keep the stored entity.

- **The key.** A SQL model that declares no key gets its `AbstractModel.Guid` as `PRIMARY KEY` (`DataBase.LoadTable`,
  marked `IsImplicitPrimary`). A key declared later through a fluent `HasPrimary` replaces it (`Table.DeclarePrimary`)
  and never joins it into a composite. A key declared by attributes, composite included, is untouched.
- **The exception.** SQL, RavenDB and the fixed JSON/XML paths throw `StoreException` (the in-memory store's type),
  with the driver's exception as `InnerException`. The connectors' unique-violation classifiers walk the inner chain,
  so `SqlEventStore`'s conflict handling still recognises it (measured live). MongoDB, CosmosDB, ElasticSearch and the
  JSON/XML single create already refused, with their own types. [[TASK-625]] unified them: the base stores' create
  wrappers translate a provider's `IsDuplicateKeyException`, after an audit found no catch site depending on the old
  types. A refused **bulk** create is not atomic on MongoDB, CosmosDB or ElasticSearch: items before or beside the
  duplicate are already stored.
- **RavenDB** stores with an empty change vector ("must not exist"). Bulk create no longer uses `BulkInsert`, which
  overwrites and has no such form: it saves sessions of 512, each all-or-nothing. That is slower for very large loads.
  Inside a unit of work (a cluster-wide transaction, where a change vector is refused and atomic guards did not cover
  a document written outside one; measured on 7.2.6) the id is checked in the session first. A concurrent writer
  between that check and the commit is not covered.
- **TimescaleDB (the user's decision).** A hypertable cannot carry a key without the time column (measured: `TS103`),
  so on a table with the configured time column the implicit Guid key is **left out**: the hypertable wins, and a
  duplicate Guid is accepted there as before. A declared key is always emitted.
- **Existing tables are reported, never altered.** `DetectDrift` reports `ColumnDriftKind.KeyMismatch` for a declared
  key column the table does not key (and the reverse).

**Migration**, for a table created before this change (drift reports `KeyMismatch` on `Guid`):

1. Find duplicates: `SELECT Guid, COUNT(*) FROM <table> GROUP BY Guid HAVING COUNT(*) > 1;` and resolve each by hand.
   Two rows with one Guid are two entities, or one entity written twice; the framework cannot tell which.
2. Add the key:

```sql
ALTER TABLE "T" ADD PRIMARY KEY (guid);                                -- PostgreSQL (the column is folded)
ALTER TABLE `T` ADD PRIMARY KEY (Guid);                                -- MySQL
ALTER TABLE [T] ALTER COLUMN Guid UNIQUEIDENTIFIER NOT NULL;           -- SQL Server: a key column must be NOT NULL
ALTER TABLE [T] ADD CONSTRAINT PK_T PRIMARY KEY (Guid);
```

   SQLite cannot add a key to an existing table: rename it (`ALTER TABLE "T" RENAME TO "T_old"`), let the store create
   `"T"` (first use, or `Init()`), copy the rows (`INSERT INTO "T" SELECT * FROM "T_old"`, naming the columns if their
   order differs), then drop `"T_old"`. Do not add a key to a TimescaleDB hypertable on `Guid` alone; it is refused.

---

## 2026-10-14 — Per-resource grants ship: Birko.Security.Grants + .AspNetCore

[[TASK-588]] ([[STORY-062]]). Owners / editors / viewers of one resource or a whole type, optionally tenant-bound,
on any store. Undeclared roles, actions or types throw. Grant and revoke need `share` and can't escalate; the last
owner can't be removed (in-process lock + post-write recount). [[TASK-589]] adds email invitations, redeemed only
when the provider says the email is verified (**never** `UserLogin.IsVerified`), and bootstrap admins listed as
`provider:subject`. [[TASK-590]]: `Birko.Security.Grants.AspNetCore`, with `RequireGrant`. A denial is 403 if the caller
can read the resource, otherwise 404 (**rule 65**, also `OwnedCrudResults`' 404). [[TASK-594]]: `.SQL` mappings + `GrantSqlIndexes`.

---

## 2026-10-13 — A template engine can encode merged values, per call

[[TASK-586]]. `RenderAsync(template, model, TemplateRenderOptions, ct)`: an `Encoder` (`MarkdownValueEncoder` escapes
ASCII punctuation) applies to every merged value except the `RawPaths` the calling code declares, so it fails closed.
No encoder = today's output. Engines without encoding (Razor) throw on an encoder instead of ignoring it (rule 55).

---

## 2026-10-13 — An HTML mail with a text part is HTML on the wire

[[TASK-585]]. With `PlainTextBody` set, `SmtpEmailSender` sent two `text/plain` parts, the HTML first: System.Net.Mail
ignores `IsBodyHtml` once an `AlternateView` exists. Now `multipart/alternative`, text/plain then text/html, both UTF-8;
an inline image is a `LinkedResource` of the HTML view. One body is unchanged. Tests read the pickup `.eml`.

---

## 2026-10-12 — A WebSocket reverse proxy ships

[[TASK-542]]. `MapWebSocketProxy(pattern, upstream, configure)` in `Birko.Communication.WebSocket/Proxy/`. It connects
upstream **before** accepting the client (refusal → 502, no upgrade), relays frame by frame (type, `EndOfMessage`,
close status forwarded), validates TLS unless `DangerousAcceptAnyServerCertificate`, and sends the credential as a
Bearer header or URL-encoded query. No auth of its own: chain `.RequireAuthorization()`.

---

## 2026-10-11 — A store persists what the store delegate returns, and the in-memory store keeps copies

[[TASK-557]] (SH-M315, SH-M311). `StoreDataDelegate<T>` returns `T`, but all ~110 invocation sites discarded the result
and persisted the original — a delegate returning a modified copy was silently ignored. Every site now persists
`StoreDelegates.Apply(delegate, entity)`: the returned entity (the original when it returns `null`; a replacement with no
Guid inherits the original's), and a bulk path's written collection takes the replacement. And the in-memory stores
kept the caller's live reference, so mutating an entity after `Create` changed stored state with no `Update` — the
canonical test double was false-green for missing-`Update` bugs. They now keep and return detached copies (a JSON
round-trip; override `Snapshot` to change it). Measured before choosing: 168 of 169 test projects passed unchanged.

**Observable — migration:** a delegate that returns a different instance now has that instance stored. Code or tests that
relied on an in-memory read returning the very object they created (`BeSameAs`), or on mutating it without `Update`,
must re-read / call `Update`; a model that cannot round-trip through System.Text.Json sets
`SnapshotEntities = false` on the store.

---

## 2026-10-11 — One identity rule: bulk create keeps the caller's Guid, and Guid.Empty is never a key

[[TASK-556]] (SH-M313, SH-M314). Store-assigned identity followed three policies across ~60 sites: `??=` (and
`x.Guid = x.Guid ?? Guid.NewGuid()`) kept `Guid.Empty` as a real key — stored under it, then unreachable through the
in-memory `Read(Guid)`; two paths replaced it; and every SQL (SQLite, PostgreSQL, MySQL, SQL Server), TimescaleDB and
RavenDB **bulk** create overwrote the caller's Guid (CR-L190), so entities linked by pre-set ids were stored under
different ones on the default provider while JSON and in-memory kept them. Now `AbstractModel.EnsureGuid()` is the one
producer: null or `Guid.Empty` → a fresh Guid, any other value kept, single or bulk, every provider.

**BREAKING (behaviour) — migration:** a SQL / TimescaleDB / RavenDB bulk `Create` now stores entities under the Guids
the caller set; code that relied on bulk create minting fresh ids must clear `Guid` first. An entity created with
`Guid.Empty` now gets a fresh Guid everywhere (it used to be stored under `Guid.Empty` on most providers). ⚠ A Guid that
is already stored is still not refused by a SQL table whose model declares no key — it inserts a second row, on single
create as before and now on bulk create too: [[TASK-567]].

---

## 2026-10-11 — An update of an entity that is not stored throws; Save of an unstored Guid creates it

[[TASK-555]] (SH-M306, SH-M309). `Update` of an entity that is not stored wrote nothing and reported success on every
backend, and `Save` with a client-chosen Guid routed to that `Update` and returned the Guid of an entity it never
stored. Now `Update` / `UpdateAsync` throw the new `EntityNotFoundException` (a `StoreException` with `EntityType` and
`Guids`), each provider reading its own matched signal — never a pre-read. A bulk `Update` writes what is stored, then
names every miss. `Save` / `SaveAsync` create the entity under its Guid when the update misses, through one producer
(`StoreSave`) that both base stores and every routing decorator now call with their own create; the delegate runs once.

Found and fixed on the way, each measured: SQL native **bulk update and bulk delete keyed on a lookup with no `Guid`
fallback**, so for a model with no `[PrimaryField]` they silently wrote or deleted nothing (all four SQL providers);
RavenDB `Update` and the async XML bulk update **created** a missing entity; `AsyncMongoDBStore.SaveAsync` skipped the
delegate when updating; `AsyncCosmosDBStore.SaveAsync` as a store's first call returned `Guid.Empty` and wrote nothing.

**Observable — migration:** code that called `Update` on an entity that might not exist, relying on the silent no-op,
now gets `EntityNotFoundException`: catch it, or call `Save` (which now upserts). A bulk `Update` with misses throws after
writing the rest. SQL connector `Update` / `UpdateAsync` and the providers' `BulkUpdate(Async)` now return the
matched count / the unmatched models (source-compatible). **InfluxDB is unchanged:** its `Update` writes the point,
so it already behaves as an upsert.

---

## 2026-10-11 — Redis serves an unnamed job to any named queue

[[TASK-561]] (FIELD-028). `RedisJobQueue` stored a job with no `QueueName` under the `default` key and a named
`DequeueAsync` read only its own key, so with `JobQueueOptions.DefaultQueueName = "work"` no `JobDispatcher` job ever
ran on Redis — it sat `Pending` forever — while every other backend admits an unnamed job on any named dequeue (the
Cosmos DB twin was TASK-317). The dequeue script now reads both keys and claims the better-scored candidate, taking
from the shared `default` key only members with no `QueueName` (so a job explicitly named `"default"` stays on its
queue), inspecting at most 100 due members per claim.

**Observable:** a processor on a non-default queue now also drains unnamed jobs on Redis, as on every sibling. No
storage change: keys and existing pending data are as before.

---

## 2026-10-11 — RuleExpressionConverter never returns null and never drops a rule

[[TASK-558]] (FIELD-025, SH-M358). `RuleExpressionConverter` dropped a child it could not translate — a field that
resolves to no property, a disabled rule, an empty group — so `AND(Status == "Open", NonExistent == "x")` became
`Status == "Open"`, wider than the rule, and negated a group with `Expression.Not` around the survivors, so
`NOT (A OR unresolved)` became `NOT A`. At the root it returned `null`, which every store reads as "no filter":
a misspelled field in a rule meant to restrict reads returned the whole table. Now such a rule matches nothing, as
`RuleSpecification` and `RuleEvaluator` answer, and negation is pushed to the leaves by De Morgan.

**BREAKING (annotation) / observable — no measured caller outside the framework's tests.** The three
`ToExpression<T>` overloads return `Expression<Func<T, bool>>` (no longer nullable) and give `x => false` where they
gave `null`: a disabled rule, a disabled or empty `RuleSet`, an empty group or rule list, an unknown field. A
`null` check on the result is now dead. A negated group over a nested field (`Address.City`) no longer includes
rows whose `Address` is null — it now agrees with the leaf's own `IsNegated` (SH-M367 remains open).

---

## 2026-10-11 — The SQL rule converter selects what the other rule engines select

[[TASK-559]] (FIELD-026, SH-M128, SH-L141). `RuleConditionConverter` turned a disabled rule, an empty or all-disabled
group and a disabled `RuleSet` into **no condition** — no `WHERE`, every row — where `RuleSpecification` and
`RuleEvaluator` match nothing; nested in an AND it was dropped, so `A AND <empty>` selected A. And **every OR group
rendered as AND** (`AndSubCondition` with `IsOr` on the children, which the renderer ignores): `A OR B` returned the
intersection, measured on SQLite. Now: match-nothing is an always-false term (`1 = 0`), negation is pushed to the
leaves by De Morgan (as TASK-320 did for `RuleSpecification`) so it cannot invert a match-nothing, and an OR group is
an `OrSubCondition`.

**Observable — no measured caller outside the framework's tests.** An OR group now selects the union; a disabled or
empty tree selects nothing, and a `Delete` fed one deletes nothing instead of throwing `WholeTableWriteException`; a
negated group renders as negated leaves (`NOT a OR NOT b`) rather than `NOT (a AND b)` — same rows.

---

## 2026-10-11 — A log model copies and loads its timestamps through any reference; a copy is never its source

[[TASK-323]] (SH-M422–SH-M424). `AbstractLogModel.CopyTo` / `LoadFrom` were overloads, not overrides, so through an
`AbstractModel`, `ICopyable<AbstractModel>` or `ILoadable<IGuidEntity>` reference only the `Guid` moved and
`CreatedAt` / `UpdatedAt` / `PrevUpdatedAt` were silently dropped. Both now override (the typed overloads stay).
`CopyTo()` with no target returned `this` — the "copy" was the source; `MongoDBLogModel.CopyTo()` returned `null`.

**Observable — migration:** `AbstractModel.CopyTo(null)` / `AbstractLogModel.CopyTo(null)` (and the no-argument
call when no override allocates) now throw `ArgumentNullException` instead of returning the source. Pass a target,
or override `CopyTo` to allocate your type when none is given — as every Birko model and the measured consumer
models already do (0 measured call sites hit the base with null). Signatures are unchanged.

---

## 2026-10-11 — An async store's one-time initialization is no longer cancelled by one caller

[[TASK-324]] (SH-M425). `AbstractAsyncStore.EnsureInitializedAsync` ran `InitCoreAsync` under the token of whichever
concurrent caller won the init lock, so a caller with a short timeout could abort the shared setup mid-flight (on a
real backend, DDL half-applied) and the next caller repeated it. Init now runs under `CancellationToken.None`, on the
winning caller's own flow — not detached, because a schema-ensure participates in that caller's transaction (rule 7).

**Observable:** an `InitCoreAsync` override receives a token that cannot be cancelled. A caller cancelled while its
own call is running the initialization gets `OperationCanceledException` **after** the initialization finishes, not
during it. A caller still queued for the init lock stops waiting as before. Initialization is bounded by the backend's
own command timeouts.

---

## 2026-10-11 — A failed unit of work releases its connection; an Elasticsearch partial commit names its failed items

[[TASK-325]] (SH-M426–SH-M428). `SqlUnitOfWork` released its pooled connection only on the success path: a failed
`OpenAsync` / `BeginTransactionAsync` kept it until `Dispose` (and a retried `BeginAsync` overwrote it — one leak per
attempt), and a failed `CommitAsync` / `RollbackAsync` — a deadlock victim, measured in TASK-306 — held the connection
and a transaction nobody could complete. All four paths now release before rethrowing the provider's exception
unchanged. `ElasticSearchUnitOfWork` kept a partly failed batch queued, already-applied items included, and reported
it as `"failed: Unknown error"`: NEST 7 folds failed items into `IsValid`, so the `Errors` branch was unreachable.

**Observable:**
- After a failed commit both units of work are **inactive**. The **first** `RollbackAsync` after it is a no-op, so
  `catch { await uow.RollbackAsync(); throw; }` still rethrows the commit's exception; a second one throws
  `NoActiveTransactionException`.
- A partial Elasticsearch commit throws `ElasticSearchBulkCommitException` (a `UnitOfWorkException`) with `Failures`
  (operation, index, id, status, reason) and `SucceededCount`. Retry the failures in a new unit of work — a second
  `CommitAsync` no longer re-sends the whole batch.

---

## 2026-10-11 — A Redis subscription without a consumer group receives messages

[[TASK-318]] (SH-H020). With no consumer group (the `RedisStreamSettings` default) and `FromBeginning` false,
`RedisConsumer` started its `XREAD` at `"$"`, which StackExchange.Redis refuses for `XREAD`
(`InvalidOperationException`, measured). Every poll failed into the internal `PollError` and retried, so **no message
was ever delivered** while `IsActive` read true. The start position is now the stream's newest entry id at the first
poll (`"0-0"` for an empty stream), and the position advances past every entry read — an unparseable or expired entry
used to be re-read on every poll with no delay.

**Observable:** default non-group subscriptions now deliver messages produced after they start. Entries already in the
stream are still skipped (that is what `FromBeginning = false` means). A consumer *group* still replays a retained
stream on creation — SH-M102, [[TASK-155]].

---

## 2026-10-11 — Cosmos DB runs dispatcher-enqueued background jobs

[[TASK-317]] (SH-H001). `CosmosDBJobQueue.DequeueAsync(queueName)` matched only jobs whose `QueueName` equalled the
requested name. `JobDispatcher.EnqueueAsync` / `ScheduleAsync` / `EnqueueWithPriorityAsync` leave `QueueName` null and
`BackgroundJobProcessor` always dequeues `JobQueueOptions.DefaultQueueName`, so on Cosmos **no dispatcher-enqueued job
ever ran**: it stayed `Pending` forever, and `PurgeAsync` never removed it. The predicate now admits an unnamed job on
any named dequeue, as every other backend does.

**Observable:** existing stranded `Pending` documents on Cosmos start running as soon as a processor polls — expect a
backlog to drain on first deploy. Redis still serves an unnamed job only to a queue literally named `"default"` —
[[TASK-561]].

## 2026-10-11 — A reindex that stopped early is a failure, so the alias swap never deletes the only complete copy

[[TASK-319]] (SH-H038). Elasticsearch answers a reindex that stopped early — `timed_out: true`, or a task cancelled
mid-copy (`canceled`, which NEST 7 does not surface) — with HTTP 200 and no failures listed, so NEST's `IsValid`
passes it. `ReindexHelper` returned `Successful`, and `ReindexWithAlias` swapped the alias to the partial index and,
with `deleteOldIndex: true`, deleted the source. The new `ReindexHelper.IncompleteReason` judges completeness by the
counts (`created + updated + noops + version_conflicts` must reach `total`; `timed_out` always fails); all four
reindex variants and `ElasticSearchDataMigrator.CopyData` use it. (Per-document `failures` were already a failure:
NEST folds them into `IsValid`, measured.)

**Observable:** a partial reindex returns `Success == false` ("timed out / stopped after accounting for N of M
document(s)"); the alias stays and the old index survives. ⚠ A reindex **script that deletes documents**
(`ctx.op = "delete"`) is now refused as incomplete, because NEST 7 reports no `deleted` count. A started-only reindex
(`waitForCompletion: false`) is still reported `Successful` — [[TASK-560]].

## 2026-10-11 — A negated rule group is honoured, by De Morgan — in the translator and the evaluator

[[TASK-320]] (SH-H045). `RuleGroup.IsNegated` was ignored by `RuleSpecification.ToExpression()` and by
`RuleEvaluator`, so `NOT(a AND b)` selected `a AND b` — the complement of the intended rows; through
`Delete(spec.ToExpression())` it deleted the rows meant to be kept. Both now push the negation to the leaves
(`NOT(a AND b)` → `NOT a OR NOT b`), so an unevaluable leaf stays match-none instead of a `Not` around the group
inverting it to match-all (TASK-116's invariant), and a negated empty group still matches nothing.

**Observable:** a rule tree containing a negated group now selects different rows — the ones it always said it
selected. Anything that stored negated groups (Symbio's IoT alarm and automation rules are evaluated from stored
rule data) gets the documented meaning; no code in the framework or its consumers constructs one. The two other
translators are separate: `RuleExpressionConverter` already negated groups but drops an unresolved child
([[TASK-558]]); the SQL `RuleConditionConverter` negates soundly but turns an empty group into every row
([[TASK-559]]).

## 2026-10-11 — The in-memory store refuses a duplicate create; StoreLocator serves async stores and refuses colliding settings

[[TASK-163]] closes `store-crud-contract`'s 15 medium findings: 9 fixed, 6 spawned ([[TASK-555]]–[[TASK-557]]).
Observable changes:

- **In-memory `Create` with a stored key throws `StoreException`** (it silently replaced the entity). A bulk create
  checks the whole batch — keys already stored and keys repeated inside it — before writing anything. JSON and XML
  already refused (`Dictionary.Add`). An in-memory `Update` can no longer resurrect an entity deleted while it ran
  (`TryUpdate` instead of `ContainsKey` + indexer).
- **In-memory `Delete(filter)` is the base class's**, so a subclass's `DeleteCore` now sees filter deletes; both
  guards (`RequireFilter`, `RequireBoundedFilter`) still run, from the base.
- **`StoreLocator.GetStore<TStore, …>` lost its `where TStore : IBaseStore` constraint** — async stores are served
  (they could not be named before); a non-store type throws `ArgumentException` at run time. The cached store is
  read inside the lock.
- **A `StoreLocator` cache hit whose settings differ from the cached store's in a value property throws
  `InvalidOperationException`.** It used to return the store configured with the first caller's settings, so two
  callers whose settings share `GetId()` but not a password / token silently shared one connection. Equal values in
  a fresh settings instance are still a hit.
- **`IsStoreOfType` sees through any depth of wrappers** — backend repository constructors rejected a store wrapped
  twice (what `StoreWrapperBuilder` builds).

**Migration:** a test that `Create`s the same entity twice into an in-memory store to overwrite it must call
`Update` (none of the framework's 853 in-memory tests did). Code that calls `StoreLocator.GetStore` with settings
that differ only outside `GetId()` must construct those stores directly, or give the settings distinct ids.

## 2026-10-11 — BREAKING: orchestration plans gain behaviour, step validators, and pinned enum values

[[TASK-528]]. `Birko.AI.Orchestration`'s `ImplementationPlan` / `ImplementationStep` were a data bag, and
DraCode.KoboldLair kept a 735-line fork with the behaviour. Backported, minus the fork's defects:

- **Step lifecycle and retry.** `Start` / `Complete` / `Fail` / `Skip`, `Metrics`, and `RetryOrFail(error, category,
  retryable)`: back to `Pending` while `RetryCount < MaxRetries`, else a final failure saying the retries ran out.
- **Plan execution state.** `CurrentStepIndex` / `AdvanceToNextStep`, `MarkInProgress` / `MarkCompleted` /
  `MarkFailed`, `ExecutionLog`, `GetAggregatedMetrics`, `CaptureLessonsLearned`, per-worker `AssignSteps` /
  `GetAssignedSteps`. **A worker missing from a split plan gets no steps** (DraCode's gave it every step, so it
  re-ran every other worker's).
- **Ordering lives on the analyzer.** `ValidateOrdering(plan)` flags only a step modifying a file a later step
  creates (DraCode's flagged the correct order too, through the symmetric `HasDependency`); `Reorder(plan)` refuses a
  started plan or one with assignments, which are positions in `Steps`.
- **`ExpectedContent` is finally checked.** `Validation/`: `FileCreationValidator`, `FileModificationValidator`,
  `ContentExpectationValidator`, `StepValidationService`. The result type is `StepValidationResult`, so it does not
  shadow `Birko.Validation.ValidationResult`. A step that declares expected content but names no files, or whose file
  cannot be read, **fails** (DraCode's passed it), and a throwing validator is a failed check.
- `EscalationAlert.WorkerId`.

Proof: 39 tests. Mutations: a missing worker given every step → 1 red; the symmetric ordering check → 3; expected
content without files passing → 1; DraCode's old step ordering → 2; no attempt count → 1.

**BREAKING — enum values renumbered and pinned.** `PlanStatus` gains `Ready` (1), so `InProgress` / `Completed` /
`Failed` move to 2 / 3 / 4, and `StepStatus.Skipped` / `Failed` swap to 3 / 4. Those are DraCode's values, so its
stored plans adopt without a data migration. No consumer stored Birko's: DraCode uses its fork, and Symbio and the
Sandbox import the project but reference none of its types. **Migration:** anyone who persisted these as integers
before today maps `PlanStatus` 1→2, 2→3, 3→4 and swaps `StepStatus` 3↔4. String-serialized values are unaffected.
`AgentTaskStatus` and the escalation enums keep their values; they are only made explicit. The full DraCode → Birko
mapping is in `Birko.AI.Orchestration/CLAUDE.md`. DraCode's `QueueTaskDispatcher` stays in DraCode: it would give
this zero-dependency project a `Birko.MessageQueue` edge for one 52-line class.

## 2026-10-10 — A SQL event store ships: `Birko.Data.EventSourcing.SQL`

[[TASK-529]]. `IAsyncEventStore` had no implementation, so consumers wrote their own (DraCode's SQLite-only one:
a non-atomic "atomic" range, no unique version, a full read for the current version). `SqlEventStore<DB>` runs on
any SQL provider: `__Events` with **UNIQUE (AggregateGuid, Version)** created explicitly on first use (it throws
if it cannot be built — the index is the concurrency guard), append-range in one `SqlUnitOfWork` that joins a
caller's boundary, `MAX(Version)` for the current version. A taken version throws the new contract-level
`EventStoreConcurrencyException` (Birko.Data.EventSourcing) and writes nothing. New connector hook
`IsUniqueViolationException` (SQLite 19/2067/1555, SQL Server 2601/2627, PostgreSQL 23505, MySQL 1062). Additive.

⚠ Found while proving atomicity: the provider stores' bulk insert is atomic by itself, but the generic
`AsyncDataBaseBulkStore`'s bulk create inserts row by row — on that path only the unit of work holds the batch
together. A test pins it.

## 2026-10-10 — BREAKING: a store overrides `DestroyCore`, and `Destroy` re-arms initialization

[[TASK-163]] (SH-M307, SH-M316). `Destroy()` / `DestroyAsync(ct)` were abstract, so the init latch stayed set after a
store dropped its table / collection / file and the next operation ran against storage that was gone. They are now
non-virtual base wrappers that clear the latch (also when the core throws). Separately, a CRUD call from inside
`InitCore` no longer recurses to a stack overflow (sync) or deadlocks (async): it passes through on the
initializing flow.

**Migration — every class deriving from `AbstractStore<T>` / `AbstractAsyncStore<T>` (any Birko store):**

```text
old  public override void Destroy() { … }
new  protected override void DestroyCore() { … }

old  public override async Task DestroyAsync(CancellationToken ct = default) { … }
new  protected override async Task DestroyCoreAsync(CancellationToken ct = default) { … }

old  base.Destroy() / base.DestroyAsync(ct)   inside such an override
new  base.DestroyCore() / base.DestroyCoreAsync(ct)
```

The compiler flags the first two (`CS0506`). It **cannot** flag the third: a `DestroyCore` that still calls
`base.Destroy*` reaches the public wrapper, which dispatches back to the override — measured as a stack overflow
in two test doubles. That call now throws `InvalidOperationException` naming the fix. Callers of `Destroy` and
repositories' own `Destroy` overrides are unaffected. No consumer repo overrides a store's `Destroy` (searched).

## 2026-10-10 — The streaming sync-fallback retries one model call, never the run

[[TASK-544]]. `RunWithHistoryAsync` wrapped the **whole** streaming run in the `StreamingFallbackToSync` catch, so a
provider error in iteration 2+, a timeout or a throwing tool restored the pre-run snapshot (CR-L001) and re-ran the
task in sync mode: every tool already executed — file writes, database calls, sends — ran a second time, and the
hooks fired again. Now the fallback wraps only iteration 1's streaming request (opening and reading the stream) and
retries that one call with `SendMessageAsync`; nothing is appended before a response is in hand, so the snapshot is
gone. Proven by mutation: with the old code restored, 5 of the new `AgentStreamingFallbackTests` fail (a tool runs
twice; the fallback re-fires iteration hooks).

**Observable change — migration:** a failure after the streaming call (a later iteration's provider call, a tool)
now **throws out of `RunAsync`** instead of being silently retried from scratch. A consumer that relied on that as a
retry should use `Birko.AI.Resilience` for transient provider errors. `AgentIterationContext.IsStreaming` still reads
`true` for an iteration whose streaming call fell back, since it is decided before the call.

## 2026-10-09 — BREAKING: `AgentOptions.CheckpointInterval` removed; the agent loop gains hooks and `ResumeAsync`

[[TASK-527]]. DraCode's `Kobold` forked `Agent.RunAsync` (~375 lines) to inject a reflection prompt and stop early,
read the protected `SystemPrompt` by reflection, and re-wrapped every tool to observe calls. `Agent` now offers those
seams, so the fork can go.

```text
Agent.Hooks               IAgentHooks? — OnIterationStartingAsync(AgentIterationContext)
                                         OnToolCallStartingAsync(ToolCallStarted, ct)
                                         OnToolCallFinishedAsync(ToolCallFinished, ct)
Agent.CurrentSystemPrompt string — the protected SystemPrompt, readable from outside
Agent.ResumeAsync         (IEnumerable<Message>, int? maxIterations, ct) — no user turn added
```

`AgentIterationContext` can `AppendUserMessage` (sent with that iteration's call) and `Stop()`; it fires before the
cancellation check, so a hook can end a cancelled run cleanly. A throwing hook ends the run as `AgentHookException`
(OCE passes through) and is excluded from the streaming sync-fallback. A tool's exception still propagates after
`OnToolCallFinishedAsync` sees it in `ToolCallFinished.Exception`. The streaming and non-streaming loops are now one
loop, so hooks and the token cannot drift between paths. Additive — no existing member changed.

**Breaking — `AgentOptions.CheckpointInterval` is removed.**

```text
old  public int CheckpointInterval { get; set; } = 3;    // also in Clone / Merge / ToDictionary / FromDictionary
new  (removed)
```

Nothing in `Birko.AI` ever read it — only DraCode's fork did — so it was an option that did nothing (rule 51).
Honouring it would have put DraCode's reflection prompt into every Birko agent. **Migration:** the compiler points at
every reader (DraCode `Kobold.cs:1418`); move the interval into your own settings and inject the prompt from
`OnIterationStartingAsync`. A persisted options dictionary's `checkpointInterval` key is now **silently ignored** by
`FromDictionary`, which skips unknown keys.

Found on the way, filed as [[TASK-544]]: the streaming fallback wraps the whole streaming run, so a failure in a later
iteration replays every iteration — and every tool — in sync mode.

---

## 2026-10-08 — WebSocketServer caps a message; one capped whole-message receive for handlers

[[TASK-537]]. `WebSocketServer.ReceiveLoopAsync` reassembled a message across frames into a `MemoryStream` with no
limit: a client that streamed frames without ever setting `EndOfMessage` grew server memory without bound. It now
receives through the new `ReceiveMessageAsync` extension (`Birko.Communication.WebSocket.Messaging`), capped by
`WebSocketServer.MaxMessageBytes` — **default 4 MiB**; an over-cap client is closed with `MessageTooBig`. An app that
legitimately receives larger messages must raise the property. ASP.NET Core handlers, which get a raw socket, use the
same extension instead of a one-`ReceiveAsync` loop that parses a fragment.

**Filed as a send-queue connection; the send half was falsified first.** The `WebSocket` docs allow one outstanding
send, and two consumers had built a per-socket gate on that. Measured on .NET 10.0.12 (`ManagedWebSocket`, which both
Kestrel and `HttpListener` return): 3 × 200 concurrent 100 KB `SendAsync` on one socket — 0 threw, 0 corrupt. No queue
was built; `ConcurrentSendsOnOneSocket_AllArriveIntact` pins the runtime behaviour so a change surfaces as a red test.

---

## 2026-10-08 — WebSocket `requireAuthentication: true` fails closed

[[TASK-536]]. `MapWebSocketEndpoint` and the legacy `MapWebSocket` default to `requireAuthentication: true`, but both
ran the token check only `if (authService != null)`. Nothing in the framework registers `WebSocketAuthenticationService`,
so the default accepted every anonymous upgrade — a safety flag that did nothing (rule 51).

```text
requireAuthentication: true, service not registered
  map time      nothing          → InvalidOperationException naming the endpoint and both remedies
  per request   upgrade accepted → 401, handler not run  (backstop when the container cannot answer at map time)
```

**Migration.** An app that maps with the default and never registered the service now fails at startup. Pick one:
register `WebSocketAuthenticationService` (+ `WebSocketAuthenticationConfiguration`) for static tokens; pass
`requireAuthentication: false` + `.RequireAuthorization()` for per-user auth; or `MapWebSocketEndpointNoAuth` for a
public endpoint. Measured across the consumers on 2026-10-08: none was affected (gameshow-app uses `NoAuth`, Symbio
passes `false` with `.RequireAuthorization()`, DraCode does not use the mapping). The check now lives in one place,
`Middleware/WebSocketAuthenticationGate.cs`, shared by both paths.

---

## 2026-10-06 — Z.AI: GLM-5.3 gets its output budget, and a truncated reply says so

[[TASK-516]]. `ZAiProvider.GetMaxTokensForModel` knew GLM-5/5.1 and older; `glm-5.3` and `glm-5.3-flash` fell to the
4096 default, so every request asked for at most 4096 output tokens. Z.AI documents GLM-5.3 with a default `max_tokens`
of 65536 and a maximum of 131072. With deep thinking on, the reasoning counts against that budget: a long answer ran out
and came back with empty `content` — measured in DraCode, whose Wyvern analyses on `glm-5.3` intermittently returned
nothing. `ParseResponse` reported every non-tool reply as `end_turn`, so the truncation was invisible to callers.

```text
max_tokens   glm-5.3        4096 → 131072   (documented maximum, as glm-5.1)
             glm-5.3-flash  4096 → 65536    (family default; no first-party maximum found)
StopReason   finish_reason "length" → "max_tokens"   (was "end_turn"; non-streaming)
```

Both models join `ValidModels` (no more "may not be recognized" warning). The constructor gains an optional
`HttpMessageHandler` test seam, as `OllamaProvider` has. `ZAiProviderTests` pin the request budget and the stop reason.

---

## 2026-10-04 — Storage change on the default provider: a SQLite `decimal` is exact TEXT with a numeric collation

[[TASK-513]]. SQLite has no decimal storage class. A `decimal` was declared `REAL` (unprecisioned) or `NUMERIC(p,s)`
(declared), and SQLite keeps both as an 8-byte float — NUMERIC's precision and scale are ignored. Measured on
Microsoft.Data.Sqlite 10 / SQLite 3.53.3: `1234567890123456.123456m` read back `1234567890123456`, `decimal.MaxValue`
was a write that succeeded and a read that threw `OverflowException`, and `Increment` of `10.10m` by `0.20m` stored
`10.299999999999999`.

```text
// before (SqLiteConnector.ConvertType, DbType.Decimal / VarNumeric / Currency)
precision + scale declared → NUMERIC(p,s)        otherwise → REAL           (both an 8-byte float)
// after
always                     → TEXT COLLATE BIRKO_DECIMAL                     (double stays REAL)
Increment on a decimal     → col = birko_decimal_add(col, @p)              (was col = col + @p)
```

The value stored is the text Microsoft.Data.Sqlite already binds a `decimal` parameter as (`10.1`, `10.0`), so
parameter binding did not change. `SqLiteDecimal` registers four things on **every** connection
`SqLiteConnector` creates (one producer, `NewConnection`): the `BIRKO_DECIMAL` collation (ordering, ranges, equality across
trailing zeros, `MIN`/`MAX`, indexes), `birko_decimal_add`, and `birko_decimal_sum` / `_avg`. Overflow and
unparseable values are refused, never rounded. Exact up to `decimal.MaxValue`; nothing is bounded at 22,6 here.

**New hook:** `AbstractConnectorBase.IncrementExpression(field, column, parameter)`, default `column + parameter`.
`PropertyUpdateSqlTranslator.Translate` (internal) now takes the connector. No public API was removed.

**⚠ Raw connections.** A connection the connector did not create — a consumer's own `SqliteConnection`, the `sqlite3`
CLI, DB Browser — can `SELECT` a decimal column but **fails** on `ORDER BY` of it and on any write to a table with an
index on it: `no such collation sequence: BIRKO_DECIMAL` (measured). Call `SqLiteDecimal.Register(connection)`.

**Not yet:** views still emit SQLite's built-in `SUM` / `AVG` over a decimal column — the same float arithmetic as
before, not worse ([[TASK-514]]). `MIN` / `MAX` are already correct through the collation.

**Who is affected.** New tables get the new type. **Existing tables are not altered.** `DetectDrift` (and
`SchemaDriftHealthCheck`) now reports each old decimal column as `TypeMismatch`: declared `TEXT COLLATE BIRKO_DECIMAL`
against stored `REAL`, `NUMERIC(p,s)`, or `TEXT` without the collation. The stored side reads the collation from the
table's own `CREATE` statement, because `pragma_table_info` drops it. Until migrated, an old column keeps working
exactly as before (float storage). Increments now go through `birko_decimal_add` and are stored back as a float.

**Migration.** SQLite cannot retype a column, so the table is rebuilt. `SqLiteDecimalStorageEndToEndTests.Migrate`
runs these statements, and two tests prove them: values (`…_keeps_every_value_a_float_held`) and indexes, unique
constraints and foreign keys (`…_keeps_indexes_unique_constraints_and_foreign_keys`):

```sql
-- one connection: both PRAGMAs are per-connection
PRAGMA foreign_keys = OFF;
PRAGMA legacy_alter_table = ON;     -- otherwise RENAME rewrites other tables' REFERENCES "T" to "T_old"
ALTER TABLE "T" RENAME TO "T_old";
DROP INDEX "ix_…";                  -- each of: SELECT name FROM sqlite_master
                                    --   WHERE type = 'index' AND tbl_name = 'T' AND sql IS NOT NULL   (run before the RENAME)
-- let the framework create "T" (first use of its store, or connector.CreateTable(new[] { typeof(T) }))
INSERT INTO "T" (col1, col2, …) SELECT col1, col2, … FROM "T_old";   -- name every column
DROP TABLE "T_old";
```

**⚠ Both extra steps were measured, not added for safety.** Index names are schema-global and stay with the
renamed table. Without the `DROP INDEX`, the framework's `CREATE INDEX IF NOT EXISTS` skips them and `DROP TABLE
"T_old"` then removes them, so the new table ends up with no index and no unique constraint, silently. Without
`legacy_alter_table`, a child's foreign key ends up referencing `"T_old"`. The first version of this entry had neither
step; the close gate's review caught it.

The `INSERT` converts each float to its shortest round-trip text, so **a value that already drifted keeps its drift**
(`10.299999999999999` stays that, measured). The migration stops new loss; it does not repair old values. A
database in development can simply be recreated.

Tests inverted, not deleted (rule 56): TASK-498's pin of the drifted increment; migrations' SQLite `NUMERIC(18,2)` /
`REAL` expectations; the Health drift tests' declared side. A provider-free scale-only comparison test now carries
the guard the SQLite scale case used to.

## 2026-10-03 — A clean drift report is a statement about the schema, not about the data

[[TASK-511]]. `DetectDrift` reported every unprecisioned `decimal` as drifted on a table the framework had just
created — MySQL stores a bare `DECIMAL` as `decimal(10,0)`, SQL Server as `DECIMAL(18,0)`. Fixed on the comparison
side: `DeclaredAsStored` states each server's documented default, the report's `Declared` stays the DDL's text,
and `DECIMAL(18,2)` against a bare declaration is still drift. The TASK-269 control tables never had an
unprecisioned decimal, which is how it went unseen. **⚠ The noise was hiding a real loss:** that column has
**scale 0**, so `7.5` is stored as `8` on both servers, measured. Now the report is quiet about it, correctly,
because the schema is what the DDL made. The declaration is [[TASK-512]]. The framework's own SQL-mapped decimals
all carry `HasPrecision(22).HasScale(6)`; consumers' plain `decimal` properties do not.

## 2026-10-03 — DDL change: an unprecisioned `decimal` is `DECIMAL(22,6)` on MySQL and SQL Server

[[TASK-512]]. A `decimal` property with no `[PrecisionField]` + `[ScaleField]` (or `HasPrecision(..).HasScale(..)`)
was created as a bare `DECIMAL`, which the server fills in with **scale 0** — `decimal(10,0)` on MySQL,
`DECIMAL(18,0)` on SQL Server. Measured on 8.4 and 2022: `7.5` was stored as `8`, with no error. A lone
`[PrecisionField]` or `[ScaleField]` on a decimal was ignored the same way.

```text
// before (MySQL / SQL Server ConvertType, DbType.Decimal)
both declared  → DECIMAL(p,s)       otherwise → DECIMAL            (server: scale 0)
// after
both declared  → DECIMAL(p,s)       missing half → 22 / 6         e.g. bare → DECIMAL(22,6), [PrecisionField(10)] → DECIMAL(10,6)
scale > precision after defaulting → FieldAttributeException naming the property
```

The migrations path (`FieldDescriptor` → `SchemaField.For`) follows the same rule: a descriptor with only `Precision`
or only `Scale` used to drop both, and now keeps the declared half. Two TASK-264 tests that pinned the bare result
were inverted, not deleted.

No API changed and nothing fails to compile. PostgreSQL (`NUMERIC`, unbounded, lossless) and SQLite (`REAL`) are
unchanged. 22,6 is the framework's canonical pair (`ValueData.StoreDecimalPrecision` / `StoreDecimalPlaces`);
`AbstractConnectorBase.DefaultDecimalPrecision` / `DefaultDecimalScale` carry it to the SQL layer, and a test pins
them together.

**Who is affected.** New tables get the new type. **Existing tables are not altered** — and `DetectDrift` (and the
`SchemaDriftHealthCheck` built on it) now reports their bare columns as `TypeMismatch`, declared `DECIMAL(22,6)`
against stored `decimal(10,0)` / `DECIMAL(18,0)`. That report is correct: those columns lose every fraction.
Measured exposure on 2026-10-03: no framework SQL table (every mapped framework decimal already declares 22,6);
Symbio has ~240 unprecisioned decimals in SQL entities, exposed only on a module configured for MySQL or SQL Server.

**Migration**, one statement per reported column — both proven by a live test that the drift clears and a fraction
survives afterwards. Values written before it **stay rounded**: the fraction was never stored.

```sql
-- MySQL
ALTER TABLE `T` MODIFY `Col` DECIMAL(22,6) NOT NULL;            -- NULL, not NOT NULL, for a `decimal?` property
-- SQL Server
ALTER TABLE [T] ALTER COLUMN [Col] DECIMAL(22,6) NOT NULL;       -- NULL, not NOT NULL, for a `decimal?` property
```

`EnsureColumns` does not do this — it adds missing columns and never retypes (TASK-510). TASK-511's
`DeclaredAsStored` comparison hook was removed: it existed only to make a bare declaration compare clean, and
nothing declares one any more (rule 53).

## 2026-10-03 — A table older than its mapping gets the column — on request, never on startup

[[TASK-510]], from consumer DraCode (its TASK-082): a `double` column `CREATE TABLE` skipped before SH-H037
stayed missing after the mapping landed, every INSERT failed, two months of rows were lost.
`AbstractConnector.EnsureColumns(Type)` now adds what `DetectDrift` reports `Missing`. Three things worth carrying:

- **⚠ `AlterTableAdd` had never worked on SQL Server.** `ADD COLUMN` was hard-coded; T-SQL is `ADD` (measured:
  `Msg 156`). So migrations' `AddColumn` was broken there too, unnoticed — nothing ran it against MSSQL.
  `AddColumnClause` is now a provider hook, and `AddColumnSql` the one producer for sync and async.
- **⚠ The back-fill is the field's writer applied to `default(T)`, not a DbType table.** `TimeOnly` is
  `DbType.String` and stores `'00:00:00'`; a per-DbType `''` would read back wrong. Literals are rendered per
  provider where measured (PG `FALSE`, MySQL `DEFAULT (expr)` for `LONGTEXT`). Proven by mutation: without the
  `DEFAULT`, 3 of 8 SQLite tests fail with DraCode's own error. 16 column types round-trip on all four providers.
- **Refuses rather than invents.** A missing unique / primary / identity / `[RequiredField]` string column is
  refused before any DDL. Explicit call, so it throws (rule 49); never wired into schema-ensure (TASK-204/254).
  Found on the way: `DetectDrift` reports an unprecisioned `decimal` as drifted on MySQL and SQL Server, on a
  table `CREATE TABLE` made — [[TASK-511]].

## 2026-09-26 — An atomic counter needs a shape a translator cannot misread

[[TASK-498]]. `PropertyUpdate<T>` gained `Increment` / `Decrement` (SQL `col = col + @p`, Mongo `$inc`,
painless `+=`), requested by Symbio for a hit counter on an anonymous GET. Three things worth carrying:

- **⚠ The one failure that must not ship is `+1` written as `= 1`, so the assignment list lost its `Value`.**
  `Assignments` is now `SetAssignment | IncrementAssignment` reached only through `Match(set, increment)` —
  every old `foreach (var (p, v) …)` stops compiling, and an enum-plus-`Value` fix is impossible because there
  is no `Value` to reach. Proven by mutation: with the SQL translator emitting `col = @p`, **50 parallel
  `Increment(1)` calls end at 1**, and all seven SQLite end-to-end tests go red. CHANGELOG carries the migration.
- **⚠ The task said "quote the identifiers"; rule 17 won.** Framework DDL writes columns unquoted, so a quoted
  `"HitCount"` misses PostgreSQL's folded `hitcount`. Columns go out bare from table metadata, the table quoted.
  *A requirement quoting a consumer's rulebook is not evidence about the framework's DDL.*
- **⚠ Measured, not assumed: a decimal counter DRIFTS on SQLite.** `10.10m + 0.20m` reads back
  `10.299999999999999m` under both `REAL` and `NUMERIC(18,2)` — SQLite keeps both as a float — while a Set of
  `10.30m` round-trips exactly. The plan had predicted `NUMERIC` would be exact; the test pins what came back.

---

## 2026-09-26 — BREAKING: `PropertyUpdate<T>.Assignments` is a closed hierarchy; `Increment` / `Decrement` added

[[TASK-498]]. `Birko.Data.Stores/PropertyUpdate.cs` gained a counter — `Increment(x => x.Prop, delta)` on a
top-level `short`/`int`/`long`/`float`/`double`/`decimal` property, and its alias `Decrement` — translated natively as
SQL `col = col + @p` (one statement with any Sets) and MongoDB `$inc`, both atomic, and painless `+=` (not yet safe
under contention, TASK-502).
To make that safe, the assignment list changed shape:

```csharp
// before
internal List<(LambdaExpression Property, object? Value)> Assignments { get; }
// after
internal IReadOnlyList<PropertyAssignment> Assignments { get; }
//   PropertyAssignment { LambdaExpression Property; TResult Match<TResult>(Func<SetAssignment,TResult>, Func<IncrementAssignment,TResult>) }
//   SetAssignment : PropertyAssignment { object? Value }
//   IncrementAssignment : PropertyAssignment { object Delta }
```

**Who is affected.** `Assignments` is `internal`, but a `.projitems` compiles into the consumer's own assembly, so
any consumer code that translates a `PropertyUpdate` itself — a custom native store — reads it. Code that only
*builds* updates with `.Set(...)` is unaffected. None of the known consumers reads it (checked 2026-09-26).

**The compiler points at every reader**, by design: `foreach (var (property, value) in updates.Assignments)` no
longer compiles. There is deliberately no shared `Value` — a translator "fixed" as `a.Property, a.Value` would
write `+1` as `= 1`, the one failure this change must not ship.

**Migration.** Handle both kinds through `Match`:

```csharp
foreach (var a in updates.Assignments)
{
    var fragment = a.Match(
        set       => $"{col} = @p",           // set.Value
        increment => $"{col} = {col} + @p");  // increment.Delta — never assign it
}
```

A store with no native translation needs nothing: `ApplyTo` now adds for an increment (read-modify-save, **not
atomic**, `checked`).

**Two quieter behaviour changes, both refusals that used to be silent:** a `Set` whose selector is not a property (a
public field) now throws `ArgumentException` from `ApplyTo` and from MongoDB's native update, where `ApplyTo` used to
skip it and MongoDB used to `$set` it — SQL already refused it. And the SQL bulk stores render every `PropertyUpdate`
through the connector's expression path, so the SET text changes from `col= @SETcol` to `col = @SETcol`; the bound
parameter names are unchanged. Precision caveats per provider (SQLite decimals drift, a string-represented MongoDB decimal is refused,
undeclared-precision `DECIMAL` truncates on MySQL/MSSql) are in `Birko.Data.Stores/README.md`.

---

## 2026-09-26 — BREAKING: `b-multi-select`'s `create` event carries `{ name: <field>, value }` and commits unless vetoed

[[TASK-490]]. `Birko.Web.Components/src/inputs/b-multi-select.ts`, the `create` event fired by a
`creatable` multi-select's "+ Create …" row:

```ts
// before: detail.name was the TYPED TEXT; the control added nothing itself
{ name: 'Green' }
// after: detail.name is the FIELD name, like every other b-* event; the event is cancelable,
// and unless a listener calls preventDefault() the typed value is added as an option and selected
{ name: 'tags', value: 'Green' }
```

**Why:** in a `b-form` with no page code the create row was a visible, clickable no-op, and `name` meant
the field on every b-* event except this one.

**No compiler will point at this.** `CustomEvent.detail` is untyped at every consumer, so an unmigrated
listener keeps compiling and now reads the **field name** as the typed text. Symbio's would have created
a tag called "tags". Find listeners by searching for `addEventListener('create'`.

**Migration.** A listener that supplies its own option (a server-minted id) must filter on the field and
veto the local commit, **synchronously, before its first `await`**:

```ts
el.addEventListener('create', async (e) => {
  if (e.detail?.name !== 'tags') return;
  e.preventDefault();
  const typed = e.detail.value;          // was: e.detail.name
  const tag = await createTag({ name: typed });
  form.addFieldOption('tags', { value: tag.id, label: tag.name }, true);
});
```

A listener that only wants to know is migrated by reading `value` and is otherwise unaffected. Without
`preventDefault()` a server-minting listener gets **two** chips: the typed text and its own option.

**Migrated:** Symbio's three tag listeners (`modules/{building,products,tasks}/list/list-page.ts`), in the
same change. A search of every checkout under `C:\Source\Birko` found no other listener.

## 2026-09-23 — A shared project cannot announce a breaking change, so someone has to

[[TASK-483]]. `Tool.ExecuteAsync` gained a `CancellationToken` on its **abstract** signature in
`6b4e374b` (2026-07-09). The framework migrated its own 10 implementers the same day and told nobody
else. DraCode's **41 tool classes have not compiled since** — `41 × CS0534 + 41 × CS0115` — and it
took 2½ months and an unrelated advisory hunt to notice. Three things worth carrying:

- **⚠ The break was RIGHT; keep the abstract signature.** The tempting fix — a virtual
  three-argument overload forwarding to the old two-argument abstract — compiles everywhere and
  **discards the token**. The run loop would pass a token believing execution could be cancelled
  while tools did uncancellable file, network and database I/O. That is rule 51's *"silent no-op
  wearing a parameter's name"*. **A compile error naming all 41 files is the cheapest failure mode
  available**, and keeping consumers compiling is not worth a parameter that does nothing.
- **⚠ A `.projitems` shared project has NO package identity, so a breaking change carries no
  signal** — nothing to bump, no `NU1605`, no restore warning. [[TASK-473]] measured that property
  from the security side; this is the same property from the API side, and it means the warning must
  be written by hand or it does not exist. The protocol is now in
  [CLAUDE-maintenance.md](CLAUDE-maintenance.md) § Breaking changes in a shared project: a
  `CHANGELOG.md` entry naming the member, both signatures, and the migration. A README update is not
  a substitute — it is a file inside the framework, and the people who need the warning are outside
  it.
- **The migration was never hard, which is the point.** BardStudio — the other consumer implementing
  `Tool` — did it without difficulty. One of two followed; the other was simply never told.

---

## 2026-09-20 — A live suite that invents its own server gate never runs in CI

[[TASK-042]] follow-up, from a red `live-tests` run. `Birko.Data.SQL.Providers.Tests` gated its three
CRUD round-trips on `BIRKO_{PROVIDER}_TEST=host;db;user;pass` — a packed variable used by that suite
and nothing else, while the other eleven SQL suites in the same job read the per-field
`BIRKO_*_HOST` / `_PORT` / `_USER` / `_PASSWORD` / `_DB` group the workflow actually sets. Three
things worth carrying:

- **⚠ `BIRKO_REQUIRE_LIVE` converted the mismatch into a red job, which is it working.** The gate
  found nothing, the promotion refused to call that a skip, and the job went **3 failed / 7 passed in
  134 ms** — the duration being the tell, since all three threw before opening a socket. Without the
  promotion this would have been eleven weeks of green instead.
- **⚠ A gate verified only by its author is verified against their shell, not against the fixture.**
  The sign-off's live 10/10 was real, measured with the packed variables exported by hand. Its own
  mutation table records *"env var absent with `BIRKO_REQUIRE_LIVE=1` → 1 failed"* — exactly the
  state CI was in, filed as a passing mutation test rather than recognised as the CI configuration.
- **The fix reads what the fixture already sets; the workflow is unchanged.** Teaching
  `live-tests.yml` the packed names was the smaller diff and was rejected — it leaves two gating
  vocabularies in one job, which is what produced the defect. **A live suite joins the family's gate;
  it does not bring its own.**

## 2026-09-19 — The four root helper scripts were PowerShell, and none of them ran on Linux

[[TASK-476]]. `audit-declarations`, `audit-dependencies`, `audit-consumer-versions` and
`install-skills` are now **.NET 10 file-based apps** (`dotnet run audit-dependencies.cs`); the `.ps1`
originals are deleted. PowerShell 7 is itself cross-platform, so the language was never the blocker —
every one of the four was written with Windows path assumptions. Six things worth carrying:

- **⚠ Three of the four failed in the SILENT-WRONG-ANSWER direction, which is why nobody noticed.**
  `audit-consumer-versions` was the worst: consumer imports are written `$(BirkoSrc)\Birko.Helpers\…`
  — the MSBuild file format, backslash-separated on *every* platform, across all 173 projitems — so on
  Linux the substituted path could not be opened, the transitive import graph came back empty, and
  **every consumer reported 0 imports**. The script's own header names that exact state: *"a consumer
  you know imports Birko and that shows 0 is a defect in this script, not a clean result."*
- **⚠ And one of them was [[TASK-474]] arriving a second time, from a different direction.** That task
  fixed a literal tab in `'Framework\tests'` that had silently dropped the entire `tests/` bucket,
  leaving the sweep reporting **81 of 248** projects as a whole-tree result. On Linux the *correctly
  typed* same expression fails the same way, and defeats the same `if (-not $buckets) { throw }` guard,
  because `Consumers` still resolves. The port closes it: **every declared bucket must resolve, each
  missing one is named, and the run stops.** *A guard for "none" is not a guard for "fewer than asked for."*
- **The shape was chosen on a measurement, and the runtime cost went the other way from expectation.**
  `.cs` file-based app: ~1.0s after an edit, 0.6s unchanged — against the PowerShell's 4.2s. So the port
  is **4–7× faster** than what it replaces. `.csx` (dotnet-script) was rejected on its
  `dotnet tool install -g` dependency, not on speed; the `csharp-script` skill's *"~15–20s cold start"*
  did not hold here, because that figure assumes a `#r "nuget:"` restore and these are BCL-only.
- **⚠ Porting to C# fixes none of the path bugs by itself, and that was the decisive point in choosing
  what to change.** `Path.Combine(root, "Framework\\tests")` is exactly as wrong on Linux as the
  PowerShell was. All ten path expressions were fixed by hand; the language change only removes the
  pwsh dependency. **Do not let a rewrite launder a bug into looking fixed.**
- **⚠ A rewritten checker is a NEW checker.** Each original carries *"verify the check can fail before
  believing it"*, and between them they encode four measured defects — the magenta-over-green bug,
  the dropped `tests/` bucket, the CPM blind spot found the day Symbio adopted it, and the
  floors-vs-`PINNED` verdict that *changed a result*. Reproducing the baselines byte-for-byte was
  necessary and **not sufficient**: each was re-proven against its own fixture, mutating a real
  declaration and asserting the exact row.
- **⚠ `install-skills` does NOT use the portable API on Windows, deliberately.** A directory *symlink*
  there needs Developer Mode or elevation; a *junction* needs neither, which is why the original used
  one. `Directory.CreateSymbolicLink` would have been a portability fix that broke the platform the
  script already worked on. .NET has no junction API, so Windows shells out to `mklink /J` and Linux
  takes the symlink. Path handling itself has **one producer**, `tools/AuditCommon/Paths.cs` — it is
  what broke, so it does not get copied into four files.
- **⚠ There was a FIFTH script, and the survey that missed it was rooted in the wrong place.**
  [[TASK-477]]: the sweep ran from `Birko.Framework/` while `tests/` is a *sibling* at the repo root,
  so `tests/Birko.Data.SQL.SqLite.Tests/tools/gen-cold-table-probes.ps1` was never in the search
  path — a search rooted where you happen to be standing answers a narrower question than the one
  asked, and reports it in the wide question's words. It had the same Linux defect (it wrote a junk
  file with a backslash in its name, left the real output untouched, and exited 0) **and a worse
  one: it never produced `PgColdTableProbeModels.g.cs` at all**, which nonetheless carried its
  `// GENERATED by … do not hand-edit` header. A hand-maintained file wearing a generated file's
  warning is the worst of both — nobody dared edit it and nothing could regenerate it. Both targets
  are now profiles in one generator, and regeneration is byte-identical to what was committed but
  for the provenance line, **including the blank line PostgreSQL has and SQLite does not**.

---

## 2026-07-09 — BREAKING: `Tool.ExecuteAsync` and `ILlmProvider` take a `CancellationToken`

*Recorded 2026-09-23 by [[TASK-483]]. This entry is late by 2½ months — `6b4e374b` shipped the change
with no changelog entry, and a shared project carries no package version to signal it, so consumers
learned about it only by failing to compile. The protocol that should have caught this is now in
[CLAUDE-maintenance.md](CLAUDE-maintenance.md) § Breaking changes in a shared project.*

`Birko.AI.Contracts/Tools/Tool.cs`:

```csharp
// before
public abstract Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input);
// after
public abstract Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input,
    CancellationToken cancellationToken = default);
```

**The default value does not make this optional.** An override of an abstract method must match the
full signature, so **every** `Tool` subclass must change, and the compiler reports it as
`CS0534` + `CS0115` naming each file.

**Migration** — add the parameter to each `override`, and pass the token to anything awaited inside:

```csharp
public override async Task<string> ExecuteAsync(string workingDirectory,
    Dictionary<string, object> input, CancellationToken cancellationToken = default)
```

Ignoring the token compiles and is a legitimate first step for a tool that does no cancellable work;
threading it is the point for anything doing file, network or database I/O. `Birko.AI`'s own 9 tools
(`47955695`) and BardStudio's `DJTools.cs` are worked examples.

**Known unmigrated:** DraCode, 41 classes (its TASK-077 § Out of scope).

## 2026-09-19 — A consumer can ship a package older than the framework, and NuGet's own guard cannot see it

[[TASK-473]] + [[TASK-474]], both from one Symbio build failure on a Linux box. The reported errors were
32 × `NU1605` from a stale `Tmds.DBus` pin — already fixed in Symbio and merely unpushed — but underneath
them sat 7 × `NU1504` nobody had chased, one of which was `Npgsql 9.*` against the framework's `10.*`. The
standing rule is in [CLAUDE-maintenance.md](CLAUDE-maintenance.md) § External dependencies; it is
deliberately **not** in [CLAUDE-conventions.md](CLAUDE-conventions.md), which holds runtime-code rules —
same placement as [[TASK-229]] and [[TASK-234]], noted so a later sweep does not read it as a skipped
promotion. Six things worth carrying:

- **⚠ NuGet already enforces this rule for free, and the `.projitems` model gives it up.** "Consumer
  declares something older than its dependency" *is* `NU1605`, an **error** by default — but `NU1605`
  compares across a **package dependency edge**, and a shared project compiled into the consumer's own
  assembly has no package identity to hang one on. So the two declarations are just two items in one
  project: `NU1504`, a warning, about *duplication*, silent on which side is older. A named cost of the
  "ship as real packages is deferred" decision, which nobody had priced.
- **The policy, settled with the user:** a consumer never declares **lower**; **higher** is allowed and it
  owns the breakage; **equal** means do not declare it at all. The middle shape is the trap — a second
  `Include` is a duplicate, not an override, so it must be `Update=`, and an `Update` placed **before** the
  `$(BirkoSrc)` imports is a **silent no-op**, because `Update` only reaches an item that already exists
  and an aggregator's imports sit at the bottom of the file.
- **Measured across all 8 importing consumers: 13 findings in 4 of them** — 3 BELOW, 2 PINNED, 8 EQUAL.
  Symbio owns 8 of the 13; DraCode 3; BardStudio and WorkoutTracker 1 each.
- **⚠ A verdict the first version of the check did not have changed a result.** Comparing *floors* called
  DraCode's `JwtBearer 10.0.0` identical to `10.*`. It is not: the framework floats so a published advisory
  heals on the next restore, and an exact pin freezes that — invisibly, when the pin sits on the floor.
  `PINNED` is not a violation, it is a decision that was living in a file as an unremarked line.
- **⚠ Two BELOW rows are [[TASK-230]]'s leftovers seen from the other end.** That task set the remedy floor
  at `Microsoft.Data.Sqlite ≥ 9.0.19 or ≥ 10.0.11` past a **High** advisory; BardStudio declares `9.0.3`
  and DraCode `9.0.4`. It recorded them as *"8 projects carry their own `SQLitePCLRaw` 2.1.10"* — consumer
  rows to report. One pin below the floor produces many advisory rows: **the audit names the line, the
  sweep names the rows.**
- **⚠ Symbio closed its half the same day, adopted CPM — and that exposed a structural hole in the check,
  which reported it clean by looking in the wrong file.** Under central management the framework's
  declaration is the *bare* half of its pair and the version lives in the consumer's
  `Directory.Packages.props`, so the project files declare nothing and a project-file scan prints a zero.
  Symbio's 16 entries were correct, so the audit was **right by accident**. Closing it added five findings
  that were structurally invisible, in the three consumers already on CPM. **Half the importing consumers
  are now CPM: this is the common case, not the exotic one.** A second pass was then needed to make the
  rows honest — the first version resolved a bare `Include` against the central file and printed
  `Include=9.0.3` for a csproj containing no version at all, reporting one fact twice and naming the wrong
  file to fix. **A finding must name the file that holds the thing it complains about.**
- **⚠ The fixture found a defect in the checker before anyone trusted it, and `audit-dependencies.ps1` had
  the same one for real.** The new script printed "could not be compared" in magenta and then a **green**
  "nothing found" underneath — the exact failure its sibling's header warns about. And reading that sibling
  to copy its discipline is how [[TASK-474]] surfaced: [[TASK-457]]'s migration rewrote `'Framework.Tests'`
  → `'Framework\tests'` with a **literal tab** for the `\t`, so the bucket silently vanished, the
  `if (-not $buckets) { throw }` guard could not fire because `Consumers` still resolved, and the sweep has
  been reporting **81 of 248 projects** as a whole-tree result since 2026-09-18. Six occurrences in three
  files, two of them in the scaffolding skills that create test projects. **A guard for "none" is not a
  guard for "fewer than asked for."**

## 2026-09-18 — The framework is one repo: 349 repos consolidated, with every commit preserved

[[TASK-457]], closing the open question `docs/adr/ADR-001` (the former untracked
`WORKSPACE-STRUCTURE.md`) left in June. The family was **365 git repos** on a personal account; the
framework is now `Birko-Framework/Birko.Framework` — 178 projects at the root, 167 test projects under
`tests/` — beside `Birko-Framework/Birko.Web` and `Birko-Framework/Birko.Sandbox`. Consumers untouched.
**349/349 absorbed, 0 failures.** Eight things worth carrying:

- **Commit reconciliation was exact: 4,096 = 2,676 + 1,074 + 1 root + 345 merges**, and history
  survives as history — oldest commit **2019-03-15**, with `git log --follow` and `git blame`
  resolving back *through renames* (`Birko.Data.SQL/Attribute/` → `Attributes/`). `filter-repo
  --to-subdirectory-filter` then merge, 349 times.
- **⚠ The strongest argument for the migration was a defect already on file.** [[TASK-131]] measured
  that every spec area globbed *out* of the aggregator's repo while `generated-at` stamped only that
  repo's HEAD, so `/specs verify`'s staleness primitive **could never observe a source change** — not
  weak, *decorative*, with `roadmap` DV7/DV8 inheriting it. One repo fixes it outright. **A polyrepo
  had been the root cause of a filed defect for six weeks and nobody had connected the two.**
- **A fix and its test could not be atomic, and three things silently followed:** `git bisect` ran
  tests from the test repo's **HEAD** — a tree from a different day, so you were not testing the
  commit you thought; CI could not know which test-repo commit matched a framework commit; and
  `git revert` of a fix left its test behind, asserting the fixed behaviour and going red for the
  wrong reason. For a codebase whose method is mutation testing, that is the real cost.
- **The size argument was measured away, and inverted.** 178 repos ≈ 47 MB of history; the
  consolidated repo packs to **14 MB** — the 200 MB aggregator was **6,566 never-gc'd loose objects**,
  not content. So **no history rewrite was needed**: `mermaid.min.js` (3.2 MB) and the 1.5 MB audit
  file stayed, and the audit file turned out to be referenced by 8 task/story files anyway.
- **⚠ `.github/workflows/` is read only from the REPOSITORY ROOT.** The four `token-parity.yml` copies
  existed per-repo *deliberately* — *"a gate that only fires on the source cannot catch an edit made to
  the output"*, the failure that had already happened twice — and three of them became **inert files**
  the moment their repos became directories. Replaced with one root workflow per repo, four checkouts
  down to two. **When a repo becomes a subdirectory, everything that only works at a repo root dies
  silently.**
- **⚠ Deleting duplicated boilerplate ripples into the rules that mandate it.** 334 identical
  `.gitignore` and 266 `License.md` went to one root each — and that invalidated the New Project
  Checklist, two scaffolding skills, and a `verify-birko-conventions` check that asserts *every project
  dir must have `License.md` and `.gitignore`*, which would have failed **345 times**. The root
  `.gitignore` also had to keep the aggregator's `!.claude/skills/` un-ignore and an exception for the
  tracked `.code-workspace`, or it would have started ignoring files the repo deliberately keeps.
- **⚠ Windows MAX_PATH bit twice and `safe.directory` is protected-config only.**
  `--to-subdirectory-filter` doubles the name depth, so `Birko.Communication.OAuth.Providers.Tests`
  blew 260 chars under a long scratch path — git needs `core.longpaths=true` and Python's `io.open`
  fails outright. And `-c safe.directory=*` is **ignored by design**; a temp `GIT_CONFIG_GLOBAL` that
  `[include]`s the real one works and leaves the machine's config untouched.
- **⚠ 46 repos had unpushed commits, so the local disk was the source of truth, not GitHub.** The
  migration cloned from local paths. Worth stating because the instinct is to clone from the remote.
  Still outstanding by explicit decision: **433 commits in WorkoutTracker (298), Presenter (72),
  BardStudio (50) and Latent (13) are local-only with no remote.**

## 2026-09-17 — A migration filter that named a field but matched nothing deleted the whole collection

TASK-314, the last high-tier `migrations` task and the fifth member of the scope-guard family — the first
where the filter is **data** rather than a predicate, so `PredicateScope` has nothing to analyse. All five
findings **CONFIRMED, 2 wider than filed, 0 refuted.** 263/263 green across 7 suites (205 before, 58 new),
plus 894 in four `Birko.Data.Core`-consuming suites to show the exception change did not ripple. **Eight
disjoint mutations.** The standing rules are in § Conventions. Nine things worth carrying:

- **`{"status":{}}` is a typo that meant "everything".** It takes the object branch in every translator and
  the operator loop adds nothing, so the clause came back empty and each caller appended its constraint
  *only when non-empty*: SQL emitted `DELETE FROM {table}` with no `WHERE`, RavenDB sent
  `FROM '{collection}'` unfiltered, Cosmos selected every document and deleted them one at a time.
  Confirmed on all four named backends.
- **ElasticSearch reached the same end state with a NON-NULL query.** `BoolQuery { Must = [] }` is
  well-formed and means match-all, so the obvious guard — refuse a null query — never fires. Third time
  this family has arrived as *a one-term thing that looks ordinary and means everything*, after `1 = 1`
  and `{ "$nin": [] }`. The discriminator has to be the **term count**.
- **One producer in `Birko.Data.Migrations`, not four copies**, guarding on each backend's own
  translation rather than re-parsing the JSON — so the guard and the emitted statement cannot disagree.
  Reusing `WholeTableWriteException` was priced first: all 4 consumer aggregators importing Migrations
  already import `Birko.Data.Core`.
- **Guard the whole verb family — including `CountDocuments`, which the finding did not name.** A count
  answering for the whole collection beside a delete refused on the identical filter is § TASK-313's
  defect. Safe to widen because the only way to mean "everything" here is the explicit `{}` door, which is
  untouched and pinned on every backend.
- **⚠ MongoDB and InfluxDB are immune by a DIFFERENT mechanism, measured and pinned rather than "fixed
  from symmetry".** Mongo hands the parsed document to the driver, where `{"status":{}}` is an exact match
  on an empty subdocument; Influx refuses a JSON filter outright (CR-M111).
- **`SH-H029` was wider: the gate one line ABOVE the filed one has the identical defect and fires first.**
  NEST's `ExistsResponse.Exists` is `HttpStatusCode == 200`, so an unreachable cluster answers "the index
  is not there". Measured — reverting only the unfiled half reds all 3 tests, i.e. fixing what the finding
  named would have changed nothing observable.
- **`SH-H033` was wider in the other direction: points are stamped with the migration's AUTHORED date.**
  So the 365-day expiry did not merely age records out — a migration authored over a year ago fell outside
  the retention window the moment it was written and was never durably recorded at all.
- **⚠ Two mutations failed ZERO, and both were my tests rather than the fix.** `SH-H030`'s suite never
  reached the swallow: `GetAppliedVersions` opens with `EnsureInitialized()` → `FindBucketsAsync()`,
  **outside** the try (§ TASK-291's exact trap) — and the second attempt, which did reach `QueryAsync`
  inside the try, met a raw `HttpRequestException` that is not an `InfluxException` and was never
  swallowed either. So that swallow only ever fired for failures Influx itself *reports*, which needs a
  live server; the offline cover is now an honest source scan and both dead ends are written into the test
  file. The Raven mutation exposed the same shape: a scan asserting the guard's call site but not the
  helper's counting.
- **⚠ And `SH-H031`'s fix had to go where the state is, not where the defect is.** `IMigrationStore` cannot
  carry a session in its signature without changing every backend, so it is ambient on the concrete store
  — entered through a **self-restoring scope**, because per-caller state assigned onto a longer-lived
  object is the trap § Conventions keeps recording. Its behavioural assertion needs a replica set, not
  merely a mongod, and skips loudly rather than passing when it finds one.

## 2026-09-17 — A ViewModel update blanked every column the ViewModel could not express

TASK-316 / `SH-H034` + `SH-H035`, ranked to the top of [[STORY-051]] as silent corruption of a stored row
on an **ordinary** write path. **Both confirmed WIDER than filed.** 37/37 in
`Birko.Data.ViewModel.Tests` (17 pre-existing + 20 new), 263 across seven suites, **eleven disjoint
mutations, every one red**. Ten things worth carrying:

- **A ViewModel is a PARTIAL projection, so an update built from a fresh model is structurally unable to
  be correct.** `Update` called `LoadModelInstance` — `CreateModelInstance()` + `MapToModel` — and never
  read the row; every backend then persisted it whole. So `CreatedAt`/`UpdatedAt` and the `TenantGuid` a
  wrapper injects — columns a ViewModel *cannot* map — were reset to their defaults on every update. The
  fix maps onto a **detached copy of the stored row**.
- **⚠ Both findings were WIDER, in different directions, and both widenings changed the work.** `SH-H034`
  was filed against the two single-item repositories; the two **bulk** ones use the same helper, so it was
  **4** update paths. `SH-H035` named 5 backends; measured, it is **96** `storeDelegate?.Invoke(...)` sites
  with **0** consuming the result.
- **⚠ And all nine live consumer repositories derive from a BULK base** — seven via
  `ElasticSearchRepository`, two via `AsyncDataBaseRepository` — i.e. the half the finding did **not**
  name. Fixing only the filed pair would have left **100% of the live consumers broken** while closing the
  ticket. § TASK-215 is usually argued from consistency; here it was the difference between fixing the
  defect and fixing nothing. **Widen on the root cause, then measure which half the consumers use.**
- **⚠ The inherited reach number was wrong, and re-measuring at the close gate inverted it.** The task
  recorded *"0 consumer `.cs` references to `AbstractViewModelRepository`"* — true, and irrelevant, because
  consumers never name the base. Re-measured: **9 `override void MapToModel`** across **2** repos, so
  **live, not latent**. § TASK-283's *grep for the subscription, not the identifier*, as *grep for the
  override, not the base name*. One of them, `ProductRepository.cs:25`, even documents the false
  assumption: *"Guid, CreatedAt, UpdatedAt are handled by base"*. Nothing handled them.
- **⚠ THE REVIEW GATE REWROTE THIS FIX, and that is the session's main lesson.** The version that was
  36/36 green and read cleanly had three real defects that `/code-review` and a security pass found
  between them. None was visible from the tests.
- **⚠ The worst of the three was a rule already in this file, six days old.** The merge mutated the object
  the store handed back — SH-H016's mechanism, which [[TASK-313]] wrote up as *hand the inner store a
  detached copy*. So the update reached store state **before** and **independently of** the write: a failed
  write left it applied, and on JSON/XML the next unrelated write would flush it to disk. **And my own
  probe store detached, which is exactly what hid it** — the test double was kinder than every real
  backend, so the suite could not see it. Proving the fix needed a *live-reference* store.
- **⚠ Enabling a dormant optimisation is a behaviour change, and it was backed out.** Making the inert hash
  skip real looked like the point of `SH-H035`. `AuditStoreWrapper`, `TimestampStoreWrapper` and
  `EventSourcingStoreWrapper` all sit **inside** `Store.Update` in `StoreWrapperBuilder`'s **recommended**
  chain, so a suppressed write silently drops the audit stamp, the `UpdatedAt` bump and the domain event —
  and `VersionedStoreWrapper`'s optimistic check stops running. § TASK-287: a fix must not smuggle in a
  behaviour change. The write stays unconditional; the decision is [[TASK-453]].
- **The skip's two silent-loss paths survive as GUARD TESTS rather than as behaviour.** While it existed it
  had a stale hash oracle (a caller restoring a value someone else changed matched the old hash and their
  write was dropped) and a hash refreshed before the write (so a retry after a failure was a no-op). Both
  are now tests that red on the naive re-enable, written onto TASK-453. **Building a thing and taking it
  out can still leave the measurement behind.**
- **Hoisting a delegate changes WHEN it sees things.** `CreateCore` assigns `data.Guid ??= …` *before*
  invoking the store delegate, so a transform that ran there could stamp child rows with the new key.
  Moving it out would have taken that away silently — so the key is pre-assigned first, which every store
  honours because every one uses `??=` (checked, not assumed).
- **Cost recorded rather than hidden, and the cheap alternative refused for a measured reason.** The merge
  is **one extra read per updated entity, including on the bulk path**. A single bulk read keyed on a Guid
  `Contains` would be one round trip and is the translation landmine § TASK-218/137 record across these
  eight backends, so `Read(Guid)` — no translator involved — was chosen deliberately. **Contract change
  stated where a consumer meets it:** `MapToModel` may now receive a **populated** target, so it must
  assign rather than accumulate; checked against all nine consumer implementations, 0 of 9 accumulate.
  ⚠ Spawned [[TASK-451]], [[TASK-452]], [[TASK-453]], [[TASK-454]].

## 2026-09-17 — Localized writes destroyed the default-culture text, and localized deletes hit the wrong rows

TASK-313, the first of [[STORY-051]]'s seven remaining high triage tasks and the top of its blast-radius
ranking: `SH-H015`/`SH-H017` claim silent corruption of stored text and `SH-H018` a destructive statement
selecting a different set of rows than its own read. **3 CONFIRMED, 1 CONFIRMED-NARROWER, 0 refuted.**
**112/112 green** (79 pre-existing + 33 new), **four disjoint mutations** — A 7, B 9, C 5, D 6 of 112. The
standing rule is in § Conventions. Eight things worth carrying:

- **All four are one root cause seen from four sides:** the decorators treat an entity's own column and
  its translation as the same slot, and they resolve a filter for reads but not for writes. Fixing the
  file a finding happened to name would have left three copies live, which is why the rule now lives once
  in `Decorators/LocalizedEntityFields.cs` and all four wrappers call it.
- **⚠ The obvious fix wrote through, and only a test caught it.** Preserving the base column by swapping
  the caller's values and restoring them in a `finally` fails on exactly the stores `SH-H016` is about —
  they keep the reference, so the restore lands in the store. 4 tests red. The fix hands over a detached
  copy instead.
- **⚠ All 79 pre-existing tests passed against the unfixed code and still pass now.** Nothing in a
  harvest-grade suite could see any of the four defects — the reason they survived. A green suite said
  nothing.
- **`SH-H015` narrowed on measurement:** the corruption holds for `Update`, where a stored default-culture
  value is destroyed; `Create` has no stored row, so both the column and the translation take the caller's
  text, which is a fallback and not a defect. Deliberately unchanged, and said so rather than fixed from
  symmetry.
- **Mutation B reds an `SH-H015` test, and that is the finding not the leak.** `SH-H016` *defeats*
  `SH-H015`'s fix on a live-instance store: preserving the base column works by reading the stored value
  back, and a corrupting read leaves nothing correct to read. The coupling is recorded on the finding.
- **The crossed-row fixture is what makes `SH-H018` provable** — one row whose Slovak *translation* is
  `Stolicka`, one with `Stolicka` in its *base* column — so a predicate naming it under `sk` has a right
  answer and a wrong one, and the delete is asserted to agree with the equivalent read.
- **Both twins are covered, because they are different code.** The async bulk wrapper implements
  `UpdateAsync(filter, action)` and `DeleteAsync(filter)` by reading and looping where the sync one hands
  a callback to the inner store (§ TASK-245: the twin you patched may not be the one anything calls).
- **⚠ Consumer reach re-measured: 0 `.cs` files across all 16 consumer repos**, so nothing observable
  changes for a consumer today — a reason not to overstate urgency, and per § TASK-219/256 not a reason to
  discount the fix.

## 2026-09-17 — `Destroy()` read as disposal on the framework's central store interface

TASK-321 / `SH-H046`, picked because it was the **only non-latent** item left in the high tier — every
other one measures 0 consumer references, while `IStore` is the interface every consumer reads.
`Destroy()` / `DestroyAsync()` were documented as *"destroys the store and releases all resources"*,
while all 17 implementations permanently delete data and `RavenDBStore` drops the **entire database**
(`hardDelete: true`). **133/133 green** across four suites, 7 new, **four mutations**. Documentation
only — no implementation changed. Seven things worth carrying:

- **⚠ The finding's supporting claim was FALSE, and correcting it made the defect worse, not smaller.**
  It said *"no store implements IDisposable, so a consumer looking for cleanup finds only Destroy()"*.
  Measured: `RavenDBStore` and `InfluxDBStore` declare it and the SQL stores reference it, releasing
  exactly the resources the doc claimed. So the doc did not merely mislead — it **described what an
  existing, correct member already does**, giving a reader no reason to look for `Dispose()`. Disposal
  is genuinely absent from the *contract*, which is why the fix belongs there and on no implementation.
  **Re-verify a finding's supporting claims, not only its headline**; this one changed the framing.
- **⚠ Widened by the SPEC REGEN, not by reading code.** Grepping the spec tree for the old phrase found
  a second area documenting the same disagreement, which traced to `IBaseRepository.Destroy()` carrying
  the **identical sentence** — and every repository family forwards to the store, so a SQL repository's
  `Destroy()` drops the entity's table. Fixed together per § TASK-215: a warning on one contract beside
  a reassurance on the other, for one operation, is the half-fix that rule names. **Step 7 is a place
  findings are discovered, not just a place specs are updated.**
- **A doc fix with no test is a doc fix somebody reverts while tidying.** The tests pin the contract
  shape (no disposal member, so the redirect stays honest) and the doc text itself. Restoring the old
  summary reds 2; deleting the paragraph that names the alternatives reds 1 — § SH-H037's *a guard that
  only says no gets reached around*, as an assertion.
- **⚠ The doors were verified before being named** (§ TASK-263). `Delete(filter)` is on
  `IBulkDeleteStore<T>`, but `DeleteAll()` is a **base-class** member and on no interface — so the doc
  says that rather than implying otherwise, and a test asserts both against the types.
- **⚠ A mutation showed two of my own tests were duplicates.** Making InMemory's `Destroy` a no-op red
  2 tests and **neither was mine** — the pre-existing behaviour tests carry that weight. My versions
  were deleted and the class remarks point at them. *A mutation tells you who owns a guarantee, not
  only whether one exists.*
- **⚠ Third scan this session to match its own explanation, and the fix had to be right twice.** The
  new remarks quote the old wording to record it, so a flat `NotContain` fails; a line-based filter
  then passed on the store interfaces **by luck** (each quotation on one line) and failed on the
  repository contract, whose async remark wraps across two. Both files now share one
  `WithoutQuotations` helper — two tests checking one thing two different ways is the shape this file
  keeps recording, and it does not stop being that because they are tests.
- **Rejected, with reasons recorded rather than left implicit:** renaming to `DestroyAll` (§ Conventions'
  naming rule is about a short name one keystroke from a safe one; `Destroy` is already alarming and it
  was the sentence underneath that disarmed it — and a rename breaks 17 implementations, 7
  `JobQueueSchema.DropAsync` helpers and every wrapper), and adding `IDisposable` to `IStore` (a design
  decision about a central interface, not something to slip into a documentation fix).

## 2026-09-16 — The Cosmos migrator escaped with the wrong dialect, and three parts of the fix had no test

TASK-450, spawned by [[TASK-447]]'s own criterion and closing that thread. `FormatSqlValue` escaped a
string by **doubling the quote** — the SQL-standard rule, which Cosmos NoSQL does not use — so the
framework held two mutually incompatible escapers for one dialect. **23/23 green** (14 → 23), **four
mutations**. Six things worth carrying:

- **Two escapers for one dialect means at most one is right, and here neither was.** Measured offline:
  `O'Brien` → `'O''Brien'` is two adjacent literals (a syntax error), and `a\' OR 1=1 --` →
  `'a\'' OR 1=1 --'` closes the literal early because **a backslash in the value was never escaped at
  all**. So the doubling is a *correctness* defect and the unescaped backslash is the *injection* —
  the same class as TASK-447, reached from the opposite direction.
- **⚠ Three parts of the fix first measured ZERO on their mutation, and that is the session's real
  finding.** I had fixed `Bind`, its three call sites, and the schema builder — and nothing tested any
  of them, because all of them sit in methods that touch a live Cosmos container before building a
  statement. Without the mutations the change would have shipped a statement full of `@pN`
  placeholders with nothing bound to them. **A fix you cannot mutate into failure is a fix you have
  not tested**, however obviously correct it reads.
- **Reach for what the shape actually permits.** `Bind` is `internal static`, so it got a direct test;
  the call sites and the schema builder got **source scans** — weaker than a behavioural test, and the
  honest alternative to none. Each scan records in its remarks what its mutation measured, so nobody
  later mistakes it for belt-and-braces.
- **Values and identifiers are treated oppositely, deliberately.** A value is parameterised (a bound
  value has no grammar to break out of); a field **name** cannot be a parameter, so escaping is the
  only containment — and CR-M104's rule became one shared producer, because
  `CosmosDBSchemaBuilder.RenameField` had been interpolating a caller's field name with **no escaping
  whatsoever** while its sibling in the same project escaped. One rule, two behaviours, two files that
  ship together.
- **⚠ A test was the defect's alibi.** `ParseFilterToSql_EscapesSingleQuotes` asserted `'O''Brien'`,
  which made a wrong escaping scheme look like a considered decision. § TASK-284's rule, third sighting
  this week — and the replacement asserts the payload is **absent** from the clause rather than
  correctly escaped, a claim that cannot rot as the grammar changes.
- **⚠ The P1 rating was understated and is left as filed.** It was chosen because the parser's
  behaviour was unmeasured, and the task's first criterion existed to settle it — which it did, as
  injection, i.e. TASK-447's P0 class. The frontmatter is not rewritten after the fact: a priority is a
  record of what was known when it was filed, and the correction belongs in the outcome.

---

## 2026-09-16 — Seeded noise was not reproducible across .NET versions, and 14 tests could not see it

TASK-449, filed by hand rather than harvested and picked by explicit instruction — it sat in
`tasks/_loose/` with an empty `findings:` and no `review-intake` parent, so nothing ranked it.
`PerlinNoise` and `SimplexNoise` both take a seed and both shuffled their permutation table with
`new System.Random(seed)`, whose algorithm changed in .NET 6 and carries no cross-version stability
guarantee. **130/130 green**, 9 new, **three mutations**. Six things worth carrying:

- **Seedable and reproducible are different properties, and the call site cannot tell them apart.** A
  constructor taking a seed *looks* like it promises a stable sequence. That is the whole reason this
  was invisible, and it is why the fix ships a **per-type reproducibility table** in
  `Birko.Random/CLAUDE.md` rather than only a code change — a consumer picking an RNG for replay or
  procedural generation should not have to read the source to find out.
- **⚠ The area had 14 tests and every one of them passes against the defect.** They assert ranges,
  continuity, zero-at-integer-coordinates, and that two instances agree **within one process** — where
  `System.Random` is perfectly deterministic. The thing never asserted was a **value**, which is the
  only assertion that can fail when the runtime changes underneath. Measured: reverting the fix reds
  8 of 130 and leaves all 14 green. § TASK-284's rule, in its purest form yet.
- **Extract to one producer when the defect IS the duplication.** The task proposed "roughly two lines
  per file" and that is correct and smaller. `NoisePermutation.Build` was extracted instead because
  two files were independently deciding where their randomness came from — which is how they came to
  make the same wrong choice. A shared producer makes the next such edit impossible to get half-right.
- **A golden vector must pin the CONSTRUCTION, not just determinism.** Mutation B keeps SplitMix and
  changes only the seed widening (`(ulong)seed` → `(ulong)(uint)seed`); it reds 2 of 130. Without a
  mutation at that granularity, "the vectors pass" would only prove *some* deterministic generator is
  in use.
- **⚠ A source scan over files that explain the defect must strip comments, or it matches its own
  explanation.** All three noise sources discuss `System.Random` in their doc comments — deliberately,
  so the reason stays with the code. Mutation C removes the stripping and the guard fails on itself.
  § TASK-276's self-matching trap, arriving from the other side: there the fix was to *assemble* the
  forbidden literal, here it is to scan code rather than prose.
- **⚠ The tracking convention contradicts itself, and this task is both halves of the evidence.**
  § *Task tracking* prescribes filing single-sub-project work in the sub-repo; **1 of 178**
  sub-projects has a `tasks/` folder, and `/tasks pick`, the dashboard and [[fix-next]] all run from
  the aggregator. So the prescribed location is *filed and scheduled by nothing* — and the
  aggregator's own `_loose/` is only marginally better, since a task there with no `findings:` and no
  `review-intake` parent is outside the pool too. Recorded rather than given an id: the decision
  belongs to whoever owns the convention, not to a defect fix in `Birko.Random`.

---

## 2026-09-16 — A Cosmos view filter's string value could break out of its own quotes

TASK-447, spawned by [[TASK-322]]'s close gate the same day and worked next because it is the same end
state reached with the caller holding the predicate. `CosmosFilterTranslator` rendered a string
operand as a quoted literal escaping only `'`; Cosmos NoSQL escapes with **backslash**, so a backslash
in the input consumed the escape the code had just added. **35/35 green**, 11 new + 6 inverted,
**three mutations**. Seven things worth carrying:

- **The containment is the API shape, not a better escaper.** Values are now **bound as parameters**.
  Both execution sites already built a `QueryDefinition` and simply never called `WithParameter`, so
  the mechanism was present and unused — and § TASK-308/SH-H028's rule is *prefer removing the grammar
  to escaping it*: escaping is a blacklist against a documented set that can grow, a bound value has
  no grammar at all. **Check for the unused mechanism before designing an escaper.**
- **A rendering layer that needed fixing twice is a rendering layer to delete.** CR-M086 corrected the
  hand-written literal formatter for enums and for `DateTime`; the `_ => value.ToString()` fallback
  still emitted **unquoted** text for anything unlisted. All of it is gone. The SDK serializes a
  parameter with the same serializer that wrote the document, so the stored form and the compared form
  match by construction instead of by a guess about System.Text.Json's defaults.
- **⚠ Say what the change gives up.** No offline test can see the wire format of a bound `DateTime` or
  `Guid` any more, and the inverted test file says so in place rather than quietly dropping the
  coverage. That is the trade, not an oversight.
- **⚠ A mutation that failed NOTHING was the most useful result of the session.** Deleting the
  enum-to-numeric conversion left all 35 green. Measured why: C# builds `v.State == Status.Published`
  as `Convert(v.State, Int32) == Convert(2, Int32)`, so the operand evaluates to a boxed **`Int32`**
  and never reaches the `is Enum` branch — which is reachable only through an operand whose static
  type is `object`. The test was aimed at the wrong shape. Retargeted, it reds; the ordinary shape is
  kept as a second test recording that the **compiler**, not this code, satisfies CR-M086 there.
- **Assert the absence of caller text, not the correctness of an escape.** The payload theory asserts
  that the input appears **nowhere** in the query text and **verbatim** in the parameter. That claim
  cannot rot as the grammar changes, where a list of correctly-escaped payloads can.
- **⚠ Measured versus documented, kept apart.** The *rendering* is measured. That the old rendering
  **parses** as an injection is read off Cosmos NoSQL's literal grammar and is **not** executed —
  that needs a live account. Both the task and the test file say which is which.
- **⚠ Spawned [[TASK-450]] (P1), and it is wrong a DIFFERENT way.** The task's own criterion sent me to
  check the Cosmos migration emitters:
  `Birko.Data.Migrations.CosmosDB`'s `FormatSqlValue` escapes with **SQL-standard `''` doubling**,
  which Cosmos does not use at all — so the framework held two mutually incompatible escapers for one
  dialect and at most one could be right (§ TASK-274). Filed P1 rather than P0 **because its effect on
  the parser is not yet measured**, and calling it a leak would be a claim ahead of its evidence.
  § TASK-253 had already flagged that file as the one site left out of the `EscapeLiteral` convergence.

---

## 2026-09-16 — A Cosmos view filter that could not be translated returned every tenant's rows

TASK-322 / `SH-H055`, the last backend still holding the fail-open CR-H047 closed on ElasticSearch and
TASK-268 generalised. `CosmosFilterTranslator.Translate` wrapped its whole recursion in
`catch { return string.Empty; }`, and both consumers append the WHERE only when the clause is
non-empty -- so an untranslatable predicate produced **no WHERE at all** and the aggregate ran over
every document. **15/15 green**, 9 new, **four disjoint mutations**, plus a measurement taken before
the fix existed. Seven things worth carrying:

- **The empty string was overloaded THREE ways, and only one of them was the defect.** "No filter
  supplied", "translation failed", and "always true" all rendered as `""`. That is why *stop
  swallowing* is the wrong fix on its own, and it is § TASK-308's *the empty state is OVERLOADED*
  arriving in a second translator -- there the ambiguity was between "constrains nothing" and "nothing
  was parsed", here it has a third member.
- **⚠ `x => true` WORKED, by accident, and the test that proves it passed against the unfixed code.**
  A `ConstantExpression` hit the unsupported-node throw, was swallowed, and the empty clause happened
  to mean the right thing. A naive throw turns a working call into an exception -- `PredicateScope`'s
  *a false refusal breaks working code*. **Write the test before the fix and the accident is visible;
  write it after and it looks like a requirement you invented.**
- **⚠ And its mirror was a silent wrong answer the finding never mentions.** `x => false` took the
  identical path and therefore matched **every** document instead of none. Same root cause, opposite
  direction, found only by asking what else reaches the swallowed branch.
- **The always-true door is at the ENTRY POINT; a nested constant renders as a literal.** § TASK-137:
  an empty fragment returned for a nested term is silently joined between its neighbours' separators
  into `(c.Amount > 0 AND )`. So the recursion always emits `true`/`false`, and only the top-level
  body short-circuits -- accepting a single `ConstantExpression` node, never a shape that merely
  reduces to true.
- **Refuse with the type the sibling already throws.** `TranslateValue` let
  `InvalidOperationException` escape from `Compile()` for a column-vs-column operand; it now reports
  `NotSupportedException`, so one catch selects "this filter cannot be translated" on Cosmos and
  ElasticSearch alike. Cancellation is excluded from that rewrap (§ TASK-291), and the message carries
  the node's **type** and never the rendered expression (§ TASK-308).
- **⚠ "This needs a live Cosmos" was false, and a harness for it already existed.** `BuildAggregateSql`
  is reached by reflection off a store built from an unreachable connection string -- the shape
  `CosmosViewAggregateSqlTests` had been using since CR-H044. Only *executing* a query needs a server.
  Third instance of § TASK-309's rule; before accepting that a sink is untestable offline, try
  rendering it.
- **⚠ Spawned [[TASK-447]] (P0):** `TranslateValue` escapes `'` and **not** the backslash, so a filter
  value breaks out of its own literal -- measured, `a\' OR 1=1 --` renders as `'a\\' OR 1=1 --'` and
  the remainder is parsed as SQL. Different root cause, so it is its own task rather than folded in.
  The existing `CosmosViewTranslateValueTests` asserts `O'Brien` -- the single input where escaping
  only the quote is correct, which is how the sink stayed invisible in a tested area.

---

## 2026-09-16 — One workflow could relabel and overwrite another's instance, on all seven backends

TASK-315 / `SH-H056` + `SH-H057`, the first of [[STORY-051]]'s ten remaining P1 per-area tasks. **Both
confirmed, one wider than filed.** Every `IWorkflowInstanceStore` backend keeps all workflows and all
`TData` types in one table/collection (SQL: `__WorkflowInstances`), and `SaveAsync` upserted by
`InstanceId` alone before assigning the caller's `workflowName` over whatever was persisted. **116/116
green** across eight suites, 12 new, **six disjoint mutations**. The standing rules are in § Conventions.
Eight things worth carrying:

- **The two findings are one chain and the silent half is the read.** `FindByState`/`FindByStatus`
  filtered on state alone, so a store typed for `OrderData` got `InvoiceApproval` rows — and
  `ToInstance<TData>()` deserializes a foreign payload into a **fully-defaulted** `TData` rather than
  throwing, because System.Text.Json ignores unknown members. A consumer enumerating that result and
  saving then relabelled the foreign row and overwrote its payload, state and history, with nothing
  raised anywhere.
- **⚠ The filed location named SQL; the defect was seven backends, and CosmosDB was wrong the OTHER
  way.** Cosmos scoped those two queries to a constructor `_workflowName` while its own
  `FindByWorkflowNameAsync` filtered on the *parameter* — so it disagreed with its six siblings **and
  with itself** (§ TASK-274). Converging the six onto Cosmos without noticing that would have adopted a
  shape its own third query contradicts.
- **The contract could not be settled by the caller, because there is none.** `IWorkflowInstanceStore`
  has **0** callers in the framework (`WorkflowEngine` never touches it), 0 construction sites in any
  test, and 0 `.cs` files across all 16 consumer repos; the seven backend test projects cover only their
  *model*. So § TASK-309's rule had to be applied to the *interface's own shape* instead: `SaveAsync` and
  `FindByWorkflowNameAsync` both take the name per call, and `TData` is fixed on the store — which makes
  the unscoped `WorkflowInstance<TData>` return type unsound however a backend implements it.
- **That made SH-H056 an API decision, not an implementation one, so it was asked rather than guessed.**
  `FindByStateAsync`/`FindByStatusAsync` now take `string workflowName` first, matching their two
  siblings; Cosmos's field and both constructor parameters are deleted. Affordable because the break is
  **loud** (`CS7036`) and was priced first at 0 call sites — § TASK-260's *removing or retyping a
  parameter is safe in a way that inserting one is not*.
- **SH-H057 is refused at one producer, not fixed seven times.**
  `Birko.Workflow.Core.WorkflowInstanceOwnership.RequireSameWorkflow` throws
  `WorkflowInstanceOwnershipException : WorkflowException`, so one `catch` still selects the family, and
  the message **names both doors this caller has** — delete and re-save, or relabel through the `Store`
  property every backend exposes.
- **This SUPERSEDES CR-L404 rather than reverting it.** That finding made the update branch refresh
  `WorkflowName` so a re-save under a different name "isn't silently kept stale"; with a mismatch refused,
  a stale name is unreachable, so the assignment is provably dead and is deleted — and the scan below
  fails if anyone puts it back.
- **⚠ Six of seven backends cannot be exercised offline, so a source scan is the only cover they have —
  and the mutations prove it.** Un-wiring MongoDB's guard reds **1 of 68**, the scan, while **MongoDB's
  own suite stays green at 8/8**; same for unscoping RavenDB's `FindByStatus`. Reflection cannot see "does
  this method call that helper", so the scan reads the seven sources and also pins the count at 7, so a
  new backend cannot arrive unguarded.
- **⚠ The interface change broke exactly one thing — this task's own pin test — and it was INVERTED, not
  deleted.** Written hours earlier to assert the unfixed read so a later change could not land silently,
  it now asserts the scope (§ TASK-211). Worth recording that a test written to pin a deliberate gap is
  the right artefact even when the gap closes the same session.

---

## 2026-09-16 — Bidirectional sync — the DEFAULT direction dropped every new item, then deleted it

TASK-309, the last open P0 in [[STORY-051]] and the first of its 15 per-area triage tasks to be drained since
TASK-308. All seven high `data-sync` findings: **6 confirmed, 1 confirmed-narrower, 0 refuted outright.**
**220/220 green across 10 suites** (Sync 64, Sync.Tenant 37, Sync.Sql 7, Sync.Json 7, Sync.Xml 7,
Sync.MongoDb 5, Sync.ElasticSearch 11, Sync.RavenDB 9, Sync.CosmosDB 14, Aggregates 59), 38 new, **seven
disjoint mutations**. The standing rules are in § Conventions. Nine things worth carrying:

- **Four findings were one chain, and the chain fired on the shipped default.** `SyncOptions.Direction`
  defaults to `Bidirectional`; `ProcessBatch`'s `Create` arm tested `Direction == Download` then
  `== Upload` **with no else**. So a brand-new entity was counted `Processed`, given a knowledge row, and
  written nowhere — and since the knowledge row was built from the **pre-action** items, it recorded the
  destination as *deleted*. Run two read that as a deletion and, under `RemoteWins`, **deleted the user's
  original row**. The conflict escape was itself a no-op, because every arm required both copies to exist
  and a conflict is only ever raised when one of them does not.
- **The fix dispatches on which side is MISSING, not on `Direction`** — the direction is already applied
  upstream by `DetermineSyncAction`, so a third arm would be a second place where direction is decided.
  Behaviour-preserving for Download and Upload: all 43 pre-existing tests stayed green.
- **The knowledge row now describes the state AFTER the action**, tracked as an `effectiveLocal` /
  `effectiveRemote` pair. Both sides are asserted — a create must not mark the destination deleted, and a
  delete must still mark the deleted side — or "never set the flag" passes as a fix and breaks delete
  propagation.
- **The one-sided conflict arms copy `DetermineSyncAction`'s own `LocalWins`/`RemoteWins` shortcuts**
  rather than inventing semantics, so a policy and its conflict path cannot disagree (§ TASK-274).
- **⚠ `SH-H009` cannot be reproduced from `SH-H011` alone, and the mutation proves it.** With the Create
  arm fixed but the hashes stale, run 1 really uploads, so run 2 sees both sides and takes the Update path.
  A consequence-finding needs its cause broken to fire — which is why the flags are asserted directly too.
- **⚠ The drop moved no counter at all** — not `Created`, not `Skipped`, only `Processed`. The finding did
  not note that, and it is why nothing ever noticed. Now pinned as
  `Created + Updated + Deleted + Skipped == TotalProcessed`.
- **⚠ Half of `SH-H013` was refuted, and fixing it as filed would have caused a regression.** The finding
  says Raven and Cosmos are both wrong "in opposite directions"; measured against the sole caller, Raven's
  conditional predicate is *correct* and its scope-wide delete is the sanctioned all-tenants path. Only
  Cosmos was wrong, and its `root["TenantId"] = null` matched nothing. See § Conventions.
- **⚠ Two areas had zero coverage of the thing that was broken.** The 50-test aggregates suite stayed green
  through the whole `SH-H014` fix — nothing asserted the old many-to-many expansion, which emitted
  `Delete` of the shared **Category** instead of the junction row, so a caller applying it destroyed a row
  every other product shares. And the Cosmos suite had no filter coverage because it believed the filter
  needed a live server.
- **⚠ Spawned [[TASK-445]] (P3):** `ConflictResolution.Merge` has no `case`, no write, no counter and no
  error, so a resolver asking for a merge is indistinguishable from a dropped item — the same silent-drop
  family, but implementing a merge is a feature, not a bug fix, so it is documented and specced as inert
  meanwhile rather than left to be believed fixed.

---

## 2026-09-12 — The migration runner's own bookkeeping table could not be created on MySQL or SQL Server

TASK-332, reported by consumer Symbio after building its 109-table schema on live PostgreSQL 16, MySQL 8.4.11
and SQL Server 2022 CU26 for the first time — every previous Symbio schema had only ever been built on SQLite.
PostgreSQL passed completely. **MySQL and MSSql both failed inside Birko's own migration bookkeeping, before a
single model table was reached**, so the SQL migration runner worked on SQLite and PostgreSQL only. Verified
with `BIRKO_REQUIRE_LIVE` set against live PostgreSQL 16.15, MySQL 8.4.11, SQL Server 2022 CU26 (16.0.4275.2),
TimescaleDB 2.30.0 and on-disk SQLite: **210 tests, 0 failed, 0 skipped** across three suites, 24 new, four
disjoint mutations. The standing rules are in § Conventions. Eight things worth carrying:

- **Both defects were reproduced against live servers before a line was written**, verbatim: MySQL's
  `ERROR 1064 … near '"__Mig_Probe" ("Version" BIGINT PRIMARY KEY'` and SQL Server's `Msg 2738, A table can
  only have one timestamp column`. The proposed replacement statement was then run on all three servers
  **before** being coded, which is what made `DEFAULT CURRENT_TIMESTAMP` a measurement rather than a bet.
- **⚠ The two defects do not overlap, and measuring that changed the story.** SQL Server accepts `"` as an
  identifier delimiter under `QUOTED_IDENTIFIER ON` — which is `Microsoft.Data.SqlClient`'s default — so
  defect 1 never fires there and defect 2 never fires on MySQL. The same statement is `Msg 102` under
  `sqlcmd`'s default `OFF` and `Msg 2738` with `-I`; I nearly recorded the wrong conclusion from the first
  run. Fixing either defect alone leaves one server broken.
- **The fix deletes the guessing surface rather than defaulting it better.** `quoteOpen`/`quoteClose` had
  **0 call sites anywhere** while the runner constructed the store holding the connector; the connector is
  now required. Same for types: `ConvertType` is the one producer (§ TASK-269), so this table is typed
  exactly as an entity table and inherits every past and future per-provider fix.
- **⚠ The tempting unification is the catastrophic one, and a mutation proved it.** Making the migrations
  table's columns bare — matching the entity DDL — reds the PostgreSQL upgrade test (`42703` against a table
  an earlier release created) while **leaving the fresh-database test green**. That asymmetry is the whole
  reason the suite carries an upgrade test and not only a clean-server round-trip.
- **The duplication was load-bearing.** Reverting **only** the async `CREATE TABLE` reds exactly the two
  async tests on exactly the two broken dialects, sync green — a half-fix that a sync-only suite calls done.
- **The read-back is the assertion, not "the DDL did not throw".** `GetAppliedVersions` answers **empty** for
  an absent table rather than failing, so an empty set cannot distinguish "created" from "never created";
  only a recorded version coming back proves the table exists, accepts a write and can be queried.
- **⚠ Two process mistakes of mine, both worth recording.** I ran `git checkout` on a file carrying
  uncommitted work to undo a mutation and **destroyed the fix**, rebuilding it from a script — mutations are
  now reverted from an explicit backup copy. And I set `BIRKO_REQUIRE_LIVE` globally across a suite whose
  server was not running and read the resulting **35 TimescaleDB failures as signal**; all 35 were
  `SKIPPED: no live TimescaleDB` promoted to failures, exactly the trap § TASK-259 and § TASK-266 record.
  Standing a TimescaleDB container up instead gave 88/88 and a fifth dialect verified live.
- **⚠ Out of scope and deliberately not conflated:** three Symbio columns (`SpaceAttributes.Key`,
  `ProductAttributes.Key`, `InAppNotifications.Read`) are reserved words in MySQL and T-SQL, so their
  `CREATE TABLE` fails there. That is a model-naming decision in the consumer (their TASK-690), not a
  framework defect — the bare-column emission it collides with is deliberate — and "fixing" it by quoting
  entity columns everywhere would break PostgreSQL, the one server dialect that already worked.

---

## 2026-09-09 — A SQL cache key did not identify its query, in two independent ways — and the obvious fix was measurably insufficient

TASK-310 / `SH-H004` + `SH-H005` + `SH-H007`, resumed after a mid-session SDK removal. **1,057 tests
green**, three disjoint mutations. Eight things worth carrying:

- **A key built from `filter.ToString()` is not a key for the query.** A closure-captured local renders
  as `value(<>c__DisplayClass…).field` — **measured, byte-identical for every value** — so
  `x => x.TenantGuid == tenant` produced **one cache key for every tenant** and the first tenant's rows
  were served to all the others. Inline literals *do* render distinctly, which is why every pre-existing
  test passed: all of them used literals. **A test suite built on constants cannot see a closure defect.**
- **⚠ The obvious fix was measured and found insufficient, which changed the design.** The framework
  already ships `ExpressionNormalizer`, whose funcletization folds a captured local to its value — so
  reusing it was the one-producer answer and looked complete. Measured first: it fixes **scalars**
  (`Guid`, `int`, `string` render distinctly) and **not collections** — `List<int>{1,2,3}` and `{9,9,9}`
  both render `value(System.Collections.Generic.List`1[System.Int32])`. So `ids.Contains(x.Id)`, the
  ordinary set-membership filter, would still have collided, and a fix stopping at normalisation would
  have closed the finding while leaving the same class of leak live. Hence **normalise, then check the
  rendering, then refuse** — and the refusal is the design, not a fallback.
- **Refusing to cache is the safe direction, and the trade is stated rather than hidden.** A miss costs
  a database round-trip and is always correct; a shared key costs one caller another caller's rows. So
  set-membership and object-valued filters are now **not cached at all**. Affordable only because reach
  was measured at 0 consumer `.cs` files — the same veto that has decided several of these.
- **The refuse-marker is what the runtime actually emits, not a type whitelist.** A whitelist of "safe"
  constant types must be complete to be safe and is silently wrong when it is not; `value(` is what
  `ConstantExpression` renders when a value does not describe itself, so the check is total by
  construction.
- **⚠ A key and its invalidation prefix must be scoped in the SAME change, and the asymmetry is the
  trap.** `SH-H005`'s missing database identity caused a leak on *reads* and **over**-invalidation on
  *writes* (one store's write removed the other database's entries). Over-invalidation is
  correctness-preserving — a spurious miss — so scoping only the prefix would have turned a harmless
  over-reach into entries **nothing ever removes**, which is worse than the leak. Both halves are
  asserted.
- **⚠ A hierarchy assumption in an earlier fix left the primary provider uncovered — spawned as a P0.**
  Reading `AsyncDataBaseBulkStore` for `SH-H007` showed it does **not** derive from
  `AbstractAsyncBulkStore`: it implements `IAsyncBulkStore<T>` directly and carries its own filter-based
  overloads (hence its own private `RequireFilter`). So [[TASK-215]]'s `RequireBoundedFilter` — wired
  into the abstract bulk stores — is **never applied in `Birko.Data.SQL` at all**. Measured with a
  throwaway probe rather than filed as a reading: `Update(x => !empty.Contains(x.Name), …)` gave
  `thrown=NONE | overwritten=3 of 3` on SQLite, a silent whole-table rewrite. [[TASK-329]].
  **When a fix is wired "into the base", check which bases the concrete types actually derive from.**
- **⚠ The planned fix for `SH-H007` was impossible, and the reason improved it.** The plan was to
  override the filter-update loop and read uncached — but that class's `RequireFilter` is **private**, so
  the guard could not be called, and copying the loop would have duplicated a rule with one producer.
  Instead the override delegates to the base and diverts only the *read*, through an `AsyncLocal`
  instance scope with save-and-restore (TASK-270's mechanism, chosen because a singleton store serving
  concurrent requests would race on a plain flag, and an exception must not strand it).
- **⚠ And the correctness pass found a defect in my own fix.** Normalization compiles subtrees, so I had
  put a possible throw on every cached read path where `filter?.ToString()` could not fail. Now
  fail-safe: any failure means "cannot be described", so the read proceeds uncached. Labelled
  **defensive, not witnessed** — `TryFold` already swallows the common case, so the catch is about a read
  never failing for a *caching* reason rather than about an observed throw.

---

## 2026-09-09 — Two tenant-isolation findings, two different KINDS of fix — and the first attempt at the code one was wrong

TASK-311 / `SH-H049` + `SH-H053`, the second `/fix-next` pick. Both confirmed. Both end in cross-tenant
access, because the tenant wrappers **deliberately fail open** on `HasTenant == false` (CR-L229, pinned
by `TenantFailOpenTests`) — so any defect that loses the ambient tenant becomes an isolation breach.
**195 tests green** across four suites, three mutations. Eight things worth carrying:

- **`SH-H049` needed code; `SH-H053` could not have it, and the difference is worth understanding.**
  The middleware took `ITenantContext` from `builder.ApplicationServices` (the **root** provider), so a
  documented `AddTenantContextScoped()` registration was never observed — fixed by taking the context
  **per request**. The event bridge's mis-wiring, by contrast, is **undetectable where it does harm**: a
  bridge reading the wrong instance and a *genuine system event* both arrive with `TenantGuid == null`,
  and narrowing that branch would break cross-tenant system events, which are its documented purpose. So
  its fix is corrected documentation plus pinned mechanism, and the residual design question was
  **escalated** ([[TASK-328]]) rather than guessed at.
- **⚠ The first version of the code fix was WRONG, and only a test written at the correctness pass caught
  it.** It passed `null` to `UseMiddleware<TenantMiddleware>(null, options)`. That helper binds args to
  constructor parameters through `ActivatorUtilities`, which **cannot match a null** — so the optional
  `ITenantContext` would have been left unmatched and filled from the **root provider**, silently
  reinstating the exact capture being removed. **Every existing test passed with it**, because
  `UseTenantMiddleware` has 0 production callers and nothing covered it. Rewired to resolve from
  `ctx.RequestServices`, which is unambiguous. **A fix in a code path nothing tests is a guess** — and
  the reason to write the missing test is not coverage for its own sake, it is that the fix was wrong.
- **⚠ Instance-level `AsyncLocal` is the load-bearing detail neither finding stated.**
  `TenantContext` holds its state in `private readonly AsyncLocal<…>` **instance** fields, not static
  ones — so two instances are two ambient scopes and share nothing. Had those been static, both findings
  would have been false positives. **When a defect turns on "a different instance", check whether the
  state is actually per-instance before believing it.**
- **A contested downgrade was resolved by reading what each side was about, not by overriding one.**
  Three closed tasks recorded `SH-H049` as *"downgraded, not tasked"*; [[TASK-118]] described a live
  fail-open through it. Both are right: TASK-118's concern was the **guard**, and TASK-118 itself routed
  the guard around the registration (it reads `HttpContext.Items`). What remained was the
  middleware/store mismatch. **A contradiction between two records is often two different subjects.**
- **The failure mode split by environment, and the dangerous half is the invisible one.** Development
  throws (`ValidateScopes` refuses a scoped resolve from root); **Production is silent**. A defect that
  announces itself in dev and hides in prod is worse than one that always throws.
- **⚠ A registration-time guard was designed, then measured inert.** Inspecting the `IServiceCollection`
  for an `ITenantContext` descriptor looked like the clean way to refuse a broken event-bridge wiring —
  but the sole consumer calls `AddEventTenantScope()` at `Program.cs:101` and `AddBirkoSecurity` at
  `:104`, so at guard time no descriptor exists. **Check the call ORDER of the real consumer before
  building a registration-time check**; a guard that cannot fire on the only real pattern is worse than
  none.
- **The literal revert of a signature change is a compiler error, not a red test — say which.** Removing
  the `InvokeAsync` parameter breaks the build at 5 call sites, so no test can run to fail. That is a
  *stronger* signal (it cannot be ignored) and it is *not* a split, so two compiler-tolerated mutations
  were run to produce one: 2 of 76 and 1 of 76, each naming its target.
- **⚠ And the first draft of the regression test committed the very sin under repair** — a leftover
  `provider.GetRequiredService<ITenantContext>()` resolving a scoped service from the root provider,
  failing with *"Cannot resolve scoped service from root provider"*. Recorded because it is a fair
  illustration of how easy the mistake is: the defect being fixed is a one-line habit.

---

## 2026-09-08 — An authentication service allowed everything when it was switched ON but misconfigured

TASK-312 / `SH-H040`, the first `/fix-next` pick from the newly-drainable high pool. A Birko service with
`Enabled: true` and no usable token accepted **every** caller, including one presenting no token at all.
`ValidateToken` gated on `IsAuthenticationEnabled()`, which answers *"enabled **and** configured"* — so a
config section with the flag set and the token list empty collapsed into the same allow-all branch as a
deliberate `Enabled = false`. Four transports share that engine. **128 tests green** across five suites,
two disjoint mutations. Eight things worth carrying:

- **One question standing in for two is the whole defect, and the fix is to separate them at one
  producer.** `IsAuthenticationDisabled` (`!_config.Enabled`) is now the only state a gate may treat as
  allow-all; `IsMisconfigured` reports the other; both gates read the producer, so a third caller cannot
  reintroduce the split. `IsAuthenticationEnabled()` is deliberately **unchanged** — five transport
  wrappers expose it and a test pins all three of its answers, so moving the *gate* was smaller and safer
  than redefining the method.
- **The correct behaviour was already written and unreachable.** `ValidateToken` ended with
  `LogWarning("Authentication enabled but no tokens or bindings configured"); return false;` — dead,
  because the gate in front returned `true` for exactly that state. § TASK-247's *a fallback nobody can
  reach* shape, guarding an auth decision. **Most of this fix was making existing code reachable**, which
  is also the strongest evidence of what the author intended.
- **⚠ The filed trigger was the SAFE case, and reproducing it as written would have closed the finding as
  a false positive.** It blamed *"a renamed `${VAR}`"*. Measured: an absent variable makes
  `GetEnvironmentVariable` return `null`, so `ExpandEnvironmentVariable`'s `?? value` **keeps the literal**
  `"${VAR}"` — non-blank, so retained, authentication stays on, every real token refused. That fails
  **closed**. The real triggers are nothing-configured-at-all and a variable that **exists and is blank**
  (`""`, where the `??` never fires). The safe case is now pinned as a *contrast* test so nobody "fixes"
  the fallback into a fail-open. **Re-verify a finding's trigger, not just its mechanism.**
- **⚠ There were TWO independent gates and only one was filed.** `SseAuthenticationService`
  (`:94`) gated on `IsAuthenticationEnabled()` directly and returned `Success` *before extracting a
  token*. Proven independent by mutation: with the engine already fixed, reverting the SSE gate alone
  still reds 2 of 24. § TASK-215's *guard the whole verb family or none of it* — shipping half a fix for
  an auth bypass is not a partial improvement.
- **⚠ The security pass found a defect in my own fix, which is why it is conditional-but-not-optional.**
  The misconfiguration arm first returned `Fail("Authentication is misconfigured on the server")` to an
  **anonymous** caller — a distinguishable signal that the server is in a known-broken state. It now
  returns the same message as an invalid token, with the operator detail in the `LogError` only, and a
  test pins the two refusals as indistinguishable. **A gate axis that only ever passes is not being run.**
- **Rejected: throwing from the constructor.** Loudest, and § SH-H037 would permit it since the opt-out
  exists and is checked first. Rejected on blast radius per § TASK-256's inversion of the same instinct:
  a consumer in this state is running an *open* endpoint, and a throw converts their running service into
  a start-up failure. Refusing at validate time closes the hole; `IsMisconfigured` + `LogError` give the
  operator the signal. **A service that silently refuses everything is as hard to diagnose as one that
  silently allows everything**, which is why the report is part of the fix rather than a nicety.
- **The defect lived in the GAP between two passing tests.** `IsAuthenticationEnabled_False_WhenEnabledButNoTokens`
  and `ValidateToken_AllowsAny_WhenAuthenticationDisabled` both existed and both were honest; nobody had
  ever asserted `ValidateToken` with `Enabled = true` **and** no tokens. So a green suite said nothing —
  a different failure from § TASK-284/279's *a test was asserting the defect*, and worth telling apart:
  **there was nothing to correct, only something absent.**
- **⚠ And it measured that NO spec area covers any of the four transports.** `docs/specs/.map.yml` has
  **0** globs reaching `Birko.Communication.SSE`, `.WebSocket`, `.REST.Server` or `.SOAP`, and **0** specs
  mention `SseAuthenticationService` — so the SSE half of an auth-bypass fix produced **no spec diff**,
  and the evidence this epic normally relies on did not exist for it. The spec layer describes the shared
  engine and none of the four network boundaries that call it. Appended as a **third instance** to
  [[TASK-142]] rather than spawned as a duplicate, and it upgrades that task from tidiness to a
  security-coverage gap.

---

## 2026-09-08 — 16 findings recovered from a lost harvest pass: 11 folded, 5 duplicates, and the one proposed high downgraded

TASK-195, closing [[STORY-055]]. The 2026-07-30 harvest aggregated by `severity`, a field its **first**
pass's output schema did not have, so three areas — `core-model-contracts` (4),
`store-lazy-initialization` (6), `unit-of-work-and-transactions` (6) — matched no section of the findings
doc and survived only as a count in a note that read *"complete"*. Recovered verbatim from the workflow
journal on 2026-07-31; rated, ID'd, folded and routed today. Documentation and routing only — **no
production code changed.** Totals **865 → 876** (`57 · 428 · 391`). Seven things worth carrying:

- **Re-verify a recovered finding before rating it, not after.** All 16 were checked against current source
  first, because 39 days and ~40 tasks had passed and several neighbouring mechanisms had moved
  ([[TASK-270]] reworked re-entrancy in `DataBase`, [[TASK-288]] added `CanTrustRememberedInitialization`
  to the store bases). **All 16 still described the shipped code** — but that was a measurement, not an
  assumption, and it is the thing that makes the ratings worth anything.
- **⚠ Five were duplicates, not the two that were known — and the three extra were found by the check the
  task file insisted on.** `SLI-1` is `SH-M307` (same file, **same line 48**, same mechanism) and `SLI-2`
  *and* `SLI-3` are both `SH-M316`, whose title — *"InitCore re-entrancy fails two different ways in the
  sync and async bases"* — deliberately spans both halves, so two recovered ids collapse into one existing
  finding. The reason the duplication exists is structural: `store-crud-contract`'s globs include the same
  `AbstractStore.cs` / `AbstractAsyncStore.cs` files, so two agents reported the same defects.
  **When folding a recovered or re-run sweep in, search the existing doc for every FILE the new findings
  name** — that search returned 15 existing ids for the two store bases and **0** for
  `AbstractModel.cs` / `AbstractLogModel.cs` / `SqlUnitOfWork.cs` / `SqlTransactionContext.cs` /
  `ElasticSearchUnitOfWork.cs`, which is what makes "the other 10 are new" a claim rather than a hope.
- **⚠ The one proposed high does not clear the bar, and two measurements settled it.** `UOW-1` (an ES
  commit failure leaving the buffer queued) was filed as high on the strength of *"a retry double-applies
  succeeded items"*. Measured: every operation `BulkOperationContext` can buffer is **idempotent** —
  `Index` sends the full document, `Delete` is by id, `Update` uses `Doc(partialDocument)` rather than a
  script, and there is no `create` — so a re-send overwrites with the same value. And the class's own doc
  comment already says *"This is NOT a true ACID transaction. Individual operations within the bulk may
  succeed or fail independently"*, so partial application is **documented rather than silent**, with the
  caller holding an exception. Downgraded to medium as `SH-M426`. The residue is real (stale `IsActive`, an
  intact buffer, no per-item outcomes for a targeted retry) and is not silent data loss.
- **So the recovered set contributed NO high finding, and that is recorded on [[STORY-051]] as "no change,
  for this reason".** Its `finding-count: 57` stands and the 15-task decomposition filed hours earlier
  still covers the tier completely. An omission and a deliberate non-change look identical in a diff unless
  one of them says so.
- **A predicted total is a hypothesis.** [[STORY-055]] predicted **881** (`58 · 430 · 393`); the answer is
  **876**. It double-counted two duplicates it knew about (the error TASK-195 anticipated), missed three it
  did not, and assumed a high that measurement removed. **And the constraint that mattered more than the
  total:** every id was appended past the existing maxima, because [[TASK-151]]–[[TASK-194]] carry
  *explicit contiguous* `findings:` lists, so renumbering anywhere inside a range would silently invalidate
  44+ task files at once. Verified mechanically — the id set went 865 → 876 with **0 lost**.
- **Routing is the half that makes it real, and these three areas had no task at all.** The 44 per-area
  tasks cover the 22 areas that *had* rated findings; these three are precisely the ones that did not, so
  folding ids in alone would have left them *"filed, and scheduled by nothing"*. [[TASK-323]]–[[TASK-327]]
  now own all 11, verified by grep: every new id resolves to a `status: todo` task's `findings:` list.
- **⚠ They are named "Fix", not "Triage", and the distinction is load-bearing.** Their 44 siblings open
  with confirm-or-refute; these arrive **pre-verified**, so a triage step would be busywork and would
  invite the next reader to redo this pass. Each task says so explicitly. Priorities are measured too:
  `SqlUnitOfWork` is named in **3** consumer `.cs` files (so `SH-M427`'s pooled-connection leak per failed
  `BeginAsync` is live), `SH-M425` sits on the base every async store inherits, and the
  `core-model-contracts` trio has **0** `.CopyTo(` call sites anywhere in the framework's non-test code —
  real API defects, latent today.
- **A cross-link that changed a finding's reachability the same day.** `SH-M428` (a failed commit skips
  `CleanupAsync`) names a deadlock-victim commit as its trigger, which was hypothetical when filed;
  [[TASK-306]] reproduced exactly that on live SQL Server 2022 hours earlier — error **1205**, *"Rerun the
  transaction"*, 1 run in 12 under CPU load. A measured trigger is the difference between a theoretical
  cleanup gap and one this tree has seen.

---

## 2026-09-08 — 39 of the 57 high spec-harvest findings had no task, a month after the same defect was fixed for medium

The intake nobody had run. [[STORY-051]] held **31 task files covering 18 of its 57 findings**; the other
**39 had no task at all**, so they were invisible to `/tasks pick`, to the `Next up` snapshot and to
[[fix-next]] — *a checklist line is filed, not scheduled*. [[STORY-053]] diagnosed exactly that for the
**medium** tier on 2026-08-09 and fixed it by decomposing into 22 per-area triage tasks; the fix was never
applied to the tier that outranks it, where **high** means silent data loss, cross-tenant leakage, auth
bypass, or a destructive operation on the wrong rows. Filed as **15 per-area tasks** (TASK-308–322), all 39
findings covered, `fix-next`'s pool **66 → 81**. Seven things worth carrying:

- **The rule the medium tier fixed did not propagate to the tier above it, and nothing noticed for a
  month.** Both stories cite the same rule; only one was decomposed. **When a scheduling defect is fixed in
  one container, check its siblings in the same change** — the severity stories are three instances of one
  shape, and the highest-severity one was the one left out.
- **⚠ Checked item by item before filing, per [[TASK-252]]'s lesson, and it changed the count.** The naive
  arithmetic (57 − 17 closed) says 40; the answer is **39**, because `SH-H037` has a `done` task *and* a
  `todo` follow-up. And **13** of the 39 are *mentioned* in closed task bodies — every one of those mentions
  turns out to be an explicit *"separate task"* / *"unverified"* / *"not fixed here"* boundary, so none was
  quietly already fixed. That check is cheap at filing time and expensive at draining time.
- **⚠ A finding can be contested rather than merely open, and that must ride on the task.** Three closed
  tasks record `SH-H049` as *"downgraded in STORY-051, not tasked"*; [[TASK-118]] then described a live
  fail-open path **through** it and closed saying *"SH-H049 is not fixed here. This task routes around it
  rather than through it."* Both are on the record and they disagree. [[TASK-311]] carries the instruction
  to re-measure the downgrade's premise before relying on it — § TASK-283's rule, which exists because a
  stale measurement kept a P2 open for nine days; here a stale *downgrade* is how a P0 stays invisible.
- **⚠ The mechanical priority rule degenerates here, so it was replaced with a stated one.** `/tasks
  intake` says *"theme 1–2 blockers → P0"* — but every finding in this story is high severity, so applying
  it literally makes all 15 tasks P0 and ranks nothing. The rule used instead was calibrated against the
  story's **existing** 8 P0s (auth bypass, SQL injection, whole-table write, cross-tenant read/delete,
  silent non-persistence): **P0** = the claim, if true, is auth bypass, cross-tenant leakage, or silent
  loss/destruction of data; **P1** = confined to one opted-into feature, decorator, migration or provider.
  Five P0, ten P1, and **each task states its own reason** so the call can be argued with rather than
  inherited.
- **⚠ Consumer reach was measured per area, and it is mostly latent — which is recorded without being used
  as a discount.** Only **two** areas have live consumer use of the exact type the finding names:
  `security-and-authorization` (`AuthenticationService`, **6** consumer `.cs` files) and
  `filter-expression-translation` (`Birko.Data.SQL` in **6** consumer aggregators, on every SQL read's
  path). For the rest the module is imported by an aggregator — often only `Birko.Sandbox`, which imports
  everything — and **0** consumer `.cs` files construct the type. Each task carries its own number, because
  a fix should be priced on what it protects; and each also carries the counter-warning, since this
  framework's recent history is largely defects that stayed latent until a consumer selected the backend
  (§ TASK-219/256: the window *"closes the moment one does"*).
- **The acceptance criteria encode this epic's own hard-won lessons rather than restating a template.**
  Every task requires that a claim of *silent* loss be asserted as **observed state** — rows counted, the
  value read back, the tenant that could see it — *never* that no exception was thrown, because § Conventions
  records several defects that a "did not throw" assertion hid, including one in this epic that hid a live
  MSSql failure for weeks. `confirmed-wider` is an allowed verdict too: of the 15 findings ever hand-checked,
  one was re-verified **wider** than filed, so a claim is not a ceiling.
- **⚠ Regenerating the dashboard surfaced two bugs in the generator itself.** Task titles were being read
  from the whole file, so the frontmatter's own `# status: todo | in-progress | …` comment became the
  displayed title of ~14 tasks (visible in the previous dashboard); and every link was built by stripping a
  forward-slash prefix from a path `glob` had returned with **backslashes**, so the strip silently did
  nothing and every link resolved to `tasks/tasks/…` from a file already inside `tasks/`. Both fixed. The
  count is now verified against `find | wc -l` (**292** task files) rather than against the previous
  dashboard, which had drifted to 269. **A generated artifact nobody diffs is a place where two bugs can
  live in plain sight.**

---

## 2026-09-08 — The three `in-progress` tasks are cleared, and two of them were stale rather than unfinished

Asked for as step 1 of a backlog review: `TASK-038`, `TASK-258` and `TASK-276` had sat `in-progress` for
82, 21 and 17 days. **All three repos were clean** — no uncommitted work anywhere — so `in-progress` was
a status nobody had resolved, not work in flight. An `in-progress` task is one no scheduler offers and no
reader can act on, which is why this was worth doing before picking anything new. Verified: MSSql
**133/133 × 12 loaded runs**, `Birko.Data.SQL` **686/686**, playground `verify.mjs` **679 checks** +
`device-fix-check` **68/68**, exit 0 throughout. Eight things worth carrying:

- **TASK-258 was answered, not unfinished — and the honest close is a NARROWED scope plus a successor.**
  Its question was what `retryWhenOwned`'s *"preserve each provider's retry policy"* preserves; the answer
  is **a no-op**, because `RetryPolicy` defaults to `None` and `ExecuteWithRetry` short-circuits. So its
  criteria 1-2 are not open work, they are questions its own answer made vacuous. Both now carry
  `→ [[TASK-305]]` verbatim, and the `pr:` field that had been left `null` points at the commit that
  landed 21 days ago. Parking such a task `in-progress` indefinitely hides a finished finding behind an
  unfinished-looking status.
- **⚠ Re-measured the claim before the successor cited it, and it had grown.** TASK-258's sweep was 17
  days and ~30 tasks old. Re-run: **0** `RetryPolicy` assignments in framework production code, **0**
  across all 16 consumer repos (production *and* test), **0** in any `appsettings*.json` — and **3** test
  files rather than 2, the new one arriving with TASK-291/294, whose own fix (a rewrap that defeated
  `IsTransientException`) is the *second* defect traceable to nobody ever exercising this machinery.
- **⚠ And the successor got a measured motivation it would not otherwise have had.** Running the MSSql
  suite under load produced a **SQL Server deadlock** — `1205`, *"Rerun the transaction"* — which
  `MSSqlConnector.IsTransientException` **already enumerates** and whose summary advertises it. So the
  framework identifies the textbook retryable error and retries nothing. TASK-305 now opens on an observed
  failure instead of a structural argument.
- **A fully-diagnosed mechanism can be tested deterministically, so the race need not be reproduced.**
  TASK-276's MSSql instance was diagnosed 2026-09-07 (a sibling class's schema escape bumps the shared
  connector's `SchemaGeneration`, so this class's store re-initialises and re-creates the table it had just
  dropped) with a fix *proposed and never applied*. Applied: its own database, hence its own cached
  connector. The test provokes the escape **synchronously** on the shared connector and asserts this
  connector did not see it — no interleaving required. Both halves are asserted, so a change that stopped
  the healing altogether reds it too rather than passing quietly.
- **⚠ TASK-303's fix for the identical twin does not port, and the measurement is what says so.** A shared
  xUnit collection served the TimescaleDB instance two days earlier because the overlap was 5 classes. Here
  **13 of 19** classes issue `DROP TABLE`, so a collection covering them is
  `"parallelizeTestCollections": false` in all but name — the fix TASK-276 explicitly forbids. A separate
  settings id is also *immune by construction*: a class added later cannot reach the connector at all.
- **⚠ The load lever generalises, and the loaded arm found a DIFFERENT flake than the one under fix.**
  0/12 idle against 1/12 loaded, same binary — TASK-276 had established load-as-trigger for the SQLite
  *pool* flake only, and it now holds for a second suite and a second mechanism. But the failure was
  `NullableUniqueColumnLiveTests` deadlocking, not the target, so **the before/after distinguishes nothing
  for the target** and the fix rests on the mechanism plus the deterministic test. Said plainly rather than
  glossed; the deadlock is [[TASK-306]], and the 0-after does not cover it either (~1 in 12 is the expected
  outcome either way).
- **⚠ TASK-038 was three months stale, and the criteria "confirmed by eye" were where the defects were.**
  Its one remaining item was a browser re-check; the playground had meanwhile grown two headless harnesses
  that answer it. Running them: 68 components, 0 empty, 9 token groups, 0 warnings. But `verify.mjs`
  counted *groups* and never drove the editor or the export — and **download-as-file had never been built**
  (no `Blob`, no `download` anywhere), while the live-edit selector is deliberately `:root[data-pg-edits]`
  and not the `[data-theme="playground"]` the task specifies, for a reason the code recorded and the task
  file never learned (an element has one `data-theme`, so claiming it wiped the edits on a theme switch).
  **When a criterion has only ever been eyeballed, drive it before ticking it.**
- **⚠ I left a literal NUL byte in `verify.mjs`, and it ran green.** A lost backslash through a heredoc
  turned `'\u0000'` into the character, which makes `grep` treat the file as binary — so the next person's
  search would silently miss it. Removed, and the same trap then bit a task file. Recorded because the
  harness worked perfectly throughout: **a test harness can be quietly corrupt and green.**

---

## 2026-09-09 — Seven ways a filter could mean something other than what it said

TASK-308, the first of [[STORY-051]]'s 15 per-area triage tasks and the biggest single defect cluster this
epic has drained: all seven high `filter-expression-translation` findings, **7 confirmed (2 narrower), 0
refuted**, five root causes, two repos. Eleven offline suites green: SQL 695, SqLite 379, ES 162, Core 102,
Caching 25, SQL.Views 59, ES.Views 19, Migrations.SQL 87, InMemory 69, JSON 23, XML 18 — **1,638 tests,
0 failed**, 51 new, eight mutations. The standing rules are in § Conventions. Nine things worth carrying:

- **The read path needed its own guard, and that is the thread this closes.** SH-H002, TASK-137 and
  TASK-215 all refuse a *destructive* statement that constrains nothing; a **read** has no such decision
  point. So the two findings claiming *"Delete deletes the whole table"* were **already fixed** — measured,
  both threw `WholeTableWriteException` and left 3 of 3 rows — while the identical predicate on a read
  returned **3 of 3 rows, silently**, which is what survived and what this fixed.
- **The empty condition set is OVERLOADED, so the smaller diff was the wrong one.** Editing
  `IsConstantBoolCondition`'s `Values == null → true` branch is the obvious fix and is measurably wrong:
  `(x.A == 1 || true) && x.B == 2` leaves the identical state and `true` is the *correct* answer there.
  Guarding the unclaimed **node** instead tells the two cases apart where the ambiguity is created — and
  one guard at the top of the recursion closed both findings, which had been filed separately as an
  operand case and a root case.
- **`SH-H022` was the one its area's guard could not cover, and it destroyed rows.**
  `ReturnSingleSubCondition` assigned the enclosing negation away, so
  `x => !(x.Amount == 10 && trueFlag)` rendered `WHERE Amount = @p` instead of `WHERE NOT (…)`: the read
  returned the exact complement and `DeleteAsync` **threw nothing and deleted the complement**. The clause
  is non-empty, so there was nothing for `AddRequiredWhere` to refuse. ⚠ And the file already carried a
  comment about this method overwriting the sibling `IsOr` flag — the `IsNot` half went unnoticed beside
  it.
- **On ElasticSearch, TASK-268's boundary guard was necessary and not sufficient.** It fires on a *null*
  query; a range with a null bound and a half-translated boolean are both non-null. Measured:
  `x.Date > cutoff` → `NumericRange(gt=NULL, gte=NULL, lt=NULL, lte=NULL)`, an unconstrained range, and it
  passed **both** `ParseFilterQuery` and `ParseRequiredFilterQuery` — so `DeleteByQuery` targeted the whole
  index on the commonest shape a time-series filter has.
- **The minimal reading of that finding would have crippled the feature.** "Never emit a null bound" makes
  every `DateTime` comparison untranslatable. NEST offers `DateRangeQuery`, so routing by the value's type
  removes the defect *and* gains the capability — § TASK-281's rule. ⚠ I also wrote a `TermRangeQuery` arm
  and then measured it unreachable (`string` declares no ordering operators); removed, with the **premise**
  pinned rather than the absence.
- **`SH-H028` is contained by removing the grammar, not escaping it.** `Contains` put the caller's value
  into Lucene's query grammar, so `secretField:*` addressed a field the predicate never mentioned. A
  `WildcardQuery` value has no grammar beyond `*` / `?` / `\`, so escaping three characters is total by
  construction where escaping `query_string` is a blacklist — and it restores what `Contains` was
  documented to mean, a substring match, which `query_string` over a keyword field never was.
- **⚠ Five existing tests asserted the wide behaviour and were inverted, not restored.** All five used an
  `InvocationExpression` as their untranslatable example and asserted `WholeTableWriteException`; the rows
  they assert are unchanged, only the type moved upstream. Affordable because **0** consumer references to
  that type exist anywhere. One test's *example* was retargeted rather than its assertion, because the old
  shape would have tested the new refusal and passed for the wrong reason.
- **⚠ Nothing pinned the ElasticSearch behaviour at all — the whole suite stayed green through all three
  of its fixes.** That absence is the finding behind the findings, and it is why the new ES suite asserts
  the numeric path, `StartsWith`, and the empty-collection operand as *unchanged*: without those, a
  refusal that was too broad would be indistinguishable from one that is right.
- **⚠ Three corrections to my own work, each caught by running rather than reading, plus one spawn.** The
  refusal message interpolated `expr.ToString()`, which renders a closure's captured **values** into a log
  — narrowed at the security pass. Two tests were written on a wrong assumption about where `!=` carries
  its negation (`Type=Equal` + `IsNot` on a nested leaf; there is no `NotEqual` type). And the `SH-H024`
  opt-out test failed on `ToUpper()`, which is how [[TASK-331]] (P1) was found: an expression-valued
  `UPDATE` that binds **no parameter** issues no statement at all, because `Update` opens with
  `if (values.Any())` — a silent no-op, now pinned as a defect so it cannot be believed fixed.

---

## 2026-09-09 — A base nothing derives from is not a base: the SQL bulk stores had no bounded-filter guard

TASK-329 / `SH-H002`, spawned while reading `AsyncDataBaseBulkStore` for [[TASK-310]] and worked next
because a silent whole-table rewrite is data corruption. [[TASK-215]] wired `RequireBoundedFilter` into
`AbstractBulkStore` / `AbstractAsyncBulkStore`; the SQL bulk stores derive from **neither**, so on the
framework's primary provider `Update(x => !empty.Contains(x.Name), r => r.Name = "OVR")` rewrote
**3 of 3 rows with `thrown=NONE`**, sync and async. Eight offline suites green: Core 102, SQL 686,
SqLite 363, InMemory 69, JSON 23, XML 18, Caching 25, SQL.Providers 8 — **1,294 tests, 0 failed**, 33 new
— and every test project in the family builds with 0 warnings and 0 errors. The standing rules are in
§ Conventions and § Architecture. Nine things worth carrying:

- **One `grep` was the whole diagnosis.** `grep -rn RequireBoundedFilter Birko.Data.SQL/` returned
  nothing. When a guard is described as living "on the base", check which file **declares** it and which
  concrete types can see it — `DataBaseBulkStore<DB,T>` implements `IBulkStore<T>` directly and carries
  its own copies of all six filter-based overloads, which is also why it has its own private
  `RequireFilter`.
- **The scope was 2 of 6, not 6 of 6, and the task file guessed wrong.** It said the `PropertyUpdate` and
  `Delete` overloads were "very likely" affected too. Measured: those four reach the connector, where
  `AddRequiredWhere` already refuses the identical predicate. Only `Update(filter, Action<T>)` was
  defective — it emits a `SELECT` then per-row `UPDATE … WHERE Guid = @g`, each individually bounded, so
  **no conditionless statement is ever emitted** for a statement-level guard to see. Blanket-wiring all
  six would have been indistinguishable from wiring the two that mattered.
- **Two implementations plus one uncovered hierarchy is a fix at the wrong layer.** Copies three and four
  in the SQL layer were four lines and are the shape § Conventions keeps naming as the cause. The rule now
  lives once in `Birko.Data.Core/Expressions/BoundedFilterGuard.cs` and all three declaration sites
  forward to it passing **only the door name** — the sole thing that differs per caller (§ SH-H037: an
  async store has no `DeleteAll()`).
- **The refactor's behaviour preservation is measured, not inspected.** Making the new producer a no-op
  reds **18** pre-existing tests across three suites (6 SqLite, 10 InMemory, 2 JSON), so the delegation is
  live rather than merely compiling. The two former copies are also byte-equivalent through the change:
  their previous 4-argument `WholeTableWriteException` call defaulted `explicitDoor` to exactly the strings
  they now pass explicitly.
- **The one override of a guarded overload was correct by delegation, and that is now pinned.**
  `CachedAsyncDataBaseBulkStore.UpdateAsync(filter, Action<T>)` — the only one in the framework, swept
  across all seven SQL projects — wraps `base.UpdateAsync`, so it inherited the fix. An edit inlining the
  loop to save a call would reopen a whole-table rewrite behind a decorator whose own tests stayed green.
- **No live per-provider run, and the reason is stated rather than skipped.** Neither defective overload is
  overridden by any provider, and the guard runs on the **expression** before any provider code executes —
  so a PostgreSQL/MySQL/MSSql run would exercise the same statement on the same shared class. Recorded as a
  reasoned scope decision with its measurement, not as a claim of live verification.
- **⚠ The close gate found the new guard had no test in its DECLARING project — third instance.**
  § TASK-255 records the rule (*a guard declared in `Birko.Data.SQL` is tested in `Birko.Data.SQL.Tests`,
  not only from its consumer's suite*) and TASK-257's gate caught it for `IsInIndexKey`; here all 17 tests
  of a `Birko.Data.Core` type lived in store projects. Writing
  `Birko.Data.Core.Tests/BoundedFilterGuardTests.cs` immediately earned a fifth mutation: the producer's
  two checks are **order-dependent** — `ReducesToAllRows(x => true)` is *also* true, so the explicit-door
  check has to run first or the documented `DeleteAll()` synonym would be refused — and nothing pinned
  that ordering. Swapping them reds 3 Core tests and 2 SqLite ones.
- **⚠ And § Architecture had been stating the defect's premise all along.** Its store-hierarchy and
  SQL-store diagrams sit next to each other with nothing saying they are **disjoint**, so they read as one
  chain. That is the misreading, in the rulebook, for the life of the file. Now stated explicitly with the
  measured cost — the register-on-introduce check earning its place by finding drift rather than a gap.
- **⚠ Spawned [[TASK-330]] (P3):** the two SQL bulk stores declare no `UpdateAll(Action<T>)`, so an
  action-overload caller is pointed at a door taking a `PropertyUpdate<T>`; the portable bases *do* declare
  it and their message still names the sibling. Nothing does the wrong thing either way — a decision about
  public surface, so filed rather than widened into a P0 defect fix.

---

## 2026-09-08 — A composite PRIMARY KEY could not be declared at all, and TimescaleDB requires one

TASK-303, split out of TASK-252 on pick. `FieldDefinition` rendered `PRIMARY KEY` inline per column, so
two primary fields emitted **two clauses** and every provider rejected the statement. Verified with
`BIRKO_REQUIRE_LIVE` set against live TimescaleDB 2.29.2, PostgreSQL 16, MySQL 8.4, SQL Server 2022 and
on-disk SQLite: **1,639 tests, 0 failed** across nine suites, 14 new. Six things worth carrying:

- **The server states the remedy itself.** `create_hypertable` over a Guid-keyed table answers
  *"cannot create a unique index without the column ts (used in partitioning)"* and hints *"ensure the
  partitioning column is part of the primary or composite key"* — so the framework could not express a
  shape one of its own providers demands. With `PRIMARY KEY (Guid, Ts)` it converts cleanly.
- **The veto measurement said go, where TASK-248's said stop.** 0 classes across the framework, its tests
  and all 16 consumer repos declare more than one primary, so the change is purely additive.
- **⚠ Two of this task's own premises were incomplete.** It cited only PostgreSQL's `42P16`; **SQLite
  fails too** (`Error 1: table has more than one primary key`). And SQLite's
  `INTEGER PRIMARY KEY AUTOINCREMENT` cannot join a table-level clause at all — refused up front with a
  message naming autoincrement, which the server's own error does not.
- **⚠ A mutation exposed a hole in my own tests.** With only the suppression asserted, deleting the
  table-level clause left `Birko.Data.SQL.Tests` **entirely green (683)** — only the live tests caught it.
  Suppression without emission is *worse than the original defect*: the table gets **no key at all**,
  silently, and bulk update and delete key on `GetPrimaryFields()` and would quietly do nothing.
  **A test that asserts a flag is not a test that asserts a statement.**
- **⚠ And writing the round-trip test found a limitation the fix does not cover.**
  `AbstractDatabaseModel` puts `[UniqueField]` *and* `[PrimaryField]` on `Guid`, so a subclass carries a
  standalone `UNIQUE (Guid)` forbidding two rows that share one — measured as
  `SQLite Error 19: 'UNIQUE constraint failed'`. The capability is real and **the framework's own base
  model still cannot use it**; [[TASK-304]] owns that, and the qualification is on the task rather than
  left implied by a passing suite.
- **⚠ [[TASK-276]]'s TimescaleDB flake was caught and diagnosed** once the sweep kept a `.trx` per project
  instead of grepping the summary line: a parallel class dropped a continuous aggregate's internal table
  mid-catalogue-read (`42P01 … _materialized_hypertable_1048`). Fixed by serialising the five live classes
  that share the database — not by disabling parallelism, which that task forbids. Two of them are ones I
  added this week, so it was plausibly my own regression.

---

## 2026-09-08 — Half of a grouped latent-gaps task had already been closed by other work

TASK-252 collected six per-provider gaps that the index-DDL thread had left as prose in closed tasks'
out-of-scope sections — filed so they would be schedulable rather than urgent. Worked today: **three of
the six were already resolved**, one was declined on a measurement, one split out, and one turned out to
have a stale premise. Verified against live PostgreSQL 16, MySQL 8.4 and SQL Server 2022: Migrations.SQL
87, MySQL 119, SQL 678 — 0 failed. Four things worth carrying:

- **⚠ A grouped latent-gaps task must be re-checked item by item before it is worked.** Its whole premise
  is that the items sat still, and adjacent tasks landing is exactly what stops them sitting still. #3
  (`Sparse()` / `WithProperty()` no-ops) was fixed by TASK-274; #4 (MySQL's 3072-byte ceiling on bounded
  columns) was answered by TASK-266, pinned rather than guarded because SQL Server and MySQL behave
  oppositely; #5 (`byte[]` unindexable on MySQL) was fixed by TASK-266. Working from the list as written
  would have been three re-investigations of closed questions.
- **⚠ And a recorded coverage fact expires exactly like a blast radius does.** The task predicted a revert
  of the async index loop *"fails **0** tests because nothing reaches it"*. Measured by making
  `CreateIndexesAsync` throw: **5 failures across three suites**. The claim was true when written, and
  TASK-273's close gate then added the async-funnel coverage it said was missing. § TASK-283's rule
  (re-measure before concluding) applies to *coverage* claims, not only to consumer counts.
- **A decline is a verdict only if it carries the measurement.** `RenameField` needs MySQL 8.0+ while the
  provider's own guide declares 5.7 support — a promise the code does not keep. Declined because there are
  **0** callers anywhere, and because the fallback is not a dialect swap: measured on 8.4.11, a type-less
  `CHANGE` is `ERROR 1064`, so a 5.7 path must read the column's full definition and restate it, which
  risks silently altering a column a rename should leave alone. **Recorded beside the version claim it
  contradicts**, not only on the method — a reader checking whether their MySQL is supported looks at the
  provider guide.
- **Splitting on pick worked as designed.** The task's own criterion said to split #2 out once it had a
  measurement, a consumer-visible consequence and a dependent — it had all three, so composite primary
  keys are now [[TASK-303]] rather than one row of a grouped table.

---

## 2026-09-08 — A hypertable probe answered "no" for a hypertable that exists, and "maybe" for one that does

TASK-280. `IsHypertable` and `GetChunkInterval` matched the caller's name against a catalogue column
holding the **bare** table name, with the schema in a separate column. Verified against live
TimescaleDB 2.29.2: **1,021 tests, 0 failed** across six suites. Five things worth carrying:

- **Both failure modes measured before the fix**, with `public."Evts"` and `reporting."Evts"` both
  hypertables: a **qualified** name matched **0** rows, so `IsHypertable` answered false for a hypertable
  that exists and `GetChunkInterval` returned null — which its own doc defines as *"not a hypertable"*.
  An **unqualified** name matched **2**, and `ExecuteScalar` took whichever the planner emitted first:
  `1 day` or `7 days`, arbitrarily.
- **The fix resolves both sides to the same OBJECT rather than comparing name text** —
  `(quote_ident(schema)||'.'||quote_ident(name))::regclass = to_regclass(@table)`. That is the server's
  own resolver, the same one `::regclass` gives the emitters, so a name means one thing on both doors
  (§ TASK-274). It also needs **no splitter at all**, which serves the one-producer rule better than the
  criterion's own suggestion of splitting and matching two columns.
- **It answers "what does an unqualified name mean?" by measurement, not taste:** the `search_path` —
  because that is what `create_hypertable` did when it created the object.
- **`to_regclass`, never `::regclass`.** The cast *throws* for a name that does not exist, and a probe
  must answer `false` for an absent table rather than fault.
- **⚠ A test was asserting the defect — third consecutive task.** It created the hypertable qualified and
  then asked for the bare name, calling it *"a documented limitation rather than a promise"*. After
  TASK-284's `[InlineData("")]` and TASK-279's `..._DefaultsOrderByTime_...`, that is three in three days,
  and it is now a standing rule: **when a defect survives a well-covered area, check whether a test is
  holding it in place.** The mutation reds only the two schema-aware tests while the **84** single-schema
  ones stay green — which is exactly why they never caught it.

---

## 2026-09-08 — CR-H070's other half: a default that could not work on any Birko entity

TASK-279, the sibling TASK-255 deliberately refused to fix from symmetry.
`BuildCompressionPolicySql` declared `orderByColumn = "time"`, and no framework-created table can have such
a column — definitions are emitted bare and every Birko entity is PascalCase. Verified against live
TimescaleDB 2.29.2: **85 passed, 0 failed**. Four things worth carrying:

- **The default was a source-compatibility artefact, and only `git show 531d816` shows that.** The commit
  that *fixed* CR-H070 introduced the parameter and defaulted it so then-existing calls kept compiling —
  never a judgement that `"time"` is good. TASK-255 recorded the rule (*measure a precedent's motivation,
  not its shape*) and left this half so it would be measured rather than copied.
- **⚠ A test was pinning the default.** `CompressionPolicy_DefaultsOrderByTime_AndOmitsSegmentBy` asserted
  `compress_orderby = 'time'`, making it a named, asserted contract — which is why it survived CR-H070's
  own remediation. **Second instance in two days**, after TASK-284's `[InlineData("")]`. When a defect
  survives a well-covered area, check whether a test is holding it in place.
- **⚠ And the task's own blast radius was stale.** It said "no other caller anywhere" relies on the
  default; four test call sites did. The number that actually decided was 0 of 16 consumer repos, which
  was unchanged — but the claim was corrected rather than reused.
- **TASK-255's silent-rebind hazard does not apply, and saying so matters.** That warning is about an
  *inserted* parameter letting a call rebind quietly. Removing a default changes neither arity nor order,
  so all four sites failed `CS7036`, loudly. `segmentByColumn` keeps its `null` — the
  `compress_segmentby` line is *omitted* when unset, so that default works, and the reflection pin asserts
  both sides so a change stripping both cannot pass half the test unnoticed.

---

## 2026-09-08 — An empty config value silently widened a refresh policy to all of history

TASK-284. `add_continuous_aggregate_policy`'s `start_offset` takes `NULL` to mean *"from the beginning of
time"*, and the emitter used `string.IsNullOrEmpty` — so a configuration value that came back `""` rather
than null produced a far heavier policy than the author intended, on every run of the job, with no error
anywhere. Verified with `BIRKO_REQUIRE_LIVE` set against live **TimescaleDB 2.29.2 / PostgreSQL 16** plus
four other providers: **1,363 tests, 0 failed** across seven suites. The standing rule is in § Conventions.
Five things worth carrying:

- **The asymmetry was the tell.** Every other interval in that class already failed loudly on `""` —
  `INTERVAL ''` is `22007`. One parameter behaving differently from its five neighbours is the signal.
- **⚠ The second finding was a false alarm, and measuring it first is what the task demanded.** It
  suspected the door its own refusal names — *"pass a null startOffset"* — might not open, since the
  server declares those parameters `"any"` and an untyped bare `NULL` is what a server can reject.
  Measured: **accepted**. So the fix was a *live* test for a path that had only ever been asserted as a
  rendered string, not a change to the message.
- **⚠ The suite was asserting the defect.** `[InlineData("")]` on the null-rendering theory made
  "empty means all of history" a documented contract, not an untested corner. When a defect survives a
  well-covered area, check whether a test is pinning it.
- **The wrong value failed by working** — an over-wide policy is a valid policy. Both behaviours are now
  on the method's remarks, because the caller has no other signal.
- **⚠ Two fixture faults of mine.** The live helper first asked for "the only policy in the database" and
  read my own probe's leftover as the answer; and the obvious catalogue join was wrong — measured,
  `jobs.hypertable_name` is the **view** name, not the materialisation hypertable, so the join matched
  nothing and every assertion read `<none>` while looking green.

---

## 2026-09-08 — A test teardown was disposing parallel siblings' database handles, and the production question is answered

TASK-276, taking the question that file names as its priority — *can this happen in production, or does it
need `ClearAllPools`?* — rather than "make the suite green". Answered **no**: measured, 0 calls in the
framework's production code and 0 in any of the 16 consumer repos' production code, so consumers cannot
reach it and it is test hygiene. Verified with `BIRKO_REQUIRE_LIVE` set against live PostgreSQL 16,
MySQL 8.4, SQL Server 2022 and on-disk SQLite: **1,483 tests, 0 failed** across seven suites. The standing
rule is in § Conventions. Six things worth carrying:

- **⚠ The expensive experiment this task designed was unnecessary, because a consumer had already run it.**
  Symbio's TASK-657 records the same mechanism independently, with 14 consecutive full-suite runs → 2
  failures, both `ObjectDisposedException: 'SQLitePCL.sqlite3'`, in two *different* classes — and they had
  already built the per-database helper and a guard. Check whether a cost is real before paying it.
- **⚠ I could not reproduce the flake, and the before/after therefore proves nothing.** 12 idle + 6 loaded
  runs before, 12 after, 0 failures throughout. The change is justified by the mechanism, confirmed three
  ways; "0 after" is not evidence and is labelled as not evidence.
- **⚠ Sample size decided the fix.** Deleting the calls outright was the obvious remedy and my first
  6-directory sample supported it. At 400 directories, **164 still held files** — the pool does hold
  handles, so deleting would have made the leak worse.
- **The guard caught its own file on the first run**, because the forbidden literal was still in its
  `<remarks>`. That is the trap its own `Forbidden` field documents, and a fair demonstration it works.
- **The suite got faster**: 11 s → 6 s. Two dozen process-wide pool clears were not free.
- **⚠ Spawned [[TASK-302]]**: ~**90,000** leaked `%TEMP%irko-*` directories, because every teardown
  swallows its delete failure. Unrelated to the pools, found while measuring them, and invisible for as
  long as the suites have existed.

---

## 2026-09-07 — Four features had put per-caller state on the process-wide connector, and only a test can stop the fifth

TASK-270. `DataBase.GetConnector` caches a connector per (type, settings id) for the life of the process,
and four independent features have put one caller's state on it — the unit-of-work's `DbTransaction`
(TASK-240), the append-only index-failure list, the migrations builder's connection and transaction
(TASK-259), and now `IsInitializing`. Verified with `BIRKO_REQUIRE_LIVE` set against live PostgreSQL 16,
MySQL 8.4, SQL Server 2022 and on-disk SQLite: **1,479 tests, 0 failed** across seven suites, 6 new. The
standing rule is in § Conventions. Six things worth carrying:

- **⚠ Instance four was already in the code and this task's own audit said "nothing is currently firing".**
  `IsInitializing` was a plain mutable flag guarding `DoInit`, so a second flow arriving while the first
  was inside its `OnInit` handlers had its initialisation **silently discarded** — not deferred, not
  retried. The unsynchronised check-then-set was the smaller half.
- **And a third defect fell out of fixing it:** the reset was a bare assignment, not a `finally`, so a
  throwing `OnInit` handler left the flag stuck `true` and permanently suppressed `DoInit` for every
  caller of that database. Now an `AsyncLocal<bool>` per instance behind a scope.
- **Prose is not a mechanism.** Instances two, three and four all shipped *after* § Conventions said not
  to do this. `ConnectorSharedStateTests` asserts the shape by reflection, plus two behavioural tests for
  instance four — and the mutation reverting `IsInitializing` reds all three, so they are regression
  provers rather than pins.
- **⚠ The obvious fix for `RetryPolicy` was measured and rejected.** Moving it onto `Settings` hides the
  sharing rather than removing it: `GetId()` is `Location:Name(:UserName:Port)` and carries neither it nor
  `CommandTimeout`, so two settings differing only there already share a connector and the first caller
  wins. It stays settable as a **ledger entry with its reasoning**, and the ledger has a currency test so
  a stale entry must be deleted rather than silently covering something else.
- **⚠ Three of this file's own counts were stale and one was wrong** — `RetryPolicy` assignments were
  claimed as 0 and are 2 (both tests, so the conclusion held and the claim did not), four events are now
  five, and the DI-seam blast radius was unmeasured: **29 `GetConnector` call sites across the consumer
  repos**, which is why Q2 is deferred rather than half-started.
- **⚠ The sweep identified [[TASK-276]]'s flake, which had been open since TASK-273 with no identity.**
  `SchemaEnsureRollbackResidueLiveTests.A_write_to_a_missing_table_fails_instead_of_reporting_success`,
  8/8 clean alone and ~1 in 5 in-suite. Every class in that suite shares one cached connector, so another
  class's deliberate schema escape bumps `SchemaGeneration`, this test's store re-initialises and
  re-creates the table it had just dropped. Not a product defect — TASK-288's healing is correct — and not
  a ledger entry, because `SchemaGeneration` *should* be shared. It is the other half of the thesis:
  correctly-shared state still has cross-caller reach.

---

## 2026-09-07 — Nothing reported a stale column type, and the obvious way to detect it would have missed the worst case

TASK-269. Birko never reconciles an existing table — `CREATE TABLE` is guarded by `IF NOT EXISTS` and
schema-ensure only creates — so a model change, or an upgrade past any of the column-typing fixes
(TASK-257, TASK-264, TASK-265, TASK-266, TASK-275), leaves the old column in place with no signal but an
exception at the call site. `AbstractConnector.DetectDrift` now answers it and
`Birko.Health.Data.SQL.SchemaDriftHealthCheck` reads it. Verified against live **PostgreSQL 16**,
**MySQL 8.4**, **SQL Server 2022** and on-disk SQLite with `BIRKO_REQUIRE_LIVE` set: **1,562 tests,
0 failed, 0 skipped** across eight suites, 23 new. The standing rule is in § Conventions. Eight things
worth carrying:

- **⚠ The provider-independent mechanism cannot see the width, and measuring that inverted the design.**
  Consumer Symbio's `SchemaDriftCheck` reads `SELECT * FROM T WHERE 1 = 0` and takes the reader's column
  *names*, explicitly to avoid "a diagnostic that only runs on the dialect the developer happens to use".
  Extending it with `GetDataTypeName()` was the obvious move and is **wrong**: measured, it returns
  `VARCHAR` for `VARCHAR(255)` and `DECIMAL` for `DECIMAL(18,2)`, and `GetColumnSchema()` answers
  `ColumnSize = -1` with null precision and scale. So a reader-based check reports TASK-264's silent money
  truncation — `DECIMAL(18,0)` against `DECIMAL(18,2)`, the same keyword — as a **clean bill of health**.
- **The dialect branch is the only mechanism that answers, so it goes where every other provider
  capability already lives.** Symbio's reasoning was right for *names* and does not transfer; it also had
  no connector to hang a branch on, and this framework does. Same family as `SupportsTransactionalDdl`,
  `FoldsUnquotedIdentifiers`, `SupportsPartialIndexes`.
- **⚠ `GetFieldType()` is value-dependent and must never be the oracle.** Measured: a SQLite `REAL` column
  holding the text `'not-a-number'` reads back as `String`, and one column answered `String` empty and
  `Double` populated. Drift would be reported or not according to which rows happened to be in the table.
- **One producer for the declared side, and it is the method `CREATE TABLE` uses.** `ConvertType`, so the
  check and the DDL cannot disagree and every past and future column-typing rule is covered without being
  restated. A check that re-derived the expected type is the second implementation this epic keeps paying
  for.
- **The subscriber ships with it, because a channel with no reader is the defect being closed.**
  Re-measured 2026-09-07: `OnIndexCreationFailed +=` has **0** subscribers across all 16 consumer repos,
  so every index failure since TASK-204 has been silent. The health check reports both, giving that
  channel its first reader.
- **⚠ Every one of the five fixes has a zero deployed population, and my own recommendation overstated
  it.** No consumer selects a server provider (`"Default": "SQLite"` in every Symbio environment; every
  non-test `DataProvider.MsSql` is a switch case), and TASK-264's only non-test `ISchemaBuilder` hit is a
  doc comment saying why it is *not* used. So the justification is **model evolution against an existing
  database**, not the five fixes — a live population of every consumer.
- **A new sibling project, not a file in `Birko.Health.Data`**, which is dependency-free by construction.
  TASK-234 refused exactly this for Redis; the distinguishing measurement is that a Redis check is useful
  without Birko.Redis while a SQL-schema-drift check is meaningless without Birko.Data.SQL — and 2 of 2
  aggregators importing `Birko.Health.Data` already import `Birko.Data.SQL`.
- **⚠ Two defects the live run caught that no offline test could.** PostgreSQL's `RegclassLiteral`
  returns the literal's *contents*, not a quoted literal, so the catalogue query raised `42703` on every
  table until the quotes were added; and `RunReaderCommandOn` invokes its transform **once per row** with
  the reader already positioned, so a transform that loops internally silently loses the **first column of
  every table**. Both were found by tests, not by reading.

---

## 2026-09-07 — A `byte[]` index key meant no table at all, and the wide composite was pinned rather than guarded

TASK-266, the binary and width half TASK-257 deliberately left when every one of its criteria said
*string*. `ConvertType` mapped `DbType.Binary` to `VARBINARY(MAX)` / `LONGBLOB` unconditionally, and
neither provider can use an unbounded blob as an index key. Verified with `BIRKO_REQUIRE_LIVE` set
against live **SQL Server 2022 (16.0.4265.3)** — the build this task's own numbers came from — **MySQL
8.4.11**, **PostgreSQL 16.15**, **TimescaleDB 2/PG16** and on-disk SQLite: **1,599 tests, 0 failed,
0 skipped** across nine suites, 43 new. The standing rule is in § Conventions. Eight things worth
carrying:

- **An inline `UNIQUE` over `VARBINARY(MAX)` is not merely a lost index — it is Msg 1919 + Msg 1750 and
  `TRY/CATCH` cannot intercept it**, so the batch aborts and the whole `CREATE TABLE` fails. A
  `[UniqueField] byte[]` entity had *no table*. On MySQL the same shape is ERROR 1170.
- **The remedy the task wanted was not expressible, which is what widened the fix.** `BinaryField` had
  no length at all and `CreateAbstractField` never passed `maxLength` for a `byte[]`, so
  `[MaxLengthField(32)]` was silently dropped — "declare a width" would have been § TASK-263's *escape
  hatch that did not open*. Opening it is half the change, and it is the shape a real binary key (a hash,
  a UUID) actually wants.
- **Bound at the provider, never refuse the declaration** — an unbounded binary unique key is legal on
  PostgreSQL and SQLite, so a framework-wide refusal would break a working entity on two providers to fix
  two others. § TASK-248's veto, third time it has decided one of these.
- **Gate on the field's runtime type, because `DbType.Object` shares that `case` on all four
  connectors.** A serialized object has no byte width, and a length applied to one would truncate it.
  Tested both ways, including that a null field neither NREs nor gets bounded.
- **⚠ The wide composite is PINNED, not fixed, and one measurement decided that.** 4 × `NVARCHAR(255)`
  is 2040 bytes against a 1700-byte limit; SQL Server creates the index anyway with a warning, rejects a
  max-width INSERT (Msg 1946) — **and a short row still inserts fine**. So it is data-dependent rather
  than broken, and refusing at DDL would break working code (`PredicateScope`'s rule). It is also not
  computable where the type is chosen: `ConvertType` sees one field, no index.
- **The two providers behave oppositely here, and both are pinned.** MySQL **refuses** the same
  4-column index outright (ERROR 1071, 4080 of 3072 bytes) where SQL Server only warns. So a framework
  guard would duplicate one server while regressing the other — and note how tight MySQL's margin is:
  three columns is 3060 bytes, inside the limit by **twelve**.
- **255 is a cross-provider agreement, not either server's ceiling** — measured, `VARBINARY(901)` indexes
  on SQL Server (the real limit being 1700 bytes) and `VARBINARY(3072)` on MySQL. The same model runs on
  both, so a width that indexes on one must index on the other. Same reasoning TASK-257 recorded for the
  string knob.
- **⚠ Two measurement faults of mine, both of which looked like code failures.** I set
  `BIRKO_REQUIRE_LIVE` globally across suites whose servers were not up and read the resulting 63 and 65
  failures as signal — the skip-as-failure trap § TASK-259 records falling into one task after
  documenting it. And my new MySQL live class defaulted `BIRKO_MYSQL_PASSWORD` to `Birko!Passw0rd`
  while **all nine** existing classes there default to `root`, producing 65 unrelated `Access denied`
  failures — the same fixture trap TASK-273 recorded *in that very suite*. Both diagnosed by reading the
  failure rather than the pass/fail bit.

---

## 2026-09-07 — A migration's declared column metadata never reached the column, and money became a float

TASK-264. `SchemaField` adapts a `FieldDescriptor` to the SQL layer's field model and forwarded **5 of
its 15** properties. The connectors read a column's size off the field's **runtime type** — `field is
CharField` before a length, `field is DecimalField && Precision != null && Scale != null` before a
precision — and `SchemaField` derived straight from `AbstractField`, so it satisfied neither test.
Verified `Birko.Data.Migrations.SQL.Tests` **87 passed** (54 → 87), plus the two suites that import it
(`Migrations.TimescaleDB` 81, `SQL.View.Migrations` 14): **183 tests, 0 failed, 0 skipped**. The standing
rule is in § Conventions. Seven things worth carrying:

- **The unfiled half was the worse half.** The task named `MaxLength`; the same method dropped
  `Precision`/`Scale` with a nastier outcome. A bare `DECIMAL` has default scale **0** on SQL Server and
  MySQL, so declared money was **truncated to whole units** — and on **SQLite, this framework's default
  provider**, an unqualified decimal falls back to **`REAL`**, so a column declared `DECIMAL(18,2)` held
  binary floating point. Both silent. Fixing one and not the other is § TASK-207's *"re-keying half a
  dictionary is not a fix, it is a narrower bug"*.
- **⚠ Two of the task's own premises were wrong, and measuring inverted both.** It said the index failure
  is *"recorded on `IndexCreationFailures` and silent (TASK-204)"*: no — `CreateIndexes` catches only
  `IsIndexAlreadyExistsException`, which the base returns `false` for and **MSSql does not override**
  (only MySQL does, for 1061), so that filter cannot match *any* exception there and Msg 1919
  propagates. The recording lives in *schema-ensure's* per-index catch, which a migration never enters.
  Verified from the type system, which is stronger than a live run.
- **`IsIndexed` cannot be set here, and the fix works anyway.** `SqlCollectionBuilder` and
  `SqlIndexBuilder` are separate nested classes with separate `Build()` calls and no shared state, often
  in separate migrations — so at `CREATE TABLE` time nothing knows an index is coming, and
  `DataBase.LoadIndexes`' trick of seeing a whole entity's attributes has no analogue. Criterion 2 is
  therefore answered **built when a length is declared, loud when not**: no cross-builder state, no
  imposed ceiling, and it is what the author must do on MySQL regardless.
- **One producer, mirroring the attribute path's dispatch — including its quirk.** `SchemaField.For`
  copies `CreateAbstractField`'s `MaxLength`-then-`Precision` fallback for strings, so the two producers
  cannot disagree about what a length is. All three construction sites go through it; the mutation that
  bypasses only the `AddField` site reds **exactly one** test, which is what proves the `ALTER TABLE ADD`
  path needed wiring independently.
- **Both sides of every switch are pinned.** An undeclared length must *still* be unbounded and an
  undeclared precision must still be the provider's default — otherwise the fix is indistinguishable from
  bounding every migration string, which would impose a ceiling on values that write fine today
  (§ TASK-248).
- **SQLite's `TEXT` is asserted as correct, not as a gap.** It has no length-enforcing string type, so
  the criterion's "all four providers" is honestly three; pinning `TEXT` is what stops a later reader
  "fixing" SQLite into a divergence from its own convention. Fourth instance of § TASK-245's *"look for
  the field that gets lost on the way in"*, after TASK-245, TASK-246 and TASK-274.
- **⚠ Two knobs deliberately left, both spawned rather than absorbed.** `DefaultValue` is accepted by
  `WithField` and **no connector emits `DEFAULT` at all** ([[TASK-298]] — a knob the mechanism cannot
  deliver, § TASK-296); `IndexName`/`IndexOrder`/`IndexDescending` are read by **nothing in any backend**,
  so an inline index declaration yields a column and no index ([[TASK-299]], which is also the one shape
  where `IsIndexed` *would* be knowable at column time). Missing features, not dropped assignments.

---

## 2026-09-07 — The close gate's project-local convention checks had never run, twice over

TASK-267, its own P1 and about the gate rather than the code. This repo ships
`.claude/skills/verify-conventions/` on the theory that a project-local skill shadows a user-level one of
the same name — the header said so, `install-skills.ps1` said so, § *Skills shipped by this repo* said so,
and the **generic** skill said so. Measured 2026-09-07 from the skill loader's own banner:
`Skill(verify-conventions)` resolved to `~/.claude/skills/verify-conventions` (the generic file, none of
checks 1–10), while `Skill(new-store-backend)` — no user-level twin — resolved to this repo. So
**project-local skills are discoverable and a colliding name resolves user-level first**: the failure was
precedence, never discovery, and shadowing was never a mechanism. Every `/tasks close` and `/fix-next` in
this repo has linted with the generic skill alone. The standing rule is in § *Skills shipped by this
repo*. Seven things worth carrying:

- **The premise was written down in four places, which is why two fixes bounced off it.** The first fix
  renamed `verify-birko-conventions` → `verify-conventions`; it could not have worked, and nothing
  verified that it had. § *verify the escape hatch opens* — a fix whose mechanism was never executed.
- **The detector belongs in the skill that WINS, not the one that loses.** Same discipline TASK-295
  records for `CreateTable`: bookkeeping a rule depends on goes in the non-bypassable wrapper. So the
  generic `verify-conventions` gained a **step 0** that globs
  `.claude/skills/verify-*conventions*/SKILL.md`, runs its own pass, hands off, and **names the extension
  on its report header** — reporting a 🛑 if it finds one it did not run. A distinct name is what *arms*
  the gate; the old header claimed renaming would disarm it.
- **Two doors, one answer** (§ TASK-274). `verify-birko-conventions` is now directly invokable *and*
  reachable by discovery, so its step 0 is conditional on which door was used — mandatory when invoked
  directly, skipped with a note when the generic pass already ran, or the two skills loop and double
  every finding.
- **The audit found a second instance and four non-instances.** `roll-changelog` collided identically and
  also never ran (renamed `roll-birko-changelog`). Four skills junction *into this repo*, so they resolve
  to the same bytes either way and were never at risk; two have no user-level twin and always worked.
- **The five `[[verify-birko-conventions]]` references were not stale — they were early.** They are
  correct again without being touched.
- **⚠ The gate caught a real violation on the change that made it able to fire.** Running it on this
  diff, check 9 reported the missing `Recent Updates` entry — this one. Before the fix that check could
  not have run at all.
- **⚠ What is NOT fixed: a skill instruction is not an enforcement mechanism.** Step 0 is as hard as a
  skill system allows — it is in the file that always loads, at the top, with a blocker for the negative
  case — but nothing *compels* an agent to execute it. A pre-commit hook is the only mechanism that
  cannot be skipped, and § *Where this runs* already names [[update-config]] for it. Recorded rather than
  claimed as closed.

---

## 2026-09-03 — A throwing diagnostic subscriber could brick an entity, and the reason it was left alone had expired

TASK-283. `RecordIndexCreationFailure` raised `OnIndexCreationFailed` with a bare `Invoke` **inside** the
catch implementing TASK-204's degrade, and stores set `_initialized` only after schema-ensure returns — so
a subscriber that threw left the entity's whole surface, reads included, throwing until restart. Exactly
what TASK-204 removed, reintroduced through the channel that reports it. Verified with
`BIRKO_REQUIRE_LIVE` set against four live servers and on-disk SQLite: **1,619 tests, 0 failed, 0 skipped**
across eleven suites. The standing rule is in § Conventions. Five things worth carrying:

- **The premise that kept it open for nine days was stale.** TASK-254 left this channel bare because it had
  real consumers where the hypertable one had none. Re-measured: **0** `+=` subscriptions across all 16
  consumer repos — the cited "consumers" were doc comments, one of them explaining why it does *not* read
  the channel. It had been free to harden the whole time.
- **Grep for the subscription, not the identifier**, and keep the *collection* and the *event* apart: the
  collection has one real reader and is untouched, with a test saying so.
- **§ TASK-259 cuts both ways** — a stale blast radius can make you claim safety you do not have, or block
  on a decision that does not exist. Re-measure before concluding you are blocked.
- **The hypertable channel moved too, narrowing this task's own out-of-scope bullet on purpose.** It was
  not broken, but it was fixed *differently* — a single `try` that swallows without recording — and two
  policies side by side is the divergence criterion 6 forbids. All three channels now share TASK-289's
  `RaiseDiagnostic`, which also gives the hypertable channel per-subscriber isolation and turns its silent
  swallow into a recorded one.
- **⚠ `pg_isready` answers during initdb.** The TimescaleDB suite reported 15 of 17 failing purely from
  that, and 56/56 twice once the server was genuinely up. Wait on a real query. This sweep also ran with a
  trx logger, the correction [[TASK-276]] asked for after a previous run lost a failure's identity.

---

## 2026-09-02 — A blanket rewrap was silently disabling the retry policy, cancellation handling and every host `catch`

TASK-291 + TASK-294, filed apart and closed as one change because they were one line.
`EnsureSchemaAndReport` rewrapped **every** exception as `new Exception(DescribeSchemaEscape(ex, …), ex)`
— right for a missing table, where TASK-286's annotation rides on the message deliberately, and pure loss
for everything else, where `DescribeSchemaEscape` returns the command text unchanged. Verified with
`BIRKO_REQUIRE_LIVE` set against live PostgreSQL 16, MySQL 8.4, SQL Server 2022, TimescaleDB 2 and on-disk
SQLite: **1,614 tests, 0 failed, 0 skipped** across eleven suites. The standing rule is in § Conventions.
Six things worth carrying:

- **Step 0 found a third consequence neither task file had**, and it was found by enumerating the catch
  filters rather than by reading the tickets: `ExecuteWithRetry` filters on `IsTransientException(ex)` —
  the **direct** predicate, not a chain walk — so a rewrapped `SQLITE_BUSY` stopped being transient and
  **a `RetryPolicy` a consumer configured silently never fired** on any failure raised inside the try.
- **Two tasks naming the same line are one change.** Fixing them apart would have meant reasoning about
  the same catch twice and building the second on the first's assumptions.
- **Keep what the rewrap was actually contributing.** The command text moves to
  `Exception.Data[AbstractConnector.CommandTextDataKey]`; dropping it would have traded one diagnostic for
  another and called that a fix.
- **`ExceptionDispatchInfo.Capture(ex).Throw()`, not `throw ex`, and it is witnessed** — the mutation reds
  exactly one test and the stack head degrades from
  `Microsoft.Data.Sqlite.SqliteException.ThrowExceptionForRC` to `EnsureSchemaAndReport`.
- **⚠ The first end-to-end test measured the one path that was already fine.**
  `RunCommandTransaction` calls `BeginTransaction()` outside its `try` and Microsoft.Data.Sqlite issues
  `BEGIN IMMEDIATE`, so a lock contended *before* the statement never reaches this funnel, already keeps
  its type and already retries — measured as 0 `OnExecute` for the INSERT and a raw `SqliteException`
  code 5. The contrast is pinned; the defect is only on failures raised inside the try.
- **⚠ TASK-294's premise is now much rarer and that is recorded, not used to close it quietly.** TASK-296
  put SQLite on WAL, where readers do not block writers, so its original 6-7 `Error 5` per storm run are
  largely gone. Reachability dropped; wrongness did not — and answering `0` for a *busy* database was
  never a candidate, because `0` is the truth for a missing table and a fabrication for a locked one.
  Also recorded on [[TASK-276]]: one unidentified `MSSql` failure (1 of 111) during the eleven-suite
  sweep, identity not captured, 5 subsequent isolated runs clean.

---

## 2026-09-02 — SQLite databases now run on WAL, which closes the schema-escape thread

TASK-296, the remedy for the mechanism [[TASK-290]] named. Every Birko SQLite database ran on SQLite's
rollback journal, where a statement on a **pooled** `sqlite3` handle can be answered from a schema image
older than a `CREATE TABLE` another connection has already committed — a freshly created table reads as
missing, and since TASK-285 answers that with `0`, silently. `SqLiteSettings.JournalMode` now defaults to
`"WAL"`. Verified with `BIRKO_REQUIRE_LIVE` set against live PostgreSQL 16 and on-disk SQLite:
**1,269 tests, 0 failed, 0 skipped** across eight suites; the SQLite suite is 4 of 4 clean on repeats and
identical with `BIRKO_STORM` set. The standing rule is in § Conventions. Seven things worth carrying:

- **The storm's verdict was the opposite of the truth on the axis that decides.** Both candidate remedies
  looked free there — `Pooling=False` ran 2.4× *faster*. On the ordinary case (warm, sequential,
  200 × write+count+read) it is **1.52× slower**: 2,731 ms against 1,801 ms. WAL is **5× faster**
  (351 ms) *and* removes the defect *and* keeps pooling. A benchmark taken under the pathology measures
  the pathology.
- **Only WAL is a persistent journal mode, and that shaped the API.** Measured: `TRUNCATE`, `PERSIST`,
  `MEMORY` and `OFF` are per-connection — a new connection reports `delete`. The seam applies the PRAGMA
  once, on its own connection, so accepting those four would take the value and silently do nothing. They
  are refused with the reason; the whitelist is `WAL` and `DELETE`, the latter being the persistent way
  back out of WAL.
- **The value is whitelisted because it is a bare keyword in statement position** — `PRAGMA journal_mode=…`
  takes no parameter, so refusal is the only containment. § Conventions' identifier family at a fourth
  kind of sink.
- **A journal mode that cannot be applied is recorded, not thrown** (`JournalModeInEffect` /
  `JournalModeFailure`). WAL needs shared memory and does not engage on most network filesystems, and
  SQLite reports the mode in force rather than failing — so that property must be **read**, not assumed.
- **The control pair now includes a rollback-journal variant that still fires**, which is what stops the
  new default's 0 being a broken reproduction. Mutation: putting the default back to `DELETE` reds 3
  guards **and the storm produces 15 escapes**.
- **⚠ Two fixture faults of mine, both instructive.** The opt-out test used `TRUNCATE` as its distinctive
  marker and was flaky twice — a mode that does not persist cannot be a marker, and it only ever passed
  because pooling handed back the same handle: the task's own mechanism, inside its own test. And
  *"an explicit DELETE is honoured"* asserted `delete` on a **fresh** database, where delete is the
  default, so it passed however the code behaved.
- **PostgreSQL measured clean** (0 escapes, 60 cold tables × 3 callers, 2 of 2) — the mechanism has no
  analogue on a server-side transactional catalogue. ⚠ That was only askable because of [[TASK-295]]:
  before it, `TablesCreated` was empty there and the same run would have reported 0 for the wrong reason.
  MySQL and SQL Server deliberately not measured, and said so.

---

## 2026-09-02 — The schema-ensure escape is named: a pooled connection answering from a stale schema image

TASK-290, the open half of consumer Symbio's TASK-602, closed after nineteen hypotheses. **A statement on a
pooled `sqlite3` handle is answered from a schema image older than a `CREATE TABLE` that another connection
has already committed.** Reproduced in this repo, observed synchronously, and isolated by a single-variable
control. Verified `Birko.Data.SQL.SqLite.Tests` **310 passed**, 0 failed, 0 skipped, both with and without
`BIRKO_STORM` set. The standing rule is in § Conventions. Six things worth carrying:

- **The ingredient was the caller topology, not the volume.** Round 1's 200-tables-at-once storm produced
  6-7 `SQLite Error 5` per run and **0** escapes — more contended than the condition, whose own evidence
  had `Error 5 = 0`. Waves of 24 tables × **3 callers per table** fire on **7 of 7** runs (2-9 escapes
  each). A caller released from another's `_initLock` reads a table whose create is milliseconds old.
- **The control is one variable and needed no framework change**, because
  `SqLiteSettings.GetConnectionString()` is virtual: `Pooling=False` gives **0 of 4** runs against 7 of 7.
  It also runs **2.4× faster** (16 s against 38-40 s), which is the opposite of the usual assumption.
- **`presentNow=True` on every escape.** `OnSchemaEscapeDetected` fires synchronously inside
  `EnsureSchemaAndReport`, so a handler opening its own connection can ask `sqlite_master` while the
  failing flow is still on the stack. The table is in the file — so this is a stale read, which killed the
  entire "something removed it" family in fifteen lines. Round 1 had planned three new public probe fields;
  the one that mattered was reachable from an event that already existed.
- **It matches the consumer's signature on every recorded axis:** all `SELECT count(*)`; created→missing
  windows of 19-30 ms against its 28-66 ms; **zero** thrown failures, so each escape served a silently
  wrong `0`; and no `SQLite Error 5`. Fixed-width probe names mean TASK-293's substring channel cannot
  account for any of it — designed in before that fix existed.
- **⚠ What is not measured is said so.** The internal reason inside SQLite/Microsoft.Data.Sqlite is not
  established, and a raw-driver probe with the framework's shape did **not** reproduce it in 200 creates —
  that negative result is kept in the tree so the next attempt does not repeat it. Two further hypotheses
  died here: an unmapped entity's schema-ensure does no-op silently but annotates as benign (and then
  throws `NullReferenceException`, so it is loud); and a boundary holding an uncommitted create gives a
  concurrent reader `SQLITE_BUSY`, never the uncommitted image — measured, where Round 1 had only reasoned.
- **The remedy is filed, not taken.** `Pooling=False` is one line and removes the defect here, but it
  changes the shipped connection behaviour of every SQLite consumer on the strength of one workload on one
  machine. [[TASK-296]] (P1) owns it with the numbers, with WAL named as the alternative that might keep
  pooling, and with the other three providers to be checked now that TASK-295 makes their escape channel
  work at all.

---

## 2026-09-02 — A vanished table healed on SQLite and nowhere else, because the recording sat in the virtual method

TASK-295, found hours earlier while writing [[TASK-293]]'s per-provider tests and worked next because the
window is closing: `RecordTableCreated` was called from the **virtual**
`AbstractConnector.CreateTable(string, fields)`, which PostgreSQL, MySQL, MSSql and TimescaleDB all
override. So `TablesCreated` was permanently **empty on four of five connectors**, and with it TASK-286's
annotation, TASK-287's `SchemaEscapes` channel and TASK-288's healing — **a table that vanished beneath an
initialised store never healed and every write threw until the process restarted**, the consumer-reported
outage TASK-288 closed, still open everywhere but the one provider the consumer runs. Fixed with a
non-virtual wrapper around a new `protected virtual CreateTableCore`. Verified with `BIRKO_REQUIRE_LIVE`
set against live PostgreSQL 16, MySQL 8.4, SQL Server 2022, TimescaleDB 2/PG16 and on-disk SQLite:
**1,579 tests, 0 failed, 0 skipped** across eleven suites. The standing rule is in § Conventions. Six
things worth carrying:

- **TASK-286's own comment stated the defect as a reassurance:** *"every CreateTable overload funnels here,
  which is why this is the one place it needs to go."* The overloads did; the **providers** did not. A
  funnel claim has to name which set it is a funnel over.
- **Step 0 priced both placements before anything was written**, and the obvious one loses on the odd
  caller: recording in the `IDictionary` dispatcher covers every override and silently drops
  `SqlSchemaBuilder`, the single external caller that reaches the leaf directly. That mutation reds the
  migration test and **leaves every provider suite green at full count** — the wrong choice would have
  looked correct exactly where anyone would have looked.
- **The signature change was measured, not assumed:** 0 overrides and 0 Birko-connector subclasses across
  all 16 consumer repos. And the break direction is the loud one (`CS0506`) — § TASK-278's silent-orphan
  hazard is about *adding* a parameter, not removing `virtual`.
- **The structural pin earns its place because the regression is invisible offline.** Making the wrapper
  virtual again reds one reflection test and nothing else; without it, restoring the old shape is noticed
  only by a live per-provider run three suites away.
- **Unbypassability is demonstrated, not claimed** — a test connector that overrides the emitter, which is
  the exact shape that used to skip the recording, records anyway.
- **⚠ A degraded create is still a create.** TimescaleDB records a failed hypertable conversion rather than
  throwing precisely because the plain table is committed and usable (TASK-254's licence), so the create is
  a fact and is recorded. Otherwise a table that later vanished would read as benign on exactly the entities
  that already have a schema problem. Asserted live on the Guid-keyed shape that cannot be converted.
  **Symbio needs no change:** it already subscribes to `OnSchemaEscapeDetected`, so the channel simply
  starts working if it moves to PostgreSQL — which is why this was done before the move rather than after.

---

## 2026-09-02 — The escape channel fabricated anomalies, and on three providers it never fired at all

TASK-293, the highest-value item [[TASK-290]]'s Round 1 left queued: the discriminator for *"a table this
connector created, reported missing"* was a **substring search over the statement**. Two false positives,
both measured before a line changed, and the second needs no unlucky naming — a recorded `Movement` makes
a first touch of `StockMovements` read as the anomaly, and a statement naming two tables (one created, one
not) reads as the anomaly on the strength of the created one, which is the ordinary shape of a view or a
multi-type count. Fixed by asking the provider's own error, which names the table that is actually missing
and names only that one. Verified with `BIRKO_REQUIRE_LIVE` set against live PostgreSQL 16, MySQL 8.4,
SQL Server 2022 and on-disk SQLite: **1,325 tests, 0 failed, 0 skipped** across six SQL suites, plus 244
in five adjacent suites needing no server. The standing rule is in § Conventions. Six things worth
carrying:

- **The comment that licensed the looseness had expired.** It said a false positive *"costs one extra line
  in an exception nobody sees"* — true when TASK-286 wrote it, false from TASK-288 on, because the same
  answer now drives `SchemaGeneration` and so invalidates the remembered init of **every** store on the
  connector. Under load that is a positive feedback loop, i.e. the profile TASK-290's trigger has.
- **It re-reads the consumer's evidence.** Three of the eight tables in Symbio's storm evidence sit on a
  substring relation (`Movements`⊂`StockMovements`, `Reservations`⊂`StockReservations`,
  `Events`⊂`AlarmEvents`), so up to 5 of its 12 escapes may have been fabricated. Ranking this ahead of
  another storm cycle was the point.
- **Extract around the quotes, never around the English** — PostgreSQL and MySQL localise the prose and
  never the identifier, and a silent non-match here disables TASK-288's healing rather than announcing
  anything. And gate the extractor on `IsMissingTableException`, or PostgreSQL's statement-shaped `42P01`
  (`missing FROM-clause entry`) hands back a relation that exists perfectly well — TASK-211's narrowing,
  inherited rather than re-derived.
- **The fallback is kept and its trigger is pinned.** Answering "not the anomaly" when a wording cannot be
  parsed is tidier and worse: a store whose table really vanished would stay broken for the life of the
  process, silently. Erring toward re-running is the asymmetry `CanRememberInitialization` records.
- **⚠ Writing the per-provider tests found something bigger: the whole apparatus is SQLite-only.**
  `RecordTableCreated` is called from exactly one place — the **base** `CreateTable(string, fields)` — and
  PostgreSQL, MySQL and SQL Server each override it without recording, TimescaleDB inheriting PostgreSQL's.
  Measured live on all three: `TablesCreated` empty, `SchemaEscapes` empty, `SchemaGeneration` 0 even for a
  table the connector created and that was then dropped. So TASK-286's annotation, TASK-287's channel and
  TASK-288's healing are all inert off SQLite — which is the only provider the consumer runs today, and
  TASK-256 records that a move to PostgreSQL is expected. Fifth instance of *"a funnel with four overrides
  is not a funnel"*. [[TASK-295]] (P1) owns it, and each provider suite pins the gap with an instruction
  not to fix it by adding a fourth copy of the call.
- **Mutations, disjoint:** revert to the substring scan → 2 of 5 red, exactly the false-positive pair with
  both true positives green; ungate the PostgreSQL extractor → 1 live test; remove the qualifier strip →
  MySQL red and **MSSql green**, since its message carries no qualifier, so the two are not
  interchangeable evidence. Also filed: [[TASK-294]] (P2) — a count that hits lock contention is a 500 on
  every provider, which the storm reproduced 6-7 times per run while TASK-285 exempts only a *missing*
  table.

---

## 2026-09-02 — A rolled-back schema-ensure was still remembered on one of the two transaction doors

TASK-292, found while working [[TASK-290]] — the open half of consumer Symbio's TASK-602, which asks why a
statement reports a table missing that this connector created while the store's init gate had passed.
TASK-244's acceptance demanded one answer for both transaction doors; it landed on one. The per-store door
(`SetTransactionContext`) publishes its scope *inside* `InitCore*` and withdraws it on the way out, while
`AbstractAsyncStore` evaluates `CanRememberInitialization` **after** that method returns — so
`DdlSurvivesRollback`'s `AmbientTransaction == null` term answered `true` about a create still sitting in a
caller's open transaction. Verified with `BIRKO_REQUIRE_LIVE` set against live **PostgreSQL 16**,
**MySQL 8.4**, **SQL Server 2022** and on-disk SQLite: **1,415 tests, 0 failed, 0 skipped** across nine
suites — SqLite 298 (287 → 298), PostgreSQL 93, MySQL 98, MSSql 108, `Birko.Data.SQL` 655,
Migrations.SQL 53, InMemory 69, JSON 23, XML 18. The standing rule is in § Conventions. Six things worth
carrying:

- **It manufactures TASK-290's signature on a legitimate path, with no `DROP` and no concurrency** —
  recorded `CREATE TABLE`, init gate passed, table absent. The next count answered `0` with one
  **anomalous** escape recorded and `SchemaGeneration` 0 → 1; the next write threw with TASK-286's
  annotation. A framework able to produce its own alarm condition will have that alarm misread.
- **⚠ And it is NOT Symbio's mechanism, which is the honest result rather than the convenient one.** Symbio
  reaches transactions through `SqlTransactionBoundary` → `SqlUnitOfWork` (the ambient door, unaffected)
  and its own tests explicitly reject `SetTransactionContext` for a singleton store. TASK-290 stays open.
- **Not SQLite-specific, and that was measured on three servers.** Reverting reds the new test on SQLite,
  PostgreSQL and SQL Server and leaves **MySQL green**, because its DDL commits itself so remembering is
  correct there (TASK-243). The green side is asserted, or the fix is indistinguishable from a blanket
  "never remember" — which is the mutation that reds 4 tests including the steady-state control.
- **Four hypotheses about the consumer's escape were killed by measurement**, in probes now in the tree: a
  committed create is immediately visible to an already-open connection (so no stale pooled schema cache);
  a hot journal does undo a create but the commit **fails loudly with Error 10**, so nothing gets recorded;
  a reader inside an open read transaction **blocks** the writer's commit rather than reading past it, so a
  committed create cannot be invisible; and the failure-versus-classification race cannot span the
  consumer's 28-66 ms windows. The one baseline that *is* confirmed: an **uncommitted** create reads as
  `SQLITE_ERROR 1: no such table`, never `SQLITE_BUSY`.
- **Two of the consumer's readings were corrected.** "All twelve escapes are counts" is an artefact of the
  instrument — both reader paths swallow a missing table at the reader, so a `SELECT` can never reach the
  channel and only counts and writes are visible. And `Error 5 = 0` is not evidence of no contention:
  `Default Timeout=30` absorbs BUSY up to that ceiling, so the storm's Error 5 failures arrive only after
  ~30 s of waiting.
- **⚠ The 200-table storm reproduces contention, not the anomaly** — `created=200`, `escapes=0`, and 6-7
  `SQLite Error 5` failures per run. It is in the tree opt-in behind `BIRKO_STORM` with a non-gated
  positive control, because a diagnostic that saturates the disk reds its neighbours: adding three classes
  that each call the project's idiomatic process-wide `SqliteConnection.ClearAllPools()` in `Dispose()`
  took the suite from 6/6 clean to 1-2 failures per 6 runs, and removing those three calls restored it.
  That dose-response is recorded on [[TASK-276]], whose leading hypothesis was killed in **isolation** and
  reproduces at **suite scale**.

---

## 2026-08-31 — A throwing diagnostic subscriber could reopen TASK-285 from outside the framework

TASK-289, found by running TASK-288's close gate — "did this spawn anything?" — on eleven lines committed
an hour earlier. `OnSchemaEscapeDetected` was raised inside `EnsureSchemaAndReport`, between building
TASK-286's annotated exception and throwing it, so a handler that threw **replaced** it: the write lost the
annotation, and `SelectCount`'s `catch … when (IsMissingTableExceptionChain(ex))` **stopped matching**, so
the count threw instead of returning `0`. Fixed while the channel still had **zero** consumers. Verified
with `BIRKO_REQUIRE_LIVE` set: `Birko.Data.SQL.SqLite.Tests` **287 passed** (277 → 287), 0 failed,
0 skipped, plus seven adjacent suites. The standing rule is in § Conventions. Six things worth carrying:

- **An exception filter is a silent coupling.** A `when` clause cannot fail loudly — an exception of the
  wrong shape simply is not caught — so anything able to substitute an exception in flight can switch off a
  `catch` from a distance, with no diagnostic at all.
- **Per subscriber, never one `try` around the multicast**, or a bug in the host's logger silently costs it
  the metric registered after it. Not in the filed criteria; it fell out of writing the helper.
- **Swallowed means recorded, and the sink cannot be an event.** `SubscriberFailures` is keyed current
  state like `IndexCreationFailures`; the absence of an event on it is asserted by a test, because
  announcing a subscriber failure through a subscriber is the same hole again.
- **Harden while there are no consumers, and check whether that window is closing.** P1 against its
  sibling TASK-283's P2 on timing, not severity — the Symbio task that would create the first subscriber
  was about to be written. `OnIndexCreationFailed` is deliberately untouched and its call site now says so.
- **⚠ The fix made one of its own acceptance criteria untestable.** The ordering test written for it could
  not fail — true of the unfixed code, vacuous once the exception cannot escape. Caught by running the
  mutation, re-aimed at what a handler observes when called, and the swap recorded in the test itself.
- **Mutations, disjoint:** bare `Invoke` → 6 red with exactly the 4 must-not-change controls green; one
  `try` around the multicast → 1; swallow without recording → 1; bump after the raise → 1.

---

## 2026-08-31 — A table that vanished under a store never came back, and every write 500-ed until restart

TASK-288, the framework half of consumer Symbio's TASK-627. `EnsureSchemaAndReport` documented itself, and
TASK-277 justified it, as *"rethrow so this attempt is reported, but call `DoInit()` so the next attempt can
succeed"* — and the second half was never delivered. Measured before a line changed, on SQLite with the
table dropped beneath an initialised store: **five consecutive writes threw and `sqlite_master` held 0 rows
throughout**, while only a fresh store instance recovered it, which is what proved the broken state was in
memory rather than on disk. Verified with `BIRKO_REQUIRE_LIVE` set: `Birko.Data.SQL.SqLite.Tests` **277
passed** (271 → 277) plus twelve adjacent suites, **0 failed, 0 skipped**. The standing rule is in
§ Conventions. Six things worth carrying:

- **TASK-277 wrote the disproof of its own next paragraph.** It records that `DoInit()` raises `OnInit`,
  which nothing in the framework subscribes to, and condemns the *swallow* on exactly that ground — then
  leaves the identical mechanism standing one paragraph later as the *promise*. The store's `_initialized`
  short-circuits before `InitCore` is reached anyway, so nothing could have re-created the table.
- **The wrong state was in a different class from the code that detected the failure.** The connector saw
  the missing table; the flag that had to change was the store's. `CanTrustRememberedInitialization` is
  `CanRememberInitialization`'s other half — *may I remember this?* at init time versus *does what I
  remembered still hold?* at use time — and it is consulted in both the outer fast path and the inner
  double-check, because guarding only the outer one lets a waiting thread return without re-initialising.
- **A pull across that gap, never a subscription.** Connectors are cached process-wide while stores are
  per-request, so subscribing would accumulate dead stores on a process-lifetime object — TASK-204's defect
  through a different door. A counter compared at the gate cannot leak.
- **⚠ Healing withdrew a discriminator Symbio TASK-602 was reasoning from**, so the replacement signal was
  part of the fix rather than a nicety: every invalidation is recorded on TASK-287's `SchemaEscapes` channel,
  so an absent table is now recorded instead of inferred. A mutation shows the two halves are independent —
  healing without recording passes every observability test — which is exactly why they shipped together.
- **The framework's own recorded asymmetry decided it.** `CanRememberInitialization` already says answering
  "no" costs one idempotent `CREATE TABLE IF NOT EXISTS` while answering it wrongly leaves a store broken for
  the life of the process. The measurement was that bad outcome, so the rule answered itself.
- **Mutations, disjoint:** never distrust → 2 red, both healing tests, every observability test green; heal
  the async store only → 1 red, the sync one; bump for every missing table rather than the anomaly → 1 red,
  the benign first-touch pin, which is what stops the fix re-running schema-ensure hundreds of times per
  start-up. **Still open on Symbio's side:** nothing subscribes to `OnSchemaEscapeDetected`, so neither this
  nor TASK-287 is visible in production yet.

---

## 2026-08-31 — The count path swallowed the escape annotation, so the instrument was blind where it mattered

TASK-287, the hole between two individually correct fixes. TASK-285 made a `COUNT` of a missing table return
`0`; TASK-286 made `EnsureSchemaAndReport` annotate its exception for the anomaly. The annotation travels on
the exception, and the count catch had just consumed it. Measured against a live Symbio API, both halves in
the same forced condition minutes apart: **COUNT → `200`, `totalCount: 0`, zero log lines; write → `500`,
annotation logged** — and both occurrences TASK-602 ever recorded were counts, so nineteen bring-ups
reporting `0` escapes was a blind instrument's `0`. Verified with `BIRKO_REQUIRE_LIVE` set:
`Birko.Data.SQL.SqLite.Tests` **271 passed** (261 → 271), `Birko.Data.SQL.Tests` 655, 0 failed, 0 skipped.
The standing rule is in § Conventions. Five things worth carrying:

- **A silence is only evidence where the instrument can see.** The same "0 escapes" number was real on the
  write path and vacuous on the count path, and nothing distinguished them.
- **Discriminate on the anomaly, not on the condition containing it.** Benign lazy first-touch is also a
  missing table and is ~245× more common per bring-up; the mutation that swaps the annotation for
  "the table was missing" reds exactly the benign-path tests, which is why those exist.
- **⚠ Recording is not rethrowing.** A throw looks more correct — `0` is a wrong answer when the table is not
  genuinely missing — and it silently reopens what TASK-285 closed at roughly one bring-up in five. Adding an
  instrument must not smuggle in a behaviour change.
- **⚠ The chain walk is defensive, not witnessed, and says so.** Measured: on both live SQLite count paths
  the annotation sits at depth 0, so collapsing the loop reds only a synthetic test. Kept because the depth
  is a property of the call stack, and the failure mode of guessing wrong is a guard that never matches —
  which has already happened once here.
- **Mutations, disjoint:** remove both recordings → 3 red, all count-path, **write-path test green**, which
  is the direction the task existed for; remove only the sync call → 2 red, async green; collapse the chain
  walk → 1; discriminate on missing-table → 2. **Superseded in part one commit later by TASK-288**, which
  needed the same detection to drive a heal and therefore moved it into `EnsureSchemaAndReport`; the two
  count-path call sites went with it, and one assertion in this task's suite was inverted rather than
  deleted.

---

## 2026-08-24 — A continuous aggregate could not be created through the migration runner at all

TASK-281, spawned by `code-review` at TASK-255's close gate hours earlier and rated the most valuable thing
that review produced. `SqlMigrationSettings.UseTransaction` defaults to `true`, and both continuous-aggregate
statements raise **SQLSTATE `25001`** inside a transaction block — so through the only path a real migration
takes, `CreateContinuousAggregate` and `RefreshContinuousAggregate` could only ever fail. Verified against
live **TimescaleDB 2.29.2 / PostgreSQL 16.15** with `BIRKO_REQUIRE_LIVE` set: **71 passed, 0 failed,
0 skipped** (61 → 71, +10). The standing rule is in § Conventions. Seven things worth carrying:

- **The task was planned AFTER Step 0, not before it** — its own criterion 1 said the hypothesis might be
  false, and the finding came from a reviewer that had already been wrong once in the same pass. Planning
  first would have invited the plan to assume the defect. It was confirmed, and the same probes priced both
  remedies.
- **The two statements needed opposite answers.** `CREATE … WITH (timescaledb.continuous)` refuses only
  because it performs an initial refresh, so `WITH NO DATA` fixes it in place; `refresh_continuous_aggregate`
  has no such escape and is refused with a message instead. Treating the family alike would have shipped
  either a needless limitation or a statement that still fails.
- **The grill found the mechanism the plan had missed, and it changed the severity.** The plan concluded a
  transactional migration could *never* populate an aggregate. False: `add_continuous_aggregate_policy` **is**
  transaction-safe, and a refresh *policy* is how TimescaleDB intends an aggregate to be kept current — the
  framework simply had no emitter. It was added in the same change, because documenting a remedy the
  framework cannot perform is TASK-263's *"named an escape hatch that did not open"*.
- **`WITH NO DATA` is emitted unconditionally**, not only inside a transaction — § TASK-274's *two doors, one
  answer*. The cost (an empty view until populated) was measured at **0 callers across 16 consumer repos**
  before it was chosen, and is asserted by a test so nobody "fixes" the emptiness and silently reintroduces
  `25001`.
- **The refusal is justified by routing, not by the server's message being poor.** PostgreSQL's own error is
  excellent; what it cannot know is `UseTransaction` or this framework's policy emitter, so the guard names
  **both** doors — and the opt-out has its own end-to-end test, per § SH-H037, because a guard whose escape
  hatch does not open is a wall wearing a door's label.
- **The prover was watched red before a line changed**, with the failure landing on the aggregate statement
  rather than an earlier one — which is what probe F (`create_hypertable` is transaction-safe) was measured
  for. Mutations: drop `WITH NO DATA` → 5 red; disable the refusal → 1; drop `RegclassLiteral` from the new
  emitter → 3, including the **live** policy test, since a bare PascalCase view folds and the policy cannot
  find its aggregate.
- **⚠ A fixture fault, and a wrong prediction, both recorded.** `Reset()` dropped `__BirkoMigrations` when the
  real version table is `__Migrations`, so a recorded version survived, `Migrate()` found nothing to do and
  **returned success having created nothing** — false green in one ordering, false red in another (§ TASK-259).
  Fixed, then proven by running the class green in isolation *twice*. And the plan's claim that CR-H071's two
  tests would stay green as untouched controls was **false**: they assert the semicolon adjacent to
  `GROUP BY bucket`, and `WITH NO DATA` now sits between. The assertions were re-expressed to preserve the
  dangling-comma intent, not weakened.

---

## 2026-08-24 — No continuous aggregate over a framework-created table could ever be built

TASK-255, filed by TASK-253's audit of the same file. `BuildContinuousAggregateSql` hardcoded its bucketing
column as the literal `time` — CR-H070's defect, fixed in `BuildCompressionPolicySql` four methods above and
left here by **the very commit that fixed it**: `531d816` edited the defect line while naming the finding.
No framework-created table can have such a column, since column definitions are emitted bare and every Birko
entity is PascalCase. Verified against live **TimescaleDB 2.29.2 / PostgreSQL 16.15** with
`BIRKO_REQUIRE_LIVE` set: `Birko.Data.Migrations.TimescaleDB.Tests` **61 passed** (56 → 61) and
`Birko.Data.SQL.Tests` **653 passed** (+20), 0 failed, 0 skipped, no new nullable warning. The standing rule
is in § Conventions. Six things worth carrying:

- **Latent, and said so up front.** 0 of 16 consumer repos call it; 1 (`Birko.Sandbox`) merely imports the
  `.projitems`. The fix removes a trap rather than repairing damage — TASK-246 had to be corrected after the
  fact for claiming live impact it did not have, so the number came first.
- **The containment mechanism is REFUSAL, and that is new.** A column reference in real identifier position
  must be emitted **bare**, so no quote character encloses it and escaping contains nothing. The only
  containment left is a whitelist — `DataBase.ValidateColumnIdentifier`, sharing `_unqualifiedIdentifier`
  with its index sibling and differing **only in the message**, because the index guard's wording would tell
  a migration author about `CREATE INDEX` (§ SH-H037/TASK-215). Pointing one at the other reds exactly one
  test; the other 19 stay green, which is the claim.
- **Bare is witnessed, not argued.** Rendering with `QuoteIdentifier` fails both live tests: the fixture
  creates `(Ts timestamptz …)` bare inside a quoted table, so PostgreSQL stores `ts`. TASK-129 got this
  exact question backwards by reasoning from one sink, which is why it was measured.
- **Two conventions live in one file, split by what kind of argument it is.** The sibling's
  `orderByColumn = "time"` looked like the precedent to copy — until `git show 531d816` showed the parameter
  did not exist before that commit, so the default was a **source-compatibility artefact**, not a judgement.
  The older convention for a *time-dimension column* is the opposite: `CreateHypertable` requires it, in four
  signatures. **Measure a precedent's motivation, not its shape.** The sibling's default is the same defect
  and is spawned as [[TASK-279]] rather than fixed from symmetry.
- **A default the compiler can forbid beats one a test forbids.** Placing the required parameter before the
  existing optional one makes a default `CS1737` — not expressible. So the reflection pin is **defensive,
  not witnessed**, and is labelled that way. The cost is the other half, measured on this change: 6 of 8
  call sites failed loudly (`CS7036`) and **2 rebound silently**, because every parameter is `string`.
  Affordable at 0 non-test callers; not a manoeuvre to copy where consumers exist.
- **Five mutations, disjoint.** Restore the literal → 3 red (both live + the rendering pin) with the CR-H071
  pair and the literal-`time` test **green**, which is the discrimination control the task demanded. Drop the
  guard → 3. Quote instead of bare → 3. Give the parameter a default → **does not compile**. Delegate the new
  guard to the index one → 1, the message test alone.

---

## 2026-08-23 — Three migration index builders created nothing, and six dropped their flags

TASK-274, the last of the index family. Filed as "the second lane drops `Sparse`", and the measurement found
much more: `Sparse()` and `WithProperty()` were `=> this` in **all six** schema builders, and the
ElasticSearch, RavenDB and CosmosDB builders had no `Build()` override at all — inheriting
`IIndexBuilder.Build()`'s no-op default while accumulating fields, a `Unique()` flag and a live client. A
migration declared an index there and nothing was ever created. Verified against live MongoDB 7 (as a
single-node replica set), SQL Server 2022, PostgreSQL 16.15, MySQL 8.4.11 and on-disk SQLite with
`BIRKO_REQUIRE_LIVE` set: **1,704 tests, 0 failed, 0 skipped** across eighteen suites, 24 new. The standing
rule is in § Conventions. Six things worth carrying:

- **The filed defect was the smallest part of it.** "Sparse is a no-op" was true; "three of six builders
  create nothing at all" was the finding, and it only appeared because the task's first step was to read
  every implementation rather than the one the title named.
- **A default no-op on an interface method is a silent-drop generator.** `Build() { }` exists so
  eagerly-creating providers need not implement it — and three providers that create nothing inherited it
  and looked implemented.
- **Two doors, one answer.** Mongo's index manager honoured `Sparse` while its migration builder discarded
  it. Third instance after TASK-214 and TASK-244, and the tell is always that both doors look right alone.
- **Where backends genuinely disagree, refuse rather than pick.** Mongo's sparse compound index includes a
  document when ANY key is present; a SQL partial index requires ALL of them. Single-column is honoured
  (the readings coincide), compound is refused, and the message names the explicit alternative.
- **Gaining a capability means re-checking the guards it implies.** SQL expresses `Sparse` through
  TASK-273's predicates, so this lane now carries predicates — and `SqlIndexManager.CreateAsync` bypasses
  the funnel that validates them. `RequireExpressiblePredicates` moved to the base and became public: one
  producer, two callers. TASK-273 had recorded that bypass as an out-of-scope note the day before, which is
  why it was not re-discovered the hard way.
- **⚠ A live suite needs the right server SHAPE.** Starting a standalone `mongod` made five untouched
  transaction tests fail, because MongoDB transactions need a replica set — as that suite's own first test
  states. `--replSet` + `rs.initiate()` fixed the fixture and all 97 passed. "Is it up?" is not "is it the
  server these tests describe?".

---

## 2026-08-23 — MySQL could not create a table with an unlengthed unique or primary string

TASK-265, filed by TASK-257 in August and closed once the live measurement it was waiting for existed.
`MySQLConnector.ConvertType` read the narrow `IsIndexed`, which `LoadIndexes` sets only for
`[IndexedField]`/`[CompositeIndex]` — so an inline `UNIQUE` or `PRIMARY KEY` over an unlengthed string emitted
`LONGTEXT`, and MySQL cannot use a BLOB/TEXT column in a key without a key length. Verified on live MySQL
8.4.11 plus the other three providers with `BIRKO_REQUIRE_LIVE` set: **1,433 tests, 0 failed, 0 skipped**
across eighteen suites, 3 new. The standing rule is in § Conventions. Five things worth carrying:

- **The task was re-scoped before it was worked, and it had shrunk by a day.** TASK-275 (closed hours
  earlier) moved every *nullable* `[UniqueField]` column onto a synthesised index, which bounded it through
  the existing branch. Measuring the four shapes separately showed the two that were still broken: a
  `[RequiredField]` unique column and a `[PrimaryField]` string. Both `ERROR 1170`.
- **The one-word fix was predicted in the filing and still not made until measured.** TASK-257 wrote down
  that `field.IsIndexed → field.IsInIndexKey` was "very likely" the answer and refused to do it, because
  this epic's recurring defect is a change believed correct on a provider nobody ran. The prediction was
  right; making it wait cost nothing and would have caught it had it been wrong.
- **The test that recorded the gap was inverted, not deleted.** It asserted `LONGTEXT` and said in its own
  failure message not to "fix" it by flipping the connector. A gap recorded as prose evaporates; a gap
  recorded as a passing test with instructions closes itself when somebody finally measures.
- **The over-long write is refused, not truncated — measured, and pinned.** `ERROR 1406`, 0 rows, because
  `sql_mode` carries `STRICT_TRANS_TABLES`. Without it MySQL truncates with a warning, which would make the
  UNIQUE constraint quietly weaker than declared. Same load-bearing session setting as TASK-257's
  `ANSI_WARNINGS` on SQL Server.
- **Mutation: reverting to the narrow flag fails 5 of 97** — the two inverted theory cases and all three new
  live tests — while the other three providers stay green, since they never read this branch.

---

## 2026-08-23 — A unique column that was allowed to be empty rejected the second empty row

TASK-275, the last member of the index/NULL family that TASK-273 opened. `[UniqueField]` produces no index
definition at all — `FieldDefinition` emits `UNIQUE` inline — so TASK-273's predicate could not reach it, and
on SQL Server an inline `UNIQUE` over a nullable column admits one NULL row and rejects every later row that
leaves the column unset (`Msg 2627`). Nullable unique columns now carry a synthesised
`CREATE UNIQUE INDEX … WHERE col IS NOT NULL` instead. Verified against live SQL Server 2022, PostgreSQL
16.15, MySQL 8.4.11 and on-disk SQLite with `BIRKO_REQUIRE_LIVE` set: **1,430 tests, 0 failed, 0 skipped**
across eighteen suites, 11 new. The standing rule is in § Conventions. Six things worth carrying:

- **The blast radius decided the shape, and it was measured first.** Exactly **2** production
  `[UniqueField]` declarations sit on a nullable column across the framework, its tests and all consumer
  repos (BardStudio `MusicTrack.FilePath`, Presenter `PresentationEntity.Slug`) — and note they are
  *non-nullable in C#*, which the framework does not read, so they are nullable in the database. Every
  `[PrimaryField]` hit is the framework's own `Guid?` key, where `PRIMARY KEY` implies NOT NULL and the
  question cannot arise. Small enough to change the shape; the alternative was documenting a limit that
  consumers plainly do not read.
- **Scoped to nullable columns only**, so `[RequiredField]` and `[PrimaryField]` keep byte-identical DDL. One
  producer (`AbstractField.UsesInlineUniqueConstraint`), consulted by all four `FieldDefinition`s.
- **DDL changes on four providers; behaviour changes on one.** That is the claim a per-provider suite has to
  make, and each one does: SQLite and PostgreSQL and MySQL assert the rule is *unchanged*, MSSql asserts it
  is *fixed*, with the error code moving from 2627 (constraint) to 2601 (index) as the task predicted.
- **It reuses TASK-273 rather than re-implementing it** — the synthesised index goes through the same
  `WhereNotNull` accumulator, so MySQL's drop-the-term policy applies for free. Mutation: removing the
  predicate leaves **MySQL green** while MSSql and SQLite go red, which is the provider-correct signature.
- **⚠ It incidentally fixes part of TASK-265, and that is recorded rather than claimed.** An unlengthed
  `[UniqueField]` string is `LONGTEXT` on MySQL and `LONGTEXT UNIQUE` is ERROR 1170, so such a table could
  not be created at all; moving the constraint to an index makes the column an index key, which bounds it to
  `VARCHAR(255)`. TASK-265 still owns the `[PrimaryField]` and non-nullable cases, which keep the inline
  form.
- **Two of TASK-257's pins changed meaning and were updated, not deleted.** Its point — a `UNIQUE` column is
  an index key invisible to `IsIndexed` — now holds only for the inline shapes; both tests moved to
  `[RequiredField]` columns and a new one asserts that a nullable unique column *is* visible, because it now
  has a real index.

---

## 2026-08-23 — Every limited read on SQL Server emitted invalid T-SQL

TASK-278, spawned an hour earlier by TASK-277 and closed the same day. `LimitOffsetDefinition` emitted
`FETCH NEXT n ROWS ONLY` with the `OFFSET` present only when the caller supplied one, and T-SQL accepts
neither that nor `OFFSET`/`FETCH` without an `ORDER BY`. So `ReadFirstAsync` — the single-row read this
framework's own guide recommends — could not work on that provider at all, and no unsorted page could be
fetched. Verified against live SQL Server 2022, PostgreSQL 16.15, MySQL 8.4.11 and on-disk SQLite with
`BIRKO_REQUIRE_LIVE` set: **1,389 tests, 0 failed, 0 skipped** across twelve suites, 16 new. The standing
rule is in § Conventions. Five things worth carrying:

- **It was found by strengthening a vacuous assertion, not by looking for it.** TASK-244's tests said
  `read.Should().NotBeNull()` after a write, which passes on an empty enumerable because a bulk store's
  `Read(filter)` returns the collection. Asserting the row instead failed instantly on MSSql. A test that
  cannot fail is worse than no test, because it occupies the space where a real one would go.
- **There was no paging coverage anywhere in the tree.** Not thin — none, on any provider. That is the whole
  explanation for how a documented API stayed unusable on a whole provider. This task adds it on SQLite as
  well as MSSql, so the shared base path is pinned by the provider everything else inherits.
- **The precondition is supplied where it is known.** `RequiresOrderByForPaging` lets
  `CreateSelectCommand` — which knows whether the caller passed a sort — synthesise
  `ORDER BY (SELECT NULL)`. Threading that fact into the emitter's `public virtual` signature was rejected
  because adding a parameter silently orphans existing overrides.
- **`TOP (n)` was the tempting alternative and would have been two code paths**: it lives in the SELECT list,
  not the tail, and an offset still forces the OFFSET/FETCH form and therefore the sort.
- **Mutations, disjoint by provider:** omitting the offset again → 3 red on MSSql, others green; removing the
  synthesised sort → the same 3; making the capability unconditionally true → MSSql **green** while SQLite
  and the base pins go red, which is the only way that over-broad fix shows up.

---

## 2026-08-23 — A write to a missing table reported success on every provider

TASK-277, spawned by TASK-244 an hour earlier and closed the same day. It is the half that turned that
task's residue into consumer Symbio's report: the residue lost one operation, this made the operation answer
**200**. All four `OnException` handlers answered a missing table with `DoInit()` and a *return*, so the
statement was discarded and reported as successful. Verified against live PostgreSQL 16.15, SQL Server 2022,
MySQL 8.4.11 and on-disk SQLite with `BIRKO_REQUIRE_LIVE` set: **1,384 tests, 0 failed, 0 skipped** across
twelve suites, 5 new. The standing rule is in § Conventions. Five things worth carrying:

- **My own task file understated the scope, and reading the siblings corrected it.** It said SQLite's
  handler was the one TASK-211 had not reached. True of the *narrowing* — but the **swallow itself was on all
  four providers**, so this was framework-wide silent data loss, not a SQLite quirk.
- **The recovery branch could never have worked.** `DoInit()` raises `OnInit`, which nothing in the framework
  subscribes to, and the failed statement is never retried. A branch that neither repairs nor retries is
  just a swallow with a reassuring name.
- **The read path never reaches that handler**, which is what made the fix surgical: `RunReaderCommandOn`
  catches `IsMissingTableException` itself. So TASK-211's "a read of a missing table answers empty" is
  untouched, and both sides of the asymmetry now have a test.
- **Blast radius measured before shipping: exactly one test**, the defect-pin from TASK-244, which was
  inverted rather than replaced. A removal that breaks nothing is a swallow nothing relied on — the opposite
  of TASK-211, whose narrowing broke two suites.
- **⚠ A vacuous assertion was hiding a second defect, and strengthening it found it.**
  `read.Should().NotBeNull()` after a write passes on an empty enumerable, because a bulk store's
  `Read(filter)` returns the collection (§ Conventions). Asserting the row instead failed immediately on
  MSSql: `Invalid usage of the option NEXT in the FETCH statement`. Measured — a limit with no offset is
  Msg 153 and offset+limit without `ORDER BY` is Msg 102, while `TOP (n)` and an explicit sort both work —
  so `ReadFirstAsync` cannot work on SQL Server at all. Filed as [[TASK-278]] (P1) with the measurement
  table and the fix shape.

---

## 2026-08-23 — A rolled-back schema-ensure left a store believing it was initialised

TASK-244, raised P3 → P1 the day before by consumer Symbio (its TASK-527) after a live instance left a
database unbuildable. The task had been open since TASK-243 as a design question — *should schema-ensure
participate in the caller's transaction?* — and it is now answered, in the direction the measurements forced:
**it participates, and a participating schema-ensure is not remembered.** Verified against live PostgreSQL
16.15, SQL Server 2022, MySQL 8.4.11 and on-disk SQLite with `BIRKO_REQUIRE_LIVE` set throughout: **1,292
tests, 0 failed, 0 skipped** across nine suites — SQL 624, SQLite 236 (+3), PostgreSQL 88 (+3), MySQL 90
(+3), MSSql 96 (+3), Migrations.SQL 49, InMemory 69, JSON 23, XML 18 — 12 new. The standing rule is in
§ Conventions. Seven things worth carrying:

- **The consumer's symptom was not reproducible, so the mechanism was reproduced instead.** Four
  from-scratch bring-ups had succeeded, so nothing was gained by chasing the trigger. Tracing the ordering
  in source gave a chain that rebuilds the symptom deterministically in three assertions, and the first
  test written was a *reproduction*, not a fix.
- **It takes two framework behaviours, and each alone is survivable.** The residue — `_initialized = true`
  after a schema-ensure the boundary then rolled back — loses one operation. The swallow —
  `SqLiteConnector.OnException` answering "no such table" with `DoInit()` and no rethrow, where `DoInit`
  raises an event nothing subscribes to — is what makes that operation report **200**. Fixed the first,
  filed the second as [[TASK-277]] with a test that pins the defect so it cannot be believed fixed.
- **The obvious reading of the evidence was the wrong half, and measuring said so.** "The DDL ran on a
  connection other than the boundary's" is true — of the `SetTransactionContext` door, which was never
  publishing the boundary before schema-ensure ran. But on SQLite that path throws `SQLite Error 5` after
  the command timeout: a 500, not a silent 200. Real defect, fixed in the same change, *not* the consumer's
  mechanism.
- **Both doors now agree, which is what the acceptance asked for.** `InitCore`/`InitCoreAsync` enter the
  transaction scope, so the per-store door lands the DDL exactly where the ambient door does.
- **MySQL keeps the opposite answer and now has a test saying so.** `DdlSurvivesRollback` is true there
  because `DoDdlCommand` suppresses the ambient (TASK-243), so the store legitimately remembers its
  initialization — and the mutation that makes the capability ignore the provider switch fails **only** the
  MySQL suite. Without that pin the flag would have been indistinguishable from "never remember".
- **Three mutations, disjoint and provider-correct.** Remembering unconditionally: 1 red each on SQLite,
  PostgreSQL and SQL Server, MySQL green. Dropping the scope from `InitCore`: the same three, with SQLite
  taking 3s — the lock timeout, i.e. the deadlock hazard the task warned about, arriving as a test failure
  instead of an outage. Capability ignoring the switch: MySQL alone.
- **⚠ A flake was found and is not being reported as clean.** `Birko.Data.Migrations.SQL.Tests` failed
  `SchemaBuilderBoundaryLeakTests.Without_a_runner_transaction_nothing_is_published_either` once in 16 runs
  with `ObjectDisposedException: 'SQLitePCL.sqlite3'`. Measured against the pre-fix code (0 in 10) and after
  (0 in a further 10), so not attributable to this change; the test takes a **process-wide cached connector**
  via `DataBase.GetConnector`, which is [[TASK-270]]'s subject and [[TASK-276]]'s hypothesis. Recorded on
  TASK-276 with the test name and the exception, which is more than that task had.

---

## 2026-08-22 — A unique index over a nullable column was undeclarable, and broke ordinary inserts on MSSql

TASK-273, raised by consumer Symbio while ruling its v1 frozen schema. `CompositeIndex` carried `Name`,
`Properties` and `IsUnique` and nothing else, so "unique **where** the column is not null" could not be said —
and the obvious full index is not merely weaker there, it is wrong: SQL Server treats NULLs as equal, so
`UNIQUE (TenantGuid, ExternalId)` admits one NULL row per tenant and rejects the second ordinary account.
`[CompositeIndex]` and `[IndexedField]` now take `WhereNotNull` / `WhereNull`. Verified against live
**SQL Server 2022 (16.0.4265.3)**, **PostgreSQL 16.15**, **MySQL 8.4.11**, **TimescaleDB 2/PG16** and on-disk
**SQLite 3.53.3** with `BIRKO_REQUIRE_LIVE` set throughout: **1,164 tests, 0 skipped** across six suites —
`Birko.Data.SQL` 619 (+22), MSSql 93 (+6), MySQL 85 (+7), PostgreSQL 85 (+3), SQLite 233 (+4),
Migrations.SQL 49 (unchanged) — 42 new, no new nullable warning. **Not a clean sweep: one unidentified
single-test failure in the offline suite, seen twice in ~19 runs and never reproduced** — see the last bullet.
The standing rule is in § Conventions. Nine things worth carrying:

- **Step 0 measured before a line was written, and it corrected the plan twice.** The code is **`Msg 2601`**,
  not the `2627` its TASK-257 neighbours cite; and the `Msg 1934` risk — SQL Server requires a specific
  SET-option state for *any* DML against a table carrying a filtered index, which this framework never sets —
  is **absent** on `Microsoft.Data.SqlClient` defaults (`ARITHABORT` reads 0 and it works anyway, because
  `ANSI_WARNINGS ON` implies it). That was the one finding that could have made the approach unusable here.
- **The task named one polarity; the framework's own code demanded two.** `ISoftDeletable` is
  `DateTime? DeletedAt` with null meaning active, and Symbio's `BaseEntity` carries it on every entity — so
  "unique among live rows" (`WHERE DeletedAt IS NULL`, over a **non-key** column) was the next caller before
  this task existed. Reading the consumer's own decorators is what turned a bool into two column lists.
- **Dropping an unexpressible term is safe only sometimes, and the first version of this rule got it wrong.**
  It shipped as "drop `IS NOT NULL`, refuse `IS NULL`" — the natural generalisation of NULL-distinctness, and
  invalid as soon as the predicate column is not one of the index's key columns:
  `UNIQUE (TenantGuid, Number) WHERE ApprovedAt IS NOT NULL` dropped to `UNIQUE (TenantGuid, Number)` rejects
  two unapproved drafts sharing a number, which the declaration permits. The close-gate review caught it —
  after two of my own tests had encoded it — and the rule is now a three-way classification: non-unique →
  drop, unique with the term over a key column → drop, otherwise refuse. It also found the mirror: a
  non-unique partial index was being refused on MySQL although dropping its term is harmless, so a declared
  optimisation was simply absent there.
- **MySQL could have honoured it and deliberately does not.** A functional key part —
  `UNIQUE (TenantGuid, (CASE WHEN DeletedAt IS NULL THEN Number END))` — was measured enforcing exactly the
  right rule on 8.4.11. Declined for four stated reasons and recorded on the property, so the next author
  meets a decision rather than a gap.
- **The plan review caught a wrong claim no later test would have caught.** It said "reject a predicate column
  whose field `IsNotNull`" — but that flag is set from the CLR type only for value types, so a `string`
  primary key reads `false` and a `WhereNull` on it would have indexed zero rows silently. Now
  `IsNotNull || IsPrimary`, and the mutation narrowing it back fails **exactly one** test.
- **Six mutations, each isolating one claim, all disjoint** — MSSql tail 3 of 6; base tail 2 of 3 (PG) and
  2 of 4 (SQLite); MySQL capability forced true 5 of 6; the two `LoadIndexes` resolution points 3 and 7 of 22;
  the async funnel guard exactly 1, failing on the exception **type**, which is why the refusal happens before
  `DoDdlCommand`.
- **Three fixture faults, each indistinguishable from the feature failing** — MySQL `1364` (an INSERT omitting
  `AbstractLogModel`'s NOT NULL timestamps), a PostgreSQL catalogue query lower-casing a table name
  `CreateTable` quotes, and a full-run 46-of-84 MySQL failure that was purely a missing `BIRKO_MYSQL_PASSWORD`
  in my environment. Read, not dismissed; that suite's password default now matches its siblings.
- **The close gate found two things the implementation had not asked about, and produced two spawns.** The
  async funnel guard had no coverage at all (TASK-245: an async store's schema-ensure runs the *sync*
  `CreateTable`, so nothing reaches `CreateIndexesAsync`) — now tested. And `SqlIndexManager.CreateAsync`
  calls `CreateIndexSql` **directly**, bypassing the guard: harmless today because that lane carries no
  predicates, which is exactly why it is recorded on [[TASK-274]]. Spawned [[TASK-274]] (the second index lane
  drops `Sparse` — `IIndexBuilder.Sparse()` is `=> this` in all six schema builders) and [[TASK-275]]
  (`[UniqueField]` on a nullable column is an inline constraint with the identical defect and no predicate can
  attach to it — `Msg 2627` / `Msg 156`, measured). Also confirmed live: this repo's project-local
  `verify-conventions` still does not shadow the generic one at the gate ([[TASK-267]]).
- **⚠ And it did not end clean, which is recorded rather than rounded off.** `Birko.Data.SQL.Tests` failed
  **1 of 619 twice in ~19 full-suite runs** and the identity was never captured: 8 further runs with a trx
  logger were clean, the new class alone is clean 6 of 6, and the suite *without* it is clean 5 of 5 — so the
  evidence points at a cross-class interaction through `DataBase`'s static table cache under xUnit's parallel
  collections (this task adds four deliberately-invalid entity types, whose `LoadTable` throws), and no
  further. Precedent for writing it down is TASK-259's own unreproducible SQLite failure; the difference is
  that this one is plausibly caused by the change, so it is [[TASK-276]] rather than a footnote.

---

## 2026-08-21 — A chunk-interval reader had been broken for the whole TimescaleDB 2.x line

TASK-261, found while writing TASK-253's live suite — the first draft of a chunk-interval assertion failed for
the same reason the product code did. `GetChunkInterval` read `chunk_time_interval` from
`timescaledb_information.hypertables`; 2.0 moved that value to `timescaledb_information.dimensions` and renamed
it `time_interval`, so the method raised `42703` on every supported server, unswallowed. Latent — the only
references in the tree were its own declaration and that test, and no consumer calls it. Verified on live
**TimescaleDB 2.29.2 / PostgreSQL 16.15** plus the four SQL providers: **1,229 tests green, 0 failed** across
nine suites, 4 net new. The standing rule is in § Conventions. Five things worth carrying:

- **The task began with a test asserting the defect, so the work was to invert it, not to write it.** The
  `42703` assertion is deleted rather than kept beside the new one — two tests asserting opposite things about
  one method is a contradiction for the next reader, not extra coverage.
- **One of the three reverts fails nothing, and that is reported rather than hidden.** Restoring the old column
  fails 4 of 56; dropping the `COALESCE` fails exactly the integer-partitioned case; dropping
  `AND dimension_number = 1` fails **0**, because the view carries its own `ORDER BY` and the right row comes
  back first. So that clause is **defensive, not witnessed** — kept because correctness without it rests on an
  ordering the catalogue does not promise, and the hazard is pinned by asserting the catalogue's shape
  (2 dimension rows, 1 carrying an interval) instead of pretending the reader can see it. My own doc comment
  initially claimed the failure did occur; the revert is what caught that.
- **The column that names the shape does not discriminate it.** An integer-partitioned hypertable reports
  `dimension_type = 'Time'` on 2.29.2, with `time_interval` NULL and the width in `integer_interval` — so
  branching on the type would have been wrong, and the discriminator is which interval column is populated.
  The reader coalesces, because returning null would claim no interval is configured when one is.
- **Another product's catalogue is a dependency with an expiry, and nothing typed says so.** The old spelling
  was presumably correct on 1.x and nothing recorded that it could lapse. The remark now names the version the
  query targets, so the next break is readable rather than silent.
- **The out-of-scope survey was actually run, and it is clean.** The framework holds exactly two
  `timescaledb_information` queries — this one and `IsHypertable`, whose column still exists and has live
  coverage. The remaining `chunk_time_interval` occurrences are `create_hypertable`'s named argument, which is
  current. No internal `_timescaledb_catalog` use anywhere. Nothing spawned.

---

## 2026-08-21 — A migration could not name a table in another schema, because one helper served two kinds of name

TASK-262, both halves filed by TASK-253's own close-gate review as regressions that task introduced. Routing
the TimescaleDB migration emitters through `QuoteIdentifier` — correct for a name from `Table.Name` — turned an
author's `reporting.evts` into `'"reporting.evts"'`, one identifier containing a period. Verified against live
**TimescaleDB 2.29.2 / PostgreSQL 16.15**, the exact version the task's original measurements used, plus SQL
Server 2022, PostgreSQL 16, MySQL 8.4 and on-disk SQLite: **1,225 tests green, 0 failed** across nine suites,
16 new. The standing rule is in § Conventions. Six things worth carrying:

- **Measure the fix's shape, not just the defect.** Reverting to a bare name would have restored the qualified
  case; per-part quoting is *strictly better*, and only measuring showed it — `'"reporting"."Evts4"'` and
  `'"Rep Ort"."Ev ts"'` each created a hypertable, and neither is reachable bare. The fix ends up more capable
  than the code TASK-253 replaced.
- **The trade is real, lopsided, and measured.** Splitting on unquoted dots gives up a table literally named
  `a.b` — kept reachable as `"a.b"`, since caller-quoting suppresses the split. Cost: **0 of 317**
  `[Table("…")]` declarations anywhere contain a dot.
- **A quoted-text scanner needs the provider's delimiters, and MSSql's are asymmetric.** `[`/`]` differ, so a
  same-character scanner mis-detects the quoted part. Exposed once as `IdentifierQuoteOpen`/`Close` beside
  `QuoteIdentifier`, covered offline for all three shapes despite only PostgreSQL having callers — and a test
  fake that overrode the quoting without the delimiters was corrected in the same change, because an
  unfaithful fake is how an override goes untested.
- **The second half was documented rather than fixed, and the reason is structural.** The column-name fold
  cannot become conditional on the caller's spelling, because the same producer serves the *store*, where an
  unquoted name means the quoted identifier the framework created (TASK-472). Making unquoted mean "fold me"
  would re-break that defect — the one whose failure is swallowed. With 0 emitter call sites, an opt-out on
  seven methods is speculative API; the limit and the shape of the eventual fix are written on the class.
- **Answering "should this support schemas?" surfaced that the framework has no schema concept at all** —
  nothing on `Attributes.Table`, `Tables.Table` or any `Settings`. Kept out of this task deliberately: it is a
  feature touching ~10 emitters, not a P2 regression fix. Filed as [[TASK-272]] with the design settled —
  identity on the table, rendering and capability on the connector, because a connector holds one schema at
  most while `Tables.Table` holds no connector.
- **Reverts:** whole-name quoting fails **4 of 52** — all four new live tests — while the 48 pre-existing tests
  stay green, which is what proves the fix additive and the new tests the thing that witnesses it. Also
  measured for the spawn: on MySQL 8.4 `CREATE SCHEMA reporting` created a *sibling database*, so
  `SupportsSchemas` will be genuinely two-sided rather than an unconditional flag.

---

## 2026-08-21 — A migration left its disposed connection on the shared connector, and the next store died of it

TASK-259, found while grilling TASK-253's plan. `SqlSchemaBuilder` called
`_connector.SetExternalTransaction(_connection, _transaction)` at three sites and **never called it again with
nulls** — and it was the framework's last user of that mechanism, which both stores had abandoned in TASK-240
with comments explaining why. Connectors are cached process-wide per (type, settings id), so a migration's
connection and transaction stayed on the shared object; the runner's `using` then disposed both. Verified
against live **SQL Server 2022**, **PostgreSQL 16**, **MySQL 8.4**, **TimescaleDB 2/PG16** and on-disk SQLite
with `BIRKO_REQUIRE_LIVE` set throughout: **1,165 tests green, 0 failed** across eight suites, 2 new. The
standing rule is in § Conventions. Seven things worth carrying:

- **"Measure before fixing" inverted the task's own hypothesis — twice.** Its title said the defect *may be
  entirely latent*. Measured: **firing on the default configuration**, and worse than described. Not just "a
  subsequent command takes the wrong branch" — the first thing a store does is its lazy schema-ensure, so the
  `CREATE TABLE IF NOT EXISTS` ran on the dead connection and threw, which leaves the store permanently
  uninitialised. One migration kills every store sharing that (type, settings id) for the process lifetime.
- **Latent in production for a reason unrelated to the defect.** The legacy branch needed `ExternalConnection`
  **and** `ExternalTransaction` non-null, and both shipped consumers set `UseTransaction = false` deliberately
  (Symbio: its DDL goes through the connector's own connection, so an outer runner transaction deadlocks
  single-writer SQLite). So the guard never fired — but the **connection was leaked on every configuration**;
  only the consequence was gated on the transaction. The dangerous value was the default.
- **The last caller moving off a mechanism is when the mechanism goes.** With `SqlSchemaBuilder` on
  `AmbientSqlTransaction`, `SetExternalTransaction` had **0** production callers (measured across 16 consumer
  repos), so it, its two properties and its four read branches were deleted — TASK-247's rule applied to a
  boundary mechanism instead of a raw-SQL fallback. Leaving a public process-wide setter in place would have
  preserved the trap just closed.
- **My own duplication defeated my own proof.** The first draft wrote the helper three times; reverting one
  copy left the regression test **green**, because the migration runs through the nested collection builder.
  Fourth instance of *"a funnel with four overrides is not a funnel"* — and the first where the duplication
  broke the *revert* rather than the fix. One `internal static` producer; the revert then failed 2 of 49.
- **A fixture mismatch is indistinguishable from the bug.** The regression test failed *after* the fix because
  the migration declared `Guid`+`Name` while the probe derived from `AbstractLogModel` and so also had
  `CreatedAt`/`UpdatedAt` — which `CREATE TABLE IF NOT EXISTS` will not add. Read the failure, not the bit.
- **I fell into the skip-as-failure trap I had documented one task earlier.** Running with
  `BIRKO_REQUIRE_LIVE=1` reported 14 failures in `Birko.Data.Migrations.TimescaleDB.Tests` — no TimescaleDB was
  running. 48/48 without the flag. Started the container rather than narrowing the flag, which is what makes
  the 1,165 figure mean something. Also recorded: one **unreproducible** SQLite failure (228/229) seen once and
  green on four subsequent runs; noted rather than dismissed.
- **Two decisions elsewhere rested on this defect and are now reopened.** TASK-253 rejected routing the
  TimescaleDB migration emitters through the connector *because* doing so required `SetExternalTransaction`;
  that constraint is gone, so the choice is open again (recorded at `TimescaleDBMigration`, not acted on —
  it is a live-path behaviour change wanting its own measurement). And § Conventions' *"the legacy pair is
  deliberately **not** suppressed"* was a blessing of the status quo, where the status quo was this bug; it now
  reads one-mechanism-one-rule. Spawned **[[TASK-270]]**: three separate features have now put per-caller state
  on the process-wide cached connector, so the pattern — not the instances — needs an answer, and the cheapest
  valuable piece is a test that fails when someone adds the fourth.

---

## 2026-08-21 — On MSSql no predicate on an unlengthed `string` worked, and the obvious fix would not have fixed the index

TASK-257, filed by consumer Symbio (TASK-472) after `DeleteWhereAsync(x => x.Label == "a")` failed on MSSql
16.00.4265 with *"The data types text and nvarchar are incompatible in the equal to operator"*. The cause was
column typing, not the boundary being verified: `ConvertType` mapped every string that is not a `CharField` to
the deprecated `TEXT`. Verified against live **SQL Server 2022 (16.0.4265.3)** — the reported build — plus live
**PostgreSQL 16**, live **MySQL 8.4** and on-disk SQLite — the three this change must not disturb — with
`BIRKO_REQUIRE_LIVE` set throughout so no gated suite silently skipped: **1,117 tests green, 0 failed** across
seven suites — MSSql 87 (was 61), `Birko.Data.SQL` 575 (was 565), SQLite 229, MySQL 78 (was 74),
PostgreSQL 82, MSSql.View 19, Migrations.SQL 47 — **40 new**. No new nullable warning in any touched project (the 64
standing ones in `Birko.Data.SQL.Tests` are in its own test files and are unchanged by this work — measured
by stashing the change, not assumed). The standing rule is in § Conventions. Eight things worth carrying:

- **The blast radius was the whole provider, not an exotic shape.** A plain `public string Name { get; set; }`
  with no length attribute is what consumers write, and it is on essentially every consumer entity —
  so every `Find`/`FindAll`/`Count`/`DeleteWhere` predicate and every `SortBy` over a string column threw on
  MSSql. Never noticed because consumers test on SQLite and the MSSql live suites added by TASK-242/243 assert
  on bulk writes and lazy init, never on a string predicate.
- **Step 0 measured what the plan intended to cite, and two of the four premises were wrong.** Against a `TEXT`
  column: `=`/`<>`/`IN` → **402** (the draft said 8116); `LOWER` → **8116**; `ORDER BY` *and* `GROUP BY` → **306**;
  `DISTINCT` → **421**, a fourth code the draft did not predict; `LIKE` and `IS NULL` → **legal**. Skipping that
  step would have shipped a test asserting the wrong error number and a comment stating it.
- **`NVARCHAR(MAX)` alone would have fixed the predicates and reported success on the indexes.** Measured: an
  index over `NVARCHAR(MAX)` raises the **same Msg 1919** as one over `TEXT`. Worse for `UNIQUE`/`PRIMARY KEY`,
  which `FieldDefinition` emits as **inline column constraints** — those took down the entire `CREATE TABLE`.
  And since TASK-204 schema-ensure *records* an unbuildable index rather than throwing, with nothing subscribing,
  the half-fix would have been silent.
- **`IsIndexed` could not see the constraint case, so the predicate was resolved once.**
  `AbstractField.IsInIndexKey => IsIndexed || IsUnique || IsPrimary` — `LoadIndexes` marks only
  `[IndexedField]`/`[CompositeIndex]`, so a `[UniqueField]` string is an index key the old flag called `false`.
  MSSql reads the new property; **MySQL deliberately still reads the narrow one** (it has the identical
  `LONGTEXT UNIQUE` → 1170 hole, but changing its DDL needs a live 8.4 run), and a test pins that asymmetry so
  nobody unifies it from symmetry.
- **255 matches MySQL on purpose, and SQL Server had room for more.** Its key limit is 1700 bytes nonclustered /
  900 clustered — 850 / 450 characters — so 450 was available and was rejected: the same model runs on both
  servers, and a value that indexes on one must index on the other. Overridable, and the override has its own
  test, since "the real ceiling is the key limit, not this number" is otherwise unenforced prose.
- **Reverts — four, each isolating one claim.** (a) restore `return "TEXT"` → **25 of 85**, and the LIKE test is
  **not** among them, which is what confirms those three assertions were pins rather than provers. (b) always
  `NVARCHAR(MAX)`, bounded branch unreachable → **11 of 85**, with **all 9 predicate tests still green** — the
  two halves proven independent rather than argued. (c) drop each `IsIndexed` marking site in turn → **4** and
  **2**, in disjoint sets; TASK-248's equivalent revert failed **0**, which is why this suite declares one entity
  per attribute form. (d) narrow `IsInIndexKey` back to `IsIndexed` → **4**, exactly the UNIQUE/PRIMARY cases.
- **Two fixtures were rigged and a third file's doc was stale.** `BulkTransactionBoundaryLiveTests` carried
  `map.Property(x => x.Name).HasPrecision(100)`, which *looks* like a length and is not one —
  `ModelMapRegistry` keeps fluent length as mapping metadata and never applies it to the SQL field, so that
  column had always been `TEXT`. Removed rather than corrected, since unlengthed is the honest shape. The old
  `IndexedStringColumnTypeTests` asserted `TEXT` for indexed *and* unindexed and called the consequence a known
  out-of-scope divergence; its premise is gone, so it was rewritten. Also corrected: `AbstractField.IsIndexed`
  and `MySQLConnector` both claimed "the other three providers index a TEXT column happily" — **MSSql cannot**,
  and it was the only one of the three that couldn't.

- **The close gate found something the implementation had not asked about, and it was a security property.**
  Bounding a UNIQUE column is only acceptable because the over-long write is *refused*, and that rests entirely
  on `ANSI_WARNINGS`. Measured: **ON** (SqlClient's default; the framework never sets it) → Msg 2628, nothing
  stored. **OFF** → the value is silently truncated to 255 and a second, genuinely different value sharing that
  prefix comes back as **Msg 2627, duplicate key** — the constraint quietly weaker than declared, which is the
  exact failure TASK-248 rejected prefix indexes to avoid, arriving through a session setting instead. No defect
  (and `[MaxLengthField(n)]` has always had the identical property on three providers), but it is the reason the
  bounded branch is safe, so it is recorded rather than relied on by luck. The gate also caught a convention
  miss of its own: `IsInIndexKey` is declared in `Birko.Data.SQL` and was tested only from the two provider
  suites, so § Testing's *"tests in `Birko.{Project}.Tests`"* wanted a suite in its own project — now
  `IsInIndexKeyTests` (10).

---

## 2026-08-19 — `[UtcField]` opened the door TASK-256's rule had named

TASK-263, spawned by TASK-256's planning grill. That task settled what a plain `DateTime` column means on
PostgreSQL — a wall clock — and named an opt-in for the case it deliberately does not serve, a value whose
**instant** must be unambiguous. The opt-in did not exist: `ConvertType` had always mapped
`DbType.DateTimeOffset` to `TIMESTAMPTZ` (PostgreSQL) and `DATETIMEOFFSET` (MSSql), but `CreateAbstractField`
had no arm and no attribute can override a `DbType`, so the rule pointed at a mapped, walled-off door.
`[UtcField]` on a `DateTime` property is that door. Verified against live **PostgreSQL 16**, **SQL Server
2022**, **MySQL 8.4** and on-disk SQLite: **1,011 tests green across five suites** (565 · 82 · 61 · 74 · 229),
31 new. The standing rules are in § Conventions. Six things worth carrying:

- **The promise is the weakest provider's, not the best column type's.** MySQL's `DATETIME` and SQLite's
  numeric affinity cannot carry an offset, and a field cannot behave differently per provider — `Tables.Table`
  holds no connector and `AbstractField.Read` goes through the provider-blind `DataBase.Read`. So the contract
  is *the instant is exact and reads back as UTC*, and a caller's original offset is normalised away
  **everywhere, including on the two providers that could have kept it**. Uniformity beat per-provider fidelity
  for the second time in two tasks, for TASK-256's reason: the product tests on SQLite and deploys on
  PostgreSQL.
- **An attribute, not a `DateTimeOffset` CLR property** — that type would advertise an offset half the providers
  cannot honour, and an API that over-promises is worse than one stating its limit. It is also cheaper: an
  existing `DateTime` model opts in per property with no type change.
- **The two features compose because of a bound value's CLR TYPE, and that is now load-bearing.** TASK-256
  strips `Kind` from every bound `DateTime` on PostgreSQL, on a premise this task falsified; `AddParameter`
  cannot know the target column, so `UtcDateTimeField.Write` returns a **`DateTimeOffset`**, which the
  stripper's `is DateTime` test misses. Reverting to a bare `DateTime` stores the instant **an hour out,
  silently** — 1 of 82, and only the non-UTC database sees it.
- **Measure the read, not just the write.** `GetDateTime` is wrong or fatal on three of four providers: it
  **throws** `InvalidCastException` on MSSql's `datetimeoffset`, returns `Kind=Local` on SQLite and
  `Unspecified` on MySQL. Only `GetFieldValue<DateTimeOffset>(i).UtcDateTime` is exact everywhere — the obvious
  implementation would have passed on PostgreSQL and failed outright on MSSql.
- **The delegated survey is answered, and the answer is "change nothing".** A plain `Kind=Utc` `DateTime` is
  stored unshifted on MySQL, MSSql and SQLite, and shifted on PostgreSQL — which reproduces the pre-TASK-256
  defect and so validates the probe. TASK-256's normalisation stays PostgreSQL-only on evidence rather than
  being spread on symmetry.
- **Two gaps are now recorded as decisions rather than left looking like oversights.** `DbType.Date`,
  `DbType.Time` and a CLR `DateTimeOffset` property are unreachable from a model **by design**, written down at
  `CreateAbstractField` since that dispatch is the only producer of fields; and SQLite's declared-`INTEGER` /
  stored-ISO-text mismatch is pinned by a test rather than "fixed" into a divergence from plain
  `DbType.DateTime`, which declares `INTEGER` and stores text too.

---

## 2026-08-19 — A UTC `DateTime` could not be bulk-inserted, and was silently shifted one row at a time

TASK-256, filed by consumer Symbio (TASK-472) after a real entity hit `BulkInsertAsync`. The filed defect was
loud and real — PostgreSQL's binary `COPY` passes `NpgsqlDbType.Timestamp` explicitly and Npgsql **refuses** a
`Kind=Utc` value, so `CreateManyAsync` threw for every UTC-kinded entity. Measuring it found **a second defect
on the path the task had cleared as working**: `AddParameter` binds no `DbType`, so Npgsql infers `timestamptz`
and the server casts it into the timezone-less column **through the session's `TimeZone`** — storing `11:30`
for a `10:30` UTC value on a UTC+1 server, with no error. Verified against live **PostgreSQL 16** and
**TimescaleDB 2 / PG16** (Npgsql 10.0.3): PostgreSQL **76** tests (was 67), TimescaleDB **44** (was 42), plus
MySQL 8.4, SQL Server 2022, SQLite and `Birko.Data.SQL` (555) all green; 0 nullable warnings. The standing rule
is in § Conventions. Seven things worth carrying:

- **The task named the loud half and cleared the quiet one.** Its scope note said *"the binary COPY path
  only… `CreateAsync` works"* — true only on a UTC-configured server. Fixing the named half alone would have
  left the two write paths storing **different instants**, so a bulk-written row would not match a filter bound
  through the parameterised path. Both are now normalised by one producer,
  `PostgreSQLConnector.NormalizeTimestampValue`.
- **The framework's own base model emitted the value its own connector refused.**
  `Birko.Data.SQL/Models/AbstractLogModel.cs:17-18` initialises `CreatedAt`/`UpdatedAt` from `DateTime.UtcNow`,
  so this was every `AbstractDatabaseLogModel` descendant on every consumer — not a Symbio quirk. That also
  killed the fail-fast option: refusing the value, per § SH-H037, would have refused a write from every
  framework entity. Second inversion of that rule after TASK-248.
- **`TIMESTAMPTZ` is the honest type and still the wrong answer.** Reopened during the grill precisely because
  it is cheapest now — no PostgreSQL data exists and models are about to freeze. Rejected on measurement: it
  makes PostgreSQL the **only** tz-aware provider (SQLite numeric, MySQL `DATETIME`, MSSql `DATETIME2`), and
  since the product **tests on SQLite and will deploy on PostgreSQL**, a green test would stop proving
  production behaviour. It also breaks the `Unspecified` case (`10:30` in → `09:30Z` back) and its `ALTER`
  silently reinterprets existing rows in the session TZ. **Uniformity across providers beat per-provider
  correctness.**
- **The chosen rule was already the consumer's rule.** Symbio's `UtcDateTimeJsonConverter` treats an
  `Unspecified` value from storage **as UTC** and converts for display via `Birko.Time`'s `ITimeZoneConverter`
  from a UTC baseline. So "the caller re-attaches the `Kind`" was written and shipped before the task existed —
  reading the consumer's conversion layer is what made the decision cheap.
- **On a correctly-configured server the silent half is unobservable, so the test misconfigures one.** Both
  paths store `10:30` on a UTC server whatever the code does — reverting the parameter fix fails **nothing**
  there. `PostgreSqlSettings.GetConnectionString()` emits no `Timezone` key, so `SET TimeZone` on a test's own
  connection cannot reach the store's; the test creates a **dedicated database** with
  `ALTER DATABASE … SET TimeZone` and calls **`NpgsqlConnection.ClearAllPools()`**, without which a pooled
  connection keeps `Etc/UTC` and the test silently measures nothing. Measured both ways.
- **Reverts:** COPY writer **16 of 76** · `AddParameter` **1 of 76** — and that one is exactly the non-UTC test
  · base COPY vs the TimescaleDB suite **15 of 44**, which is how the inherited fix was proven rather than
  read. The blast radius was measured before the parameterised path was touched: `DataProviders.Default` is
  `SQLite` and **no deployment holds PostgreSQL data**, so no stored row could be orphaned — a window that
  closes when production moves to PostgreSQL, which is why both halves landed now (same shape as TASK-219).
- **The close gate caught my own rule overstating itself.** The first draft said "every write boundary strips
  `Kind`". The bulk update/delete paths bypass `AddParameter` entirely — pre-create parameters with
  `DBNull.Value`, `Prepare()`, assign `.Value` per row — so six binding sites sit structurally outside the
  funnel; measured, they are unshifted anyway, because `Prepare()` pins each parameter to the column's real
  type before a value is assigned. The fix was neither to wire them nor to wave them off but to **pin the
  mechanism**, so dropping `Prepare()` fails a test rather than silently shifting. The word that made the rule
  true — *un-prepared* — was earned by measuring, not by reasoning (§ TASK-258).
- **Two fixtures were rigged, one by omission.** TimescaleDB's built rows `Unspecified` with a comment
  explaining the refusal — a defect worked around in a fixture. PostgreSQL's `BulkRow` carried **no `DateTime`
  property at all**, which is the same avoidance with nothing to notice. De-rigging both is what makes the COPY
  revert fail 16 rather than a handful. Spawned **TASK-263**: `ConvertType` maps `DbType.DateTimeOffset` to
  `TIMESTAMPTZ` (and `DATETIMEOFFSET` on MSSql) but **nothing can reach it** — no `DateTimeOffset` arm in
  `CreateAbstractField`, no attribute can override a `DbType` — so there is no way to persist an instant with
  its offset, and the new rule's named escape hatch does not exist yet.

---

## 2026-08-18 — The migration emitters wrote the same statement without the escaping

TASK-253, spawned by TASK-472. That task fixed `create_hypertable` in `TimescaleDBConnector` after measuring
that **no hypertable had ever existed for a PascalCase entity**; this is the copy it deliberately left behind.
`Birko.Data.Migrations.TimescaleDB` had built the same call by raw interpolation with **no escaping at all** —
not even the single-quote doubling the connector had — and the audit found **nine** interpolating emitters, not
the three the finding named, needing **four** treatments, not the two it described. Verified against live
**TimescaleDB 2.29.2 / PostgreSQL 16**, **PostgreSQL 16**, **MySQL 8.4** and **SQL Server 2022**:
Migrations.TimescaleDB **46** tests (was 4), TimescaleDB **42** (was 39), SQL **555**, plus 10 further SQL
suites — all green, 0 nullable warnings. The standing rules are in § Conventions. Six things worth carrying:

- **A rule stated in one method and implemented in two places will be got wrong in the second.** The
  quoting/folding rule was written down correctly and only in `BuildCreateHypertableSql`; a different repo
  re-derived the statement and got the escaping, the quoting and the folding all wrong. It now has one producer
  each on `AbstractConnectorBase`, plus `SqlLiteral.EscapeLiteral` for the `''` doubling that was hand-written
  **21 times**.
- **`BuildCompressionPolicySql` needs the same table BOTH ways in one statement** — `ALTER TABLE "T"` takes a
  real identifier, `add_compression_policy('"T"')` takes a regclass in a literal. TASK-472's "two identifiers,
  opposite treatments" arriving inside a single method, and reasoning from either position alone leaves the
  statement broken at the other.
- **A containment classification, not a quoting one, is what separated the fixable from the unfixable.**
  Everything inside a `'…'` literal is completely contained by escaping; exactly two arguments
  (`selectClause`, `groupByClause`) are raw SQL in statement position and cannot be contained at all. That is a
  property of the parameters, so the answer is an API change ([[TASK-260]]) rather than a validator — and
  validating them was measured and rejected, since `date_trunc('day', x)` is a legitimate `GROUP BY`.
- **The plan was wrong three times and the doing corrected it.** Its commit order was unbuildable (tests before
  the production signature change); its instruction to leave the four *value* escaping sites alone inverted
  once they were read (three document that parameters are unavailable to them); and its claim that a lowercase
  fixture is "a discrimination control that must survive every revert" was too strong — measured, it survives
  the folding revert (5 of 34) and dies with the quoting revert (15 of 34).
- **A containment test that demands the payload's characters vanish is testing deletion.** The first injection
  helper asserted `NotContain(";")` / `NotContain("--")` and failed **16 of 16 against correct code** — a
  contained `--` is still a `--`, sitting inertly inside a literal. Assert the payload appears in exactly the
  escaped form its position prescribes, plus a structural invariant (after collapsing doubled quotes, the
  remaining delimiters must be even).
- **"Run the live suites, don't just build them" needs its own proof, because the pass count cannot give it.**
  These suites `return` early rather than skip, so the total is identical with and without a server. Pointed at
  a dead port: PostgreSQL fails **34 of 67**, MySQL **40 of 68**, MSSql **23 of 57** — that is the measurement
  which says those tests reached a server. Spawned **TASK-255** (the aggregate's hardcoded `time` column,
  CR-H070 unfixed in the method next door — now demonstrated live), **TASK-259** (P1: `SqlSchemaBuilder` never
  clears `SetExternalTransaction`, publishing a migration's connection onto a process-wide cached connector —
  found by evaluating a *rejected* option), **TASK-260** and **TASK-261** (`GetChunkInterval` reads a catalogue
  column TimescaleDB moved in 2.0, so `42703` on every 2.x server — found because my own first assertion used
  the same stale name).

---

## 2026-08-18 — No hypertable was ever created, and TimescaleDB never published the boundary

Consumer Symbio TASK-472 asked for the bulk-write boundary to be verified on TimescaleDB "separately, over a real
hypertable", because `TimescaleDBConnector : PostgreSQLConnector` overrides no bulk method and therefore
*inherits* TASK-242's fix — and *"it inherits, so it is covered"* was named in the task as the claim most worth
disproving. It disproved, twice, and both defects were silent. Verified against live **TimescaleDB 2 /
PostgreSQL 16**: **39 tests green in `Birko.Data.TimescaleDB.Tests`, up from 19**; 20 new. The standing rules are
in § Conventions. Five things worth carrying:

- **Establishing the premise is what found the bigger defect.** `create_hypertable` emitted its table **bare**
  inside a string literal, so the regclass folded to `tsschemarows` against the `"TsSchemaRows"` that
  `CreateTable` had created → `42P01` → which `IsMissingTableException` classifies as a missing table, so
  `OnException` ran `DoInit()` and **returned**. `CreateTable` reported success and **no hypertable existed** —
  for every PascalCase entity, which is all of them. Chunk routing, compression and retention silently absent
  while a plain PostgreSQL table served reads and writes and made the store look correct. **A suite written
  without checking the premise would have "verified the boundary over a hypertable" against a plain table.**
- **The two identifiers in one call needed opposite treatments**, which is the generalisable half: the table is
  a `regclass` and must carry its **own quotes**; the time column is a `name` compared literally against
  `pg_attribute.attname` and must be **pre-folded**, because column definitions are emitted bare (TASK-209).
  Neither travels as an identifier, so the parser's folding never runs — see § Conventions. The column half was
  hidden by the shipped default `TimeColumn = "timestamp"` matching a folded `Timestamp` property **by luck**.
- **TASK-242's own lesson had a ninth store nobody wired.** It taught that joining a boundary is only half of
  it — something must **publish** it — and put `EnterTransactionScope()` into the eight provider stores' bulk
  `*Core` overrides. TimescaleDB got none, so the inherited connector fix was **unreachable from this store**
  and `SetTransactionContext` was inert for every bulk write, which is the *only* door a sync store has.
  Fifth instance of "a funnel with four overrides is not a funnel". **And the broken door was the quiet one:**
  `SqlUnitOfWork` publishes the ambient itself, so it worked all along — a test written against the unit of
  work alone reports success either way.
- **Two traps that both read as product defects.** `timescaledb_information.hypertables` holds the name with its
  **case intact**, so a lowercased lookup returned 0 and briefly made a working fix look broken (*check whether
  a reproduction failed for the reason you think*). And `ModelMapRegistry` applies into process-wide state and
  **accumulates** — one model type mapped two ways merged both mappings into `42P16 multiple primary keys`.
- **A test that pinned the defect did so through its fixture's choice of name.**
  `BuildCreateHypertableSql_ComposesQuotedArgsAndInterval` asserted `create_hypertable('metrics', …)`, and for an
  already-lowercase name the missing quotes make no difference at all. Same family as TASK-246's fallback branch:
  **a fixture that cannot distinguish the fix from the defect is not coverage.** Reverts: bare table **5 of 5**,
  dropped fold **4 of 5** (survivor = the lowercase case, the correct discrimination), removed publications
  **4 of 13** (exactly the per-store-door tests). Spawned **TASK-253** (the migrations project duplicates the
  broken statement in three emitters with *no* escaping, and `CreateHypertableAsync` bypasses the DDL funnel) and
  **TASK-254** (the fix turns a silent no-op into a throw out of lazy schema-ensure, against TASK-204 — shipped
  only because the blast radius measured **0** entities today).

---

## 2026-08-18 — MySQL could not index an unbounded string, and refusing the declaration was the wrong fix

TASK-248, the last of TASK-245's three spawns. MySQL maps a plain `string` to `LONGTEXT` and cannot index a
BLOB/TEXT column without a key length (**1170**), so after the statement-syntax fix an index over an unbounded
string still could not be built there. The obvious remedy — refuse the declaration at table load, per
§ SH-H037 — was **measured and rejected**: 7 live consumer entities declare exactly that shape and work
correctly on PostgreSQL today, while 0 framework domain models declare it at all. Fixed instead by bounding the
column on MySQL alone (`VARCHAR(255)` when `AbstractField.IsIndexed`). 1,170 tests green across 19 suites
including the five `Birko.Models.*.SQL` domain suites; 6 new. The standing rule is in § Conventions. Four
things worth carrying:

- **The measurement inverted the decision.** "This declaration is unhonourable, so refuse it" was right in
  the abstract and wrong here: it is unhonourable on one of four providers, so refusing framework-wide would
  have turned seven working entities into start-up failures. § SH-H037's fail-fast still requires the blast
  radius to be cleared first, and this is the case where clearing it says no.
- **A revert that fails nothing is a missing test.** `DataBase.LoadIndexes` resolves index columns at two
  points, one per attribute form; dropping the per-property marking failed **0 of 67** because every model in
  the new suite used `[CompositeIndex]`. Adding an `[IndexedField]` model made it fail exactly 1. Second
  instance of this shape in three days after TASK-245's async-site revert.
- **Degrade what the caller can see.** A prefix index would have made all seven UNIQUE constraints weaker
  than declared — silently refusing genuinely different values sharing a prefix. A bounded column refuses the
  over-long write instead, loudly.
- **The blast-radius survey was wrong twice before it was right.** The consumer entities declare their
  attributes fully qualified, so an unqualified `[CompositeIndex(` grep found none of them, and a hand-rolled
  property parser then mis-classified them as bounded. Both corrections came from checking one known instance
  by hand. Verify such a count against a known case before trusting it — a survey that under-reports reads
  exactly like a clean bill of health.

---

## 2026-08-18 — The migration schema builder's connector-free fallbacks were deleted, not fixed

TASK-247, closing the index-DDL family TASK-245 opened. `SqlSchemaBuilder` took an **optional** connector and
carried a hand-written raw-SQL fallback in all eight methods for the null case; two had drifted into emitting
DDL that MySQL and PostgreSQL reject (`CREATE INDEX IF NOT EXISTS "Col"`, and a `DROP INDEX IF EXISTS … ON …`
that is wrong on both in opposite directions). So the connector-free path was never portability — only the
appearance of it. Deleted, connector required, 48 lines lighter. Build clean; **1,199 tests green across 17
suites**; the revert fails 2 of 47. Four things worth carrying:

- **The fallback's real damage was to the tests.** `connector == null` was how **every** test in that project
  built the schema builder, so six of them exercised only the dead branch — exactly how TASK-246's missing
  `Unique` flag on the live branch stayed green. Requiring the connector turned those six into real tests.
- **Unreachability was measured, not assumed** — and the same sweep corrected a claim I had already committed.
  All 16 consumer repos: 0 hand-built contexts, 0 uses of `ISchemaBuilder`, 0 migration-declared indexes. That
  last one means **TASK-246 was latent, not firing**; its entry below and its commit message said "silently
  accepting duplicates", which overstated the live impact. Corrected in place rather than left to read as data
  corruption.
- **The test that pinned the fallback became the test that pins its refusal.** TASK-246 had added one
  asserting the fallback honoured `_unique` correctly; rather than delete it, it now asserts the null connector
  is refused *and* that the message names both why the fallback was not a usable alternative and where to get a
  connector.
- **Two capabilities genuinely disappear with it**, written down so a later reader can tell a deliberate drop
  from an oversight: composite `PRIMARY KEY (a, b)` (the connector renders per-column primary keys only), and
  `RenameField` keeps its hand-written SQL because there is no connector equivalent — with `RENAME COLUMN` not
  being universal, a latent gap of the same family.

---

## 2026-08-18 — A migration's `.Unique()` built a non-unique index on every provider

TASK-246, spawned by TASK-245's planning grill. `SqlIndexBuilder.Build()`'s connector path — the one every
production migration takes — constructed its `Tables.IndexDefinition` without copying `_unique`, so
`.Unique()` emitted a plain `CREATE INDEX` on SQLite, PostgreSQL, MySQL and MSSql alike. A missing
**constraint**, not a missing optimisation — any duplicate the migration was written to forbid would be
accepted. **Latent, not firing** (corrected 2026-08-18 by a sweep of all 16 consumer repos): no consumer
declares an index through a migration, and Symbio's unique docnumber indexes come from `[CompositeIndex]`
attributes via schema-ensure, which was never affected. The fix still matters — it is public surface, and
Symbio's own `UniqueIndexDataCheck` exists because they expect to add migrations — but no data was corrupted. One-line fix; the work was the test surface. 7 new tests, 46 green in
`Birko.Data.Migrations.SQL.Tests` with live PostgreSQL 16; the revert fails **3 of 46**, including the live
one. Three things worth carrying:

- **A fallback branch can make a green suite meaningless.** The raw-SQL fallback three lines below the defect
  *did* honour `_unique`, and it is taken exactly when `connector == null` — which is how **every**
  pre-existing test in that project built the schema builder. The feature was demonstrably working in the
  branch nobody uses and broken in the branch everybody uses. Check which branch your fixture selects.
- **Second instance of the lost-flag shape in two days**, after `SqlIndexManager.ToSqlIndexDefinition`
  dropped the identical property one layer over (TASK-245). Both were invisible for the same reason: the
  omission is in an object initialiser, where a missing line looks like nothing at all.
- **The enforcement assertion is the test; the DDL text is the companion.** Asserting `UNIQUE` appears in
  `sqlite_master` would also pass for an index the engine never applied, so every test here inserts the
  duplicate and requires the write to fail — and the without-`.Unique()` case is pinned too, so the fix
  cannot be "make everything unique".

---

## 2026-08-18 — No declared index was ever created on MySQL or PostgreSQL

TASK-245, spawned by TASK-243. Two independent defects with one user-visible symptom — a declared
`[IndexedField]` / `[CompositeIndex]` producing **no index, and for a UNIQUE one no constraint** — on the two
providers most likely to be in production, silent since TASK-204 made schema-ensure record rather than throw.
MySQL rejected `CREATE INDEX IF NOT EXISTS` outright (`ERROR 1064`); PostgreSQL 16 could not resolve the
quoted index columns against the folded ones its bare-column `CREATE TABLE` actually creates (`42703`) —
seventh instance of the identifier family. `DROP INDEX` was wrong on MySQL twice over (`IF EXISTS` rejected,
mandatory `ON` clause missing). The standing rule is in § Conventions above. Verified against live **MySQL
8.4**, **PostgreSQL 16** and **SQL Server 2022** plus on-disk SQLite: **1,086 tests green across 14 suites**,
61 of them new. Six things worth carrying:

- **The gate found it, and the boundary of it, before the fix existed.** Written test-first, the new MySQL
  suite failed **12 of 14** against the unfixed tree; the 2 that passed were "still throws" pins that passed
  for the *wrong* reason (1064 rather than 1062/1091), so both were strengthened to assert the error code and
  now discriminate. Choosing the test model is also what exposed a **third** defect: an index over an
  unbounded `string` (→ `LONGTEXT`) fails with `1170` on MySQL — closed the same day by TASK-248, which
  bounds an *indexed* string to `VARCHAR(255)` on that provider only. That shape is exactly what the canonical
  SQLite example declares.
- **Revert splits, each isolating one claim:** MySQL statement **13 of 14** · base column unquote **6 of 6**
  (PostgreSQL) · tolerance filters **3 of 14** · predicate narrowing **4 of 14** · `DropIndexSql` **2 of 14**
  · `Unique` hand-off **1 of 6** · DDL funnel **1 of 14** — but only at the **sync** site.
- **The async path you patch may not be the one anything calls.** `AsyncDataBaseStore.InitCoreAsync` invokes
  the **sync** `Connector.CreateTable` inside a `Task.Run`, so `CreateIndexesAsync` has no store-level caller
  and reverting it alone fails **0 of 14**. Fourth instance of TASK-243's "a funnel with four overrides is
  not a funnel", and it was found by a revert measuring zero rather than by reading.
- **Three duplicate emitters existed because one property was dropped upstream.**
  `SqlIndexManager.ToSqlIndexDefinition` never copied `Unique`, which is the *only* reason
  `CreateUniqueIndexSql` existed on the base plus the PostgreSQL and MSSql managers — and the PostgreSQL copy
  carried the quoted-column defect independently, so `IIndexManager.CreateAsync` could never build a unique
  index there either. Copying one field collapsed four emitters into one producer. The filed plan had proposed
  adding a **fourth** override.
- **An opt-out only one provider can honour is a silent no-op.** `CreateIndexes(..., throwIfExists: true)`
  would have been meaningful on MySQL alone, so `CreateIndexSql` gained `conditional` too — base drops
  `IF NOT EXISTS`, MSSql drops its `sys.indexes` guard, MySQL stops tolerating 1061. Pinned per provider.
- **The close-gate review returned after the commits landed, and three of its four findings were defects in
  them** — filed and fixed as **TASK-249**, +14 tests, **1,100 green** with all four providers live. The
  serious one: this fix's own rule ("enumerate that sink's callers by provenance") applied to one of **two**
  caller-derived sinks, so `SqlIndexBuilder.WithField` in `Birko.Data.Migrations.SQL` still let a migration
  append a statement through a column name. Also: the new guard accepted a `Table.` qualifier *and its test
  pinned that as correct*; `IIndexManager` was left more divergent on MySQL than it started (it bypasses the
  funnel by design, so it needed its own tolerance on **both** verbs); and a comment asserted the very
  invariant the same commit reversed. A late review is still a review.
- **"Nothing in the tree called `CreateIndexes` directly"** — the TASK-204 contract it supposedly preserved
  was documented and entirely unasserted. Narrowing it to what it *meant* (unbuildable = 1062 still throws;
  "already present" = 1061 no longer does, matching the other three) is now pinned by tests in both
  directions. Also spawned **TASK-246**: a migration's `.Unique()` silently builds a NON-unique index on all
  four providers, because `SqlIndexBuilder.Build()` loses the flag the same way — and **TASK-247**, the same
  builder's raw-SQL fallbacks carrying a third and fourth copy of the broken clause.

---

## 2026-08-18 — A store's first operation inside a boundary silently committed it on MySQL

TASK-243, spawned by TASK-242's own regression suite. Stores initialise lazily, so the first data access
issues `CREATE TABLE IF NOT EXISTS` — and after TASK-240 that DDL ran on the ambient boundary's connection.
**MySQL implicitly commits an open transaction on any DDL**, so the boundary was committed before the
caller's own write ran and the rollback undid nothing: 3 rows survived, no error either way. Fixed with
`SupportsTransactionalDdl` (false for MySQL alone) consulted by one DDL funnel; the standing rule is in
§ Conventions above. 24 new tests across four suites; reverts **7 of 38** (MySQL rejoins), **3 of 3**
(suppress unconditionally → SQLite deadlock), **7 of 38** (provider override bypasses the funnel); 19 SQL
suites / 1,129 tests green. Five things worth carrying:

- **The obvious provider-independent fix is a hang.** "Run schema-ensure outside any boundary" was this
  task's own filed first option; measured, it fails 3 of 3 on SQLite with `database is locked`. The two
  halves of the trade land on opposite providers — SQLite *needs* DDL on the boundary's connection, MySQL
  needs it off — which is exactly why the answer is a stated capability and not a rule.
- **A funnel with four overrides is not a funnel.** The base emitters were rewired and the fix measured as
  not working: all four server connectors override `CreateTable(string, IEnumerable<string>)` with their
  own `DoCommand`. Third instance in a fortnight after TASK-215 and TASK-242. Grep `override` before
  believing a funnel is wired, and prove it with a revert.
- **Measure the objection before mitigating it.** Issuing DDL on a second connection looked like a
  metadata-lock hazard worth a much larger fix. One `docker exec` settled it: on MySQL 8.4 an open
  transaction holding a row lock does not block a concurrent `CREATE TABLE IF NOT EXISTS` on that table
  (17 ms).
- **A warm-up in a test is a claim that needs an owner.** TASK-242 added `WarmUpAsync` to three MySQL
  tests with a comment naming this task; closing it removed the warm-up and all 38 pass cold. A warm-up
  whose reason is not written down is indistinguishable from a bug being hidden.
- **Two providers now answer oppositely and both are pinned.** A table created by schema-ensure inside a
  boundary survives the rollback on MySQL and dies with it everywhere else. Asserting both is the record
  of why they are allowed to differ. Also spawned **TASK-245**: MySQL cannot create *any* declared index —
  the base emits `CREATE INDEX IF NOT EXISTS`, a syntax error there, and MySQL is the one provider that
  neither overrides nor supports it. Silent since TASK-204 made schema-ensure record rather than throw.

---

## 2026-08-18 — Bulk writes escaped every transaction boundary — silently on three providers

TASK-242, completing [TASK-240] which wired `AmbientSqlTransaction` into the single-command paths and left
the bulk ones behind. `BulkInsert` / `BulkUpdate` / `BulkDelete` + async twins opened their own connection
and their own transaction unconditionally, and every collection-shaped repository write routes through them
— so create-many, update-many, delete-many, delete-where and delete-all all happened *outside* the caller's
boundary. Measured in consumer Symbio (TASK-442): **20 of 158** boundary-wrapped service operations broke.
Verified here against live **PostgreSQL 16**, **MySQL 8** and **SQL Server 2022**, plus on-disk SQLite; the
standing rule is in § Conventions above. 21 connector methods + 24 store-level scope publications; 43 new
tests across four suites; 19 SQL suites / ~1,105 tests green. Five things worth carrying:

- **The loud provider is not the dangerous one.** On SQLite the escaping write cannot take the boundary's
  write lock, so it blocks for the command timeout and fails — survivable. On PostgreSQL / MySQL / MSSql two
  connections are perfectly legal, so it **committed and survived the owner's rollback with no error
  anywhere**: on the three providers most likely to be in production, the boundary read as working and was
  not. Every assertion counts committed rows after a rollback, because "no exception was thrown" passes
  against the broken code on all four.
- **A rule wired into one layer is not wired.** TASK-240 taught the connectors; the eight provider stores
  override the bulk `*Core` methods and call `Connector.Bulk*` directly, and the base was the only place
  that entered the scope — so `SetTransactionContext` was inert for every bulk write on every provider.
  Reverting just those 24 lines fails 4 of 10 (SQLite) and 3 of 11 (each server). Same shape as TASK-215's
  "wire it per backend does not mean wire it only in backends".
- **Two provider paths were dead on arrival, and only a live server said so.** PostgreSQL's binary COPY
  quoted its column list, so `BulkInsert` had **never** worked for a PascalCase column (sixth instance of
  the identifier family: bare DDL columns case-fold, a quoted `"Name"` cannot resolve). MSSql's
  `command.Prepare()` throws on placeholder parameters with no explicit type, so **`BulkUpdate` and
  `BulkDelete` have never worked on MSSql at all**. Both had to be fixed inline — a regression test that
  cannot reach the behaviour cannot distinguish a fix from a no-op.
- **A shared helper is where per-provider policy gets flattened by accident.** SQLite's bulk path retries
  (CR-M144) and the three servers' never did. `retryWhenOwned` makes that an explicit parameter rather than
  a silent change to three production write paths. Likewise `RunBulkOnConnection`, so COPY and
  `SqlBulkCopy` keep running without a transaction of their own on the owned path — the boundary is the fix,
  not their standalone atomicity.
- **Proving it found a third defect that is nobody's fault here.** On MySQL a store whose *first* operation
  happens inside a boundary silently commits it: lazy `CREATE TABLE` goes through the ambient connection and
  **MySQL implicitly commits on any DDL** (TASK-243, with TASK-244 for the ordering underneath it). The
  MySQL suite warms up and names the reason; PostgreSQL and SQL Server have transactional DDL and are
  unaffected.

---

## 2026-08-17 — Every worker enqueued its own copy of every recurring job

TASK-237. `RecurringJobScheduler` kept `NextRunAt` in process memory, so N workers each concluded
independently that a job was due — N copies, on every backend **including the two that have a lock**,
because nothing consumed `IJobLockProvider`: it appeared in exactly three files, its declaration and its two
implementations. Now wired as leader election, opt-in: pass a provider and only its holder schedules; pass
nothing and behaviour is bit-for-bit unchanged, which is what lets the two shipped consumer call sites stay
untouched. Reverts: un-wiring **5 of 86** offline + **3 of 20** Redis + **3 of 25** PostgreSQL; removing only
the re-baseline **1 of 86**. 166 tests green across 9 job suites. Four things worth carrying:

- **The filed acceptance criterion had its own mechanism inverted, and implementing it literally would have
  shipped the bug it warned about.** It paired "skips enqueueing but still advances `NextRunAt`" with "fires
  immediately on becoming leader" — opposite halves. Advancing keeps a follower *in phase*; not advancing is
  what leaves it overdue. The answer was neither: a follower makes **no scheduling decision at all**, and the
  new leader **re-baselines** (`NextRunAt = now + interval`), because it cannot know what the previous leader
  enqueued. Re-derive a criterion's mechanism before implementing to it.
- **"Has this occurrence already been enqueued?" is an idempotency question, not a mutual-exclusion one.**
  Locking each individual decision cannot work — every process releases right after enqueueing, so one whose
  clock lags arrives later, finds the lock free and duplicates. Closing that means holding until the *next*
  due instant, which is a persistent record, not a lock. The right long-term answer is a unique key on the
  queue (job name + due instant), which all eight backends could enforce rather than the two that can express
  a lock. Recorded, not built: it is a queue-contract change.
- **A test that could not fail was caught by reading it, not by running it.** The cancellation test cancelled
  the loop from outside, which its own `Task.Delay` observes essentially every time — so it passed with and
  without the fix. Only a provider that cancels *during acquire* reaches the path. Same family as this
  epic's recurring finding, arriving in a test this time rather than a checker.
- **A guard's catch has to be narrowed as well as added.** Swallowing every `OperationCanceledException`
  would end the loop on a cancellation belonging to someone else's timeout — permanently stopping scheduling
  over a transient. And the *release* passes `CancellationToken.None` deliberately: the loop exits precisely
  because its token was cancelled, and both providers' `ReleaseAsync` open with `ThrowIfCancellationRequested`,
  so forwarding it would skip the release on the only path that ever runs.

---

## 2026-08-16 — The inventory domain could not say how much stock was on hand, and `IBatchable` was unimplementable

TASK-444, filed from consumer Symbio and carried out across three model repos. Two findings, one root:
the retired `Birko.Models.Warehouse` migration recorded `AbstractItemRepository → StockMovement` as a
one-to-one rename, and it was **one-to-four**. Verified by re-derivation on 2026-09-16 (all six repos
clean): `Birko.Models.Contracts.Tests` **15 passed**, `Birko.Models.Inventory.Tests` **15 passed**,
`Birko.Models.Inventory.SQL.Tests` **19 passed** — 49 total, 0 failed, 0 skipped. Seven things worth
carrying:

- **⚠ BREAKING — `StockMovement.Batch` and `InventoryDocumentLine.Batch` no longer exist.** Both are
  renamed **`BatchNumber`**, on the models *and* their ViewModels, and both types gained `ExpiryDate`.
  A consumer that reads or assigns either property will not compile. Taken deliberately while nothing
  read it — re-checked at close against the one consumer that looked likely to, and **no committed
  consumer is affected**: `FisData.Stock.Core` references `Birko.Models.Inventory` in **0** files at
  `HEAD`, and the three files that inherit the renamed property exist only in that repo's uncommitted,
  in-flight migration.
- **⚠ BREAKING — `IBatchable.BatchNumber` is now `string?`.** It was non-nullable `string`, which is
  almost certainly why the interface had **zero implementors** for its whole life: batch tracking is a
  per-item choice and most stock carries no batch, so the contract was unimplementable by exactly the
  entities it was written for. Changed while there were still none to break. It now has three
  framework implementors (`StockBalance`, `StockMovement`, `InventoryDocumentLine`) and, since
  Symbio's TASK-446, a consumer one.
- **The source that settled it was one repo over — in a consumer's CURRENT source, not its history.**
  `AbstractItemRepository` was an **abstract coordinate base** — item, variant, repository, agenda,
  batch, and **no quantity and no date at all** — with concrete descendants: `ItemRepository`
  (+`Amount`) the balance, `ItemRepositoryMovement` (+amounts, prices, VAT, document, date) the ledger,
  and `ItemRepositoryInventory` (start/add/remove/end, × 5 period variants) a period snapshot.
  ⚠ **Provenance corrected at close:** the task, and `Birko.Models.Inventory/CLAUDE.md`, say this was
  *"recovered from `FisData.Stock.Core`'s git history"*. It was not — `git log --all -S` finds no such
  file ever in that repo. The shape is in FisData's **committed, current** models, because FisData
  never moved off the old hierarchy. Same conclusion, better evidence, wrong stated source.
- **⚠ The finding survived re-derivation and the explanation offered for it did not.** The task's first
  reading was a 1:2 balance/movement split, inferred from the rename table's naming system plus two
  consumers' behaviour and labelled circumstantial. The base was **neither** a balance nor a movement.
  It was corrected only because the finding was written down as circumstantial and the confirming
  evidence was then looked for. *Record the confidence level, and say where the confirming evidence
  would live.*
- **`StockBalance` is the missing state model** — item × variant × location × batch within a tenant,
  with a **signed** `Quantity`, because a negative balance is a real state consumers need to detect
  rather than one the model forbids. That the gap was real rather than a naming quibble is evidenced by
  both consumers carrying the concept the framework lost: FisData never migrated off the old hierarchy
  at all, and Symbio wrote its own `StockItem` with `QuantityOnHand`.
- **No cost on the balance, deliberately.** A balance's value depends on a costing *policy* — FIFO,
  LIFO and weighted average produce different numbers from the same movements — so it is derived, not
  stored state, and putting it here forces one policy on every consumer. The retired design agreed:
  `ItemRepository` carried `Amount` alone while every price lived on `ItemRepositoryMovement`.
  Reservations and min/max/reorder are the same kind of thing and are likewise absent. A test
  (`Carries_no_cost_or_valuation_field`) fails if anyone adds one, so the next person has to argue
  against the reasoning rather than around it.
- **New tables, and the reason is column compatibility rather than novelty.** `StockBalances` and
  `StockMovements` do **not** reuse the retired `ItemRepositories` / `ItemRepositoryMovements` names,
  although both existed, because a mapping's column name defaults to the property name and every
  coordinate was renamed in the move — `ItemGuid` → `StockItemGuid`, `RepositoryGuid` →
  `StorageLocationGuid`, `AgendaGuid` → `TenantGuid`, `Batch` → `BatchNumber`, `Amount` → `Quantity`.
  `StockItem` → `Items` and `StorageLocation` → `Repositories` keep their legacy names precisely
  because their columns *did* survive. Both new mappings pin `decimal` at **22,6** — an unmapped
  decimal takes the provider default, 18,2 on several, which silently truncates the fractional
  quantities this domain exists to track.

---

## 2026-08-16 — CosmosDB rendered `.Date` as a JSON sub-property and matched nothing

TASK-223 made `CosmosFilterMatrixLiveTests` runnable — it was gated *and* unreachable, because the
framework could not select Gateway mode and the emulator serves nothing else. Its first run ever reported
26 of 27. TASK-224 closed the 27th: `x.When.Date == d` emitted
`WHERE (root["CreatedAt"]["Date"] = "…")`, addressing a member of a *string* (Cosmos stores a DateTime as
ISO text), so the query ran and returned **zero rows with no error**. Now 27/27. Split: unwiring **1 of
54**, gutting the rewriter **3 of 86**; 1,168 tests green across 8 suites. Four things worth carrying:

- **The whole thread was one dark suite deep.** TASK-214 → 218 → 220 → 221 → 222 → 223 → 224, and every
  single defect was found by running a suite that had never run. The last two needed a Docker emulator
  that took a minute to start. **"Needs a live service" is a claim to test, not a reason to skip** —
  Cosmos renders SQL offline, Raven builds RQL offline, and both emulators run in one `docker run`.
- **A per-backend rewrite family now has three members**, all in `Birko.Data.Core/Expressions/` and all
  wired only where measured: `SpanContains` (Mongo, Cosmos), `RavenFilterRewriter` (Raven),
  `DateTruncation` (Cosmos). The shape is settled; the discipline is that the helper is available to
  everyone and the wiring follows a measurement.
- **Handle the whole operator family or none of it.** `.Date` needed all six comparisons plus operand
  mirroring — `d < x.When.Date` inverts silently if only `==` is rewritten, which is the same defect in
  a different coat. Same rule as TASK-215's "guard the whole verb family".
- **Two implementations of one semantics is recorded debt, not an oversight.** The SQL connector has
  had this exact rewrite since Symbio TASK-355 but emits `Condition` objects, so it could not be shared
  as-is. Both operator tables now name the other, and the consolidation (run the pre-pass before the SQL
  parser, delete the method) is written down rather than done as a side effect of a Cosmos fix.

---

## 2026-08-16 — RavenDB dropped a boolean ternary's WHERE clause entirely

TASK-222, the last of the five TASK-214 spawned. RavenDB does not *reject* a boolean ternary — it emits
**no `where` clause at all** and returns every document, or emits malformed RQL like
`where Active = $p0 and`. `ExpressionNormalizer` already existed to desugar exactly that and its own doc
comment excluded the native-LINQ backends; running it for Raven fixes the whole silent class. Split:
Revert A **1 of 51**, Revert B **2 of 70**; 1,147 tests green across 8 suites. Four things worth carrying:

- **The filed hypothesis was wrong in the useful direction.** The task guessed the normalizer would close
  4 of 6 shapes; it closes **1** — the normalizer keeps non-boolean coalesce and arithmetic intact *by
  design*. But probing the silent class found **three more unfiled shapes**, all silent or malformed. The
  count went down and the coverage went up: **count the mechanism, not the symptoms.**
- **Silent beats loud, and they need opposite treatments.** One dropped predicate outranked five loud
  refusals, and the loud five were then *accepted* — computed operands need a Raven static index, not a
  tree rewrite. Fix what lies; document what refuses.
- **A ledger must fail in both directions.** The matrix's accepted-divergence list fails the run on an
  unlisted divergence **and** on a listed one that starts passing. Without the second half an entry
  silently becomes a blanket and masks the next regression in that shape.
- **A unit test proving a transform is not a test that anyone benefits.** Reverting the boolean-constant
  reduction failed 2 of 70 in Core while RavenDB's live suite stayed green at 51/51 — its shape list had
  no literal-branch ternary. Two shapes were added there. Same lesson as TASK-221's dead wiring, from the
  other end: there, the helper was tested and uncalled; here, the transform was tested and unexercised.

---

## 2026-08-16 — RavenDB could not express `IN`, and its matrix suite was broken in its own setup

TASK-220's audit excluded RavenDB from the span rewrite because *every* `Contains` spelling fails there,
not just the array one — a different defect, filed as TASK-221 and fixed here. `IN` is the canonical
batch-load pattern, so the portable spelling that works on SQL, ElasticSearch, MongoDB and CosmosDB threw
on RavenDB alone. `RavenSetMembership` now rewrites it to Raven's own `.In()`. Split: **6 of 51**;
6 suites green. Four things worth carrying:

- **The suite that would have caught it was gated AND broken in setup.** `RavenFilterMatrixLiveTests`
  built its oracle with `ReadAsync(x => true)`, which RavenDB refuses outright — so even with
  `BIRKO_RAVEN_URL` set it threw before reporting a single shape. Worse than TASK-214's plain gating:
  there the suite would at least have run. Its first run ever, after both fixes, reports **21 of 27**;
  the other 6 are TASK-222, one of them a **silent wrong answer** (`ternary` returns 6 rows where C#
  says 1).
- **The live run caught dead wiring that 15 offline tests walked straight past.** The bulk
  `ReadCoreAsync` rewrite had been inserted *inside* `if (_documentStore == null) { return …; }` —
  unreachable. Every non-gated test passed because they call the rewriter directly. **Offline tests pin
  a helper; only an end-to-end run pins that anything calls it.** The Cosmos and MongoDB wirings were
  then checked for the same slip — both fine, verified rather than assumed.
- **The dangerous half of a rewrite is what it must NOT touch.** `x.Tags.Contains("red")` is membership
  in the opposite direction and already worked; a blanket `Contains` → `In` would have broken it. The
  discrimination — which operand references the lambda parameter — was already written in
  `ElasticSearch.ParseContains`, so it was reused rather than re-derived.
- **`ls *.cs` is not a survey of a test project.** I filed the task asserting Raven had no matrix suite
  at all and called that the larger finding. It had one, in a subdirectory. Corrected in the task rather
  than quietly dropped, because the claim had also been reported verbally and an acceptance criterion was
  written against it.

---

## 2026-08-16 — An array-backed `IN` filter could not be translated on MongoDB

TASK-218, the last of the three tasks TASK-214 made visible. `MongoFilterMatrixLiveTests` had never run
until TASK-214 fixed serialization; on its first run it reported 26 of 27 shapes correct, and the 27th was
real. `x => arr.Contains(x.Amount)` over an `int[]` throws `NotSupportedException: Specified method is not
supported` on the driver, while `List<int>` renders `$in` — a look-alike one keystroke away and no warning
either way. The standing rule is in § Conventions above. Split: unwiring the rewrite **2 of 85**, gutting
it **2 of 85 + 2 of 59**; 5 suites green (85 + 59 + 500 + 129 + 69). Four things worth carrying:

- **The measurement was the deliverable, and it both shrank and widened the fix.** The task's first
  acceptance row demanded SQL and ElasticSearch be measured. Both were already correct, so a normalisation
  pass over every translator became one helper. The follow-up audit (TASK-220) then found CosmosDB
  *equally* broken — TASK-218 had waved it off as needing a live service, and it renders SQL offline.
- **A test that calls the helper is not a test that the wiring exists.** TASK-220's first three Cosmos
  tests invoked `SpanContains.Rewrite` in their own render helper; unwiring all six store entry points
  left the suite green at 47/47. Only running the revert exposed it. The fix discriminates on failure
  *phase* — unwired throws at translation before any I/O, wired reaches the network — which needs no
  server.
- **Three symptoms, one cause, found from three directions over three months.** The same overload change
  had already produced an unguarded destructive filter (`PredicateScope`) and a silently-empty SQL result
  (Symbio TASK-249/254). Only writing them down together made it obvious they were one thing — and that
  the unwrap should have one producer.
- **Nine entry points, not thirty hand-offs.** The stores pass a filter to the driver from ~30 call sites
  but the caller's expression *arrives* at nine methods. Normalising on arrival is what makes the guard,
  the whole-collection check and the driver agree, and what makes the next hand-off site correct for free.
- **A test pins the premise.** `arr.Contains(x)` binding `MemoryExtensions` is a runtime fact, not a law;
  if it reverts, the rewrite becomes dead code and that test is the only thing that would notice.

---

## 2026-08-16 — Two answers for what MongoDB's `_id` is — so every view was silently wrong

TASK-219, spawned by TASK-214's close-gate review and picked immediately after it. Yesterday's fix left
`_id` to the driver as an auto-generated ObjectId with the canonical `Guid` beside it;
`Birko.Data.MongoDB.Views`'s translator had always rewritten the `Guid` property to `_id`. Each layer was
self-consistent; together they made **every Mongo view wrong** — measured on MongoDB 7, projecting the
canonical id **threw** and filtering on it returned **0 rows for a document that exists**. Settled by
making the canonical `Guid` **be** `_id`. The standing rule is in § Conventions above. Split: Revert A
(back to ObjectId `_id`) **6 of 84** + **1 of 12**, Revert B (drop the view class map) **1 of 12**;
ungated 84/84 + 12/12, 7 suites green. Four things worth carrying:

- **The cheaper edit was the wrong one.** Patching the translator would have satisfied the filed finding
  and left two ids per document — plus the framework-wide silent-drop reader that tolerating the second
  one required. Resolve the contradiction, don't patch the louder side.
- **The migration objection was measured away, and it was expiring.** Changing an id layout is normally
  expensive; TASK-214 had just proved no write had ever succeeded, so there was nothing stored to
  migrate. That is only true until the fixed stores are used — which is why this was worth doing
  *immediately after* TASK-214 rather than scheduling it.
- **Fixing the entity half did not fix the view half, and the probe said so.** After `SetIdMember` the
  projection worked but the filter still returned 0: `MongoViewStore` renders `$match` through the *view
  type's* class map, where a `Guid?` property still used the global binary serializer and compared
  BinData to a string. A second registration (`MongoViewSerialization`) was needed. **Re-run the whole
  probe after the fix — the first symptom clearing is not the finding clearing.**
- **A projection type is not an entity.** The same registration also clears the id member and pins
  element names, because the driver's `NamedIdMemberConvention` binds a view property called `Id` to
  `_id` — which the projection explicitly suppresses. Found by accident: my first probe named its view
  property `Id` and threw for that reason, which looked like the defect and was not. **Check whether a
  reproduction failed for the reason you think.**

---

## 2026-08-16 — Nothing could be saved to MongoDB — the store was never able to serialize an entity

TASK-214, verified against a live **MongoDB 7** rather than the offline registry the finding was filed
from. The finding held and was **wider than filed**: not "the sync store cannot serialize", but
**neither store could persist a single entity**, and repositories inherited it through the same
constraints. `Birko.Data.MongoDB` registered no driver serialization at all, and `MongoDBModel`'s
attempt to compensate — a `[BsonRepresentation(BsonType.String)]` **override** of `AbstractModel.Guid`
— is what made the class map unfreezable. Fixed by deleting the override and adding one
`MongoSerialization.EnsureRegistered()`, called from the `MongoDBClient` constructor. The standing rule
is in § Conventions above. Split: **Revert A 7 of 78** (6 fix-dependent), **Revert B 6 of 78**
(5 fix-dependent); ungated 78/78, 6 dependent suites 39/39. Four things worth carrying:

- **The live server found a third failure the offline probe structurally could not.** With the writes
  finally landing, every *read* threw `FormatException: Element '_id' does not match any field or
  property` — no Birko model declares `_id`, by design, so the driver's auto-generated ObjectId had
  nowhere to go. **Failures queue** (§ TASK-209's rule), and the ones behind the filed one only appear
  once you clear it.
- **The env-gated suite had never run, and running it was most of the value.** `MongoFilterMatrixLiveTests`
  no-ops without `BIRKO_MONGO_HOST`, so the entire MongoDB surface was green while unable to write.
  Starting a container took a minute. The new serialization suite is deliberately **non-gated** —
  class-mapping and BSON round-trip need no server, which is precisely why gating them was indefensible.
- **Registration goes at a funnel and lets the consumer win.** `MongoDBClient`'s constructor, not a
  `[ModuleInitializer]`: shared projects compile into the consumer's assembly, so an initializer would
  run *first* and the framework would always beat the consumer's own configuration. Stricter coverage,
  wrong precedence.
- **`.map.yml` under-coverage, fifth instance — and this time it bit before the fix, not after.** None
  of the four changed files was reachable by any glob, so the harvest never specced the defect *and*
  this fix's own regen would have produced a clean diff over unread code. Added to
  `core-model-contracts`; `ChangeStreams/*.cs` + `MongoDBLogModel.cs` remain unmapped (TASK-208).
  Also spawned **TASK-218**: with writes working, the matrix suite reported 26/27, and the 27th is real
  — an array's `.Contains` binds to `MemoryExtensions.Contains` on .NET 9+ and the driver rejects it.

---

## 2026-08-16 — The unbounded-filter guard was never wired into the base it lives on

TASK-215 set out to wire `RequireBoundedFilter` into two more backends and found the hole one layer up:
`AbstractBulkStore` / `AbstractAsyncBulkStore`'s **own six** filter-based destructive wrappers never called
it. Measured on `JsonStore`, which overrides none of them, `Delete(x => !empty.Contains(x.Value))` left
**0 of 3** rows with no exception — so the defect was live on JSON, XML, RavenDB, CosmosDB and InfluxDB,
none of which the finding named. Now called by all twelve paths: six base wrappers, InMemory's two
overrides, ElasticSearch's four. The standing rule is in § Conventions above. Split: **18 of 34** on the
whole revert (InMemory 10/16, JSON 2/5, ES 6/13), plus **2 of 69** on an isolating revert of the door-name
fix alone; 35 suites / ~2,100 tests green. Four things worth carrying:

- **A "wire it per backend" rule got read as "wire it only in backends".** The guard's helper and its
  unguarded callers were in the *same class*, and three tasks walked past them. When a rule says measure
  before wiring, that is about not guessing which shapes reach destruction — not a licence to skip the
  implementation every unlisted backend inherits.
- **The probe for the filed half found the real half.** The InMemory measurement was only supposed to
  confirm two overrides; including the four non-overridden `Update` paths in the same probe table is what
  exposed the base. Probe the whole verb family, not the methods the finding lists.
- **ElasticSearch is the third backend where the defect shape renders as ordinary output.**
  `!empty.Contains(x)` → `bool { must_not: [match_none] }` (selects everything) versus the legitimate
  `bool { must_not: [terms] }` — same structure, different inner type, so CR-H047's null-check guard never
  fired. After SQL's `1 = 1` and MongoDB's `$nin: []`, this is settled: guard the expression.
- **`.map.yml` under-coverage, fourth instance, this time caught before it mattered.** The ES stores were
  reachable by no glob in `bulk-filter-operations`, so the regen for this very fix would have been blind to
  them. Added. The older `AbstractConnectorBase.cs` gap the file already documents twice is still open
  (TASK-208).

---

## 2026-08-15 — The write half: a filtered DELETE/UPDATE drops the qualifier the read path aliases

TASK-216, spawned by TASK-211 rather than absorbed into it, because the mechanism is shared but the fix is
not. `ResolveColumnName(…, withTableName: true)` qualifies every condition name while a write quotes its
target table, so on PostgreSQL every filtered `Delete`/`Update` on a PascalCase entity failed:

```sql
DELETE FROM "FwPeople" WHERE FwPeople.Name = $1
-- ERROR: missing FROM-clause entry for table "fwpeople"
```

Fixed by **stripping** the target table's qualifier in `AddRequiredWhere` — not by quoting it and not by
aliasing (MSSql rejects `DELETE FROM t AS a`). The standing rule is in § Conventions above. Split: **4 of 22**
live PostgreSQL, **3 of 500** offline; 23 SQL suites green. Four things worth carrying:

- **Unlike the read half this was loud, and that is the whole reason it was a separate task.** The
  missing-FROM wording is not the missing-relation wording, so it threw rather than being swallowed. Same
  root cause, opposite failure mode — worth separating, because severity follows the failure mode, not the
  cause.
- **The reproduction found all four shapes at once, including both function-wrapped ones.** `LOWER(T.Col)`
  and the `.Date` rewrite's `(T.Seen >= @a AND T.Seen < @b)` are the shapes a per-condition-name rewrite
  misses, and they were in the first run because the probes were written to include them *before* choosing
  the mechanism. Design the reproduction against the fix you might get wrong, not the one you expect.
- **Two of the six probes passed immediately, and both were worth writing.** `SelectCount` goes through
  `CreateSelectCommand`, so TASK-211's alias already covered it — the task's acceptance asked whether a
  fourth sink existed, and measuring answered *no* instead of leaving it to be rediscovered. The other pins
  the whole-table write guard, which the rewrite runs after.
- **The regression test found a second, unrelated defect and it was filed, not asserted.** The obvious
  `Update(Table, values, conditions)` overload builds its SET list from **every** column while binding only
  the caller's subset, so a partial update emits unbound placeholders. Measured on both providers before
  filing (loud on each; SQLite leaves the row unchanged) — the initial guess, that unbound would bind NULL
  and silently blank the other columns, was wrong and would have justified a much larger fix. TASK-217.

---

## 2026-08-15 — Every read on PostgreSQL returned zero rows, and the swallow hid the bug that caused it

TASK-211, filed by TASK-209 as "on-the-fly views are broken". They were — and the measurement that confirmed
it also showed the premise was two orders of magnitude too small. The task named *multi-table joined*
SELECTs as the residue; the emitter qualifies **unconditionally**, so verbatim from the server:

```sql
SELECT OfPersons.Name, OfPersons.Guid FROM "OfPersons"
-- ERROR: missing FROM-clause entry for table "ofpersons" at character 8
```

Every SQL store read funnels through that builder, so on PostgreSQL **every read of every entity whose table
name is not already all-lower-case returned zero rows, silently** — `Read()`, `ReadFirst()`, filtered,
unfiltered — and `TimescaleDBConnector : PostgreSQLConnector`, so it reached consumer Symbio. The fix is
`FROM "Widgets" AS Widgets`: quoted relation, bare alias, one site, every qualifier correct by construction.
The second half is the swallow that made it invisible — `IsMissingTableException` accepted any `42P01`
(*missing FROM-clause entry* shares that SQLSTATE with *relation does not exist*) plus a
`Contains("does not exist")` catch-all that also covered undefined **columns**. Both standing rules are in
§ Conventions above. Split: **5 of 16** live PostgreSQL, **7 of 538** offline across three suites; 23 SQL
suites green. Five things worth carrying:

- **⚠ Consumers: reads that returned nothing on PostgreSQL will now return rows.** No API changed and no
  behaviour that ever worked is altered — but code written around "this query is always empty" on
  PostgreSQL/TimescaleDB will start seeing data, and a rejected statement that used to read as an empty
  result now **throws** (an undefined column, function or type; a genuinely missing table still reads empty).
- **The filed defect was real, correctly diagnosed, and one twentieth of the actual blast radius.** TASK-209
  wrote the scope note from reading the emitter and got "multi-table" from the join it happened to be looking
  at. One probe against a single-table read moved this from a view bug to a framework-wide one. **When a
  residue is filed from reading rather than running, re-measure its boundary before costing it** — the
  seventh time in a month a written remedy needed re-costing, and the first where the correction made the
  task *bigger*.
- **The choice of mechanism was decided by the failure mode, not by symmetry with the previous fix.**
  TASK-209 quoted each qualifier through a `quoteTable` delegate, and copying that here looked obviously
  right. It would have been a partial fix: the read path's qualifiers include function-wrapped ones
  (`LOWER(T.Col)`, `COALESCE`, `.Date`), each a separate producer, and a missed producer reproduces the
  identical silent empty result. An alias is one site and cannot be partial. **When the failure mode is
  "silently incomplete", prefer the mechanism that cannot be incomplete.**
- **A guard that swallows an error class must be narrower than the bug it can hide.** `42P01` is *undefined
  table*, and PostgreSQL also raises it for a statement that merely mis-references an existing table — so
  the framework's own qualifier defect produced an error its own swallow classified as "table missing, yield
  empty". The two halves of this task are one story: nothing was ever red because the layer that should have
  gone red was configured to interpret the failure as an empty table.
- **The write path was measured, found broken, and NOT fixed here.** `DELETE FROM "T" WHERE T.Col = $1` fails
  the same way, but the alias does not port (MSSql rejects `DELETE FROM t AS a`) and writes fail *loudly*
  rather than silently. Filed as TASK-216 with its evidence, and the test that measured it was **removed
  rather than left asserting the broken behaviour** (the TASK-111 precedent).

---

## 2026-08-14 — A computed operand inside `Contains` was answered by a different predicate

TASK-213, found by TASK-137's own spec step — adding its shapes to the compiled-delegate oracle made a case
fail for an unrelated reason. `ids.Contains(x.Amount + 1)` never emitted an `IN`: the arm looped **every**
argument through `ParseConditionExpression`, so a computed operand was parsed as a nested **predicate**, took
the binary-comparison path, and fabricated a **subcondition** (`Amount = 1`) on the condition being built.
`AppendConditionTo` branches on `SubConditions` before it consults `Type`, so the `In` and its values were
discarded and the fabricated equality was emitted instead. Measured on SQLite: **1 row where C# says 0**, and
**3 where C# says 4** — wrong in both directions, silently. The operand now resolves through
`RenderValueFragment` exactly as a comparison's column side does. Split: **18 of 21**. Four things worth
carrying:

- **⚠ Consumers: an operand this parser cannot express now throws.** `ids.Contains(x.Name.Length)` (and an
  unmapped collection property in the extension-method form) previously returned rows chosen by a substituted
  predicate; they now raise `NotSupportedException` at parse time. That is § SH-H037's position, and the blast
  radius was measured across 22 SQL-touching suites with no failures — but the change is visible to a consumer
  whose predicate was quietly wrong.
- **The fix was a reuse, and the task's own § Approach had budgeted for a translator.** `RenderValueFragment`
  already rendered arithmetic / `COALESCE` / `CASE` / `.Value` and already threw for the rest, and
  `BuildValueComparison` was already doing precisely this for comparisons — so "translate or refuse" was not
  an open decision, it was answered by code that shipped months ago. Same shape as TASK-112, where the
  per-provider type mapping the task called "the bulk of the work" already existed. **Look for the existing
  producer before costing a new one.**
- **A test written to pin the fix passed against the defect, and only the revert said so.** The always-true
  read test used a seed with no NULL `Score`, and over non-null values the fabricated `NOT (Score = 0)`
  returns exactly the right rows. Adding one NULL row made SQL's three-valued logic diverge from C# and took
  the split from 17 to 18. Third instance of this in the epic (TASK-113, TASK-118) — **the revert is what
  classifies a test, not the intent it was written with.**
- **Two of the three surviving pins pass by arithmetic coincidence**, not by design: for
  `Ids.Contains(x.Score ?? 0)` and `x.Amount > 4 && Ids.Contains(x.Amount + 1)` the correct answer and the
  fabricated predicate's answer are both 0 rows on that seed. Their shapes are still covered by evidence
  because the *positive-match* variants of each fail on revert. Worth designing sets that match rather than
  sets that happen to exclude everything.

---

## 2026-08-14 — The tautology chosen for being harmless was the thing that walked past the guard

TASK-137. An empty `NOT IN` rendered `WHERE 1 = 1`, filed — correctly — as a log-hygiene defect: `1 = 1` is the
`' OR 1=1--` signature and trains operators to scroll past it. What nobody had checked was what the constant
does one layer up. `AddRequiredWhere`'s whole contract (SH-H002 / TASK-109, landed 18 days earlier) is
*"nothing rendered → refuse"*, and `1 = 1` is a **non-empty `WHERE` that constrains nothing** — so
`store.DeleteAsync(x => !emptyIds.Contains(x.Amount))` reached a whole-table `DELETE` **with the guard's
blessing**: measured on real SQLite, 0 of 3 rows left and no exception, while the `Update` twin rewrote 3 of 3.
Always-true terms are now reduced away instead of rendered, and `WouldTargetEveryRow` shares that reduction.
The standing rule is in § Conventions above. Split: **29 of 54** (re-derived; the first number, 29 of 45,
expired when the fix's own spec step added 9 oracle cases). Five things worth carrying:

- **⚠ Consumers: a call that used to succeed now throws.** `Delete`/`Update` with a filter that reduces to
  everything — an empty negated `Contains`, or an `OR` chain containing one — now raises
  `WholeTableWriteException` instead of writing every row. Anything relying on that (deliberately or not) must
  move to `DeleteAll()` / `UpdateAll(updates)` or an explicit `x => true`. Reads are byte-for-byte unaffected.
  `InConditionStrategy.BuildSql` also now throws for the empty negated case rather than returning `1 = 1`,
  which is breaking only for code calling the strategy directly rather than through `ConditionDefinition`.
- **The finding was right, its severity was wrong, and the task's prescribed remedy would have preserved the
  bug.** Acceptance criterion 2 required the sole-condition destructive case to reach TASK-109's
  *deliberate-all-rows* path — i.e. to keep deleting everything — reasoning that refusing "would be a
  regression, not a fix". It was inverted before any code was written. **Sixth time in a month a written
  remedy needed re-costing** (TASK-111, 112, 117, 129, 207). The tell each time is the same: the approach
  reasons about what the code *should* do without measuring what it *does*.
- **Reads were never wrong, which is why nothing found this for 18 days.** All eight read shapes returned
  correct rows before and after — `1 = 1` is genuinely always-true. The 9 cases added to the
  compiled-delegate oracle (`SqlExpressionParityTests`, the strongest instrument available: SQL vs
  `expr.Compile()` over a real database) therefore **pass either way** and are recorded as contract pins.
  When a defect's whole surface is a guard being fooled, no amount of result-correctness testing can see it.
- **The fix's own first draft had the defect it was fixing.** Dropping an always-true term that *opened* an
  `OR` run would have rendered `A OR TRUE AND B` as `A AND B` — the intersection instead of the union, a
  silent narrowing. Caught by reasoning through the reduction rather than by a test, since the flat-list path
  is unreachable from the parser (which always yields one nested root). The dropped term now hands its `OR` to
  the next survivor.
- **Adding the shapes to the oracle suite found a second, unrelated defect — filed, not asserted.** A
  **computed** operand inside `Contains` (`x.Amount + 1`, `x.Score ?? 0`) is silently discarded and replaced
  by a fabricated subcondition, so `SomeIds.Contains(x.Amount + 1)` over a *non-empty* set answers 1 row where
  the truth is 0 — a wrong answer in the positive direction, pre-existing and independent (TASK-213). The
  parity case was rewritten over a plain column: encoding the broken behaviour to keep the suite green would
  have blessed it (the TASK-111 precedent). MongoDB's half-guard is TASK-212 — `RequireFilter` refuses only a
  *null* filter, so the shape this task spent its whole scope on is unguarded there, filed with its mechanism
  marked **unverified** because the MongoDB driver owns the translation and nothing in this repo settles it.

---

## 2026-08-14 — Re-keying half a dictionary moved the collision instead of closing it

TASK-207, the residue TASK-129 filed rather than widening its own scope. `View.AddField`'s
`if (!table.Fields.ContainsKey(fieldName))` discarded any field whose key was taken — no column, no
exception, no log entry, the property reading back as `default(T)`. TASK-129 closed the aggregate instance by
keying aggregates on their view property and **left the guard**, which put two namespaces in one key space:
aggregates keyed by view property, non-aggregates beside them keyed by source column. Both surviving shapes
reproduce off the public fluent API and off the attribute builder — **6 of 7 first-pass tests failed against
unmodified code**. Every view field is now keyed by the property it populates. The standing rule is folded
into § Conventions' existing "one producer" entry above. Split: **7 of 9**. Three things worth carrying:

- **The task's own § Context under-counted the legitimate re-add paths, and that decided the design.** It
  named two; the load-bearing third is that `ViewAttribute` is `AllowMultiple = true`, so `LoadView` runs its
  whole per-property field loop **once per `[View]` attribute** — the ordinary way a three-table view
  declares its second join — re-presenting every field as a *fresh* `AbstractField`. § Approach's preferred
  option ("throw when the incoming field is genuinely different") would have broken every such view under the
  natural reading of "different". Fifth time in a month a prescribed remedy needed re-costing (TASK-111,
  TASK-112, TASK-117, TASK-129). **Enumerate the callers before choosing between report-it and prevent-it.**
- **Prevent beat report, and then both shipped.** Keying by view property makes the collision impossible;
  the throw stays as a backstop for `AddField`'s explicit `name` and for `AddTable`, because "I keyed it so
  it can't collide" is construction, not evidence — the same argument that put a test on `FlushDatabaseAsync`
  being off `ICache` (TASK-117). The backstop has its own test and its own opt-out test.
- **The fix landed in a file no spec area covers, exactly as the map predicted.** `View.cs` is in the 90% of
  `Birko.Data.SQL.View` the map excludes; its comment names TASK-129 and asks for a DECISION (TASK-208, still
  open). The new spec scenarios are grounded in `SqlViewTranslator.cs` instead and the backstop is left
  unspecced — the second consecutive task to hit this, which is the argument for deciding TASK-208 rather
  than routing around it a third time.

---

## 2026-08-14 — An aggregate column had two names, so it got two aliases — and the quiet half lost a column

TASK-129. Every SQL view containing an aggregate generated
`COUNT(VOrders.PersonId) as COUNT AS "OrderCount"` — **two aliases on one column**, which SQLite rejects with
`near "AS": syntax error` and which is a syntax error on every other provider, so a persistent (or `Auto`)
aggregate view could **never be created**. The capability was unreachable, not degraded. Reproducing it turned
up a second defect with the same root cause and no filing: two aggregates of the *same* function collided on
their `Fields` dictionary key and the second was **dropped silently** — no column, no exception, no log entry,
the property reading back as `default(T)`. The standing rule is in § Conventions above. **Split: 15 of 17**
new-or-changed tests fail on a full revert. Five things worth carrying:

- **CR-L195 was right and only got two thirds of the way.** It decided an aggregate's identity is its view
  property and taught `GetPersistentViewSelectFields` and `ViewOrderFieldName` to read `field.Property.Name` —
  then aliased at its own emit site instead of at the producer, leaving `Table.GetSelectFields` still reading
  the dictionary key. Two producers of one name is what put two aliases on the column. The fix moves the read
  to the producer so a fourth consumer is correct without being told.
- **This task's own § Approach recommended the smaller fix, and the smaller fix was wrong.** It suggested
  parameterising an un-aliased projection so the shared `Table.GetSelectFields` stayed untouched — which
  closes the syntax error, leaves the identity split, and leaves the silent-drop defect entirely alive. Its
  *caution* was still correct about what to check: the on-the-fly path was verified to read **positionally**
  (`SqlViewStore.CreateTransformFunction` ignores the field-name map) and ORDER BY to match on
  `Property.Name`/`Name`, never the key — which is what made the larger fix safe. **Check what the written
  approach tells you to check, then re-decide the approach** — fourth time in a month a prescribed remedy
  needed re-costing (TASK-111, TASK-112, TASK-117).
- **The shipped test asserted the absence of the broken thing, and the broken thing passed it.**
  CR-L195's pin was `sql.Should().Contain("AS \"OrderCount\"")` — satisfied byte-for-byte by
  `as COUNT AS "OrderCount"`. It never executed the DDL. Its MSSql twin asserted `AS [OrderCount]` and did
  the same. Every DDL assertion now **executes** against SQLite and reads the created columns back out of the
  database, compared to what `GetPersistentViewSelectFields()` asks for rather than to a literal. Same lesson
  as the `b-chart` suite (2026-08-09): **assert the shape you want positively.**
- **Two tests changed classification by changing what they execute.** TASK-128's two
  `Persistent_aggregate_sort_*` were contract *pins* while their DDL was hand-written — they asserted a shape
  the generator could not produce, so no revert could touch them. Switching them to the generator (an
  acceptance criterion here) made both fix-dependent evidence. TASK-118 saw this in the opposite direction;
  the rule is that **classification follows what a test executes, not what it was written for.**
- **The fix landed partly in files no spec area covers, and `.map.yml` had predicted exactly that** — naming
  this task, and asking for a DECISION rather than a coverage fix. `ViewSelectSqlBuilder.cs` and
  `DataBase_View.cs` are in no area's globs, so the spec diff could not be evidence for the part of the
  change that lives there; a fix confined to those files would have produced a spotless diff. Left excluded
  and filed as TASK-208 (`assignee: human`) rather than silently widened — a note that gets quietly acted on
  stops being a decision. The residual silent-skip in `View.AddField` is TASK-207.

---

## 2026-08-12 — "Clear the cache" deleted the database — by default, and the default had no default

TASK-117 / SH-H006. With no `KeyPrefix` configured — the **default**, since `RedisSettings.KeyPrefix` is an
unassigned `string?` — two doors in `RedisCache` targeted every key in the logical database, including the
queued messages and pending jobs of the siblings that share the connection by design
(`Birko.MessageQueue.Redis`, `Birko.BackgroundJobs.Redis`, the Redis sync stores). `ICache.ClearAsync` promises
to clear *the cache*; the implementation was wider than its own contract. Both doors now refuse with
`WholeDatabaseDeleteException` before opening a connection, and `FLUSHDB` lives on
`RedisCache.FlushDatabaseAsync` — off the `ICache` surface. The generalised rule is in § Conventions above.
Split: **9 of 27** new tests fail on a surgical reintroduction. Six things worth carrying:

- **The finding named the loud door and the quiet one was next to it.** `ClearAsync`'s `FLUSHDB` is what the
  finding described — but `FLUSHDB` is admin-gated by StackExchange.Redis (measured by reflecting the shipped
  2.8.41: `Message.IsAdmin` is `true` for `FLUSHDB` and `KEYS`, `false` for `SCAN`/`DEL`), and
  `GetConnectionString()` never emits `allowAdmin=true`, which nothing in `Framework`, `Framework.Tests` or
  `Consumers` sets. So on a settings-built cache that branch **threw** rather than flushing. The door that
  destroyed data silently on every configuration was `RemoveByPrefixAsync("")` — `SCAN "*"` + `DEL`, neither
  gated — found while re-verifying and filed as *secondary*. It was primary. Two lessons: **a defect's
  reachability depends on the client library's own gates, not only on the code path**, and the ranking
  rationale ("the default path destroys and reports success") was right about the defect and wrong about which
  command did it. Both were recorded, then corrected.

- **The finding's preferred remedy was unimplementable, and the reason is worth more than the fix.** It asked
  for an unprefixed clear to delete "this cache's entries and leave other keys intact". That set does not
  exist: an unprefixed cache writes bare keys, so they are byte-for-byte indistinguishable from every
  sibling's, and two unprefixed caches on one database *are* the same key space. Every way to invent one was
  worse — an owned-key index needs a key name (the layout change the finding's option 2 was rejected for),
  costs a round-trip per write, and grows without bound because Redis expiry does not remove members; while
  scanning a made-up prefix finds nothing and turns the clear into a **silent no-op reporting success**. The
  option the task ranked *last* was the only one that is neither destructive nor a lie. **When a finding
  prescribes a remedy, check the remedy is possible before costing it** — third time in a fortnight (TASK-111
  rejected "resolve and quote", TASK-112 found the mapping already built).
- **The documented door was not the only door.** `RemoveByPrefixAsync("")` reached the identical
  whole-database delete by scanning `"*"` instead of `FLUSHDB` — same root cause, one function away, not in
  the finding. Fixed together through one resolver. Findings travel in packs, and the pack members are
  usually in the same file.
- **Widening the guard meant narrowing what it fires on.** Guarding "no `KeyPrefix` configured" would have
  refused `RemoveByPrefixAsync("user:")` on an unprefixed cache — bounded and legitimate. The guard is on the
  *resolved scope* (`"*"`), not on the configuration that produced it. A refusal must not fire on the case it
  was never about.
- **`verify-conventions` found the register-on-introduce gap, and its own step 0 is why.** This is the second
  instance of one guard (after `WholeTableWriteException`) and § Conventions recorded it only in SQL terms —
  precisely the TASK-111 lesson arriving again, twelve days later, in a different backend. The frozen
  checks 1–10 could not have caught it; the live rulebook sweep did. Check 5 then caught that a ticked
  criterion ("`FLUSHDB` not reachable from `ICache`") rested on construction rather than a test.
- **The close gate then found a one-character bypass of the new guard, and the split had to be re-derived
  three times.** `security-review` could not run (no `origin/HEAD`, and the production change is in a sibling
  repo no skill in this repo can diff), so the pass ran **inline** — which is the only reason the question
  *"can this guard be walked past?"* got asked. It could: the literal prefix went into a Redis `MATCH` pattern
  unescaped, so `RemoveByPrefixAsync("*")` resolved to `"**"` — non-null, past the emptiness check, and
  matching **every key in the database**. A `KeyPrefix` of `"*"` did it to `ClearAsync` via `"*:*"`. The same
  escaping fixed a latent read/write disagreement, since `GetFullKey` always wrote metacharacters as literals.
  Two things generalise: **when a review skill fails to resolve, run the pass by hand — the gate is not
  optional**, and **a scope guard's own test is whether a caller can widen the scope back**, not whether it
  fires on the reported input. The split went 5 of 13 → 5 of 16 → **8 of 25**; the first number would have
  understated the check by three tests and the fix by a whole defect. Final: **9 of 27**, after the review's
  findings added two more.
- **The regression suite for a destructive-clear defect was itself destructive.** The tests asserting a call is
  *not* refused must run past the guard, so they reached `GetDatabase()`/`GetServer()` — and pointed at
  `localhost:6379` they issued real `SCAN test:*` + `DEL` and `SCAN user:*` + `DEL` against database 0. On any
  developer box with a local Redis they were deleting live `user:*` keys, and
  `NotThrowAsync<WholeDatabaseDeleteException>` swallowed every trace. They now point at TEST-NET-1
  (`192.0.2.1`, RFC 5737, never routable). The tell was in plain sight and nobody read it: suite runtime went
  **36s → 800ms** once the connections stopped. **A "not refused" assertion is an instruction to execute the
  dangerous path** — give it somewhere harmless to execute, and treat a slow offline suite as evidence it is
  not offline.
- **A `NotThrowAsync<TSpecific>` assertion passes on every other exception.** `FlushDatabaseAsync_IsNotItself
  Refused` claimed to prove "the escape hatch opens" while asserting only that one exception type was absent —
  so it passed identically whether the flush worked, hit the admin gate, or never connected. Narrowed to what
  it can actually see, with the real property (the admin precondition) pinned separately and by measurement.

---

## 2026-08-12 — A rule field was executable SQL, and the second sink proved the first one's rule

TASK-111 / SH-H023. `RuleConditionConverter` made a rule's `Field` into the condition's **name**, and every
strategy interpolates that straight into `CommandText`. Measured against SQLite on a 3-row table, with rules
whose value matched nothing: `Rank OR 1=1 --` returned **3 rows of 3**, and
`Rank; CREATE TABLE Pwned (x INTEGER); --` **created the table** — from configuration data that
`docs/rules.md` advertises as a way to build "dynamic filtering from user-defined rules". Fields now resolve
against table metadata via new type-aware overloads (`ToConditions<T>`), which also fixes the ordinary half:
a `[NamedField("label_col")]` property emitted `WHERE Label = @p` and the database answered *no such column*,
so a remapped property could not be filtered at all. The standing rule is in § Conventions above.

Four things worth carrying:

- **The second instance is what turns a fix into a rule.** TASK-110 closed the identical defect on ORDER BY
  twelve days earlier and recorded its reasoning beautifully — in a commit message and a doc comment, which
  is exactly where the *next* sink's author will not look. Two sinks, one root cause, and no § Conventions
  entry between them. The shared `ResolveFieldNameIn` and the rule above exist so the third sink is a
  compile-time reuse rather than a rediscovery. **When a fix is the second of its kind, the deliverable
  includes the rule, not just the fix.**
- **The prescribed remedy was wrong, and the closed twin was the evidence.** The finding said "resolve
  **and quote**". Quoting would have broken working filters on PostgreSQL, where an unquoted DDL identifier
  folds to lower case — TASK-110 had already measured this and rejected it. Following the finding would
  have shipped a regression while closing a hole. Read what the twin decided before re-deciding it.
- **A test tripped over a second, unrelated defect, and the honest move was to not assert it.** The
  end-to-end OR-group check returned 0 rows where 2 were expected — SH-M128, already filed, different root
  cause (`ConvertGroup` wraps with `AndSubCondition`). Asserting the OR result would have had to encode the
  broken behaviour to stay green, which blesses it. The test uses an AND group and says why.
- **Full revert would have reported a fraction of the check.** Most of the new tests reference the new
  type-aware overloads and would not compile against the pre-fix tree, so a plain revert would have hidden
  them behind a build error — the TASK-204 trap arriving again. Reintroducing the defect *surgically* (one
  line in `ConvertLeaf`, every signature intact) gave a real split: **42 of 55**.
- **The split was then reported stale, and `/code-review` caught it.** The first recorded numbers ("34 of
  42", plus two mutually inconsistent totals) were taken *before* the security pass added four payload
  cases, and were carried by hand across three edits without being re-run. **A red-verify split expires the
  moment the suite changes** — re-derive it as the last step before reporting, never carry it forward. Two
  further defects in the fix came out of the same review: rules over a `[View]` type threw on the first
  call in a process (the resolver was registered only inside `LoadView`, while rule fields resolve at the
  caller — now a `[ModuleInitializer]`), and the "don't quote, for PostgreSQL" rationale was recorded in
  three places without noting that it covers the *column* and not the *table qualifier*.

---

## 2026-08-12 — One index it could not build took down six entities' read surfaces — and the fix leaked per request

TASK-204. A duplicate `(TenantGuid, OrderNumber)` pair made a later-declared UNIQUE index unbuildable, and
because schema-ensure runs lazily and sets `_initialized` only on success, the store never initialised and
**re-threw on every later operation** — reads included, on six entities in consumer Symbio, permanently. An
unbuildable index is now recorded (`IndexCreationFailures` / `OnIndexCreationFailed`) instead of thrown; the
two standing rules that came out of it are in § Conventions above. Four things worth carrying:

- **The read surface is what makes repair possible.** The old behaviour was self-sealing: you could not read
  the duplicate rows to delete them, because reading them ran the schema-ensure that refused. Degrading the
  index kept the door open, and the fix's own recovery test walks through it — read, delete the duplicate,
  re-init, index builds itself with no restart.
- **The fix had the same class of bug as the defect.** An append-only failure `List` on a **process-cached**
  connector, fed by a **per-store** init flag, grew one entry per HTTP request and re-raised its event each
  time. Measured 5 stores → 5 entries and 5 re-executed failing DDL statements. Lifetime mismatches between
  a cached collaborator and its per-instance gate are worth checking whenever you add state to a connector.
- **Only two of the original five tests were evidence.** The other three referenced the new API and so could
  not compile against the reverted fix — pins, not proof. Counting them as red-verified would have reported
  five-fifths confidence for two-fifths of a check.
- **Found by diffing the working tree, not by a failure.** This arrived as three modified files with no
  commit, no test and no task — the third such find in a week after TASK-197/198. Nothing in this repo knew
  it existed, and nothing would have.

---

## 2026-08-09 — Six fixes that were written but never committed — and the false premise that kept them there

A sweep of the sibling repos found six real fixes sitting in working trees or landed without their
aggregator commit. All are now committed with framework-side regression coverage: `TimeOnly` mapping
(**TASK-197**, `b0dec59`), the `.Date` predicate rewrite (**TASK-196**, `f3cdf99`, landed 2026-08-08 with
no tracking at all), and four in the `Birko\Web` bucket — `b-chart`'s span-aware time axis (`a2521ce`),
`FormControlComponent`'s `willValidate` guard (`5a94c59`), `BaseCrudPage._openEdit`'s pre-fill window
(`352e198`) and the `setChecked` page object (`69e0583`), with Playground coverage in `c285e48`.

The individual defects are in their task files. What generalises:

- **A false premise about tooling can quietly replace version control.** The four Web fixes were
  uncommitted because a consumer's `docs/birko-framework-fix-prompts.md` recorded, twice, that *"the
  framework repo has no git"* and reproduced the diffs as prose on that basis. All four packages are
  ordinary git repos (Components 165 commits, Shell 59, Core 53, Testing 2). For two days a consumer's
  docs folder was the source of truth for framework code, and Symbio's committed `wwwroot/app.js`
  shipped a bundle whose sources existed in no repository. Nothing was broken and nothing failed —
  the only symptom was a note explaining why it had to be that way. **Run `git log` before concluding
  a repo is unversioned;** the cost of being wrong is invisible until a restore.
- **A polyrepo fix that stops at two commits looks finished.** `.Date` had its production fix and its
  regression suite, both excellent, and no aggregator commit — so no task, no `pr:` sha, no spec regen,
  and nothing in this repo knew it existed. It was found by diffing sibling `git log` against this
  repo's HEAD, which is now the only reliable way to notice: the third commit is the one with no
  compiler or test to demand it.
- **"We enumerated what this will break" was not true.** `TimeOnly` was on neither TASK-112's
  CLAUDE.md note nor TASK-150's list of remaining unmapped types, and it is the one that reached a
  consumer. An inventory of what the *mapper omits* is worth less than an inventory of what *consumer
  models declare* — grep the consumer trees, don't reason from the dispatch.
- **A wrong finding id survives every check a compiler can make.** The `TimeOnly` code cited SH-H038,
  which is an unrelated ElasticSearch reindex finding; it came in with the working-tree comments and
  was carried into two commit messages before anyone compared it to the register. It points every
  "which findings are closed" sweep at the wrong defect.
- **Two regression suites passed against the wrong thing, in opposite directions.** The `b-chart`
  checks set `type: 'line'` via `setOptions` — but `type` is an *attribute*, so the default **bar**
  renderer ran and its thinned category labels (`"0"`,`"3"`,`"6"`…) satisfied a "no label is a clock"
  assertion; three checks passed against a chart that was never a line chart. Assert the shape you
  want **positively**, never the absence of the broken one. And the `willValidate` checks used only
  `b-input`, which reports no validity flag while disabled, so they passed with the fix reverted — the
  throw needs `b-select`/`b-textarea`. **One representative is not a suite**, and picking the wrong one
  gives a green run over a live crash.

---

## 2026-08-08 — Five CLR types that mapped to no column at all — and the mapping that was waiting for them

TASK-112 / SH-H037. A `[Table]` model with a `long`, `short`, `double`, `float` or `byte[]` property got a
`CREATE TABLE` **without that column**: the value was dropped on every save and read back as the type's
default, with no exception and no log entry. `decimal` *is* mapped, so money was safe — which is precisely
why it survived; what vanished were identifiers, measurements and blobs. Five new `AbstractField`
subclasses and their dispatch arms fix it, and an unmappable type now throws instead of disappearing (the
standing rule is in § Conventions above).

**⚠ Consumers: this can break a running deployment.** A consumer whose model already carries a `long` has a
live table with no such column. Adding the mapping means their DDL and their live schema now disagree, and
a read will *fail* rather than silently return zero. Migrating those tables is deliberately out of scope —
it is a consumer decision. The same applies to any model with a property the mapper still cannot express
(`char?`, `TimeSpan`, `DateTimeOffset`, collections): those now throw at table load where they previously
loaded fine minus a column. `[IgnoreField]` / `[NotMapped]` is the opt-out.

Four things worth carrying past this mapper:

- **The finding was right and its cost model was wrong — check both.** The task called the per-provider type
  mapping "the bulk of the work". All four `ConvertType` implementations **already** had `Int16` / `Int64` /
  `Single` / `Double` / `Binary` arms emitting exactly the requested types, `AddParameter` binds untyped, and
  `ModelMap<T>` does no type dispatch at all. The mapping had been built for a `DbType` the dispatch could
  never produce. Scope went from four providers to one method plus five small classes; following the written
  approach would have meant a large pointless change.
- **A test that builds the object under test by hand cannot witness a dispatch fix.** Step 6's first run had
  **all 15** per-provider DDL tests passing with the fix reverted — they constructed `new LongField(...)`,
  and the field classes survive a revert that only touches `CreateAbstractField`. They were pinning the
  providers' `ConvertType` contract while looking like evidence. Driving `DataBase.LoadTable(typeof(Model))`
  instead took the provider suites from 0 → 15 failing, and the total from 28 → **43 of 52**.
- **Fixing an inert defect is cheaper than filing it.** SQLite mapped `DbType.Single` → `INTEGER`, grouped
  with the integral types — the identical mistake PostgreSQL and MSSql had both already fixed under CR-H087.
  It was unreachable because nothing could produce a `Single` field; the moment `float` mapped, the reference
  and test provider would have been the one declaring a float column as an integer.
- **A silent skip and a wrong answer are the same bug.** `char?` was never in this task's scope and is still
  unmapped — but the fail-fast changes it from *silently dropped* to *reported*, which surfaced a latent
  instance of the very defect being fixed. Pinned by a test and specced rather than quietly mapped.

---

## 2026-08-04 — Birko.Web: a cascade invariant that needed asserting twice, and two half-fixes

A review of what landed in the `Birko\Web` bucket over 2026-08-02…04. Three shipped fixes, one in flight; the
per-component detail is in `Birko.Web.Components`/`.Shell`'s own CLAUDE.mds. What generalises past the web
tree:

- **A style invariant that must hold in both trees needs a rule in both sheets.** `[hidden] { display: none
  !important }` now sits in `reset.css` *and* in `BasePage.styles` — `BasePage.styles` is adopted into a
  shadow root and `reset.css` styles the document, so neither reaches the other. The UA's `[hidden]` rule
  ties on specificity (0,1,0) with any class selector, so an author `display` declaration silently un-hid an
  element the code believed was gone: it shipped a four-week date range recorded as **one day**, with a
  success message, under a fully green suite. `!important` because a specificity bump only outranks the
  selectors that exist today. **Assert computed style, not the attribute** — an attribute assertion was green
  throughout the original defect.
- **Two layers sizing themselves in different viewport units is a defect even when both units are correct.**
  `BCoreAppShell` sized itself in `dvh`; `reset.css` kept `body { min-height: 100vh }`. `vh` is the *large*
  viewport, so on Android Chrome in a tab the body was taller than the shell by exactly the URL-bar height
  (56px), giving dead scroll that dragged the bottom nav behind the system bar. Neither declaration is wrong
  in isolation; the disagreement is the bug. And it **cannot be reproduced headlessly** — with no retractable
  chrome `vh == dvh` — so the guard asserts the declaration and labels itself as not a reproduction.
- **A regression test the fix's own revert cannot break is not evidence.** Two of the three fixes shipped as
  half-fixes for exactly this reason. `b-segmented`'s touch floor cited a 44 × 44 target and floored only
  *height*, and the test asserted height; the consumer's suite ran a locale whose labels all cleared 44px
  from padding alone, so no label short enough to fail existed. Reviewing the in-flight
  `Surface.alsoMatches` change found the same shape: its "first match wins" check passed with the fix
  reverted, because the fallback chain's last resort is `surfaces[0]` — the same answer it asserted. Both are
  fixed and red-verified (3 of 6 nav checks now fail on revert, up from 2).
- **A shared component's regression test belongs in the framework, not only in the consumer that reported
  it.** The half-floor's only coverage lived in the consumer for two months, which is how a single-locale
  suite was able to bless it. The framework check now includes the inverse case (a *fine* pointer stays
  dense), since a fix that floored every pointer type would have passed the original assertion and silently
  resized every consumer.

---

## 2026-08-03 — A tenant-scoped sync that only filtered its writes — and deleted other tenants' rows

TASK-113 / SH-H050+H051+H052, three findings with one root cause. `TenantSyncProvider.ApplyTenantFiltering`
wrapped `CanSaveToLocal`/`CanSaveToRemote` and **said so in its own XML doc** — *"only modifies save filters,
not fetch predicates"*. Everything else followed from that sentence being true: every tenant's rows entered
`localDict`/`remoteDict`, so a preview under tenant *t* enumerated and version-hashed another tenant's
entities, their guids went into the knowledge store, and the `SyncAction.Delete` arm — the one arm that
consulted no predicate at all, unlike Create/Update/conflict-resolution — **deleted them**. The tenant term
now goes on the fetch predicates and one `ResolveTenantScope` answers "which tenant" for the whole run. The
two standing rules this produced are in § Conventions above; four things worth carrying past this provider:

- **A silent no-op beats a wrong answer only if someone notices.** The worst of the three was the *documented*
  call shape: `SyncAsync(new TenantSyncOptions { TenantGuid = u })` from a background job with no ambient
  tenant keyed knowledge to *u* while `if (_tenantContext.HasTenant …)` installed **no write filter at all**,
  copying every tenant's items into both stores. The configuration the docs recommend was the one that failed
  hardest, and it reported success.
- **Widening the guard's reach meant narrowing what the API accepts.** Ambient *t* plus an explicit *u* now
  **throws** instead of resolving by precedence, and a tenant-scoped entity with no tenant anywhere throws
  instead of syncing everything. From first principles the explicit option is the more specific instruction
  and should win — rejected, because that is code running in *t*'s scope reaching *u*, the same shape as
  SH-H048, and a silent winner makes it unobservable. The deliberate cross-tenant caller says so out loud.
- **A refusal must not fire on the case it was never about.** The missing-tenant throw applies **only** to
  entity types that declare `TenantGuid`. This provider legitimately serves models without one — two
  pre-existing regressions use exactly such a model — so an unconditional throw would have broken working
  behaviour rather than closing a hole. Fail-closed still has to know what it is closing.
- **The tests that passed before the fix are the informative ones.** 14 of 37 failed on the revert;
  `Sync_DoesNotCopyAnotherTenantsRowsIntoTheLocalStore` passed, because the write filter was the single path
  the old code *did* scope. Recorded as a contract pin, not as evidence — a pin logged as proof is how the
  next reader concludes a fix was verified when it wasn't.
- **The review found a defect in the fix, and then the revert found a defect in that fix's test.**
  `code-review` caught that scoping the fetch predicates wrote them back onto the **caller's**
  `SyncFilterOptions`, so the per-tenant admin loop — reusing one instance, the shape the README had just
  blessed — would carry `t1 && t2` on iteration two and silently sync nothing (fail-closed, so it would have
  read as "tenants stopped syncing", never as a leak; third time this file has been bitten by writing to a
  caller-owned object, after CR-M168). Its regression test then **passed the pre-fix revert**: asserting only
  the loop's *end state* ("both tenants present") cannot distinguish two correctly-scoped iterations from one
  unscoped iteration that copied everything. Asserting after *each* iteration fixed it. **Re-run step 6 when
  a later step adds a check** — a test written to pin a fix is not automatically evidence of it.

Also: `/specs regen` for `tenant-isolation` deleted three scenarios that **asserted the defects** as shipped
behaviour (`Both stores are read across all tenants`, `Deletes bypass the save predicates entirely`, `A
caller-supplied TenantSyncOptions is mutated in place`) — the ordering constraint the spec harvest warned
about, arriving exactly as predicted. And the `shaped-by` evidence pass **cannot run from this repo at all**:
every `tenant-isolation` source glob points into a sibling repo, so no task's `pr:` sha resolves under
`git show` here. That is true of every area in this aggregator's spec tree, not just this one.

---

## 2026-08-02 — The tenant guard was on a transport, not on the tenant — and its own correction was wrong

TASK-118 / SH-H048. The guard shipped on 2026-07-28 compared one hard-coded `X-Tenant-Id` header against the
JWT `tenant_id` claim. Every other door was open: `TenantQueryStringKey`, `TenantRouteKey`, both
custom-resolver hooks, `SubdomainTenantResolver`, and — the quiet one — a **renamed**
`TenantMiddlewareOptions.TenantHeaderName`, which made the guard stop working with no error on a deployment
that looked correctly configured. A caller authenticated in tenant A reached tenant B's reads *and writes*
with their own permissions intact, and nothing failed or logged. Both resolving middlewares now publish their
result as a `ResolvedTenant` and the guard checks that, so a source added later is covered without editing it.

Four things worth carrying past this middleware:

- **A correction to a finding can be the thing that's wrong.** Both the filed finding and this task instructed
  the fix to record that "no `RouteValues` tenant source exists". It exists — `TenantMiddleware.cs:111-120`.
  Following the correction would have deliberately left a live, unguarded source out of a security fix. The
  usual step-3 failure is a finding that overstates; this one *understated*, via its own verification pass.
  Re-verify the corrections too, not just the claims.
- **Where the resolution travels decides whether the guard fails open.** Reading the resolved tenant off
  `ITenantContext` covers every source and is simpler — and would fail open, because `UseTenantMiddleware`
  binds its context from the root provider (SH-H049) while the guard resolves one per request, so under
  `AddTenantContextScoped()` they are different objects and the guard sees no tenant. It goes on
  `HttpContext.Items` under a **fixed** key: `TenantContextKey` is configurable, and a guard keyed on a
  configurable name is defeated by the same class of config change as the hard-coded header constant was.
- **Widening a guard can narrow it.** Replacing the literal `X-Tenant-Id` check with the resolved-tenant check
  would be cleaner and would have been a *coverage regression* for any app that never wired a tenant
  middleware but reads the header in its own code — the premise the original guard was written on. Kept both.
- **The revert reclassified one of the tests.** `SystemScopeToken_CannotAddressARealTenant` was filed as a
  contract pin and failed on the step-6 revert: it reaches the victim through the query string, so it was
  never pinning old behaviour. Split: **9 of 16 failed**, 2 more don't compile pre-fix, 7 genuine pins. The
  guard had also shipped with **zero tests** — this is its first suite.

---

## 2026-08-02 — Shadow depth per theme, and the generator drift that had been running for two days

Started as a question — *should shadows be distinguishable on dark / neon / inverse?* — asked while trying
the new global theme switcher in `Birko.Web.Playground`. Measuring rather than eyeballing answered it and
turned up two defects and a process hole.

**The scale, not the depth, is the contract.** `sm`→`lg` on the dark themes were already fine: they raise
alpha from light's 0.05–0.1 to 0.3–0.6 and measure on par with light. But **`dark`/`neon`/`inverse` had
never overridden `--b-shadow-xl`**, so it fell through to the light `:root` value (0.1/0.04) and measured
**7 / 4 / 9** against those themes' own `--b-shadow` at **13 / 10 / 15** — the ladder inverted at its
deepest rung, and `xl` is the level *every* overlay uses (`b-modal`, `b-drawer`, `b-confirm-dialog`,
`b-command-palette`, `b-tour`). Now 33 / 25 / 37. `finstat` had the same inversion one rung lower
(`md` > `lg`, from a 1:1 mapping to the legacy `@box-shadow-preset`); where a brand mapping contradicts the
ladder, **the ladder wins** — `md` and `xl` still map 1:1.

Three things worth carrying past shadows:

- **A metric that is too narrow invents defects.** Judged on peak pixel, finstat's `xl` looked broken too.
  It isn't: it is deliberately wide and diffuse (`0 20px 70px -25px`), reads as the theme's deepest level,
  and only measures a low peak. Switching to *ink* (delta integrated down the column) cleared `xl` and kept
  `lg` condemned. Assert the ordering; the absolute number is decoration.
- **A question can be correctly closed with "no change".** `dark`/`inverse` set `--b-bg-secondary` ==
  `--b-bg-elevated`, so a `b-card` has zero surface step — which sounds like a defect until measured: the
  card edge reads at **26 / 23** against light's **22**, because the 1px border does the work. Nothing
  changed, and a permanent check now guards the property that made "no" the right answer.
- **Some defects have no DOM to assert against.** `--b-shadow-*` has no element, no ARIA, no geometry, so
  `verify.mjs` and every in-page smoke suite are blind to it *by construction*. It has to come off rendered
  pixels — screenshot, hand the PNG back into the page, sample a canvas. Now a permanent group in the
  playground's `device-fix-check.mjs` (63 checks, up from 47), verified to fail by reverting both fixes.

**The process hole is the more valuable find.** `verify` was **already red before any of this work**:
`c97d9bd` and `e07f9d3` had written real fixes straight into the *generated* CSS — the four dark
`--b-color-*-light` tint fixes and `--b-split-detail-sticky-top` — so `generate` would have deleted them,
and did, until they were restored and recovered with `extract`. That recovery exposed a live bug nobody
could see: the **Avalonia dark dictionary was still serving the light pastel tints** (`#DCFCE7`/`#FEF3C7`/
`#FEE2E2`/`#CFFAFE`) under near-white text — the very defect the web side fixed on 2026-08-01 — because
AXAML is generated from `tokens.json` and agreed *perfectly* with a stale source.

- **`verify` answers "does the output match the source", never "is the source still true".** A green run is
  evidence of consistency, not correctness. It flagged the two CSS files and passed the AXAML that was
  actively wrong.
- **Only the CSS has ever drifted, and only the CSS lacked a banner.** Every AXAML dictionary opens with
  `AUTO-GENERATED … DO NOT EDIT`; `tokens.css` opened straight into `:root {` and `dark.css` opened with a
  prose "how to use this theme" comment that reads exactly like a hand-authored file. All five sheets now
  carry the banner (in `Sheet.prologue`, so the verbatim round-trip keeps it with no emitter change), with
  `CssParityTests.Every_sheet_declares_itself_generated` per sheet.
- **The banner is a human signal; the gate is CI, and there was none.** `tokens.json`, the CSS, the AXAML
  and the parity suite live in **four separate repos**, so no single checkout can run the gate — which is
  exactly why an editor's diff, review and test run never mention `tokens.json`. A `token-parity` workflow
  now exists in **all four**: a gate that only fires on the source cannot catch an edit made to the output.

---

## 2026-07-30 — `b-button`: the form story was already decided — the button had just been left out

Third gap under STORY-052 (framework `TASK-107`), from Reps stopping **before** converting 69 buttons because
reading the component first found two silent regressions. Shipped: `--b-button-padding-y` / `-x` (no size
reached a mobile tap target, and the consumer could not fix it from outside without hijacking the button's own
`gap`), and form participation via `type` (`button` default, `submit`, `reset`).

Three things worth carrying:

- **Check whether the "open question" is already answered before you decide it.** This arrived as a three-way
  policy choice — `ElementInternals` vs a synthetic submit vs documenting it away. The catalogue had settled
  that a day earlier: `FormControlComponent` (`formAssociated` + `attachInternals`) already backs **15**
  controls, and `b-button` was the only member of the family still on `BaseComponent`. What looked like a
  design decision was a three-override omission. Read the family before writing the policy.
- **Where a default is contested, the call sites decide it.** From first principles `type` should default to
  native's `submit` — defaulting to `button` preserves exactly the silent-nothing-happens bug that raised the
  ticket. One grep overruled it: Presenter has five `b-button`s in a `<form>` whose `submit` listener does
  something *different* from the buttons' own click handlers, so a native default would fire two actions on
  one tap. Symbio has 102 files of `b-button` and no `<form>` at all. Opt-in it is — and the reasoning is
  written down so it is not "fixed" later by someone reasoning from first principles again.
- **Expose the knob, not the policy** — the same line taken on `--b-card-shadow`. A `pointer: coarse` media
  query inside the component would have fixed every consumer with no opt-in, which is precisely the problem:
  it re-renders apps that did not ask (a desktop back-office on a touch laptop reports `coarse`) and makes a
  component's size depend on the input device rather than its design. The consumer writes the media query.

Also: the origin task's premise (`--b-space-md` ≈ 44px, from Reps' own `.btn`) **did not survive
measurement** — `b-button` fixes its font at `--b-text-sm` with a tight line-height, so it measures 32px →
39px → 46px across `sm`/`md`/`lg` padding, and `--b-space-lg` is the rung that clears 44. The numbers live in
the smoke check names rather than in a pass/fail against a magic constant.

## 2026-07-30 — `b-card`: two additive options, one refusal, one deferred framework-wide decision

Second gap under STORY-052, from Reps adopting `b-card` (framework `TASK-105`). Shipped: a `padding="md"`
rung (the scale skipped it although `--b-space-md` exists and the card's own header pads with it) and
`--b-card-shadow` defaulting to `var(--b-shadow-sm)`, so a consumer can flatten one card without
neutralising `--b-shadow-sm` for everything else in scope. Both additive; Reps has opted into neither and
measures byte-identical.

The parts worth carrying past the component:

- **A gap can be correctly answered with "no", and the "no" is the deliverable.** A `layout`/`gap`
  attribute on `b-card` was rejected: a card is chrome, how its contents stack is the contents' business,
  and the need is not card-specific — the same stack is wanted in three *non-card* Reps surfaces, so a
  card-scoped answer helps none of them. The bar this repo's backports have met is *things a consumer got
  wrong or would rediscover the hard way*; a flex column is neither. Recorded with its reasoning in the
  task so it is not re-proposed as if unexplored.
- **Don't settle a framework-wide question as a side effect of a component tweak.** The refusal leaves a
  real complaint standing — "I cannot style into a shadow root" — whose platform answer is `::part`, which
  today appears in exactly one component (`b-sidebar`). Whether the catalogue commits to it is an API
  decision (an exposed part is a selector consumers write; renaming it breaks them silently at runtime),
  so it is filed as **TASK-106** in `tasks/_loose/` next to TASK-059, and no parts were added.
- **Assert against the live token, not a px literal.** The consumer check compared card padding to a probe
  carrying `var(--b-space-lg)`. Just as well: it computes to **14px**, not 16px, because the Birko reset
  sets `html { font-size: var(--b-text-base) }` = 14px, so every `rem` in the token scale resolves against
  a 14px root. A literal would have failed for the wrong reason — and would have kept passing if the scale
  were ever rescaled.
- **A back-compat check is only worth something if the fix-dependent ones can fail.** Removing both changes
  and re-running took the suite to 126/131: exactly the five fix-dependent checks broke, and the five
  back-compat ones stayed green. Without that split they would just be restatements of the fix.

## 2026-07-30 — `b-chart` small-chart axis, and a new home for gaps consumers find in the catalogue

Reps reported that `b-chart` reads busy at 90–150px — the sizes its Progress surface is entirely made of.
Fixed in the component (`Birko.Web.Components`, framework `TASK-104`; per-component detail in that repo's
CLAUDE.md): the y-tick count now follows the plot height (`tickIntervalsForHeight`, capped at 5 so the default
300px chart is unchanged) or an explicit `yAxis.ticks`; tick values snap to 1/2/2.5/5×10ⁿ (`niceScale`);
`showLatestValue` is a top-level option instead of something you could only reach by opting into `realTime`.

Three things worth carrying past this component:

- **A "label overlaps X" report is a z-order question before it is a coordinates question.** The write-up
  named the label's x coordinate, a halo shipped on that reading, and the screenshot of the real surface then
  showed a bar painted straight *through* the text — the label was emitted with its line, before the bars.
  Placement was never wrong.
- **Only the real surface found it.** The playground proved the component correct and the smoke was green;
  the defect needed a bar tall enough to reach the threshold, in the consumer's own data. Finish verification
  in the surface that reported the problem, not in the harness.
- **Decouple what varies for different reasons.** Deriving the *band* from the height-derived tick count made
  a 90px chart round an 11 357 peak up to 20 000 and draw its bars at 57% of an empty plot. The band is now
  rounded at a fixed density and only the labels thin out, so the same data lands on the same band at every
  size — same shape as the ribbon lesson that the scaling decision must not read the applied layout.

Tracking: **STORY-052** under EPIC-016 is the new home for gaps a consumer hits while *adopting* an existing
component — distinct from STORY-037/038, which are closed ledgers of capabilities moved upstream. The two have
opposite acceptance tests: a backport is done when the consumer can delete its copy, an adoption gap is done
when no consumer needs a fork or a special case.

## 2026-07-30 — `docs/specs/` exists: 25 capability specs harvested from code, and the 865 findings that fell out

`docs/specs/` now holds **25 cross-cutting capability specs** — 736 SHALL requirements and 2,426
Given/When/Then scenarios, generated from 648 source files at code HEAD `f3ac675`. **Spec bodies are
generated, not written**: `/specs regen` overwrites them, so a wrong statement is fixed by fixing the code or
the map, never by editing the `.md`. `docs/specs/.map.yml` (capability → source globs) is the only
human-owned file in that directory. Scope is deliberately **aggregator-only** — cross-cutting contracts
spanning several `Birko.*` sub-repos, with globs reaching out via `../Birko.X/...`; per-sub-repo
`docs/specs/` trees remain follow-up work, and 64 single-repo projects are named in the map's explicit
out-of-scope block so their absence is a decision rather than a silent gap.

**Areas include their backend implementors, not just the interface**, wherever the contract's whole point is
cross-backend conformance. That is a direct consequence of this family's bug history: the empty-`IN` and
dropped-ElasticSearch-clause defects were per-provider *divergence*, which a contract-only spec cannot see.
The uncapped sweep vindicated it — `RefreshAsync` validates its view name on ElasticSearch and silently
no-ops on the other four backends; MySQL inherits a `CREATE INDEX IF NOT EXISTS` and a table-less
`DROP INDEX` that it does not accept.

**Specs record actuality, defects included — which is what makes them find things.** Harvesting turned up
**865 findings (57 high)** under `tasks/EPIC-014-code-review-remediation`, with `SH-*` ids and one story per
severity mirroring the `CR-*` sweep — **STORY-051** (high, 11 tasks pre-created for the verified subset),
**STORY-053** (medium), **STORY-054** (low), **STORY-055** (the three unrated areas, whose findings were
swept but never written down). Distinct provenance from the `CR-*` audit, so nothing renumbers. Confirmed by
hand: `Pbkdf2PasswordHasher.Verify`
returns **`true` for any password** against a `PBKDF2-SHA512:600000::` column (empty string is valid Base64,
so the CR-M233 guard never fires and `FixedTimeEquals` compares two zero-length spans); a null or
silently-dropped filter renders **`DELETE FROM "T"`**; `long`/`double`/`float`/`short`/`byte[]` properties map
to **no column and never persist** (`decimal` is mapped, so money escapes); the tenant write guard compares a
**caller-settable** `item.TenantGuid` instead of the stored row; and ORDER BY keys are interpolated verbatim,
reachable via `OrderBy<T>.ByName(string)`. Note the ordering constraint this creates: **the specs currently
document these defects as shipped behaviour**, so any fix must be followed by a `/specs regen` of its area
with the spec diff reviewed — that diff is the fix's evidence.

Three rules worth keeping beyond this exercise:
- **A spec that silently picks a side is wrong.** `store-crud-contract` specced `Destroy()` with its
  destructive implementation meaning while the interface doc says "releases all resources" — but the
  *disagreement* was the defect, and recording only one side hid it. Where code and its own documentation
  contradict each other, spec both.
- **Verify before filing.** Of the 15 high findings checked by hand, 12 held exactly and **3 needed their
  scope corrected** — one named the wrong trigger entirely (the `IsNegated` claim: the unresolved-field
  branch returns *before* the negation, so only the non-string path degrades to match-all). Filing all 57
  unverified would have put three misleading tickets into EPIC-014.
- **Structured-output bounds silently shape results, in both directions.** A `maxItems: 8` on the
  finding array made 22 of 25 areas return exactly 8 — hiding roughly 90% of what was found, and looking like
  data rather than a ceiling. Later a 600-character per-item limit made one area fail its schema five times
  and be dropped entirely. A bound that is too small does not truncate a list, it loses the agent; make
  agents report exhaustion explicitly and treat a suspiciously round number as a cap, not a count.

## 2026-07-29 — Ribbon overflow: the ribbon body scales, it does not scroll — delivered in both skins

A field report — on a narrow window the ribbon shows fewer commands with no way to reach the rest — turned
out to be true in **both** skins, failing differently. `Birko.Xaml.Avalonia`'s `Ribbon` clipped its tab strip
*and* its groups row with no `ScrollViewer` at all. `b-ribbon` had working tab-strip chevrons but its panel
was `overflow-x: auto` with `scrollbar-width: none` and no buttons — scrollable in theory, invisible in
practice, so an overflowing group was unreachable by mouse. Its tab arrows also only re-evaluated on `scroll`
and on re-render, so narrowing the window left the arrow hidden while the tabs overflowed.

The **standing design rule** this establishes, recorded here because it constrains all future ribbon work:
the ribbon *body* **resizes, it never scrolls.** Office degrades each group `Large → Medium → Small → Popup`
in an author-declared priority order (`scalingPriority`), collapsing a whole group to one chunk button with a
full-size flyout rather than moving commands offscreen. A scroll offset destroys the spatial memory the ribbon
exists to provide ("Cut is top-left of Clipboard") — the exact failure the ribbon was invented to fix over
Office 2003's toolbars. The `»` overflow chevron *is* an Office pattern, but it belongs to **toolbars**
(Fluent `CommandBar`/`OverflowSet`), not the ribbon body. **Ribbon tabs are the deliberate exception** and do
scroll, as in Office Web / Fluent.

**Delivered (TASK-097 → TASK-100).** Both skins now scale: `Large` → `Medium` → `Small` → `Popup` (the whole
group as one chunk button with a flyout), plus a **compact** chunk that drops the group name at the extreme.
The groups row has **no scroller in either skin**; only the tab strip scrolls. `RibbonScaling` in
`Birko.Xaml.Core` owns the policy and `b-ribbon`'s `ribbon-scaling.ts` mirrors it, with the playground smoke
asserting the *same numeric table* as the C# unit tests so the two cannot drift. Default look is `Medium`
(what both skins already rendered, so no consumer's ribbon changed height); `Large`/`Small` are opt-in.

Two model-level decisions worth knowing beyond the ribbon:
- **`MinSize` is a preference, not a guarantee** — breached least-important-first rather than letting the row
  overflow. Unreachable commands are worse than a group being less legible than its author wanted.
- **The scaling decision must never be a function of the applied layout**, or it oscillates at a boundary.
  Proven the hard way: while the groups row still had a scroller, the scroll chevrons' hysteresis fed back
  into the width being scaled against and the same window width resolved differently depending on drag
  direction. Removing the scroller fixed it with no other change.

**The accessibility round found more than the layout round did (2026-07-30), and every defect was in a
control whose behaviour was already correct and tested.** The XAML skin was, in effect, unusable without a
mouse: **no ribbon button had an accessible name** (Avalonia derives one from `Content` only when it is a
*string*, and a ribbon item's content is a panel — so a screen reader was handed `"Avalonia.Controls.StackPanel"`,
or the bare glyph at `Small`); there is **no focus visual on `Button` anywhere** in the skin, which faked two
"Tab is broken" reports before anyone suspected styling; `Rebuild()` **destroyed focus**, so activating a tab
by keyboard threw the user out of the ribbon; and **arrow navigation did not exist at all**, while `b-ribbon`
had it in both the tab strip and the panel. `b-ribbon` had every one of these right — hence the rule now in
`Birko.Xaml.Avalonia/CLAUDE.md`: **when porting a web component, port its ARIA discipline too.** The XAML
equivalents (`AutomationProperties.Name`, `AccessibilityView.Raw`, an automation peer) all exist, and none of
them are automatic. The missing focus visual is framework-wide and is tracked as **TASK-103**.

Two lessons that generalise past the ribbon:
- **A non-empty accessible name is not a criterion.** `Content.ToString()` satisfies it, so the first version
  of that test passed with the fix removed. Assert the name is a string the *user* would recognise.
- **Some criteria cannot be signed off by hand, and saying so beats a false tick.** "An open flyout closes
  when its group is promoted" was ticked with no implementation behind it, and the manual step could never
  have caught that: dragging a window edge is a click outside the flyout, and snapping or moving it between
  monitors dismisses popups too. Three causes, one observation. Only a headless resize isolates it.

Review found five defects the automated suites had missed, four of them one species — **state that did not
survive a re-render** (an imperative CSS class wiped by a synchronous morph; chevron visibility that changed
*layout*, letting a tab swallow the click; a tab-strip scroll offset discarded by `Rebuild()`; flyout wiring
applied only in `onUpdated` while the measure pass re-rendered). The fifth was subtler and is now a documented
Avalonia gotcha: **measuring an `IsVisible = false` control yields zero**, so a panel that hid its
alternatives before measuring them under-degraded and clipped its last group — while the tests, which asserted
the *decision* rather than whether the row *fits*, stayed green. Per-skin detail lives in the two sub-project
CLAUDE.mds. Remaining Avalonia parity gaps are tracked as TASK-101 (pinned / temporary-reveal) and TASK-102
(narrow fallback — `b-ribbon` has a hamburger, the XAML ribbon has never had one).

## 2026-07-29 — Per-theme AXAML dictionaries — Avalonia themes are opt-in like the web ones

Themes were opt-in on the web (one CSS file each, linked + `registerThemes`) but all-or-nothing on
desktop: one 36 KB `Tokens.axaml` held all four `ThemeDictionaries`, and `BirkoTheme.axaml` pulled the
lot. `Birko.DesignTokens` now emits **one file per theme** — `Themes/Tokens.{Light,Dark,Neon,Finstat}.axaml`
plus a shared `Tokens.Brushes.axaml`, with `Tokens.axaml` kept as a back-compat aggregate merging all
five (existing consumers unaffected). New `BirkoTheme.Core.axaml` ships light+dark; extra themes are
merged per file. Core+extras is ~43% lighter than all-in (23 KB vs 41 KB).

Three Avalonia behaviours were spike-verified first and are now pinned by `ThemeCompositionTests`,
because the design rests on them: `ThemeDictionaries` entries **do** resolve from *merged*
dictionaries (so the split is possible at all); an omitted custom variant degrades to its
`InheritVariant` (so Neon/Finstat are safely omissible); **`ThemeVariant.Dark` has no
`InheritVariant`**, so a light-only app resolves *nothing* under OS dark mode — which is why core is
light+**dark**, not light alone.

Themes are **detected, not listed twice.** Each generated dictionary declares
`<x:String x:Key="BThemeId">` naming itself, and `AvaloniaThemeManager.DetectThemes(IResourceNode)`
reads it, so `Available` is derived from what was actually merged and the switcher can never offer a
theme whose tokens are missing. Presence probing cannot do this — an omitted variant inherits
silently and would answer anyway; only a value that names its dictionary distinguishes the cases.
This is the fix for the drift that bit the web side, where CSS-linking and `registerThemes` are two
lists nobody reconciles.

Also, while regenerating: **`tokens.json` was stale and `CssParityTests` had been red on main.**
Generated CSS had been hand-edited — `--b-color-danger-text` (a WCAG contrast token, all four
sheets), an AA-darkened finstat `--b-text-secondary`, `--b-modal-width-xxl`, `--b-modal-full-inset`,
`--b-drawer-width-xxl`, `--b-input-font-size` — so `generate` would have silently deleted all of it.
Recovered with `extract` (folds the live CSS back into the source and self-checks the round-trip);
CSS is byte-identical again and the AXAML now carries those tokens too. `verify` gained an **AXAML**
drift gate (it was CSS-only, so six generated dictionaries would have been unguarded). Three
`ShellChromeTests` were also converted `[Fact]`→`[AvaloniaFact]`: they built an `AvaloniaThemeManager`
with no `Application` and only passed when an earlier test happened to leave `Application.Current`
set.

Both gaps are now closed at the mechanism level rather than just fixed:
- **`AxamlParityTests`** gates the six generated dictionaries from the *suite* (each must equal what
  tokens.json regenerates, plus a check that `Themes/` holds exactly the generated set so a dropped
  dictionary can't linger). The CSS always had a suite gate; AXAML had only the `verify` CLI verb, and
  nothing runs a CLI verb by itself — which is precisely how the CSS drift went unnoticed. Verified to
  actually fail by perturbing a generated file.
- **Every one of the 32 Avalonia test classes now passes in isolation**, so order-dependence can no
  longer mask a broken test. Swept the whole suite for the same ambient-`Application` pattern; the
  five remaining plain `[Fact]`s are genuinely app-independent (pure VM/service logic).

Tests: `Birko.DesignTokens.Tests` 42 (was 18 green / 12 red), `Birko.Xaml.Avalonia.Tests` 144,
`Birko.Xaml.Core.Tests` 41.

## 2026-07-28 — X-Tenant-Id must agree with the JWT tenant claim

`Birko.Security.AspNetCore` gained **`TenantHeaderClaimGuardMiddleware`**, wired via
`UseBirkoTenantHeaderGuard()`. `HeaderTenantResolver` parsed `X-Tenant-Id` with no comparison to the
`tenant_id` claim — and *cannot* compare, because `TenantMiddleware` runs before `UseAuthentication()`, so
`context.User` is unpopulated there. In a typical app the header and the claim feed **different** consumers
(repository tenant scoping follows the header, permission resolution follows the token), so a caller could
authenticate in their own tenant, send `X-Tenant-Id: {victim}`, keep their home-tenant permissions and point
every tenant-scoped read **and write** at another tenant. Hence a separate post-authentication step, placed
after `UseAuthentication()`/`UseAuthorization()` and before anything that scopes by tenant; a mismatch returns
403 `Tenant.HeaderClaimMismatch`. **Secure by default** — `BirkoSecurityOptions.RequireTenantHeaderMatchesClaim
= true`; an opt-*in* guard was rejected because a check nobody knows to enable protects nobody. Deliberate
pass-throughs: no header (the claim is then the only source; SSE cannot set headers), unauthenticated
(login/register/setup), wildcard `*` holders (cross-tenant reach is intentional), unparseable header (resolves
to no tenant anyway). `BirkoSecurityOptions` is now registered as a singleton so middleware can read it.
Docs: [docs/security.md](docs/security.md#tenant-headerclaim-guard), [docs/tenant.md](docs/tenant.md).

## 2026-07-27 — Empty-set and enum filter translation fixed across SQL + ElasticSearch

Three defects in the same family — an operand the parser mis-read, and an empty collection with no explicit
case — each of which made a filter match the **wrong rows** rather than fail:
- **SQL, empty `IN`** — `InConditionStrategy` had no empty-set case and emitted `Col IN ()`. SQLite's grammar
  permits it (always-false), which hid the defect from the SQLite-backed suites; PostgreSQL and MSSQL reject
  it as a syntax error. Now renders set-faithful constants: empty `IN` → `1 = 0`, empty `NOT IN` → `1 = 1`
  ("not in the empty set" is true of every row — always-false there would silently invert the predicate). All
  four providers share the one strategy, so the single change covers them. `ParseConditionExpression` also
  stopped degrading an empty materialization to `IsNull` (a different wrong answer: rows with a NULL column).
- **SQL, `enumSet.Contains(x.EnumColumn)` matched zero rows** — on .NET 9+ an array `Contains` binds to
  `MemoryExtensions.Contains(ReadOnlySpan<T>, T, IEqualityComparer<T>?)` when `T` isn't `IEquatable<T>` (every
  enum), and the trailing `null` comparer was parsed as a value, flipping the condition to `IsNull`.
  `IsNonOperandArgument` now skips comparer / `StringComparison` / `CultureInfo` arguments (same family as the
  earlier `Contains(q, StringComparison…)` bug). Plus `NormalizeParameterValue` unwraps enums to their
  underlying integer in all four provider connectors — Npgsql rejects an unmapped CLR enum.
- **ElasticSearch, empty `Contains` DROPPED the clause** — `ParseContains` returned null and `CombineBool`
  drops nulls, so `ids.Contains(x.Field) && x.Status == active` with an empty `ids` silently became
  `x.Status == active`. Now `MatchNoneQuery` for both the empty and null collection (negation via `MustNot`
  gives every document — the same asymmetry as SQL's empty `NOT IN`).

Also **CR-H047 is now enforced at every ES filter→query boundary**, not just in `ElasticSearchViewStore`: the
entity stores assigned the parser's output straight to their requests across 14 sites, and a NEST request with
`Query = null` reads as match-all — so an untranslatable filter turned reads into "return everything" and
reached `_delete_by_query`/`_update_by_query` unguarded. Two shared helpers own the invariant:
`ParseFilterQuery` (optional filter — null filter means read-everything on purpose, untranslatable throws) and
`ParseRequiredFilterQuery` (the four destructive paths — a null filter throws). Three outcomes stay distinct
and only one is an error: no filter, matches-nothing (`MatchNoneQuery` — a legitimate translation), cannot be
expressed. Details: `Birko.Data.SQL` / `Birko.Data.ElasticSearch` CLAUDE.md § "Filter translation".

## 2026-07-21 — Doc-index registration is now a required, linted step

`Birko.EventBus.Tenant` shipped fully built and build-registered yet invisible in every human-facing
doc (README project table, `CLAUDE-projects.md`, `docs/event-bus.md`) — an audit found it was the only
project of 175+ missing from the doc index. Added it there, and closed the gap structurally so it can't
recur: new **`CLAUDE-maintenance.md` § "Documentation Index Registration"** makes doc-index membership a
required registration step distinct from build-file registration (`.slnx`/`.code-workspace`/`.csproj`
make it compile; the doc index makes it discoverable), and **`verify-conventions` check #7b** lints
new `.shproj` projects against all three index locations — including a full-repo drift sweep that catches
pre-existing gaps, not just the current diff.

## 2026-07-19 — Shared expression normalizer — ternary / `??` / column-arithmetic in SQL predicates

STORY-047 follow-up. Added `Birko.Data.Expressions.ExpressionNormalizer` (in `Birko.Data.Core`) — a
backend-agnostic pre-pass the hand-rolled store parsers run at the lambda boundary. It **funcletizes**
any parameter-free subtree to a constant (collapsing parameter-free ternary / `??` / arithmetic and all
closures) and **desugars** boolean-typed ternary `c ? t : f` → `(c && t) || (!c && f)` and boolean-typed
`a ?? b` → `(a == true) || (a == null && b)`, so predicate parsers only ever see AND/OR/NOT/comparisons.
Wired into `DataBase.ParseConditionExpression` (Where/Delete/Update predicates) and `DataBase.ParseExpression`
(value position). SQL parser additionally gained **value-expression operands in predicates** — column
arithmetic (`x.A + x.B > 5`, `x.Price * 2 >= 10`, `x.Total == x.A + x.B`, `x.Bonus % 2 == 0`),
null-coalescing (`(x.Score ?? 0) > 5`) and a value-position ternary compared to something
(`(x.Vip ? x.Premium : x.Score) > 100`, i.e. **CASE in WHERE**). The value side renders to a raw fragment
in `Condition.Name` (arithmetic / `COALESCE` / `CASE WHEN`), operator flipped when the value is on the left,
`IsField` for column-vs-column; fragment-internal constants are inlined as portable SQL literals (numeric /
bool→1/0 / enum→int / escaped string), with `NotSupportedException` for non-portable types (DateTime/Guid)
instead of a silent drop. Value position also gained `COALESCE` / `CASE WHEN` / `IS [NOT] NULL`.
**ElasticSearch adopted the same normalizer** (`ParseLambda` runs it first), so boolean ternary / `??`
desugar to AND/OR/NOT with no ES-specific code; ES **value-expression operands** (arithmetic / value-`??` /
value-CASE compared) now emit a guarded Painless `ScriptQuery` (`(existence-guard) ? (body) : false` so a
missing field excludes the doc, matching C#) instead of being dropped, throwing on non-scriptable shapes
(also fixed ES `ContainsParameter` to recurse into `ConditionalExpression`). The **live document-backend
matrices** (Mongo/Cosmos/Raven `FilterMatrixLiveTests`) gained ternary/`??`/arithmetic shapes to check the
driver LINQ translators against the oracle when a backend is present (env-gated no-op otherwise). Tests:
`ExpressionNormalizerTests` (Core, 12) + `SqlPredicateNormalizationTests` (SqLite, 24, oracle-compared) +
`ExpressionDivergenceTests` (+5 ES cases); existing `SqlExpressionParityTests` (23) and full
SQL/SqLite/Core/ES suites green (312 / 75 / 29 / 102).

## 2026-07-18 — Composite UNIQUE index support in attribute-driven SQL DDL

`[IndexedField(name, order, IsUnique: true)]` now emits a composite `CREATE UNIQUE INDEX` — the storage-level backstop for per-tenant uniqueness such as `(TenantGuid, Number)` (two tenants may each issue `FV2026000001`; the pair must still be unique). Additive and provider-wide:
- `IndexedField` gained `IsUnique` (default false); `Tables.IndexDefinition` gained `Unique`.
- `LoadIndexes` sets `idx.Unique` when any contributing `[IndexedField]` for that name is unique (both the direct-cast and cross-assembly reflection paths).
- `AbstractConnectorBase.CreateIndexSql` (all providers — SQLite/PostgreSQL/MySQL) and the `MSSqlConnector` override emit `CREATE UNIQUE INDEX` when `index.Unique`.
- **Class-level `[CompositeIndex("name", nameof(A), nameof(B), IsUnique = true)]`** (added next; `AttributeTargets.Class`, `Inherited = false`, `AllowMultiple`) declares a composite index whose columns may be **inherited from a base class** — the only safe way to form `(TenantGuid, Number)` when the tenant discriminator lives on a shared base type (per-property `[IndexedField]` on a base would land on every subclass table and collide on the DB-global index name). `LoadIndexes` resolves each property → column via the same fields map (so `[NamedField]`/ModelMap remaps and inherited props work) and fails fast at table-load on an unmapped property name. Reuses the existing `IndexDefinition.Unique` + `CreateIndexSql` — no connector changes.
- **Decision on the draft-empty case:** only a **full** unique index is emitted — partial/filtered unique indexes (`WHERE Number <> ''`, to allow multiple empty-string drafts) are **not** supported, because they are not portable (SQLite/PostgreSQL partial vs MSSQL filtered vs MySQL neither). Composite-unique therefore fits **always-populated** columns; columns left empty on drafts must rely on an application-level guarded allocator. Tests: `Birko.Data.SQL.Tests` `CompositeUniqueIndexTests` (DDL) + `Birko.Data.SQL.SqLite.Tests` `CompositeUniqueIndexEndToEndTests` (enforced end-to-end). Consumer follow-up tracked in Symbio `TASK-170`.

## 2026-07-18 — Filter-parser parity: SQL negated-group fix + ElasticSearch gaps closed + cross-backend tests

Audited the LINQ-`Expression` filter translators across backends. Fixed two hand-rolled parsers and added parity tests:
- **SQL correctness bug:** a negated **group** (`!(a && b)`, `!(a || b)`, or a negated comparison that became a sub-group) rendered as `(a AND b)` with the `NOT` **silently dropped** — the filter matched the opposite rows. Fixed in `AbstractConnectorBase.AppendSubConditionsTo` (prefix `NOT` + parenthesise negated groups).
- **ElasticSearch gaps** (separate commit): `EndsWith`/`ToLower`/IN-pattern threw, bitwise `&`/`|` was silently dropped, bare/const bool produced malformed queries — all brought to parity. See `Birko.Data.ElasticSearch` CLAUDE.md § "Filter translation".
- **Tests:** `SqlExpressionParityTests` (SQLite oracle) + `ExpressionDivergenceTests` (ES structure) cover comparisons, null, strings, IN, and complex nested grouping in-process; env-var-gated `*FilterMatrixLiveTests` (Mongo/Cosmos/Raven) verify the native LINQ/driver translators against a compiled-delegate oracle when a live backend is available (tracked in `tasks/EPIC-011 STORY-047`).

## 2026-07-18 — SQL translator: nullable-column `== nullVariable` now emits `IS NULL`

`Birko.Data.SQL` `ParseConditionExpression`: a predicate `x.Col == v` where `v` is a **closure
variable that holds null** compiled to `Col = NULL` (three-valued-logic UNKNOWN → silently zero rows),
whereas a literal `x.Col == null` correctly emitted `IS NULL`. The closure-member branch set
`Values=[null]` with `Type=Equal`; it now maps a null-valued variable to `ConditionType.IsNull` (and
`IS NOT NULL` for `!=`), mirroring the literal-null branch. Dangerous because the in-memory store
compiles the lambda (`null == null` → true), so unit/E2E tests pass while real SQL returns nothing —
surfaced by a Symbio audit where `x.VariantId == variantId` for variant-less products returned zero
rows (duplicate cart lines, false "no stock", missed dedup guards). Tests:
`Birko.Data.SQL.Tests` +3 (`NullEqualityTranslationTests`); full SQL suite 302 + SQLite integration 43 green.

## 2026-07-18 — WithAllTenants now spans all tenants on reads (even with a tenant set)

Follow-up to EPIC-017. `WithAllTenants(...)` bypassed the Strict no-tenant *throw* and the write-authorization guards (`BelongsToCurrentTenant` / `SetTenantGuidIfNeeded` both special-case `IsAllTenantsScope`), but the **read** seam did not: `TenantFilter` unconditionally built `ModelByTenant(CurrentTenantGuid, …)`. So from within a request scope (a tenant set), `WithAllTenants` reads/counts silently stayed scoped to the ambient tenant — contradicting its documented "operate across tenants on purpose" intent. Back-office/maintenance code reading global reference data (`TenantGuid == Guid.Empty`) or other tenants' rows saw only its own tenant. Fixed in both the async and sync `TenantFilter` (the STORY-044 single seam): while `IsAllTenantsScope` is active the effective tenant is treated as null, so reads span all tenants. `CurrentTenantGuid` is unchanged, so a nested `WithTenant(...)` used purely for event attribution still stamps that tenant. Surfaced by the Symbio Pricing "global FX rate + per-tenant override" model (needs to read global + own rows under Strict). Tests: `Birko.Data.Tenant.Tests` +1 (`Read_InsideAllTenantsScope_SpansAllTenants_EvenWithTenantSet`); adjacent tenant suites (Composition/Sync.Tenant/EventBus.Tenant/InMemory) green.

## 2026-07-17 — Tenant isolation hardening — EPIC-017

Multi-tenant fail-closed support across the data + event layers (from a Symbio security review):
- **`TenantIsolationMode { Permissive (default), Strict }`** in `Birko.Data.Tenant` (STORY-044) — Strict throws on "no tenant in scope" instead of silently spanning all tenants; opt in via `StoreWrapperBuilder.Build(tenantMode:)`, `AsTenantAware(mode:)`, or the `AddTenant*Repository` DI extensions. Explicit cross-tenant admin via `ITenantContext.WithAllTenants(...)` (non-breaking default interface methods). Both async **and** sync wrappers are mode-aware.
- **`StoreWrapperBuilder` decorator reorder** (STORY-045) — Tenant now sits *inside* Default/Sluggable/SoftDelete but *outside* Audit/Timestamp/EventSourcing, so per-tenant uniqueness probes are tenant-scoped (fixed a cross-tenant default-clobber + global-slug-uniqueness leak).
- **`IEventScopeAccessor`** in `Birko.EventBus` + `OutboxProcessor` scope restoration (STORY-046) — background event dispatch re-establishes the tenant an event was published under, so handlers work under Strict. New **`Birko.EventBus.Tenant`** bridge sibling implements both halves via `AddEventTenantScope()`: a publish-side `TenantEventEnricher` stamps `EventContext.TenantGuid` from the ambient `Tenant.Current` (so `OutboxEntry.TenantGuid` is correct for HTTP, jobs, and explicit `WithTenant` scopes — not just authenticated HTTP), and a consume-side `TenantEventScopeAccessor` restores it (`WithTenantAsync` / `WithAllTenants`) before handlers run.

## 2026-07-14 — Birko.Helpers.PathValidator.ValidateDirectory — reject only path-invalid chars (consumer backport)

`Birko.Helpers.PathValidator.ValidateDirectory` checked the **whole** directory path against `Path.GetInvalidPathChars()` **plus** `Path.GetInvalidFileNameChars()` — but the file-name set additionally includes the directory separators (`\`/`/`) and the drive-letter `:` on Windows, so it threw `ArgumentException` on **every absolute Windows path** (e.g. `C:\Users\…`). A directory path legitimately contains separators and a drive colon; the method now checks against `Path.GetInvalidPathChars()` only (control chars etc.), and `Path.GetFullPath` still rejects truly-malformed paths. Surfaced by a consumer app. Tests: `Birko.Helpers.Tests` 88 → 92 (`ValidateDirectory` accepts an absolute path + separators/drive-colon, rejects a NUL control char, rejects null/empty).

## 2026-07-14 — BardStudio consumer backports — SQL/Xaml/Migrations/AI fixes

Backported seven framework fixes surfaced while building the BardStudio consumer (see `Consumers/BardStudio/docs/framework-backports-prompt.md`).
- **SQL translator (`Birko.Data.SQL/SQL/DataBase.cs`)** — `string.Contains/StartsWith/EndsWith(value, StringComparison)` corrupted the LIKE pattern: the argument loop fed EVERY arg into the condition value, so the trailing `StringComparison` enum (e.g. 5) overwrote the search string → `Title LIKE '%5%'`. String-pattern methods now use only the first argument; culture/comparison args carry no SQL operand and are ignored (case-insensitivity delegated to DB collation — SQLite LIKE is already ASCII-insensitive).
- **Avalonia Button (`Controls/Buttons.axaml`)** — the template now binds `BorderBrush`/`BorderThickness` (consumer borders rendered as none before), and hover/pressed set the Button's own `Background` property (was set directly on `PART_ContentPresenter`, outranking every consumer style) so consumer styles override normally.
- **Avalonia TabItem (`Controls/Surfaces.axaml`)** — `PART_Border` binds `{TemplateBinding Background}` (default Transparent via setter) instead of a hardcoded `Transparent`, so a consumer's `:selected`/`:pointerover` Background paints.
- **Avalonia ComboBox (`Controls/Inputs.axaml`)** — obsolete `PlacementMode` → `Placement` (clears AVLN5001 on every consumer build).
- **`SqlScriptMigration` (new, `Birko.Data.Migrations.SQL`)** — raw-SQL migration base: `UpSql` (required) + optional `DownSql`, runs each against the migration context's `Connection`/`Transaction`; consumers no longer cast `IMigrationContext`→`SqlMigrationContext` or hand-roll plumbing.
- **`Message.GetText()` / `MessageText.From` (new, `Birko.AI.Contracts`)** — canonical text accessor for `Message.Content` (an `object?` — string for user turns, `List<ContentBlock>` for assistant turns); replaces the `Content is string` cast that stringified a block list to a CLR type name.
- **Nested-projitems MSB4011 (#5) — interim "middle option"** — the three nested projitems imports (`Data.Stores`→`Configuration`, `Data.Core`→`Contracts`, `Time`→`Time.Abstractions`) now carry an **include-guard sentinel**: each leaf sets a `Birko*ProjitemsImported` property and each parent conditions its nested import on it, so an aggregator listing the full closure no longer double-imports (MSB4011 gone) while a parent-only import still pulls the leaf. Keeps the documented free-closure architecture; the permanent convention decision (keep guards vs. flip to "shared projects never import shared projects") is tracked in `tasks/_loose/TASK-059`.
- Suites green: SQL 289 (+4), Migrations.SQL 34 (+6, **0 MSB4011**), AI 27 (+7), Xaml.Avalonia 134 (+4). Not committed — pending review.

## 2026-07-14 — SqLiteConnector AUTOINCREMENT DDL fix — closes CR-M166 offline (TASK-058)

`SqLiteConnector.FieldDefinition` appended a bare `AUTOINCREMENT` after any other constraints for **any** `IsAutoincrement` field — invalid SQLite: the keyword is only legal as part of an `INTEGER PRIMARY KEY AUTOINCREMENT` constraint (adjacent to PRIMARY KEY, type exactly `INTEGER`), and never on a non-PK column. So a **dual-key** model (`[PrimaryField] Guid` + a separate non-PK `[IncrementField] Id`, e.g. `SqlSyncKnowledgeItem`) made `CreateTable` throw a syntax error. Fixed ([TASK-058](tasks/_loose/TASK-058-sqliteconnector-autoincrement-ddl-non-primary-key.md), option (a)): an autoincrement **PK** now emits `INTEGER PRIMARY KEY AUTOINCREMENT` as one adjacent clause; a non-PK `[IncrementField]` emits a **plain column** (SQLite has no per-column auto-increment outside the PK — the caller assigns the value; MSSql `IDENTITY` / PostgreSQL `SERIAL` differ, documented inline). **Verified offline (no Docker):** `Birko.Data.SQL.SqLite.Tests` 24 (no regression); the SQL sync-store CRUD round-trip now runs on a real SQLite `.db` (`Birko.Data.Sync.Sql.Tests` 2 → 6). This **closed CR-M166 offline** and removed it from the STORY-028 Docker pile → STORY-026 **267/275**, STORY-028 down to **8** findings.

## 2026-07-14 — Code-review remediation — STORY-027 low findings (EPIC-014)

Worked the 418 low-severity code-review findings from EPIC-014 in ~30 batches by project cluster (Birko.AI → BackgroundJobs → Caching → the whole Communication cluster → the Data.* storage backends → the SQL provider/view family → Data.Sync). Reached **209/418**; every batch ran `/code-review` clean. This entry replaces the ~30 per-batch notes that previously lived in `CLAUDE.md` § Recent Updates — the per-finding record (CR-L001 … CR-L209, with the fix + tests for each) lives in `tasks/EPIC-014-code-review-remediation/STORY-027-low-findings`. Breaking API changes surfaced by this story are recorded as their own entries (e.g. `IPort : IDisposable` below).

## 2026-07-13 — Code-review remediation — STORY-026 medium findings (EPIC-014)

Worked the 275 medium-severity code-review findings from EPIC-014 in ~60 batches spanning every project — Birko.AI, BackgroundJobs, Caching, the full Communication cluster, the Data.* storage backends (CosmosDB / ElasticSearch / InfluxDB / MongoDB / RavenDB / the SQL family / JSON / XML / InMemory), Migrations, Models (+ the SQL mapping siblings), MessageQueue, EventBus, Security, Serialization, Storage, Structures, Telemetry, Workflow, and the TypeScript Birko.Web.* track (verified via the Playground headless build — no in-framework unit runner by design). Reached **267/275**; the remaining **8** need Docker / a live server and are tracked as STORY-028. This entry replaces the ~60 per-batch notes previously in `CLAUDE.md` § Recent Updates — the per-finding record (CR-M001 … CR-M275) lives in `tasks/EPIC-014-code-review-remediation/STORY-026-medium-findings`.

## 2026-07-14 — Birko.Communication.Ports — BREAKING: `IPort : IDisposable`, `InvokeProcessData` protected (CR-L042/L043)
Two public-API changes landed with the STORY-027 low-findings sweep. **No in-tree consumer is affected** (a scan of `Consumers/` found no source implementing `IPort` directly nor calling `InvokeProcessData`), but they are breaking for **external** consumers, so recording them here.
- **`IPort` now extends `IDisposable`** (CR-L043). Every port is disposable (`AbstractPort.Dispose()` calls `Close()`), so consumers can use `using`. **Impact:** any type implementing `IPort` **directly** (not via `AbstractPort`) must now provide a `Dispose()`. Types deriving from `AbstractPort` inherit it and are unaffected; the three ports that already had their own `Dispose` (Serial, NfcReaderPort, BluetoothLE) became `override`. The one in-tree direct implementer, the Modbus test `MockPort`, was updated.
- **`AbstractPort.InvokeProcessData()` is now `protected`** (was `public`) (CR-L042). It fires the `OnProcessData` notification internally from a derived port after it processes data — it was never part of the `IPort` contract. **Impact:** external code calling `InvokeProcessData()` on a concrete port instance won't compile; derived ports (which is every caller in-tree) are unaffected.

## 2026-07-08 — Birko.Xaml — imperative dialog service (web `dialogs` backport)
Backported the web `birko-web-components/dialogs` helper (Reps TASK-062/063) into the XAML skin: an imperative, awaitable dialog API so a view-model calls a function instead of hand-wiring a `Modal` + buttons per screen.
- **`Birko.Xaml.Core/Dialogs/IDialogService`** (Avalonia-free — Core constraint #1) + option/enum models (`ConfirmOptions`, `PromptOptions`, `ChooseOption<T>`, `DialogVariant`, `NotifyVariant`). Eight members mirroring the web: `ConfirmAsync` / `ConfirmDeleteAsync` (→`Task<bool>`), `AlertAsync`, `PromptAsync` (→`Task<string?>`), `ChooseAsync<T>` (→`Task<T?>`), `PromptFormAsync<T>` (model-based, not a value dict — matches the XAML `Form` which two-way binds a POCO → returns the mutated model or `null`), `BusyAsync<T>`/`BusyAsync`, and `Notify`.
- **`Birko.Xaml.Avalonia/Dialogs/DialogService`** renders each as a token-styled `Modal` (reused) / spinner / toast added to a host `Panel` that spans the window (supplied via a `Func<Panel?>` provider, so a VM holds only the Avalonia-free interface). Confirm/prompt/choose/promptForm reuse `Modal`; `busy` is a non-dismissable `BusySpinner` overlay; `notify` stacks transient token-colored toasts (auto-dismiss). Localized via `II18n` (`bxaml.dialog.*`) with English fallbacks.
- **Danger/secondary buttons applied here** via token brushes (`BColorDangerBrush` / `BColorSecondaryBrush`) — the framework ships only a primary `Button` theme.
- **Gotcha fixed:** `Dismiss()` flips `Modal.IsOpen=false`, which re-enters the backdrop-cancel handler — so the result must be set *before* dismissing (guard on `TaskCompletionSource.TrySetResult`'s return), else the cancel value clobbers a positive answer.
- **Tests:** `DialogServiceTests` (Avalonia suite **119→129**) — confirm/cancel, danger+delete defaults (background bound to the danger token), alert removal, prompt value/required-block/Escape, choose selection, promptForm save-returns-model / cancel-null, busy overlay-then-remove, notify toast, + a rendered screenshot. Core stays **41** (the Avalonia-free guard still holds). **Gallery visual sign-off deferred** (needs a desktop session; behaviour + a headless screenshot cover it).

## 2026-07-06 — Birko.Communication.AspNetCore — docs backfill + workspace registration
The `Birko.Communication.AspNetCore` project (owner-scoped minimal-API CRUD helpers) had shipped its code + tests but was missing the mandatory per-project docs and its `.code-workspace` folder entries. Backfilled to convention — no code change.
- **Per-project docs added** — `README.md`, `CLAUDE.md`, `License.md` (the standard trio every sibling carries), documenting `MapOwnedCrud<TModel,TRequest,TRepo>`, the host-free `OwnedCrudResults` guards (404-absent/foreign, 409-own-vs-404-foreign id, PUT/DELETE gate), and the per-resource `OwnedCrudMapping` delegate set. Requires the `Microsoft.AspNetCore.App` shared framework in the host (like `.gRPC.Server`).
- **Root registration** — added to `README.md` (Communication table), `CLAUDE-projects.md` (Communication list), `docs/communication.md` (new section), and `Birko.Framework.code-workspace` (project + `.Tests` folders; it was already in `Birko.Framework.slnx`).

## 2026-07-06 — Birko.Xaml — clickable Breadcrumb (web b-breadcrumb parity)
The Avalonia `Breadcrumb` was display-only (static `TextBlock`s from an `IEnumerable` of arbitrary objects) while the web `b-breadcrumb` renders non-last crumbs as `<a href>` links. Brought them to parity.
- **`Navigation.BreadcrumbItem`** (`Birko.Xaml.Core`, Avalonia-free) — the crumb model (`Label` + optional `Href` / `Run`), mirroring the web `{ label, href? }` items.
- **`Breadcrumb` control** (`Birko.Xaml.Avalonia`) — `ItemsSource` now accepts plain values (static text, **backward compatible** — strings still render as before) **or** `BreadcrumbItem`s. A non-last item carrying a `Run` action or an `Href` renders as a clickable text link; clicking invokes `Run` and raises a new `ItemInvoked` event (so a shell can route on `Href`). The **last** crumb is the current location and is never clickable (exact web behaviour).
- **`BBreadcrumbLink` ControlTheme** (`Controls/Nav.axaml`, merged by `Controls.axaml`) — a chrome-free `Button` styled as a link: token-driven secondary text that turns primary + underlined on hover (web `a` / `a:hover`), disabled-opacity aware. Resolved in code via `Application.Current.TryGetResource` (falls back to a plain clickable button if absent).
- **Tests:** Avalonia suite **116→119** (`Tier1TailTests`: links render only for non-last items with a target; click fires `Run` + `ItemInvoked` carrying the item/`Href`; last item is never a link). Core stays Avalonia-free (suite 41 — `BreadcrumbItem` is pure model).

## 2026-07-06 — Birko.Xaml — Form MultiSelect / Tags / File field types (EPIC-015 / TASK-057)
The remaining `b-form` field types that needed new Xaml controls — closes the field-type parity gap entirely. [tasks/EPIC-015/TASK-057](tasks/EPIC-015-birko-xaml-ui-framework/TASK-057-xaml-form-multiselect-tags-file.md).
- **MultiSelect** → a multi-`ListBox` (`SelectionMode=Multiple|Toggle`) over `Options`, synced to an `IList` model prop on SelectionChanged (SelectedItems isn't bindable); initial model selection reflected.
- **Tags** → a `WrapPanel` chip input over an `IList<string>` (seeded when null): Enter adds, ✕/Backspace removes, chips re-render (token-styled).
- **File** → a read-only path `TextBox` (bound to a `string`) + a Browse `Button` via `TopLevel.StorageProvider.OpenFilePickerAsync` (no-op headless/unsupported).
- Core stays Avalonia-free (FieldType neutral; controls in the Avalonia `Form`). Avalonia suite **111→116** (MultiSelect/Tags bind, File render, screenshot); gallery `DemoForm` exercises all three; screenshot-verified. **`FieldType` is now 21** — full parity with `b-form` (the File OS-dialog pick is the one manual check). EPIC-015 complete.

## 2026-07-06 — Birko.Web.Components — b-range vertical orientation (equalizer) (EPIC-001 / TASK-053)
The web counterpart to the Xaml Slider work: `b-range` gained a vertical mode so it can stack into an equalizer/mixer. [tasks/EPIC-001/TASK-053](tasks/EPIC-001-web-components-ui-polish/TASK-053-b-range-vertical-orientation.md).
- **`orientation` attribute** (`horizontal` default | `vertical`). Vertical: native input via `writing-mode: vertical-lr` + `direction: rtl` (up = more); the custom rail/fill overlay geometry switches to bottom/height (`_fillStyle` + `_updateFill` branch). Horizontal path untouched.
- **Layout fix:** a vertical `<input type=range>` has a huge (~600px) vertical min-content height that blew out the container; positioning it `absolute` (fills the definite slider box) makes sizing uniform.
- Playground `pg-equalizer` demo (5 slider-only vertical ranges) + README updated. Screenshot-verified in headless Chromium (grey rail, primary fill bottom→thumb, thumbs at their values). Web has no unit runner (TASK-052), so verification is verify.mjs + the screenshot.

## 2026-07-06 — Birko.Xaml — date/time picker field types; EPIC-015 complete again (TASK-056)
The last EPIC-015 gap: the Form had no date/time inputs. [tasks/EPIC-015/TASK-056](tasks/EPIC-015-birko-xaml-ui-framework/TASK-056-xaml-date-time-picker-controls.md).
- **`FieldType` +4:** `Date` (→`CalendarDatePicker.SelectedDate`), `Time` (→`TimePicker.SelectedTime`), `DateTime` (a date+time composite; handlers recombine into one `DateTime?`), `DateRange` (two pickers over a shared `Forms.DateRange` value class, seeded when the model prop is null). Core stays Avalonia-free (the composites/handlers live in the Avalonia `Form`).
- **Light restyle:** `CalendarDatePicker` + `TimePicker` ControlThemes `BasedOn` Fluent's + Birko token setters on the resting surface (border/bg/radius/font). Verified to resolve at runtime (whole theme loads). The flyout calendar/clock keep Fluent internals — full grid re-theming is a deferred follow-up. Native pickers are culture-aware automatically (screenshot: `5. 1. 2026`).
- **Tests:** Avalonia suite **106→111** (Date/Time bind, DateTime combine, DateRange seed+write, datetime screenshot). Gallery `DemoForm` now exercises all four.
- **EPIC-015 is complete again** (TASK-054/055/056 done) — the field-type/Slider follow-ups that reopened it are all landed.

## 2026-07-06 — Birko.Xaml — Slider control + Range field type (EPIC-015 / TASK-054)
Closed the Tier-1 `Slider` gap and wired a `Range` form field — the vertical/equalizer slider the review surfaced. [tasks/EPIC-015/TASK-054](tasks/EPIC-015-birko-xaml-ui-framework/TASK-054-xaml-slider-control-and-range-fieldtype.md).
- **Token-restyled `Slider` ControlTheme** (`Inputs.axaml`), horizontal **and** vertical. Custom template: a rail `Border` + a `Track` laying out DecreaseButton (primary fill) | `Thumb` (white circle, primary border) | transparent IncreaseButton; cross-axis thickness/alignment set per orientation via `:horizontal`/`:vertical` styles on the named parts (one template, both orientations). Sub-themes `BSliderRepeat` / `BSliderThumb`. All `{DynamicResource B*}`.
- **`Forms.FieldType.Range`** — `Form` renders it as a `Slider` (Min/Max, `Step`→SmallChange+TickFrequency+snap), `RangeBase.Value` two-way bound to the model. (`Min`/`Max`/`Step` came from TASK-055.)
- **Tests:** Avalonia suite **102→106** — Range-field bind, `Slider_uses_the_birko_template` (both orientations, rail+thumb present), + an equalizer screenshot. Gallery Controls tab shows a horizontal slider + a 6-up vertical equalizer bank; verified visually (grey rail, primary fill bottom→thumb).

## 2026-07-06 — Birko.Xaml — Form field-type parity with b-form (EPIC-015 / TASK-055)
The schema-driven Xaml `Form` supported only 5 field types (Text/TextArea/Number/Checkbox/Select) vs `b-form`'s ~22; this lands the "cheap half" — the types whose restyled Avalonia control already exists. [tasks/EPIC-015/TASK-055](tasks/EPIC-015-birko-xaml-ui-framework/TASK-055-xaml-form-field-type-parity.md).
- **`FieldType` +8:** `Switch` (→ToggleSwitch), `Markdown` (→MarkdownEditor), `Password` (TextBox `PasswordChar`), `Email` / `Search` (TextBox — semantic), `Percent` (numeric TextBox), `Radio` / `OptionGroup` (RadioButton group, vertical/horizontal). `Form.cs` grew the render branches; a radio group two-way-binds each button to the model via an equality converter (checked ⇔ value == option; only the newly-checked one writes back).
- **`FormField` +5 props (Core, neutral):** `Min` / `Max` (Number/Percent clamp on commit) · `Step` (carried for slider/spinner consumers — TASK-054) · `Default` (seeds the model property when null at bind time) · `Hint` (muted helper text rendered under the field).
- **Tests:** the `Form` control is Avalonia-side, so tests live in `Birko.Xaml.Avalonia.Tests` (`FormFieldTypesTests`, 8 headless) — Avalonia suite **94→102**; Core stays Avalonia-free (suite 41). Gallery `DemoForm` now shows Email/Password/Switch/Radio/Number+Hint.
- **Deferred (own tasks):** Range slider (TASK-054), date/time pickers (TASK-056), and MultiSelect/Tags/File (new controls).

## 2026-07-06 — Birko.Xaml — offline mirror + device utils (EPIC-016 / STORY-040 P3)
Closed STORY-040 (6/6) with the offline/device trio, ported as **neutral abstractions + desktop impls** (mobile backends slot in once `Birko.Xaml.Avalonia` targets mobile TFMs). [tasks/EPIC-016/STORY-040](tasks/EPIC-016-birko-backports-from-reps/STORY-040-web-to-xaml-backports/STORY.md).
- **`Data.MirrorDataSource<T>`** (`Birko.Xaml.Core`, Avalonia-free) — network-first read-through over the `ICrudDataSource<T>` port (the web `MirrorStore`/`readThrough` analogue): reads try the remote and refresh a local mirror; on failure fall back to the mirror; a remote 404 evicts the stale entry; writes pass through remote→mirror. Exposes an observable `Status` (`SyncStatus` Synced/Syncing/Offline). Caller supplies an `idOf` selector (the port has no id accessor).
- **`Controls.SyncStatusIndicator`** (`Birko.Xaml.Avalonia`) — the `<b-sync-status>` analogue; a `ContentControl` whose `Status` styled property drives localized text (`bxaml.sync.*`, English fallback) + a status class + token foreground (success/warning/danger). Binds straight to `MirrorDataSource.Status`.
- **`Device.IWakeLock` / `IAudioCue`** (`Birko.Xaml.Core`) + **`AvaloniaWakeLock` / `AvaloniaAudioCue`** (`Birko.Xaml.Avalonia`) — screen wake-lock (desktop no-op tracking `IsActive`, `AcquireCore`/`ReleaseCore` hooks for mobile) and a beep+vibrate cue (`Console.Beep` on Windows off the UI thread, no-op elsewhere; never throws). The web audio-cue's gesture-unlocked `AudioContext`/iOS priming is documented as web-only (doesn't port).
- **Tests:** Core suite **37→41** (`MirrorDataSourceTests`: passthrough / offline-fallback / 404-eviction / upsert), Avalonia suite **90→94** (`WakeLockTests`, `AudioCueTests`, `SyncStatusIndicatorTests`). Offline/online/evict behaviour is exercised via a togglable fake remote; mobile-device verification (real wake-lock, audible tone/vibration) is inherently deferred to the mobile-TFM work.

## 2026-07-06 — FIX: MSSqlStore.SetSettings was lossy (EPIC-016 / TASK-051)
Bug found while building TASK-042: the **sync** `MSSqlStore<T>.SetSettings(RemoteSettings)` rebuilt a `PasswordSettings` keeping only Location/Name/Password — dropping UserName/Port/MultipleActiveResultSets/TrustServerCertificate — so the store's connector authenticated with no user id and ignored the SQL-Server flags. (Its pre-existing `SetSettings(PasswordSettings)` override redirected *into* that lossy method, so both entry points were affected.) [tasks/EPIC-016/STORY-039/TASK-051](tasks/EPIC-016-birko-backports-from-reps/STORY-039-cross-provider-sql-di/TASK-051-fix-mssqlstore-setsettings-lossy.md).
- Fix: `SetSettings(RemoteSettings)` now passes the full settings through (`base.SetSettings((ISettings)settings)`), matching `AsyncMSSqlStore` and the MySQL/PostgreSQL sync stores. MySQL/PostgreSQL were already correct — no change.
- Regression test in `Birko.Data.SQL.Providers.Tests` (now **8**): after `SetSettings` with a full `MSSqlSettings`, the store's connector retains `User ID=…` + `MultipleActiveResultSets=True` (and is an `MSSqlSettings`, not a narrowed `PasswordSettings`).

## 2026-07-06 — Cross-provider SQL store-factory + DI (EPIC-016 / TASK-042)
Backported SQLite's store-factory + `IServiceCollection` wiring (TASK-033) to the other three SQL providers, so a server-DB host gets the same one-line setup. [tasks/EPIC-016/STORY-039](tasks/EPIC-016-birko-backports-from-reps/STORY-039-cross-provider-sql-di/TASK-042-store-factory-di-mssql-mysql-postgres.md).
- **`Add{MSSql,MySql,PostgreSql}Stores(...)`** + `{P}StoreFactory` / `I{P}StoreFactory` / `{P}StoreFactoryOptions` in `Birko.Data.SQL.{MSSql,MySQL,PostgreSQL}` (Stores/ + Extensions/). Options carry server/db/user/port/UseSecure/CommandTimeout + the provider flag (MSSql MARS+TrustServerCertificate / MySQL BulkInsertBatchSize / PG UseBinaryImport); the factory builds one shared `{P}Settings` and exposes `GetAsyncStore<T>()` + `GetConnector()`. No file-path logic (that's SQLite-only). Registered in each `.projitems`.
- **Factory hands out the *async* store** — `MSSqlStore<T>.SetSettings` is lossy (drops UserName/Port/flags, keeping only Location/Name/Password); `AsyncMSSqlStore` passes full settings. Fixing the sync store is a flagged follow-up.
- **`Birko.Data.SQL.Providers.Tests`** (new, registered in `.slnx` + `.code-workspace`) — 7 guarded tests: per-provider factory/settings/connection-string + `AddXStores` singleton resolution run offline; the **live CRUD round-trip is env-gated** (`BIRKO_{PROV}_TEST`) and skipped until a server is supplied. Task stays `review` pending that run.
- The other two backend backports were confirmed already-shared (create-tables migration + migration-transaction fix live in `Birko.Data.Migrations.SQL`, inherited by all SQL providers), so no work was needed there.

## 2026-07-06 — BMobileAppShell showcased in Playground + Gallery (EPIC-016 / STORY-041)
Reference-surface demos for the mobile shell, so it's discoverable, not just library code. Consumer-side (no framework edits). [tasks/EPIC-016/STORY-041](tasks/EPIC-016-birko-backports-from-reps/STORY-041-bmobileappshell-showcase/STORY.md).
- **Birko.Web.Playground (TASK-049, done)** — a playground-local `BMobileAppShell` subclass registered as `pg-mobile-shell` (surfaces Home/Log/Stats), shown phone-framed in the Navigation section. Headless-verified: `node verify.mjs` renders it non-empty with zero page errors; `backport-smoke` asserts one nav item per surface + hash-driven active state.
- **Birko.Xaml.Gallery (TASK-050, review)** — a "Mobile shell" tab hosting `MobileShellView` (3 surfaces) in a phone frame; gallery builds clean. Run-the-app visual sign-off pending (needs a desktop session).

## 2026-07-06 — Birko.Xaml.Shell — mobile app-shell (BMobileAppShell equivalent) (EPIC-016 / TASK-043)
The flagship Web→Xaml backport (EPIC-016, from Reps): the Xaml family shipped only desktop *sidebar* + *ribbon* shells; this adds the **mobile** chrome the web already had. [tasks/EPIC-016/STORY-040](tasks/EPIC-016-birko-backports-from-reps/STORY-040-web-to-xaml-backports/TASK-043-xaml-mobile-app-shell.md).
- **`Views/MobileShellView`** (`Birko.Xaml.Shell`) — fixed top-bar (active-surface title + theme switcher), scrolling content region (same `ViewLocator` + `CrossFade` as the other shells), and a fixed **bottom-nav** (one item per surface, `UniformGrid Rows=1`). Binds the **same `ShellViewModel`** as the desktop shells — no new shell VM.
- **`MobileNavItem` + `ShellViewModel.NavItems`** (`Birko.Xaml.Core`, Avalonia-free) — the bottom-nav model is a *projection* of the existing `ModuleDefinition` list (the review's point that the web `Surface[]` maps 1:1 onto `ModuleDefinition`), adding only an observable `IsActive`. `ShellViewModel` refreshes active state on `Navigated`; the active item highlights primary via `Classes.active`. **No new nav-model type invented.**
- **Safe-area insets** — code-behind reads the platform `IInsetsManager` and pads the top-bar (notch/status-bar) + bottom-nav (home indicator); on desktop/headless the manager is null → no-op. Deliberately keeps `Birko.Xaml.Avalonia` on `net8.0` (mobile TFMs are a separate precondition tracked in STORY-040).
- **Tests** — 6 Core VM tests (`MobileShellViewModelTests`: NavItems projection + active-surface tracking on navigate/back/command) + 4 headless render tests (`MobileShellTests`: one nav item per surface, active page via ViewLocator, surface switch, screenshot). Core suite **31→37**, Avalonia suite **→90**. Screenshot-verified at a 390×780 phone viewport (fixed top-bar + content + bottom-nav, active Home highlighted).

## 2026-07-06 — Birko.Xaml.Core — locale-aware Formatter (EPIC-016 / TASK-044)
First of the **Web→Xaml backports from Reps** (EPIC-016, migrated from the WorkoutTracker consumer). `Birko.Xaml.Core` had translation-only `I18n` but no formatter; this adds the XAML analogue of Birko.Web.Core's `createFormatter`. [tasks/EPIC-016/STORY-040](tasks/EPIC-016-birko-backports-from-reps/STORY-040-web-to-xaml-backports/TASK-044-xaml-formatter.md).
- **`Localization.IFormatter` / `Formatter`** — bound to an `II18n`; resolves `CultureInfo` from the active `Locale` at call time, so a `SetLocale` reflows formatting with no re-wiring. Avalonia-free (only `System.Globalization`).
- **`Duration(totalSeconds, alwaysHours=false)`** → `m:ss` / `h:mm:ss`, negatives clamp to `0:00`, fractional seconds floored — **byte-for-byte parity** with the web `duration()` (ported verbatim, locale-independent).
- **Culture-aware** `Date` (Short/Long/Full via `DateStyle`; Long strips the weekday to mirror Intl `{day, month:'long', year}`), `Time`, `DateTime`, `Number` (null decimals → ≤3 fraction digits), `Currency` (symbol driven by the currency **code**, not the culture, matching Intl), `Percent` (0–100 input).
- **16 xUnit + FluentAssertions tests** (`Birko.Xaml.Core.Tests/FormatterTests.cs`) — duration boundaries/clamp/floor + locale-independence, en-US vs de-DE separator parity for Number/Currency, code-driven currency symbol, Full-vs-Long weekday, live locale switch, and unknown-locale → invariant fallback. Core suite now **31**.

## 2026-07-06 — EPIC-015 (Birko.Xaml) complete — shell polish closes STORY-036
Final polish, closing STORY-036 and the whole **EPIC-015**. [tasks/EPIC-015](tasks/EPIC-015-birko-xaml-ui-framework/EPIC.md).
- **RibbonShellView** (`BAppShell`): a second shell chrome — a `Ribbon` (bound to `ShellViewModel.RibbonTabs`) over the content region + status bar, in place of the sidebar, on the same `ShellViewModel` (+ Ctrl+K palette). Screenshot-verified (ribbon tabs/groups + ListPage content).
- **Cross-fade page transitions**: both shells' content regions use a `TransitioningContentControl` (`CrossFade`) so navigation fades.
- **`ListBoxItem` restyle** (`Controls/Lists.axaml`): token hover/selected — improves the command palette, split-page list, kanban.
- Avalonia suite now **84**; CSS parity clean.
- **EPIC-015 done (8/8 stories):** single-source design tokens (byte-identical web CSS + Avalonia AXAML), the theme system (4 variants, runtime swap), Avalonia-free Core (i18n + MVVM base VMs), ~20 Tier-1 controls + building blocks (Form/Drawer/SplitPanel/Modal), 7 Tier-2 composites (tree-menu, command-palette, object/JSON + XML viewers, kanban, markdown-editor, chart), and the app shell with **both** sidebar + ribbon chrome, nav, page bases, palette, user/tenant, and transitions. WPF skin deferred (shares tokens/VMs; forks templates). Gallery lives in `Birko/Consumers`.

## 2026-07-06 — Birko.Xaml.Avalonia — BChart on LiveCharts2 → STORY-035 done (EPIC-015)
The final Tier-2 composite, closing **STORY-035** (all 7 done). [tasks/EPIC-015/STORY-035](tasks/EPIC-015-birko-xaml-ui-framework/STORY-035-tier2-composite-controls/STORY.md).
- **`BChart`** (`b-chart`) over **LiveCharts2** (`LiveChartsCore.SkiaSharpView.Avalonia` 2.0.5) — chosen over ScottPlot/OxyPlot for the best API + UX (modern/animated, MVVM-first) and Avalonia+WPF support (the epic's both-platforms constraint). Bind `Series` (Core `ChartSeries`) + `Kind` (Line/Column) + `Labels`; series colored from the token palette (`BColorPrimary`/`Info`/`Success`/`Warning`/`Danger` → `SKColor`). Verified: series/kind config tests + a screenshot (token-blue line + axes/labels; LiveCharts animates on load so the headless frame is mid-animation). **First external UI dependency beyond Avalonia**; SkiaSharp aligns cleanly with Avalonia 11.2.3 (spike-checked).
- Avalonia suite now **81**. **STORY-035 complete** — Tier-2: tree-menu, command-palette, object/JSON + XML viewers, kanban, markdown-editor, chart.

## 2026-07-06 — Birko.Xaml — Ribbon (BAppShell chrome) (EPIC-015 / STORY-036)
The last big chrome piece: **`Ribbon`** (`b-ribbon`) — a tab strip whose active tab shows labeled groups of icon+label command buttons, model-driven via Core `RibbonTab`/`RibbonGroup`/`RibbonItem` (`Tabs` + `SelectedIndex`, item `Run` on click), token-styled. Screenshot-verified (Home/View tabs; Clipboard + Records groups). Avalonia suite now **78**. Remaining STORY-036: a thin RibbonAppShell view (compose the ribbon over the content region), transition animations, ListBox restyle. [tasks/EPIC-015/STORY-036](tasks/EPIC-015-birko-xaml-ui-framework/STORY-036-shell-page-bases/STORY.md).

## 2026-07-06 — Birko.Xaml.Shell — command palette (Ctrl+K), user area, tenant switcher, FormModal (EPIC-015 / STORY-036)
Advanced the shell chrome + page shapes. [tasks/EPIC-015/STORY-036](tasks/EPIC-015-birko-xaml-ui-framework/STORY-036-shell-page-bases/STORY.md).
- **Command palette (Ctrl+K):** `ShellViewModel` builds `PaletteCommands` from the nav modules (go-to) + themes (switch), exposes `IsPaletteOpen`/`OpenPaletteCommand`; `ShellView` overlays the `CommandPalette` (from STORY-035) bound to those, opened by a `Ctrl+K` `KeyBinding`.
- **User area:** header avatar + `UserName` (hidden when empty) with a Flyout of `UserCommands` (`RunUserCommand`).
- **Tenant switcher:** header `ComboBox` bound to `Tenants`/`CurrentTenant`, shown when `HasMultipleTenants`.
- **`FormModal` page-shape** (`Birko.Xaml.Avalonia`): reusable create/edit dialog composing `Modal` + `Form` + Save/Cancel (`IsOpen`/`Title`/`Fields`/`Model`/`SaveCommand`/`CancelCommand`). The epic's `FormModal<T>`.
- Screenshot-verified (full header chrome: tenant + theme + user; and the FormModal dialog). **11 shell/formmodal tests**, Avalonia suite now **74**. Remaining STORY-036: the ribbon (`BAppShell`), transition animations, ListBox restyle.

## 2026-07-05 — Birko.Xaml.Avalonia — Tier-2 composites: tree-menu, command-palette, viewers, kanban, markdown-editor (EPIC-015 / STORY-035)
Building the Tier-2 composites. [tasks/EPIC-015/STORY-035](tasks/EPIC-015-birko-xaml-ui-framework/STORY-035-tier2-composite-controls/STORY.md) in-progress.
- **tree-menu** — `TreeView`/`TreeViewItem` token restyle (`Controls/Tree.axaml`): expander chevron (`PART_ExpandCollapseChevron`), token hover/selected, indented children, `:empty` hides the chevron on leaves. Screenshot-verified.
- **command-palette** — `CommandPalette` (`Controls/CommandPalette.cs` + Blocks.axaml template) over a platform-neutral `CommandItem` model (`Birko.Xaml.Core.Commands`): an overlay whose search box filters commands, keyboard-navigable (Up/Down/Enter/Esc), invokes `Run` + closes. Screenshot-verified (search box + grouped command list). This is also the **STORY-036** shell palette — the control exists; wiring Ctrl+K into `ShellView` is a small follow-up.
- **object-tree / JSON viewer** — `ObjectTree` (`Controls/ObjectTree.cs`): `Source` (object graph) or `Json` (string) → recursive tree over the restyled `TreeView`, type-colored monospaced values (string=success/number=primary/bool=warning/null=muted); walks `JsonNode`/dict/enumerable/POCO; invalid JSON → raw-string leaf. Screenshot-verified (nested `user{}`/`roles[]`/`null`). Covers `b-object-tree` + `b-json-viewer`.
- **xml-viewer** — `XmlViewer` (`Controls/XmlViewer.cs`): `Xml` string → `XDocument` → tree (elements `<tag>` primary, `@attributes`/`#text` success-colored leaves, monospace); invalid XML → raw leaf. Screenshot-verified. Covers `b-xml-viewer`.
- **kanban** — `Kanban` (`Controls/Kanban.cs`) over Core `KanbanColumn`/`KanbanCard`: horizontal token-styled columns (header + live count) each an `ItemsControl` bound to `column.Cards` (`ObservableCollection` → model moves update live), card surfaces; best-effort pointer drag-drop between columns. Screenshot-verified (3-column board). Covers `b-kanban` (recursive nesting deferred).
- **markdown-editor** — `MarkdownEditor` (split editor + live preview) + dependency-free `MarkdownRenderer` (static): a common Markdown subset (headings, `**bold**`/`*italic*`/`` `code` ``/`[text](url)`, lists, fenced code, hr) → token-styled controls. Screenshot-verified (H1 + bold + list + inline-code + code block). Covers `b-markdown-editor` (Markdig can replace the parser later).
- Avalonia suite now **65**. **Only `chart` remains** in STORY-035 — parked for a both-platforms plotting-lib decision (LiveCharts2/ScottPlot/OxyPlot).

## 2026-07-05 — Birko.Xaml.Gallery moved to the Consumers bucket
Relocated the gallery from `Birko/Framework/Birko.Xaml.Gallery` → `Birko/Consumers/Birko.Xaml.Gallery` so it mirrors `Birko.Web.Playground`: a **consumer/demo app**, not a framework project. It now references the `Birko.Xaml.*` assemblies via `ProjectReference` across the bucket (`../../Framework/...`), is **removed from `Birko.Framework.slnx` + `.code-workspace`**, and the framework test suite no longer depends on it (dropped the gallery-only `ParityScreenshotTests`; the gallery is run/validated standalone via `dotnet run`, like the Web playground's `verify.mjs`). Keeps its own git history. Framework Avalonia suite: 45 → 44.

## 2026-07-05 — Birko.Xaml.Avalonia — Tier-1 complete: Modal + DataGrid (EPIC-015 / STORY-034 done)
The last two Tier-1 controls, closing **STORY-034** (all ~20 restyled controls done). [tasks/EPIC-015/STORY-034](tasks/EPIC-015-birko-xaml-ui-framework/STORY-034-tier1-native-controls/STORY.md).
- **`Modal`** — centered dialog over a dimming backdrop (`IsOpen`/`Title`, backdrop-click closes, `--b-modal-width` card). A `Form` + Save/Cancel inside it = the **FormModal** pattern (screenshot-verified: titled card, required-asterisk form, buttons).
- **`DataGrid`** (`data-table`) — restyled with Birko tokens. DataGrid ships its theme as **Styles** (not a ResourceDictionary), so it's a separate `Controls/DataGridStyles.axaml` (includes DataGrid's Fluent theme + layers Birko tokens: header band via `--b-table-header-*`, cell text/font, grid lines) added to `Application.Styles`; needs the `Avalonia.Controls.DataGrid` package. Finstat's dark charcoal header band verified in the gallery.
- **3 new tests** (Modal toggle + FormModal screenshot, DataGrid header token) — Avalonia suite now **45**. CSS parity clean.
- **EPIC-015 is now 6/8 stories done** (029/030/031/032/033/034); only STORY-036 tail (ribbon/command-palette/user-tenant) and STORY-035 (Tier-2 composites) remain.

## 2026-07-05 — Birko.Xaml.Avalonia — Tier-1 tail: ToggleSwitch, BusySpinner, dropdown menu, Breadcrumb (EPIC-015 / STORY-034)
Filled in most of STORY-034's deferred controls — now **16 Tier-1 controls** done, only `DataGrid`/`modal` remain. [tasks/EPIC-015/STORY-034](tasks/EPIC-015-birko-xaml-ui-framework/STORY-034-tier1-native-controls/STORY.md).
- **`ToggleSwitch`** — token-driven; correctly declares the required `PART_MovingKnobs` + `PART_SwitchKnob` (the latter must be a `Panel`) so the XAML compiler's `AVLN2207`/`AVLN2205` contract passes; `:checked` moves the knob + turns the track primary.
- **`BusySpinner`** — custom `TemplatedControl` (renamed from `Spinner` to avoid colliding with Avalonia's built-in `Spinner`): a rotating token-colored `Arc`, default size from `BSpinnerSize`.
- **Dropdown menu** — `MenuFlyoutPresenter` (token surface) + `MenuItem` (hover/padding) ControlThemes.
- **`Breadcrumb`** — `ContentControl` that builds token-styled crumbs + separators in code, last crumb emphasized.
- **Gotcha captured** (project CLAUDE.md): a top-level ControlTheme animation `Style` (`<Style Selector="^ /template/ X"><Style.Animations>`) **silently breaks the whole theme's application** — scope animations inside the templated element's own `.Styles` (BusySpinner rotates via `Arc.Styles` + a `RotateTransform.Angle` animation).
- **6 headless tests** (ToggleSwitch checked-track, BusySpinner theme+arc, Breadcrumb crumbs+separators, dropdown themes registered, + the existing) — Avalonia suite now **42**; shown across themes in the gallery.

## 2026-07-04 — Birko.Xaml.Shell — app shell + navigation + page views (EPIC-015 / STORY-036, MVP)
The capstone: a working desktop CRUD app shape — sidebar chrome + navigation + generic list/detail/split page views binding the STORY-032 base VMs. New `Birko.Xaml.Shell` Avalonia assembly + platform-neutral nav/shell VMs in `Birko.Xaml.Core`. [tasks/EPIC-015/STORY-036](tasks/EPIC-015-birko-xaml-ui-framework/STORY-036-shell-page-bases/STORY.md) is **in-progress** (MVP done; ribbon/command-palette/user-tenant/FormModal deferred).
- **Navigation (Core, Avalonia-free — constraint #3):** `Navigation/ModuleDefinition` (the `buildModuleRoutes`/`ModuleManifest` analogue), `INavigationService`/`NavigationService` (module map + back-history + `Current` page VM), `Mvvm/ShellViewModel` (nav + `IThemeManager` + title; Navigate/Back/SetTheme commands), `Mvvm/SplitPageViewModel<T>`. Page-base VMs (`CrudViewModelBase`/`DetailPageViewModel`) gained a `Fields` schema so the generic views render a `Form`.
- **`Birko.Xaml.Shell` (Avalonia):** `ViewLocator` (`*ViewModel→*View` naming convention, else generic base-page mapping — Split before List since it derives from List); `Views/ShellView` (**sidebar** chrome = module nav + header title + theme switcher + content region via the ViewLocator + status bar — the `BSidebarAppShell` analogue); generic `ListPageView` (permission-gated New/Edit/Delete toolbar + search + inline create/edit `Form`), `DetailPageView` (`Form` + Save/Cancel), `SplitPageView` (master list + detail `Form` over `SplitPanel`).
- **Proven end-to-end** — a headless screenshot shows the full shell (sidebar Contacts/About nav, header title + theme switcher, a SplitPage list in the content region, status bar), all token-driven. **6 shell/nav tests** (navigation + Back, ViewLocator resolves Split/List/Detail VMs, shell renders the active page via the locator, nav swaps the page). Avalonia suite now **38**.
- **Page views use `x:CompileBindings="False"`** — their DataContext is a *generic* base VM with no fixed `x:DataType`, so bindings are reflection-based (documented in the project CLAUDE.md).
- **Deferred:** ribbon chrome (`BAppShell`), command palette, user-area / tenant switcher, a `FormModal` dialog (inline edit covers create/edit), content-transition animations, ListBox restyle/display templating.

## 2026-07-04 — Birko.Xaml — building blocks: Form + Drawer + SplitPanel (EPIC-015 / STORY-033)
The three controls the page layer composes, so the CRUD page bases stay declarative. Closes [tasks/EPIC-015/STORY-033](tasks/EPIC-015-birko-xaml-ui-framework/STORY-033-building-blocks-form-drawer-splitpanel/STORY.md). EPIC-015 now **5/8 stories done**.
- **`Form`** (keystone) — schema-driven (`Birko.Xaml.Avalonia/Controls/Form.cs`): binds `Fields` (`Birko.Xaml.Core.Forms.FormField[]`) + `Model` and generates labeled, two-way-bound inputs (Text/TextArea/Number→`TextBox`, Checkbox→`CheckBox`, Select→`ComboBox`) with a required asterisk, all token-styled. **Pairs directly with the STORY-032 VMs** — bind `Fields` + `CrudViewModelBase.EditingItem` / `DetailPageViewModel.Model` instead of hand-rolling XAML per screen. Verified in the gallery (renders + re-themes incl. finstat flat corners).
- **`Drawer`** — slide-in overlay (`IsOpen`/`Placement` left|right, backdrop-click closes), token width/bg.
- **`SplitPanel`** — master/detail over `GridSplitter` with responsive collapse (`:collapsed` below `CollapseWidth` hides the master; pixel master column so the splitter can drag).
- **Schema in Core, control in `.Avalonia`** — the `FormField` schema is platform-neutral (Avalonia-free, reusable by a future WPF `Form`); the control is the Avalonia view. Same split as i18n's logic/markup-extension.
- **8 headless tests** (Form generate/initial-bind/two-way/required-asterisk, Drawer visibility toggle, SplitPanel wide-vs-narrow collapse) + per-theme gallery screenshots. Avalonia suite now **31**.
- **Deferred:** DataAnnotations validation (only the required asterisk today), Drawer slide animation, `GridSplitter` drag precision.

## 2026-07-04 — Birko.Xaml.Core — i18n + base ViewModels (EPIC-015 / STORY-032)
`Birko.Xaml.Core` grew from theme abstractions into the thin, **Avalonia-free** platform core: i18n + base MVVM ViewModels + a CRUD port. Closes [tasks/EPIC-015/STORY-032](tasks/EPIC-015-birko-xaml-ui-framework/STORY-032-xaml-core-foundation/STORY.md). Its only dependency is CommunityToolkit.Mvvm (platform-neutral, works Avalonia + WPF).
- **i18n** — `Localization.II18n`/`I18n` (+ `I18n.Instance` singleton, mirrors Birko.Web's `i18n`): locale dictionaries, `this[key]` indexer (fallback → key), `SetLocale` (raises `INotifyPropertyChanged` + `LocaleChanged`), `Translate(key, args)` with `{placeholder}` interpolation.
- **`{l:Tr}` markup extension** lives in **`Birko.Xaml.Avalonia`** (`Markup/TrExtension.cs`), not Core — it must return an Avalonia `Binding`. It resolves through the Core singleton and re-resolves live on `SetLocale`. **Gotcha:** Avalonia doesn't observe `INotifyPropertyChanged` on **indexer** accessors, so `{l:Tr}` binds a small per-binding source's real `Value` property (refreshed on `LocaleChanged`) rather than `I18n[key]` directly.
- **Base ViewModels** (CommunityToolkit.Mvvm) — `BasePageViewModel` (busy/loaded/title + live re-localization), `CrudViewModelBase<T>` (observable items, selection, editing slot, **permission-gated** Create/Edit/Delete/Save/Refresh commands), `ListPageViewModel<T>` (client-side search), `DetailPageViewModel<T>` (load-by-id, gated Save).
- **`Data.ICrudDataSource<T>` port — deliberately NOT `IAsyncBulkStore<T>` directly.** Key architectural boundary: `Birko.Data.*` are shared **`.projitems`** (compiled into each importing assembly) while `Birko.Xaml.*` are **real assemblies** — importing the store projitems into Core would duplicate those types against a consumer's own aggregator (the hazard root CLAUDE.md warns about). So Core owns a thin CRUD port and the consumer supplies a ~10-line store→port adapter in the assembly that already has the Birko.Data types.
- **Avalonia-free enforced by test** — `Birko.Xaml.Core.Tests` asserts the Core assembly references no `Avalonia.*` (WPF-addendum constraint #1). **15 Core tests** (i18n, CRUD VM over a fake port, permission gating, i18n re-emit) + a headless `{l:Tr}` re-resolution test in `Birko.Xaml.Avalonia.Tests` (now 24). Registered in `.slnx` (`/Tests/`) + `.code-workspace`.

## 2026-07-04 — Birko.Xaml.Avalonia — Tier-1 restyled controls, first batch (EPIC-015 / STORY-034)
Started the Tier-1 control sweep (the ~80%-of-visual-value layer). `Birko.Xaml.Avalonia/Controls/` is now split into category `ResourceDictionary`s — **Buttons / Inputs / Toggles / Surfaces / Indicators / Overlays** — merged by `Controls.axaml` (which `BirkoTheme.axaml` includes). [tasks/EPIC-015/STORY-034](tasks/EPIC-015-birko-xaml-ui-framework/STORY-034-tier1-native-controls/STORY.md) is **in-progress**.
- **11 controls done, all token-driven** (`{DynamicResource B*}`, no hard-coded colors/sizes): `Button`, `TextBox` (single + multiline via `AcceptsReturn`), `Card`, `Badge`, `Tag`, `TabControl`/`TabItem`, `CheckBox`, `RadioButton`, `ProgressBar`, `ToolTip`, `ComboBox` (+ `ComboBoxItem`). Named `ContentControl` themes (`BCard`/`BBadge`/`BTag`) apply via `Theme="{StaticResource …}"`.
- **Verified visually** — the gallery now shows the full set; headless Skia screenshots per theme confirm parity, incl. finstat's flat/square corners + brand green flowing through checkbox/radio/progress/tab accents. **23 headless tests** (theme system + control themes + Tier-1 + screenshot).
- **Deferred** (need more than a mechanical restyle; some are STORY-035 candidates): `ToggleSwitch` (strict `PART_MovingKnobs`/`PART_SwitchKnob` + knob animation), a `Spinner` (custom control + rotation), `Menu`/dropdown, `table`, `data-table` (Avalonia `DataGrid` = separate pkg + row-height parity), `modal` overlay, `breadcrumb`.
- **Control-theme gotchas** captured in the project CLAUDE.md: `double`→`CornerRadius` needs a `CornerRadius` resource (generator now emits radius tokens as such); several native controls enforce required template parts (`AVLN2205`) — supply them or defer; `TextPresenter.Foreground` isn't bindable (let it inherit).

## 2026-07-04 — Birko.Xaml — Tier-0 gallery + first restyled controls, gate = GO (EPIC-015 / STORY-031)
Third slice of **EPIC-015** and the **go/no-go gate**: the first restyled `b-*`-equivalent controls + a runnable Avalonia gallery proving the token pipeline gives visual parity with Birko.Web and live theme swap. Closes [tasks/EPIC-015/STORY-031](tasks/EPIC-015-birko-xaml-ui-framework/STORY-031-tier0-gallery-validation/STORY.md). **Verdict: GO** — Tier-1 (STORY-034) proceeds.
- **First ControlThemes** — `Birko.Xaml.Avalonia/Controls/Controls.axaml`: token-driven `Button` + `TextBox` (implicit `{x:Type}` themes) and reusable `Card`/`Badge` (`ControlTheme` on `ContentControl`, applied via `Theme=`). Every visual value is `{DynamicResource B*}`, so controls re-theme live. New one-include `BirkoTheme.axaml` merges `Tokens.axaml` + `Controls.axaml`.
- **`Birko.Xaml.Gallery`** — a runnable Avalonia `net8.0` desktop app (Avalonia.Desktop + Fluent base), dev/validation artifact (not a shipped consumer). Theme switcher + Button/TextBox/Card/Badge; `dotnet run --project Birko.Xaml.Gallery`.
- **Gate proven visually** — a headless **Skia screenshot** test renders the gallery to a PNG per theme; all four (light/dark/neon/finstat) render distinctly and correctly, incl. **finstat's flat/square corners** (radius token → 0) vs rounded elsewhere. Same token source as the web → same look.
- **Generator fix surfaced by the gate** — a `double` radius token can't bind to a `CornerRadius` property (runtime `InvalidCastException` that aborts the ControlTheme). STORY-029's `AxamlEmitter` now emits `--b-radius*` as **`CornerRadius`** resources (not `x:Double`); other lengths stay `x:Double`. **CSS byte-parity unaffected** (`verify` clean).
- **15 headless tests** (`Birko.Xaml.Avalonia.Tests`, now with Fluent + Skia) — theme-system resolution (9) + control themes (Button/TextBox/Card re-theme per variant, `CornerRadius`-from-token, Badge findable) + the parity-screenshot capture. DesignTokens suite stays 30, `verify` clean.

## 2026-07-04 — Birko.Xaml.Core + Birko.Xaml.Avalonia — Avalonia theme system (EPIC-015 / STORY-030)
Second slice of **EPIC-015**: the Avalonia skin's theme system — drop in the generated token dictionaries and switch theme at runtime (light/dark/neon/finstat), matching Birko.Web. Closes [tasks/EPIC-015/STORY-030](tasks/EPIC-015-birko-xaml-ui-framework/STORY-030-avalonia-theme-system/STORY.md). **First real Avalonia/.NET assemblies in the `Birko\Framework` bucket** (the EPIC convention break — compiled AXAML through `.shproj`/`.projitems` is fragile), both `net8.0` (Avalonia 11.2.3; TFM differs from the framework's net10.0 because that's what Avalonia 11.2.3 targets). Registered in `Birko.Framework.slnx` (`/Xaml/`) + `.code-workspace`; referenced via `ProjectReference`, **not** the `Birko.Framework.csproj` aggregator (that's `.projitems`-only).
- **`Birko.Xaml.Core`** (Avalonia-free, WPF-addendum constraint #1 — enforced: no `using Avalonia.*`) — `ThemeInfo` (mirrors the web shell's `ThemeOption`), `BirkoThemes` (the 4 built-ins, in sync with the `Birko.DesignTokens` sheets + web `BUILTIN_THEMES`), `IThemeManager` (`Available`/`Current`/`ThemeChanged`/`SetTheme` — the XAML analogue of the web `setTheme`). STORY-032 grows this with i18n + base VMs.
- **`Birko.Xaml.Avalonia`** — `BirkoThemeVariants` (the `ThemeVariant` instances: Light/Dark reuse built-ins; **Neon** inherits Dark, **Finstat** inherits Light), `AvaloniaThemeManager : IThemeManager` (over `RequestedThemeVariant`), and the generated `Themes/Tokens.axaml`.
- **ThemeDictionaries, not swapped MergedDictionaries.** A single `Tokens.axaml` `ResourceDictionary` whose `ThemeDictionaries` hold one entry per theme; setting `RequestedThemeVariant` re-resolves every `{DynamicResource}` **live, no restart**. A spike de-risked this first: Avalonia resolves **custom** variants (neon/finstat), not just Light/Dark, via `TryGetResource(key, variant)` with `InheritVariant` fallback.
- **Key identity is the trick** — `ThemeDictionaries` keys are `{x:Static themes:BirkoThemeVariants.X}`, the *same* static `ThemeVariant` instances assigned to `RequestedThemeVariant`, so lookup matches by identity (not fragile string keys). **Brushes at root, colors per-variant**: one `SolidColorBrush` per color token with `Color="{DynamicResource BColorX}"`, so a swap updates the brush without duplicating it 4×; colors live per-theme in `ThemeDictionaries`. Controls bind `{DynamicResource BColorXBrush}` / `{DynamicResource BRadius}`.
- **Generator restructured** — STORY-029's `AxamlEmitter` now emits this one ThemeDictionaries file instead of 4 separate dicts. **CSS byte-parity is unaffected** (still `verify`-clean; the `git diff` on the web CSS stays empty).
- **8 headless tests** (`Birko.Xaml.Avalonia.Tests`, Avalonia.Headless.XUnit, net8.0) — the real `Tokens.axaml` loads, all 4 variants resolve `BColorPrimary`, `var()`-ref tokens (`BBorderFocus`) follow the active primary, lengths bake (finstat radius → 0), a live `RequestedThemeVariant` swap re-colors a `DynamicResource` brush, and `AvaloniaThemeManager` lists/switches themes. (DesignTokens suite adjusted to 30 for the single-file AXAML.)
- **Deferred:** composite/motion tokens (shadows/focus-rings/transitions/easings/gradients) map when a control needs them (STORY-034); gallery app is STORY-031; scoped `inverse` theme not emitted to AXAML.

## 2026-07-04 — Birko.DesignTokens — single-source token generator (EPIC-015 / STORY-029)
First slice of **EPIC-015 (Birko.Xaml)**: `tokens.json` becomes the single source of truth for all design tokens, and a C# tool generates every target so the web (CSS) and desktop (Avalonia XAML) design systems can never drift. Closes [tasks/EPIC-015/STORY-029](tasks/EPIC-015-birko-xaml-ui-framework/STORY-029-design-tokens-generator/STORY.md).
- **`Birko.DesignTokens` — the first real, buildable `.csproj` in the `Birko\Framework` bucket** (every other sibling is `.shproj`/`.projitems`). Justified: it is a build-time code-generation **tool**, not a runtime shared library, so it needs build output and is **not** imported into the `Birko.Framework.csproj` aggregator. Foreshadows EPIC-015's note that `Birko.Xaml.*` also ship as real assemblies. Registered in `Birko.Framework.slnx` (new `/Xaml/` folder) + `.code-workspace`.
- **CLI** — `generate` (everyday: emit CSS + AXAML from `tokens.json`), `verify` (diff on-disk CSS vs `tokens.json`, exit 1 on drift — for CI/pre-commit), `extract` (bootstrap/re-derive `tokens.json` from the current CSS). Path resolution follows the `$(BirkoSrc)`/`BIRKO_SRC` convention (walks up to the folder holding both `Framework` and `Web`).
- **Byte-identical CSS parity (the acceptance gate).** Each CSS file is modeled as `prologue` + `{selector} {` + ordered body lines + `}` + `epilogue`; every body line is one node — a structured `var` (name/value/**verbatim trailing comment**, which preserves the hand-authored comment-column alignment) or verbatim `raw` (comments, blanks). **Values** are single-sourced on the `var`; comments/layout round-trip verbatim. Regenerating all 5 files (`tokens.css` + `themes/{dark,neon,finstat,inverse}.css`) is byte-identical to the committed files, proven against `git show HEAD:`.
- **Line endings** — the repo is canonically **LF** (`core.autocrlf=true` had presented `tokens.css` as CRLF in the working tree; the 4 theme files were LF). The model is kept LF and comparisons normalize CRLF→LF, so generation is **machine-independent** (no dependency on a checkout's autocrlf state) — this fixed a latent "works on my machine" trap.
- **Avalonia AXAML** (first cut) — `Tokens.axaml` + `Theme.{Light,Dark,Neon,Finstat}.axaml` into `Birko.Xaml.Avalonia/Themes/`. `--b-color-x` → `Color` + paired `SolidColorBrush` (`BColorX`/`BColorXBrush`; `rgba` alpha folds into `#AARRGGBB`); rem/px → `x:Double` (rem baked at 16px; unitless `0` → 0); `--b-font*` → `FontFamily`. `var()` refs resolve **per theme**, so each dictionary is full & self-contained (a theme swap is a whole-dictionary replace) — all 4 expose an identical 181-key set. Composite/motion tokens (shadows, focus rings, transitions, easings, durations, gradients), `ThemeVariant`/`DynamicResource` wiring, and the scoped `inverse` partial in AXAML are **deferred to STORY-030**.
- **`tokens.json` is deliberately language-neutral** (no C#-isms, no logic in the data) so a later swap of the C# generator for a TypeScript one is a one-file emitter rewrite against the golden CSS — the schema and extracted data carry over untouched.
- **32 xUnit + FluentAssertions tests** (`Birko.DesignTokens.Tests`) — per-sheet CSS round-trip parity, extractor round-trip on the live files, single-source/uniqueness checks, AXAML well-formedness, per-theme resolution (primary + `var()`-ref follow-through), cross-theme key-set parity (swap safety), and color/length/key-name conversion unit tests.

## 2026-06-25 — Birko.Security.AspNetCore — server-side role resolution + claim-delimiter fix
`ICurrentUser.Roles` was always empty: the JWT deliberately omits roles and — unlike permissions — they were never resolved server-side, so anything relying on `Roles` silently got nothing. Roles now have the same per-request server-side resolution path permissions already had.
- **`IUserPermissionResolver.GetRolesAsync(userId, tenantId, ct)`** — new method, added as a **default interface method** returning an empty set so existing implementers don't break; role-store-backed resolvers override it (parallel to the existing `GetAsync` for permissions)
- **`PermissionResolutionMiddleware`** — new `RolesItemsKey` const; after stashing resolved permissions it now also calls `GetRolesAsync` and stashes the result in `HttpContext.Items[RolesItemsKey]`
- **`ResolvedPermissionsCurrentUser.Roles`** — reads the middleware-resolved set first, falls back to the role claim when the slot is absent (splitting on both `,` and `;`)
- **`ClaimsCurrentUser` delimiter fix** — the producer (`TokenServiceAdapter`) joins multi-values with `;` but both readers split on `,` only; `Roles` and `Permissions` now split on **both** `[',', ';']` (fixes e.g. a superadmin `*` packed into a joined permission claim not surfacing for `Contains("*")`)
- **Consumer responsibility** — the framework default returns empty; a consuming app must override `GetRolesAsync` (in Symbio: `UserPermissionResolver.GetRolesAsync` → cached → `RoleService.GetUserRoleNamesAsync`, batched, tenant-scoped, mirroring the permissions path)
- **13 new xUnit + FluentAssertions tests** (`Birko.Security.AspNetCore.Tests`) — `ResolvedPermissionsCurrentUserTests` (resolved set wins, claim fallback, both-delimiter split, empties), `PermissionResolutionMiddlewareTests` (populates both slots, null tenant, no-ops when unauthenticated / bad userId, default `GetRolesAsync` is empty), plus delimiter `[Theory]` cases in `ClaimsCurrentUserTests`. Suite green (77 total)

## 2026-06-24 — Birko.Web.Testing — shared E2E / browser-automation package
New fourth source-only sibling in the **`Birko\Web` bucket** (`Birko.Web.Testing`, pkg `birko-web-testing`) — a reusable browser-automation toolkit for every Birko.Web consumer (Symbio, Playground, Presenter, WorkoutTracker, …). Consumed by TypeScript `paths` via the Node test runner (not esbuild — no `build.js` alias). Not in any `.slnx`/`.sln`.
- **Two lanes + a driver-agnostic core.** **Playwright** = the test suite (`birkoPlaywrightPreset`, `runSmoke` route-sweep, fixtures `page/form/dataTable/nav/consoleGuard`, page objects). **Puppeteer** = utility scripts only (`launchSession` for PDF/screenshot/perf/scrape). **Core** (`/core`, no driver imports) = `RouteEntry` manifests, `b-*` selectors, `loginViaApi` (+ the `localStorage` auth snapshot `birko-web-shell`'s `createAuthStore` writes), one `attachCollector` (console + 4xx/5xx) that works for both drivers.
- **Selectors grounded in real source** — `b-data-table` `.row-action-trigger[data-id]` → top-level `b-dropdown-menu .item[data-id]`; `b-form` `[data-field]`/`[name]`; `b-sidebar`/`b-ribbon`; `BaseCrudPage` `#btn-create`/`#modal`/`#form`/`#btn-save`. Playwright CSS pierces shadow automatically; Puppeteer uses `>>>`.
- **One-Chromium policy** — Playwright owns the browser (`npx playwright install chromium`); Puppeteer reuses it (`PUPPETEER_SKIP_DOWNLOAD=1` + `PUPPETEER_EXECUTABLE_PATH`). Never install the drivers globally; pin per consumer. Note: a path-mapped source package resolves its deps relative to its own dir, so each consumer's tsconfig must also map `@playwright/test`/`puppeteer` → its `node_modules`.
- **Reference implementation** wired into Symbio at `Birko.Consumers/Symbio/tests/ui-e2e/` (config + `auth.setup` + Communication `smoke.spec` + Inquiries `communication.spec`); **typechecks clean**. Live run is the consumer's step (needs the dev stack up + a seeded Building). Docs: package `README.md`/`ENV.md`, `docs/web.md`, and the [[birko-new-project]] skill.

## 2026-06-19 — Birko.Web.Components — b-accordion + shared `coerceCssLength`
Closed [tasks/EPIC-001/STORY-028](tasks/EPIC-001-web-components-ui-polish/STORY-028-display-disclosure-components/STORY.md) (display & disclosure components), both surfaced while building the Birko.Web Playground. Note: these live in the **`Birko\Web` bucket** (frontend libs), not the .NET `Birko\Framework`.
- **`b-accordion`** (new `layout` component, 58th overall) — collapsible disclosure group. `setItems([{id,header,open?,disabled?}])` config mirroring `b-tabs.setTabs`; bodies via `slot="{id}"`. Single-open by default, `multiple` attribute allows several open. Native `<button>` headers (`aria-expanded`/`aria-controls`), `<section role="region">` panels toggled via `hidden`, keyboard Enter/Space (toggle) + Up/Down/Home/End (`rovingIndex` from `dom-utils`) across enabled headers. `size` (sm|md|lg) = vertical-footprint via `--b-control-min-height-*`. Emits `toggle` `{id,open}`. No new i18n keys (headers are consumer-supplied; state is conveyed via ARIA). Added to the playground gallery.
- **`coerceCssLength(value, unit='px')`** (new in `Birko.Web.Core`, `src/css/length.ts`) + **`BaseComponent.lengthAttr(name, fallback, unit)`** — coerce a bare-number length (`"160"` → `"160px"`) so it can't produce the invalid `style="height:160"` the browser drops (which let a `height:100%`/`width:100%` child stretch unboundedly). Routed `b-chart` (`height`), `b-skeleton` (`width`/`height`/`size`), and the four data viewers (`b-json-viewer`/`b-object-tree`/`b-pre`/`b-xml-viewer`, `max-height`) through it — six components, same latent bug.

## 2026-06-15 — Birko.Data.InMemory — in-memory store backend + test-fake consolidation
New `Birko.Data.InMemory` sibling: the simplest possible store, backing the entity set with a thread-safe `ConcurrentDictionary<Guid, T>` and no persistence. Built to be the canonical **test double** (one correct implementation instead of a hand-rolled fake per test project), a **reference implementation** (the `AbstractJsonStore` dictionary model minus the file I/O), and a zero-setup **prototyping/demo** backend.
- **Stores** — `InMemoryStore<T>` (sync, `AbstractBulkStore<T>`) and `AsyncInMemoryStore<T>` (async, `AbstractAsyncBulkStore<T>`), plus `AbstractInMemoryStore<T>` / `AbstractAsyncInMemoryStore<T>` base classes. Both implement the **full** `IBulkStore<T>` / `IAsyncBulkStore<T>` contract — filter-based `Update(filter, …)` / `Delete(filter)`, `ReadFirst`/`ReadFirstAsync`, ordering + paging, and `IAggregatableStore<T>` / `IAsyncAggregatableStore<T>` via `AggregateHelper.LinqAggregate(Async)` — which the ad-hoc fakes never fully did
- **Conventions honored** — overrides only the `*Core` methods (lazy-init preserved); `Read(Guid)` / `ReadAsync(Guid)` do O(1) dictionary lookups; `Delete(filter)` / `DeleteAsync(filter)` do a single pass; bulk reads return a `List<T>` snapshot so the concurrent dictionary can mutate mid-enumeration. No settings class — `ISettingsStore<Settings>` is implemented as a no-op purely for drop-in compatibility (an in-memory store can stand in for a JSON/SQL store in the same wiring)
- **40 xUnit + FluentAssertions tests** (`Birko.Data.InMemory.Tests`) covering both stores: CRUD, bulk ops, filter update/delete, ordering/paging, lazy-init, aggregation, `Save`, `Destroy`, settings surface, and async cancellation
- **Fake consolidation** — migrated five hand-rolled in-memory stores across four sibling test repos to subclass the new store, deleting ~250 lines of duplicated boilerplate: `Birko.Security.OAuth.Server.Tests` (78→14 lines; the 5 marker stores are now bare subclasses), `Birko.Validation.Tests` (~90-line nested fake → 4 lines), `Birko.Localization.Data.Tests` (kept only `Seed`), and `Birko.Data.Sync.Tests` (`TestBulkStore` + `TestSyncKnowledgeItemStore`, keeping only the sync-bookkeeping members). All four suites stay green (43 / 122 / 26 / 21)
- Registered in `Birko.Framework.slnx` (Data.NoSQL + Tests folders), `Birko.Framework.code-workspace`, and the `Birko.Framework.csproj` aggregator

## 2026-06-15 — Birko.Data.Stores — async stores observe cancellation consistently
`AbstractAsyncStore.EnsureInitializedAsync` now calls `ct.ThrowIfCancellationRequested()` at the top. **Behavior change:** every public async CRUD method funnels through this gate, so an already-cancelled `CancellationToken` now surfaces as `OperationCanceledException` even on an already-initialized store (previously the gate returned at `if (_initialized) return;` without checking the token, so cancellation was only observed on the very first, uninitialized call). This is the idiomatic .NET contract and affects only callers that pass a cancelled token — which is what they asked for.
- **Regression fix** — `AsyncStoreTests.Operations_ShouldRespectCancellationToken` was red on `main`: written 2026-03-11 when the in-memory test store overrode the *public* async methods as token-ignoring no-ops, it went stale when the **lazy-init refactor (2026-04-10)** routed all public methods through `EnsureInitializedAsync(ct)`. Its assertion (`NotThrowAsync<TaskCanceledException>`) contradicted the test's own name; corrected to `ThrowAsync<OperationCanceledException>` (the base type also catches `TaskCanceledException`)

## 2026-06-15 — Birko.Data.Stores — `ReadFirst` / `ReadFirstAsync` on bulk stores
Closed a sharp overload-shadowing footgun in the store hierarchy. On any bulk store, `store.Read(filter)` does **not** return a single entity (the `IStore<T>` contract) — it returns the whole `IEnumerable<T>` result set. This is C# member lookup, not overload preference: a bulk store declares the collection overload `Read(filter, orderBy, limit, offset)`, and the compiler only keeps methods named `Read` declared in the *most-derived* type that declares any such method, so the inherited single-result `Read(filter)` is removed from the candidate set entirely (reachable before only by casting to `IReadStore<T>`). The same applied to `ReadAsync`.
- **New single-result accessor** — `IBulkReadStore<T>.ReadFirst(filter)` → `T?` and `IAsyncBulkReadStore<T>.ReadFirstAsync(filter, ct)` → `Task<T?>`, added as **default interface methods** (delegate to the cast-through-`IReadStore<T>` path) so every existing `IBulkStore<T>` implementer — including the decorator/wrapper chain — gets them with zero breakage, and interface-typed callers can use them directly
- **Concrete `public virtual` overrides** on the four bulk base classes — `AbstractBulkStore<T>`, `DataBaseBulkStore<DB,T>`, `AbstractAsyncBulkStore<T>`, `AsyncDataBaseBulkStore<DB,T>` — so concrete-typed callers (the common case) call `ReadFirst` directly; each delegates to `base.Read(filter)` / `base.ReadAsync(filter, ct)`, which routes through the single-row `ReadCore` (the SQL stores already issue `LIMIT 1`). Override on a platform store for native single-row optimization
- **Non-breaking** — `Read(filter)` keeps returning the collection; nothing currently working changes. `ReadFirst` is purely additive. Named `ReadFirst` (not `ReadSingle`) because it is `FirstOrDefault` semantics, not uniqueness-enforcing
- **7 xUnit + FluentAssertions tests** (`Birko.Data.Tests/Stores/BulkStoreReadFirstTests.cs`) — single-match, no-match→null, the collection-vs-single distinction, and reachability through `IBulkStore<T>` / `IAsyncBulkStore<T>` for both sync and async
- Documented in the **Conventions** section above

## 2026-06-15 — Birko.Web.Components — accessibility (ARIA / screen-reader) pass
Closed the accessibility gaps found in an audit of the `b-*` catalogue. Adds shared infrastructure so new components stay accessible by default, plus a new [`Birko.Web.Components/ACCESSIBILITY.md`](../Birko.Web.Components/ACCESSIBILITY.md) reference. Form-association via `ElementInternals` is deliberately out of scope (it's a feature, not an SR gap) — tracked in [tasks/EPIC-001/STORY-023/TASK-035](tasks/EPIC-001-web-components-ui-polish/STORY-023-form-associated-elements/TASK-035-element-internals-form-association.md).
- **`BaseComponent.uid`** (`Birko.Web.Core`) — stable per-instance id prefix, allocated lazily, surviving re-renders. Used to mint deterministic element ids for `aria-*` IDREFs (`${this.uid}-error`, `${this.uid}-body`, `${this.uid}-tip`)
- **Form-validation ARIA** — new `fieldAria()` + `renderError()` helpers in `inputs/label-hint.ts`. `fieldAria({uid, error, required})` spreads `aria-invalid`/`aria-describedby`/`aria-required`; `renderError(uid, error)` renders the error as a `role="alert"` live region linked via `aria-describedby`. Wired across **12 inputs** (input, textarea, select native+combo, color-picker, multi-select, tag-input, markdown-editor, date-picker native+custom, datetime-picker, time, range, date-range-picker). `aria-required` only on non-native (div-based) controls; native `required` covers the rest
- **`aria-expanded`** on every expand/collapse toggle — `b-tree-menu` (on the `treeitem`; invalid empty value for leaves fixed; `aria-busy` while lazy-loading), `b-kanban` card toggles (+ `aria-controls`), `b-object-tree` (now full `tree`/`treeitem`/`group` semantics), `b-form` collapsible group legends (now `role="button"` + Enter/Space activation + `aria-controls`), `b-sidebar` toggle
- **Shared `.sr-only` utility** — new `srOnlySheet` (`@sheet srOnly` in `shared-styles.css`, + `.sr-only-focusable`), replacing the copy previously private to `b-kanban`
- **`b-breadcrumb`** rebuilt as `nav > ol > li` with `aria-label="Breadcrumb"` and `aria-current="page"` on the last crumb
- **`b-command-palette`** — polite `role="status"` live region announcing result counts / "Searching…" / "No results", plus `role="combobox"` + `aria-controls` + `aria-activedescendant` on the search input
- **`b-ribbon`** — fixed broken `aria-controls` (every tab pointed at a per-tab panel id, but only the active tab's panel exists; now a single static `ribbon-panel` id, omitted in `tabs-only` mode); mobile tab headers gained `aria-expanded` + `aria-controls` (kept in sync on toggle); mobile `<dialog>` gained `aria-labelledby`
- **Reference/keyboard sweep across nav + data + inputs** —
  - `b-tabs`: tab buttons had no `id`, so each panel's `aria-labelledby` pointed at nothing → added `id="tab-${id}"` (panels reference it)
  - `b-button`: now forwards `aria-label` / `aria-current` / `title` from the host to the inner shadow `<button>` (they were previously dropped, so e.g. `b-pagination`'s "Previous page" never reached AT)
  - `b-dropdown-menu`: trigger exposes `aria-haspopup`/`aria-expanded` immediately, not only after first open
  - `b-multi-select`: invalid `role="listbox"` wrapping checkboxes → `role="group"` + `aria-label` + `aria-controls` (it's a checkbox group, not a listbox)
  - `b-data-table`: select-all + per-row selection checkboxes gained `aria-label` (new `labels.selectAll` / `labels.selectRow`)
  - `b-table`: sortable headers were click-only → inner `<button>` makes them keyboard-operable while the `<th>` keeps `columnheader`/`aria-sort`
  - `b-segmented` + `b-option-group`: were `tab`/`tablist` (or plain buttons) with no panels and no keyboard nav → now proper `radiogroup`/`radio` with roving tabindex + arrow/Home/End selection
  - `b-inline-edit`: click-only display → `role="button"` + `tabindex` + Enter/Space
  - `b-file-upload`: the native input is `display:none`, and the dropzone wasn't focusable → keyboard users couldn't upload; dropzone is now `role="button"` + `tabindex` + Enter/Space (+ focus ring), new `bwc.fileUpload.browse` label
- **De-duplication** — extracted a shared `src/dom-utils.ts` (`escapeHtml` / `escapeAttr`, `isActivationKey`, `rovingIndex`). Replaced **16** per-component copies of `_escapeHtml`/`_escapeAttr`/`_esc` (and `cell-renderers.ts`'s standalone pair — whose `escapeAttr` didn't escape `&`, now fixed) and the duplicated radio-group / Enter-Space keyboard logic with imports from it
- **Smaller fixes** — `b-button` loading sets `aria-busy` (+ `aria-hidden` spinner); `b-confirm-dialog` gets `aria-labelledby`/`aria-describedby`; `b-tooltip` links trigger→tip via `aria-describedby` (cross-shadow slotted-content naming documented as a known limitation)
- New i18n keys `bwc.palette.resultsCount`, `bwc.breadcrumb.label`. Documented in `Birko.Web.Components` CLAUDE.md (new **Accessibility** section + checklist item) and README

## 2026-06-11 — Birko.Communication.gRPC + .Server — gRPC client/server primitives
New gRPC support split into a client and a server shared project, mirroring the existing `Birko.Communication.REST` / `.REST.Server` split (client over `Grpc.Net.Client`, server over `Grpc.AspNetCore` which pulls in ASP.NET). Closes [tasks/EPIC-009/STORY-019/TASK-026](tasks/EPIC-009-communication-protocols/STORY-019-grpc/TASK-026-grpc-client-server.md). Code generation (`.proto` → C#) is intentionally out of scope — consumers bring generated clients/services via `Grpc.Tools`; these primitives configure and wrap them.
- **`Birko.Communication.gRPC`** (client) — `GrpcSettings : RemoteSettings` (`Endpoint` aliases `Location`; `MaxReceiveMessageSizeBytes` / `MaxSendMessageSizeBytes` / `DeadlineSeconds` / `Credentials` / `ExtraMetadata`); `GrpcChannelPool` (endpoint-keyed `ConcurrentDictionary` cache of reusable `GrpcChannel`s — `GetChannel` / `Remove` / `Clear`, mirrors `RestClient.GetClient`); `GrpcClientFactory.CreateClient<TClient>()` (constructs any generated `ClientBase` over a pooled channel or explicit `CallInvoker`, applying interceptors via `CallInvoker.Intercept`); `GrpcAuthenticationInterceptor` (client `Interceptor` overriding all five call kinds, token-provider or raw `Action<Metadata>` constructor); `GrpcException` (wraps `RpcException` → `StatusCode` / `Detail` / `Trailers`, mirrors `GraphQLException`)
- **`Birko.Communication.gRPC.Server`** (server) — `GrpcServerSettings : Settings` (`EnableDetailedErrors`, message-size caps, `EnableReflection`); `AddBirkoGrpc(this IServiceCollection, GrpcServerSettings?)` DI extension (in `Microsoft.Extensions.DependencyInjection` namespace, returns `IGrpcServerBuilder`); `GrpcServerAuthenticationInterceptor` (server `Interceptor` overriding all four handler kinds, validates request metadata via a `Func<Metadata, ServerCallContext, Task<bool>>`, throws `RpcException(Unauthenticated)` on failure)
- **Settings** descend the `RemoteSettings` (client) / `Settings` (server) chain; shared projects carry no `PackageReference` — the importing csproj supplies `Grpc.Net.Client` / `Grpc.AspNetCore` (+ the `Microsoft.AspNetCore.App` framework reference for the server)
- **32 xUnit + FluentAssertions tests** (24 client + 8 server) — settings, channel-pool caching/eviction/guards, interceptor metadata injection (captured-continuation), client factory over an in-memory `CallInvoker`, exception mapping; server settings, `AddBirkoGrpc` DI registration, and the auth interceptor against an in-memory `ServerCallContext`
- Registered in `Birko.Framework.slnx` (Communication + Tests folders) and `Birko.Framework.code-workspace`

## 2026-06-10 — Birko.Web.Components — `b-table` uniform row height
Fixed the long-standing visual mismatch where the `b-table` / `b-data-table` header band rendered shorter than body rows. The header CSS was already balanced for *plain text* (the `th` carries `+1px` extra vertical padding and a `2px` bottom border to offset its smaller `--b-text-xs` font vs the body's `--b-text-sm`), so text-only tables matched within a pixel. The visible gap appeared in `b-data-table`, whose body cells carry **controls** — the `size="sm"` row-action `⋮` `b-button` (`b-data-table.ts:451`), selection checkboxes, badges — whose intrinsic height (~24–26px) inflates `tbody` rows past the ~33px header. `vertical-align: middle` centred them but couldn't shrink the band.
- **`--b-table-row-height` token** — both `th` and `td` now set `height: var(--b-table-row-height, var(--b-control-min-height, 2.375rem))` (38px) with `box-sizing: border-box`, `vertical-align: middle`, and vertical padding dropped to `0` (horizontal `--b-space-md` kept). The fixed band height now drives the row; single-line content — plain text, `size="sm"` *and* default `b-button`s (both fit under 38px), badges, checkboxes, inline-edit inputs — all centre within one consistent height, header included. Wrapped/multi-line content still grows the row gracefully; the empty-state `.empty` cell keeps its `--b-space-3xl` padding (class beats element selector)
- **Consumer override** — set `--b-table-row-height` on the `<b-table>`/`<b-data-table>` instance (or globally on `:root`) for denser/airier grids, e.g. `--b-table-row-height: var(--b-control-min-height-sm)` (28px). Works on `b-data-table` too since it wraps a `b-table`
- Documented in `Birko.Web.Components` README design-token table

## 2026-06-10 — Birko.Web — `finstat` theme + 5 new themeable tokens
Added a fourth built-in theme that reproduces the Finstat web app's brand look, so a Birko.Web app (e.g. a migrated Finstat admin SPA) can match the existing product visually. Adding it surfaced 5 design facets that had no `--b-*` slot — those are now first-class tokens (so any theme can set them), wired into the components with defaults that preserve the existing look.
- **`[data-theme="finstat"]` token block** in `Birko.Web.Components/css/tokens.css` — extracted from Finstat's LESS design tokens (`finstat/DevContent/less/`, catalogued in `finstat/LESS_TOKENS.md`). Brand green primary (`#25ba7a`, hovers *lighter* `#33db93` per Finstat's actual button behavior), warm-grey surfaces (page `#f3f2f0`, white cards), charcoal text (`#434040`), `"Roboto", Arial` font, blue focus glow (`#54b9e8`), and Finstat's signature **flat/square corners** (`--b-radius*: 0`, since its `@border-radius-*` are all `0px`). Shadows mirror Finstat's `@box-shadow` / `@box-shadow-dropdown`. `-light` tints and darker danger-hover are derived (Finstat had no token for those slots)
- **5 new tokens** (defined in `:root` with current-look defaults, overridden in `finstat`):
  - **`--b-font-heading`** — title/heading family (default `var(--b-font)`); wired into the card header (`b-card`) and the shared `overlayHeader` sheet (`b-modal` / `b-drawer` titles). Finstat → `"Roboto Condensed"`
  - **`--b-table-header-bg` / `--b-table-header-text` / `--b-table-header-text-hover`** — `b-table` `<th>` band (defaults `var(--b-bg)` / `var(--b-text-secondary)` / `var(--b-text)`). Finstat → dark `#434040` band + white text (`@table-header-bg` / `@table-header-color`)
  - **`--b-row-hover-bg`** — `:host([hoverable])` row hover in `b-table` (default `var(--b-bg-tertiary)`). Finstat → warm-yellow `rgba(253,222,129,.3)` (`@clr-hover`)
- Documented in `Birko.Web.Components` README + CLAUDE.md

## 2026-06-10 — Birko.Web — modular, per-project opt-in themes
Made themes pluggable so each consumer app ships only the theme tokens it actually uses, instead of every theme sitting in one `tokens.css`. **Behavior change:** the switcher no longer hard-codes light/dark/neon/finstat — apps register what they want.
- **CSS split** — `Birko.Web.Components/css/tokens.css` now holds only the base/light `:root` tokens (+ reduced-motion). Each alternate theme moved to its own file under `css/themes/` (`dark.css`, `neon.css`, `finstat.css`). A project links/bundles `tokens.css` + only the theme files it uses; unused theme bytes never load. A project-private theme is just a `[data-theme="my-brand"]` block in the app's own CSS — no framework edit
- **Theme registry** (`Birko.Web.Shell/src/shell/theme-registry.ts`) — `registerTheme()` / `registerThemes()` / `unregisterTheme()` / `getRegisteredThemes()` + `BUILTIN_THEMES` (ready-made `{id,label,icon}` for light/dark/neon/finstat — metadata only, CSS still opt-in). `'light'` is always present and can't be removed. Exported from `birko-web-shell`
- **Shell wiring** — `BCoreAppShell.getAvailableThemes()` now returns `getRegisteredThemes()` (was a hard-coded array). `renderThemeDropdown()` auto-hides the switcher when fewer than 2 themes are registered (a single-theme app has nothing to switch). App bootstrap: `registerThemes([BUILTIN_THEMES.dark, BUILTIN_THEMES.finstat])` + link the matching CSS
- **Migration** — apps that relied on the old default switcher must add a one-line `registerThemes([...])` in bootstrap (and link the theme CSS) to restore the entries they want
- Documented in `Birko.Web.Components` README/CLAUDE.md + `Birko.Web.Shell` README (new "Themes" section)
- **Base-token upstreaming** (from the Symbio consumer) — promoted genuinely-universal tokens into Birko base `:root` so consumers need fewer local overrides: a **status-alpha** system (`--b-color-{danger,success,warning,info}-alpha-bg/-border`), a **neutral overlay** system (`--b-overlay-subtle/light/medium`), and scale extensions (`--b-text-4xl`, `--b-icon-2xl`, `--b-border-width-thick`). `dark.css`/`neon.css` retune alpha+overlay for dark surfaces. Also fixed a latent z-index bug: `--b-z-dropdown` `100 → 220` so menus overlay sticky bars (`--b-z-sticky: 200`). Symbio now imports neon/finstat (which carry their own alpha/overlay) and a build-time token-parity guard warns when Birko base adds tokens Symbio's `:root` lacks

## 2026-06-08 — Birko.Web.Shell — `renderHeaderActions()` hook
Added a first-class extension seam for app-specific header controls, replacing the prior practice of overriding `renderThemeDropdown()` to smuggle in unrelated buttons.
- **`BCoreAppShell.renderHeaderActions(): string`** — new `protected` hook, returns `''` by default. Rendered at the left edge of the header action cluster (before the theme switcher and user area) in all three layouts: the core/minimal `renderHeader()`, the sidebar shell (reuses core's header), and `BAppShell`'s ribbon `after-tabs` slot. The header is not re-rendered by `refresh*()`, so subclasses wire returned controls once in `onMount()` and keep mutable state in sync from store subscriptions
- **Why** — `renderThemeDropdown()` is documented as rendering only the theme switcher, and the shell's `refreshThemeMenu()`/`_setupThemeDropdown()` assume its markup *is* the switcher. The old hack (prepend custom markup, chain `super.renderThemeDropdown()`) silently dropped the custom controls whenever `showThemeSwitcher` was false, and hid the extension point from the base class
- **Consumer migration** — the gameshow control shell (`gs-control-shell`, the only consumer that was overriding `renderThemeDropdown`) now overrides `renderHeaderActions()` for its key-color picker + reload button; its `onMount` wiring is unchanged. `renderThemeDropdown()` remains for legitimately restyling the switcher itself. Documented in `Birko.Web.Shell` CLAUDE.md + README

## 2026-06-08 — Birko.Web.Components — b-color-picker
New `inputs` component backported from the Gameshow control surface (its chroma-key backdrop picker, previously a raw native `<input type="color">`).
- **`<b-color-picker>`** — pairs a native color swatch (reskinned with `--b-*` tokens; the swatch opens the OS color dialog) with a monospace hex text field. Both stay in sync: dragging the swatch live-previews into the text field, typing a valid hex live-previews on the swatch, and either control commits on `change`.
- Accepts loose hex input (`#rgb`, `rgb`, `#rrggbb`, `rrggbb`); the canonical `value` and the `change` detail are normalized to lowercase `#rrggbb`. Bad hex snaps back to the current value on commit.
- **Opt-in `alpha`** — adding the attribute shows an opacity slider (native `<input type="range">`, track tinted over a token checkerboard so opacity reads visually) and switches the canonical value to 8-digit `#rrggbbaa`; the text field then accepts `#rgba`/`#rrggbbaa` too. The native swatch is sRGB-only, so RGB comes from the swatch and the alpha byte from the slider. Typing a 6-digit hex in alpha mode preserves the current slider alpha.
- Two-event contract mirroring native: `input` = ephemeral live preview during any drag/typing (no attribute reflection → no re-render storm), `change` = committed (attribute reflected). Standard form-input surface: `formFieldSheet` + `formControlSheet`, `label`/`hint`/`error`/`required`/`disabled`, `size` (vertical-footprint — swatch matches `--b-control-min-height*`), i18n via `bwc.colorPicker.*`.

## 2026-06-05 — Birko.Web.Components — b-button-group + b-toolbar
Two new layout components backported from the Gameshow control surface (its contest transport controls):
- **`<b-button-group>`** — bordered, padded, rounded cluster (`--b-bg-secondary` fill, `--b-radius-lg`) that makes related `b-button`s read as one unit (e.g. Start/Pause/Stop). Purely presentational: `role="group"`, optional `label` → aria-label, default slot only — slotted buttons keep their own variant/size/clicks.
- **`<b-toolbar>`** — flex row (`--b-space-lg` gap, wraps) laying out the clusters; `role="toolbar"`, optional `label`. An `end` slot pushes content to the far edge — the conventional spot for destructive/exit actions (the end container hides itself when empty so no phantom trailing gap, same slotchange pattern as `b-card`).

## 2026-06-05 — Birko.Web.Shell — user area hides for anonymous apps
`BCoreAppShell.renderUserDropdown()` (inherited by `BSidebarAppShell` + `BAppShell`/ribbon) now follows the shell's return-value feature-toggle convention instead of always rendering a dropdown:
- **`getUserName()` returns `''`** → the whole user area (avatar + name + dropdown) is omitted — for anonymous apps (kiosks, public dashboards, ribbon apps without auth)
- **`getUserMenuItems()` returns `[]`** → static avatar + name badge (`.user-trigger.is-static`, no pointer cursor/hover) instead of a dropdown that opened an empty list
- `refreshUserMenu()` no-ops when items are empty; switching anonymous ↔ signed-in needs a full `update()` (apps already re-render on auth change since the username is baked into `render()`)

## 2026-05-30 — Birko.Web — `neon` theme + header theme switcher
Added a third built-in theme and a built-in theme switcher to all shells.
- **`neon` theme** — new `[data-theme="neon"]` token block in `Birko.Web.Components/css/tokens.css`: dark navy base (`#0b0f1a`), neon green primary (`#8cffb0` with dark `#06301a` text), magenta danger (`#ff4466`), cyan info (`#66e0ff`), amber warning (`#ffaa44`). Mirrors the `dark` theme's override set plus neon focus glows and an `--b-input-thumb-bg` flip
- **`--b-bg-gradient` token** — only defined in the `neon` theme (`radial-gradient(circle at 50% 30%, #16306a 0%, #0b0f1a 70%)`); the shell content area uses `var(--b-bg-gradient, var(--b-bg-secondary))` so light/dark are unaffected and any theme can opt into a radial backdrop
- **Theme switcher** — `BCoreAppShell` now renders a theme dropdown in the header (inherited by `BSidebarAppShell` + `BAppShell`/ribbon). New API: `setTheme(id)` (applies `data-theme`, persists to `{storagePrefix}-theme`, emits `theme-change`), `currentTheme` getter, `getAvailableThemes()` (override to add/localize), `themeMenuLabel`, `showThemeSwitcher`, `renderThemeDropdown()` helper, `refreshThemeMenu()`. Active theme shown with a checkmark; trigger shows the active theme's glyph. Reuses the existing `data-theme` restore path — no new persistence wiring
- New `ThemeOption` type in `shell-types.ts`. Switcher works out-of-box with English labels (no consumer i18n keys required)

## 2026-05-29 — Birko.Security.OAuth.Server — OAuth2 authorization server
New shared project that issues tokens — complements the existing `Birko.Communication.OAuth` client. Pure handler library (no ASP.NET dep); a host wires the four handlers to whatever HTTP framework it's running. Closes [tasks/EPIC-009/STORY-020/TASK-027](tasks/EPIC-009-communication-protocols/STORY-020-oauth2-server/TASK-027-birko-security-oauth-server.md).
- **Four grant types** — `client_credentials`, `authorization_code` (+ PKCE), `refresh_token`, RFC 8628 `urn:ietf:params:oauth:grant-type:device_code`. `password` and implicit are intentionally not supported (deprecated by OAuth 2.1)
- **Composition root** — `OAuthServer` owns one handler per endpoint: `Token`, `Authorize`, `DeviceAuthorization`, `ClientRegistration`. Hosts route their HTTP endpoints to those handlers
- **Persistence via `Birko.Data.Stores`** — five new entity models (`OAuthClient`, `AuthorizationCode`, `RefreshTokenRecord`, `DeviceCodeRecord`, `ConsentRecord`) plus matching `IXxxStore : IAsyncStore<T>` interfaces with default-interface-method lookups (`GetByClientIdAsync`, `GetByCodeAsync`, `GetByHashAsync`, …). Any backend that implements `IAsyncStore<T>` works
- **Security defaults** — PKCE required for public clients (`RequirePkceForPublicClients` = true), refresh-token rotation enabled (`RotateRefreshTokens` = true, per RFC 6819 §5.2.2.3). Client secrets and refresh tokens stored as SHA-256 hashes with `CryptographicOperations.FixedTimeEquals` verification — plaintext only exists in transit. Authorization codes are single-use (`Used` flag set on redemption)
- **Settings** — `OAuthServerSettings : Settings` (extends `Birko.Configuration.Settings`) — `AccessTokenLifetimeSeconds` (3600), `RefreshTokenLifetimeSeconds` (14d), `AuthorizationCodeLifetimeSeconds` (60), `DeviceCodeLifetimeSeconds` (600), `DeviceCodePollingIntervalSeconds` (5), `Issuer`, `RotateRefreshTokens`, `RequirePkceForPublicClients`, `SupportedScopes`
- **Token signing** — composes with existing `Birko.Security.Jwt` `JwtTokenProvider` (or any `ITokenProvider`). The handler builds the claims dictionary (`sub`, `client_id`, `iss`, `scope`) and delegates to the provider
- **RFC 8628 device flow** — `DeviceAuthorizationHandler` issues `device_code` + ambiguity-free `user_code` (alphabet `BCDFGHJKMNPQRSTVWXYZ23456789`); `ApproveAsync(userCode, userId, approved)` is the consent-UI bridge. Token endpoint enforces poll interval as `slow_down`, `authorization_pending` until the user clicks Allow, `access_denied` on Deny, `expired_token` after `DeviceCodeLifetimeSeconds`
- **Dynamic client registration** (RFC 7591) — `ClientRegistrationHandler.RegisterAsync` returns the plaintext secret once at registration; subsequent `GetAsync` calls omit it. `ClientType` is immutable post-creation. Host gates this endpoint behind its own admin-only policy
- **43 xUnit + FluentAssertions tests** — one success + one failure path per grant type plus PKCE/redirect-URI/replay/expiry edges, full device-flow lifecycle, all four `OAuthErrorCodes` callsites exercised
- **Registered in** `Birko.Framework.slnx` (Security folder + Tests folder), `Birko.Framework.code-workspace`, and `Birko.Framework.csproj` aggregator

## 2026-05-28 — Task tracking — `tasks/` folder + `/tasks` skill
Introduced hierarchical task tracking (Epics → Stories → Tasks) as markdown files under `tasks/`. Pilot import migrated all open work from the former `TODO.md` into a structured backlog: **12 EPICs, 22 STORIES, 34 TASKs**, organized by area of concern (Web.Components polish, Data.Redis, Caching.NCache, Storage cloud providers, Messaging/MessageQueue expansion, Telemetry exporters, Health checks, Communication protocols, RavenDB index ergonomics, Test coverage gaps, MQTT v5). Each TASK is self-contained (Context / Acceptance criteria / Out of scope) so a human or AI agent can pick it without re-discovery. Old `TODO.md` removed (history preserved in git).
- **Skill location** — `~/.claude/skills/tasks/` (global, reusable across projects)
- **Verbs** — `/tasks new`, `/tasks triage`, `/tasks pick`, `/tasks close <ID>`, `/tasks import <file|--github|--jira>`, `/tasks export <ID> --to github|jira`, `/tasks migrate --to github|jira`
- **Modes** — `local` (file-only, default) and `hybrid` (files + GitHub Issues / Jira export via `gh` CLI / Atlassian MCP). Configured per project in `tasks/.config.yml`
- **Shape detection** — meta-repo (Birko.Framework) uses per-sub-project `Birko.X/tasks/` for project-local work and root `tasks/` for cross-cutting epics with `affects: [Birko.AI, Birko.Data, ...]`; consumer solutions use solution-root `tasks/`
- **Lifecycle** — status-only, no archiving. Dashboard hides done by default; epics/stories are often open-ended areas of concern
- See [tasks/README.md](tasks/README.md) for the live dashboard

## 2026-05-28 — Birko.AI.Agents — Prompt convention realignment
Audited all 20 agents in `Birko.AI.Agents` against Anthropic's "Building Effective Agents" principles (simplicity, transparency, well-documented tools) and the helper pattern in `Agent.cs` (`GetDepthGuidance()` virtual + `GetFileOperationGuidelines()` + `GetCommonBestPractices()` statics). Realigned 5 outlier agents so the catalogue is consistent.
- **`RefactorAgent` / `TestAgent` / `DebugAgent` / `DocumentationAgent`** — were inlining a local `Options.ModelDepth switch` directly in `SystemPrompt`'s getter, bypassing the `protected virtual string GetDepthGuidance()` hook in `Agent.cs:126`. Now each `protected override`s the method (same shape `OrchestratorAgent` already uses) and the prompt interpolates `{GetDepthGuidance()}` like every other agent. Depth-behavior tuning is now in one method per agent instead of buried in a string literal
- **`TestAgent` guideline list** trimmed 24 → 9 bullets (removed redundant phrasing — AAA pattern, behavior-over-implementation, boundary values, mocking, pyramid, regression tests, clean code). System prompt down from ~100 lines to ~70
- **`RefactorAgent` guideline list** trimmed 22 → 9 bullets (consolidated duplicate "preserve behavior", "small steps", "no bug fixes during refactor" mentions). System prompt down from ~95 lines to ~65
- **`{GetCommonBestPractices()}`** now interpolated by `RefactorAgent`, `TestAgent`, `DebugAgent`, `DocumentationAgent`, `DiagrammingAgent` — previously these 5 silently dropped the shared best-practices block (test, retry on failure, be methodical). Replaced redundant ad-hoc "be systematic and methodical" closers with the helper
- **`HtmlCodingAgent` / `CssCodingAgent`** — step 4 was "Test your changes by viewing rendered output", which the agent loop cannot do (no browser tool). Replaced with "Validate by re-reading the file (structure/syntax/specificity)" — reachable with existing tools
- Reference for future audits: [`design-agent` skill](~/.claude/skills/design-agent/SKILL.md) encodes both the Anthropic pattern ladder and the Birko.AI prompt template + review checklist

## 2026-05-26 — Birko.Web.Components — b-date-range-picker

Added `<b-date-range-picker>` as the 21st input component (total components now 55). Selects a date range with two endpoints in one panel; the API mirrors existing `b-*` input conventions (single `value`, `inputValue` contract, `change` event with `{name, value: {start, end}}` payload — same shape as `b-range` range mode).

- **Two-month side-by-side panel** by default; `months-visible="1"` for narrow viewports. Single `value="start/end"` ISO interval attribute (uniform with all other inputs); `getRange()` / `setRange({start, end})` typed accessors mirror the `getSelected()` / `setSelected([])` family. Static `BDateRangePicker.setLocale({months, days, today, clear, apply, cancel, presets})` matches the other date components.
- **Two commit modes** — default is instant commit on second click; `confirm` boolean attribute switches to an Apply-button footer (Apply enabled only when both endpoints set, Cancel reverts pending range).
- **Range painting via `data-range` attribute** (`start | end | in | hover-in | hover-end`) — JS only mutates the attribute, CSS does all the visual work via `::before` pseudo-elements. Smooth hover preview as the user mouses over potential end dates without `innerHTML` thrash. Emits `range-preview` `{ start, end }` during pick, `change` `{ name, value: { start, end } }` on commit.
- **Constraints** — `min` / `max` (hard date bounds), `min-days` / `max-days` (range length; auto-extend / clip on second click). `min-days="0"` default allows same-day ranges; auto-swap if user picks `end < start`.
- **Opt-in presets** — `presets='[{"label":"bwc.daterange.preset.last7days","start":"-7d","end":"today"}]'` JSON; no footer if `presets` attribute absent (no default list). Token resolver handles `today`, `yesterday`, `month-start`/`-end`, `year-start`/`-end`, `quarter-start`, relative `±Nd/w/m/y`, and any ISO date.
- **Native fallback** (`native` attribute) renders two `<input type="date">` posting as `${name}-start` / `${name}-end`.
- **b-form integration** — new `date-range` `FieldType`, `_getFieldValue` returns `{ start, end } | null`, `_setFieldValue` accepts object or interval string. `FormField` gains `minDays`, `maxDays`, `monthsVisible`, `confirm`, `presets`, `separator` props.
- **i18n** — new `bwc.daterange.*` keys (`placeholderStart`, `placeholderEnd`, `apply`, `presets`, `nightsCount`, `daysCount`, `preset.*`) in `locales/en.json`.

## 2026-05-24 — Birko.Models.SQL Split into Framework + Domain Siblings

Decoupled the fluent SQL mapping framework from the canonical domain mappings. `Birko.Models.SQL` now contains only `Mapping/` (ModelMap, FieldBuilder, IModelMapping, ModelMapRegistry — ~150 LOC). Consumers can pick exactly the domains they persist.

- **5 new sibling shared projects** — `Birko.Models.Users.SQL` (8 mappings: User, UserLogin, UserProfile, UserRole, UserTenant, Role, RolePermission, Tenant), `Birko.Models.Customers.SQL` (Address+InvoiceAddress+ContactPerson, Customer), `Birko.Models.Inventory.SQL` (StockItem, StorageLocation, InventoryDocumentLine), `Birko.Models.Pricing.SQL` (Currency, Tax, PriceGroup), `Birko.Models.Product.SQL` (MeasureUnit, UnitConversion, ProductPartnerCode)
- **`CurrencyMapping.cs` split** — the old file mixed Pricing (Currency/Tax/PriceGroup) with Product (MeasureUnit/UnitConversion). Now in their respective domain projects; new `MeasureUnitMapping.cs` in `Birko.Models.Product.SQL`
- **Namespaces renamed** — `Birko.Models.SQL.Mappings` → `Birko.Models.{Domain}.SQL.Mappings` (e.g. `Birko.Models.Users.SQL.Mappings.TenantMapping`). Consumers using `RegisterFromAssembly(typeof(SomeMapping).Assembly)` need to update the type anchor (Symbio updated in same change)
- **Aggregator imports** — `Birko.Framework.csproj` and `Symbio.Birko.csproj` now `<Import>` the 5 new projitems alongside the existing `Birko.Models.SQL.projitems`. Consumers that don't persist a given domain can simply omit that domain's `.SQL` import
- **Why** — importing `Birko.Models.SQL` previously forced you to also import `Birko.Models.Users` + `.Customers` + `.Inventory` + `.Pricing` + `.Product` (the 5 domain projects whose canonical mappings live there), regardless of which models you actually use. Split removes that coupling

## 2026-05-19 — Birko.Serialization.Yaml

Added YAML serializer sibling project alongside `.Newtonsoft` / `.MessagePack` / `.Protobuf`.

- **`YamlDotNetSerializer`** — implements `ISerializer` over YamlDotNet; `ContentType` = `application/yaml`, `Format` = `SerializationFormat.Yaml`
- **`SerializationFormat.Yaml`** added to the enum
- Constructor accepts optional `YamlDotNet.Serialization.ISerializer` / `IDeserializer` to override the default pipeline (camelCase + `IgnoreUnmatchedProperties()`)
- Stream overloads wrap UTF-8 `StreamReader`/`StreamWriter` (`leaveOpen: true`); async methods are sync-wrapped since YamlDotNet has no async API
- 13 new tests in `Birko.Serialization.Tests/Yaml/` (xUnit + FluentAssertions)

## 2026-04-28 — Birko.Security.AspNetCore — Per-Request Permissions + JWT-from-Query

ASP.NET Core integration gained an opt-in path for hosts whose effective permission sets are too large to embed in a JWT, plus query-string token retrieval for SSE/WebSocket clients that cannot set headers.

- **`IUserPermissionResolver`** (`Authorization/IUserPermissionResolver.cs`) — host-supplied service returning the effective permission set for `(userId, tenantId)`; typically backed by the app's role store + cache
- **`PermissionResolutionMiddleware`** — runs after `UseAuthentication`, invokes the resolver once per request, stashes the set in `HttpContext.Items`
- **`ResolvedPermissionsCurrentUser`** — `ICurrentUser` that reads identity claims like `ClaimsCurrentUser` but pulls `Permissions` from the middleware slot (sync getter, no per-call DB hit)
- **Opt-in DI** — `services.UseResolvedPermissions()` swaps the registration; `app.UseBirkoPermissionResolution()` inserts the middleware. Default `ClaimsCurrentUser` behavior unchanged unless host opts in
- **JWT from query string** — `JwtBearerExtensions` now wires `OnMessageReceived` to extract `?token=…` for `/api/sse` and `/ws` paths (EventSource cannot set custom headers)
- **Comma-joined claim values** — `ClaimsCurrentUser.Permissions`/`Roles` now split each claim value on `,` so both shapes work: multiple same-name claims and a single comma-joined claim (fixes superadmin `*` bypass when multiple permissions packed into one claim)
- **`TenantId → TenantGuid`** rename across `ICurrentUser` and related types (originally 2026-03-15)

## 2026-04-24 — Birko.Web — Unified i18n

All three Birko.Web.* packages share a single global i18n singleton — no more per-component `this.attr('label-X', 'English')` islands or one-off `setTranslate` hooks.

- **`birko-web-core` exports** `i18n` (default `I18n` instance), `t(key, params?, fallback?)`, `useI18n(instance)` (swap in an app-owned instance), `onI18nChange(fn)` (subscribers auto re-wire on swap), plus the existing `I18n` class, `createFormatter`, `getFormatter`
- **`BaseComponent.label(attrName, i18nKey, fallback, params?)`** — new helper: explicit attribute wins > global i18n lookup > English fallback; all `bwc.*`-prefixed keys interpolate `{param}` placeholders; `BaseComponent` auto-subscribes to `onI18nChange` so components re-render on `setLocale()`
- **`BaseComponent.listen<T extends Event>(...)`** — now generic so consumers can pass `(e: KeyboardEvent) => void` without casts
- **~150 call sites migrated** across command-palette, ribbon, sidebar, tree-menu, pagination, toast, empty, confirm-dialog, modal, drawer, spinner, file-upload, search-input, json/xml-viewer, object-tree, table, markdown-editor, datetime-picker, time, date-picker
- **Canonical key namespaces** — `bwc.*` for Components (`bwc.common.close`, `bwc.palette.placeholder`, `bwc.pagination.prev`, etc., shipped in `Birko.Web.Components/locales/en.json`); `bws.*` for Shell (`bws.common.new`, `bws.common.confirmDelete`, `bws.pagination.items`, `bws.ribbon.selectModule`). Shell's `t()` auto-interpolates `{entity}` with `this.entityLabel` so bundle entries like `"bws.common.new": "Nový {entity}"` produce localized entity-specific strings
- **`b-app-shell.ts` simplified** — no longer passes `label-*` attributes to `<b-ribbon>` / `<b-command-palette>`; those components pull from `bwc.*` global i18n directly
- **Backward-compatible shims preserved** — `BForm.setTranslate(fn)` still works (forwards to legacy path), `BDatePicker.setLocale(...)` / `BDatetimePicker.setLocale(...)` / `BTime.setLocale(...)` still win over global i18n for per-class month/day overrides, `base-crud-page.t(key)` still returns English defaults and can still be overridden
- **Library ergonomics tuned** for strict-mode consumer apps: `TableColumn.render` now accepts `any`-typed callbacks, `FormGroupDef.layout`/`TableColumn.align`/`FieldType`/`RuleType` widened via `(string & {})` so inline object literals type-check
- **Consumer migration** — one line: `useI18n(mineI18n)` in app bootstrap. Existing `label-*` attributes keep working unchanged

## 2026-04-24 — Provider-Specific Settings Classes

Created typed settings descendants for all store providers, replacing hardcoded configuration with per-instance settings. Stores and connectors now read from typed settings instead of static properties or inline constants.

**New settings classes:**
- `SqlSettings` (Birko.Data.SQL) — `CommandTimeout`, `ConnectionTimeout`, abstract `GetConnectionString()`
- `MSSqlSettings` (Birko.Data.SQL.MSSql) — `MultipleActiveResultSets`, `TrustServerCertificate`; overrides `GetConnectionString()`
- `MySqlSettings` (Birko.Data.SQL.MySQL) — `BulkInsertBatchSize` (previously hardcoded `const`); overrides `GetConnectionString()`
- `PostgreSqlSettings` (Birko.Data.SQL.PostgreSQL) — `UseBinaryImport`; overrides `GetConnectionString()`
- `SqLiteSettings` (Birko.Data.SQL.SqLite) — extends `PasswordSettings` (not `SqlSettings`), `CommandTimeout`; virtual `GetConnectionString()`
- `Birko.Data.CosmosDB.Stores.Settings` — `PartitionKeyPath`, `RequestTimeout`, `AllowBulkExecution`, `GetCosmosClientOptions()`; `CreateDocumentStore()` helper
- `Birko.Data.RavenDB.Stores.Settings` — `RequestTimeout`, `CreateDocumentStore()` helper

**Settings hierarchy (final):**
```
Settings → PasswordSettings → RemoteSettings → SqlSettings → MSSqlSettings / MySqlSettings / PostgreSqlSettings
                                                      → CosmosDB Settings / RavenDB Settings
PasswordSettings → SqLiteSettings
SqlSettings → TimescaleDBSettings
```

**Store changes:**
- CosmosDB stores: `ISettingsStore<RemoteSettings>` → `ISettingsStore<Settings>`, removed static `PartitionKeyPath`/`RequestTimeout`
- RavenDB stores: `ISettingsStore<RemoteSettings>` → `ISettingsStore<Settings>`, removed static `RequestTimeout`
- SQL connectors: `CreateConnection` checks for typed settings first, uses `GetConnectionString()` when available
- TimescaleDB `Settings`: now extends `SqlSettings` instead of `RemoteSettings`
- Migration settings: `SqlMigrationSettings` extends `SqlSettings`; `CosmosMigrationSettings`/`RavenMigrationSettings` extend their provider `Settings`

**Downstream consumers updated:**
- BackgroundJobs (SQL, CosmosDB, RavenDB) — switched to typed settings
- Workflow (SQL, CosmosDB, RavenDB) — switched to typed settings

**Bug fix:** `AsyncRavenDBStore` previously ignored `RequestTimeout` entirely — now reads from `_settings.RequestTimeout` via `CreateDocumentStore()`.

---

## 2026-04-23 — Platform-Agnostic Migrations + FieldDescriptor Unification

Rewrote the migration system so migrations are written once and run against any provider. Unified `PropertyMap` (Birko.Models.SQL) with `FieldDescriptor` (Birko.Data.Patterns) into a single type.

**Migration system:**
- `IMigration` now has `Up(IMigrationContext context)` / `Down(IMigrationContext context)` — no more provider-specific base classes
- `IMigrationContext` provides `Schema` (ISchemaBuilder), `Data` (IDataMigrator), `Raw(Action<object>)`, `ProviderName`
- Schema abstractions in Birko.Data.Patterns: `FieldType` enum, `FieldDescriptor`, `ISchemaBuilder`, `ICollectionBuilder`, `IIndexBuilder`
- Each provider implements IMigrationContext: SQL (wraps DbConnection + AbstractConnector), MongoDB (IMongoDatabase), ElasticSearch (ElasticClient), RavenDB (IDocumentStore), CosmosDB (Database), InfluxDB (InfluxDBClient), TimescaleDB (extends SQL)
- NoSQL providers silently skip inapplicable operations (AddField/DropField are no-op on schema-less databases)
- Runner constructors take the store's native connector: `new SqlMigrationRunner(store.Connector)`, `new MongoMigrationRunner(store.Client)`
- Deleted provider-specific base classes: SqlMigration, MongoMigration, ElasticSearchMigration, RavenMigration, CosmosMigration, InfluxMigration

**FieldDescriptor unification:**
- `PropertyMap` (Birko.Models.SQL.Mapping) deleted — `FieldDescriptor` (Birko.Data.Patterns.Schema) now serves both model mapping and migrations
- `PropertyMapBuilder<T>` renamed to `FieldBuilder<T>` — wraps FieldDescriptor with fluent API
- Added to FieldDescriptor: ColumnName, IsIgnored, IndexName, IndexOrder, IndexDescending
- Changed FieldDescriptor from `init` to `{ get; set; }` to support the builder pattern
- `ModelMap<T>` and `ModelMapRegistry` updated to use FieldDescriptor
- All 31 consumer mapping files unchanged (fluent API surface is identical)

---

## 2026-04-23 — Birko.Communication.GraphQL

New GraphQL client project following Birko.Communication.OAuth patterns. Zero external NuGet dependencies — uses HttpClient for queries/mutations, ClientWebSocket for subscriptions, and Birko.Serialization (SystemJsonSerializer) for JSON.

**Components:**
- `GraphQLSettings` extends `RemoteSettings` (Endpoint = Location alias). Adds SchemaPath ("/graphql"), UseSubscriptions, SubscriptionProtocol enum (WebSocket/SSE), TimeoutSeconds (30), EnableAutoPersistedQueries, ExtraHeaders.
- `IGraphQLClient` interface with `QueryAsync<T>`, `MutateAsync<T>`, `SubscribeAsync<T>`, `ExecuteAsync<T>` plus OnRequest/OnResponse/OnError events.
- `GraphQLClient` implementation — static `GetClient(endpoint)` caching (RestClient pattern), optional HttpClient injection, thread-safe via SemaphoreSlim. Uses `ISerializer` for all JSON operations.
- `GraphQLRequest` — serializable request model with Query, Variables, OperationName, Extensions. Serialize via ISerializer.
- `GraphQLResponse<T>` — typed response with Data, Errors, Extensions. Static Deserialize factory.
- `GraphQLError` — error model with Message, Locations (line/column), Path, Extensions.
- `GraphQLSubscription<T>` — IObservable<T> over ClientWebSocket using graphql-ws protocol. IDisposable.
- `GraphQLRequestBuilder` — fluent API: Query(), Mutation(), Variables(), OperationName(), WithExtension(), Build().
- `GraphQLException` — mirrors OAuthException with Errors list and StatusCode.

**Tests:** 49 tests in Birko.Communication.GraphQL.Tests (xUnit + FluentAssertions).

---
## 2026-04-22 — Birko.Web.Components — Markdown Editor Formatting

Extended `b-markdown-editor` with all missing formatting options:
- **Heading dropdown** — single H button replaced with dropdown panel showing H1–H6 levels with markdown hints (`#` through `######`); positioned below button, closes on outside click
- **Table insertion** — toolbar button inserts 2-column GFM table template (`| Header | Header |`); renderer already handled GFM tables
- **Task list** — toolbar button inserts `- [ ] task` checkbox item; renderer converts `- [ ]` / `- [x]` to `<li class="task-list-item">` with styled checkbox inputs; handled before general unordered list regex to avoid conflicts
- **Highlight** — `==text==` wraps in `<mark>` tag; pandoc extension; styled with `--b-color-warning-light` background; added to Word HTML cleanup (`<mark>` → `==text==`)
- **Superscript** — `^text^` wraps in `<sup>` tag; pandoc extension; added to Word HTML cleanup (`<sup>` → `^text^`)
- **Subscript** — `~text~` wraps in `<sub>` tag; pandoc extension; single-tilde syntax doesn't conflict with double-tilde strikethrough (`~~`); added to Word HTML cleanup (`<sub>` → `~text~`)
- **Preview CSS** — `.preview-content mark` with warning-light background, `sup`/`sub` with 0.75em sizing, `.task-list-item` with no bullet and styled checkbox using `--b-color-primary` accent; all values use `--b-*` tokens

## 2026-04-22 — Birko.Web.Components — b-kanban Card Nesting

Extended `b-kanban` with recursive card nesting support:
- **Data model** — `KanbanCard` gains `parentId`, `collapsed`, and `children` fields; `KanbanConfig.renderCard` signature updated to `(card, depth) => string` for depth-aware custom rendering; `maxNestingDepth` config option limits recursion
- **Expand/collapse** — `_expanded` Set tracks parent card state across re-renders; toggle button (`.card-toggle`) follows b-tree-menu pattern; public API: `toggleCard`, `expandCard`, `collapseCard`, `expandAll`, `collapseAll`
- **3-zone drag-and-drop** — Cards support `drop-before` / `drop-inside` / `drop-after` zones (top 25% / middle 50% / bottom 25% of card height, same as b-tree-menu); dropping inside a card sets `parentId` on the moved card and nests it; descendant-drop prevention
- **Nested DnD** — All nested cards are draggable; `moveCard` accepts optional `targetParentId` parameter for nesting operations; card-move/card-reorder events include parent context
- **Keyboard navigation** — ArrowRight on parent: expand or focus first child; ArrowLeft: collapse or focus parent; ArrowLeft on root-level card: move to previous column; flat up/down/home/end across all visible cards
- **Nesting API** — `addSubCard(parentId, card)`, `getChildren(cardId)`, `removeCard` removes card and all descendants recursively
- **CSS** — `.card-children` container with dashed `border-left` guide (using `--b-border` token), `.card-toggle` expand/collapse button, `.card-child-count` badge, `.card-header` flex row, `.drop-inside` outline highlight; all spacing, colors, radii, transitions use existing `--b-*` tokens

## 2026-04-22 — Birko.Web.* — Design Token Audit + Tokenization Cleanup

Swept `Birko.Web.Core`, `Birko.Web.Components`, `Birko.Web.Shell` for bare CSS values that should be tokens and filled the gaps:

- **New tokens in `tokens.css`** — `--b-space-2xs: 0.125rem` (2px fixed spacing); `--b-input-thumb-bg: #ffffff` (always-white thumbs/glyphs on colored active states); popover / picker / dropdown dimension tokens: `--b-date-picker-width` (17rem), `--b-time-picker-width` (11rem), `--b-tooltip-max-width` (16rem), `--b-dropdown-min-width` (10rem), `--b-kanban-col-min-width` / `--b-kanban-col-max-width` (16/22rem), `--b-dropzone-icon-size` (3rem), `--b-file-thumb-size` (5rem), `--b-filter-chip-width` / `--b-filter-chip-width-lg` / `--b-filter-chip-width-xl` (12/16/24rem), `--b-app-brand-max-width` / `--b-app-user-max-width` (8/12rem).
- **Tokenized bare `#fff` on colored surfaces** — `b-ribbon` notification badges, `b-chat` outgoing bubble + send button, `b-checkbox` checkmark + indeterminate dash now use `var(--b-text-inverse)`; `b-switch` / `b-range` thumbs now use `var(--b-input-thumb-bg)`. Not a dark-mode bug (colored surfaces are theme-agnostic), but makes intent explicit and overridable per-theme if desired.
- **Tokenized rem/px dimensions** — `b-date-picker`, `b-datetime-picker`, `b-time`, `b-tooltip`, `b-kanban`, `b-file-upload`, `shared-styles.css` dropdown-panel, shell app-bars, and CRUD-page filter row now reference named dimension tokens instead of bare values.
- **Tokenized small spacing** — `b-badge`, `b-inline-edit`, `b-tree-menu`, `b-chat`, `b-table`, `b-checkbox`, `b-file-upload` now use `--b-space-2xs` for 2px offsets instead of raw `2px` / `0.125rem` literals.
- **Tokenized transition** — `base-crud-page.ts` sub-row border/shadow transition now uses `var(--b-transition)` instead of hardcoded `0.15s ease`.
- **Structural borders/outlines left as-is** — 2px/3px `border-bottom`, `outline`, `border-left` accents and focus-ring fallbacks are visual design constants, not spacing; tokenizing them would add indirection without benefit.
- **Form-control sizing unified** — new `--b-control-min-height: 2.375rem` (≈38px) token applied to `input`/`select`/`textarea` via `formControlSheet`, `.combo-container` via `comboControlSheet`, and `b-tag-input`'s container. Before: three different heights (`~2.375rem` / `2.25rem` / `2rem`). Now: `b-input` / `b-select` (plain + searchable) / `b-multi-select` / `b-tag-input` / `b-textarea` all share the same vertical footprint, border, radius, focus ring (`var(--b-border-focus)` + `var(--b-focus-ring)`), error ring, and disabled-state opacity (`var(--b-disabled-opacity)`).
- **Form-control `size="sm"` / `size="lg"` variants** — added tokens `--b-control-min-height-sm: 1.75rem` (≈28px, dense grids/toolbars) and `--b-control-min-height-lg: 2.75rem` (≈44px, touch targets). Applied via `:host([size="sm|lg"])` rules in `formControlSheet` / `comboControlSheet` / `b-tag-input`. Opt-in: `<b-input size="sm">`, `<b-select size="lg">`, etc. — no `observedAttributes` changes needed (pure CSS-attribute switch).
- **`size` attribute semantics documented** — `Birko.Web.Components/CLAUDE.md` now has a five-category convention table (vertical-footprint / text-scale / width / shape-weight / inline-chip) so new sizeable components pick the right interpretation. `b-button` normalized from class interpolation (`class="${size}"`) to the shared `:host([size="sm|lg"])` pattern used by every other component — fixed a latent bug where `loading=true` emitted two `class` attributes. `b-badge` gained a `sm` variant for symmetry with `lg`.

## 2026-04-22 — Birko.Web.Components — Sticky Headers + Shared Viewer Sheets

Extended the display-widget set added earlier on 2026-04-22 with unified sticky-header behavior and extracted shared CSS:

- **New attributes on `b-object-tree`** — `show-header` (opt-in card chrome + Expand/Collapse/Copy toolbar), `header-title` (default `Tree`), `no-copy`, `no-expand-actions`. When the header is shown the component gets the same card look as `b-json-viewer` / `b-xml-viewer` (bg-tertiary, border, radius).
- **New attributes on `b-object-tree`, `b-json-viewer`, `b-xml-viewer`, `b-code-block`** — `max-height` (internal scroll; body/pre becomes the scroll container) and `sticky-header="page"` (card overflow flips to visible so the `position: sticky` header pins to the page viewport instead). The two modes are mutually exclusive: `sticky-header="page"` takes precedence and ignores `max-height`.
- **New shared `@sheet` sections in `src/shared-styles.css`** — `dataViewerCard` (card shell + `.sticky-page` modifier), `dataViewerHeader` (compact sticky toolbar header with `.title` + `.actions`), `toolbarBtn` (small bordered action button with `.copied` state). Exported as `dataViewerCardSheet`, `dataViewerHeaderSheet`, `toolbarBtnSheet`.
- **Refactored viewers** — `b-object-tree` (when `show-header` is on), `b-json-viewer`, `b-xml-viewer`, and `b-code-block` now consume the three shared sheets via `static get sharedStyles()`; each component's local `styles` shrank by ~40–50 lines (removed duplicated card shell, header flex row, and toolbar button CSS).
- **Design rationale** — `b-card` is intentionally different (elevated bg, semibold text-lg header) so reusing it would misrepresent data-inspection widgets as content cards. A separate `dataViewerCard`/`dataViewerHeader`/`toolbarBtn` family keeps the two visual languages distinct while eliminating per-component duplication.

## 2026-04-22 — Birko.Web.Components — Display & Inspection Widgets

Added 7 new Shadow DOM components (42 → 50):

- **`b-pre`** (`src/data/b-pre.ts`) — preformatted text block with `wrap`, `max-height`, `size` attributes. Slot-based content, monospace, tokenized colors and spacing.
- **`b-code-block`** (`src/data/b-code-block.ts`) — syntax-highlighted code display with built-in lightweight highlighter for `json`, `js`, `ts`, `html`/`xml`, `css`, `sql`, `csharp`, `bash`. Supports `language`, `code`, `wrap`, `show-line-numbers`, `no-copy`, `max-height`, `size`. Emits `copy` event after clipboard write.
- **`b-definition-list`** (`src/data/b-definition-list.ts`) — semantic `<dl>` wrapper with `layout` variants (`stacked` default, `inline`, `horizontal`, `grid`). `setItems([{term,description}])` or slot-based usage.
- **`b-object-tree`** (`src/data/b-object-tree.ts`) — generic recursive property tree for any JS value. Lazy expansion via `expanded-depth`, upper bound via `max-depth`, optional `show-types`. Methods: `setData`, `getData`, `expandAll`, `collapseAll`. Emits `toggle` with path + expanded state.
- **`b-json-viewer`** (`src/data/b-json-viewer.ts`) — composes `<b-object-tree>` with JSON-specific UX: header with Expand/Collapse/Copy buttons, parse-error panel, `src` attribute for string input, accepts both strings (parsed) and objects via `setData`.
- **`b-xml-viewer`** (`src/data/b-xml-viewer.ts`) — parses XML via `DOMParser` and renders the DOM as a collapsible tree with distinct coloring for elements, attributes, text, CDATA, comments, and processing instructions. Header with Expand/Collapse/Copy. `setSource(xml)` or `setDocument(doc)`.
- **`b-tag-input`** (`src/inputs/b-tag-input.ts`) — freeform multi-value input. Supports Enter-to-create, Tab-to-commit, Backspace-to-remove, paste-split on delimiters (default `,`, newline, tab; configurable via `separators` attribute). Attributes: `label`, `name`, `value`, `placeholder`, `max-count`, `allow-duplicates`, `error`, `disabled`, `required`, `hint`. Events: `change`, `add`, `remove`, `reject` (duplicate/max-count). Methods: `setTags`, `getTags`, `clear`. Fills the gap between `b-input` (plain comma-string) and `b-multi-select` (dropdown-driven creatable).

All components use existing `--b-*` design tokens and shared stylesheets (`formFieldSheet`, `formControlSheet`) where applicable; no new shared sheets required. `b-tag-input` replaces/avoids the need for `<b-multi-select>` `creatable` mode when no predefined option list is available.

## 2026-04-16 — Store-Level Aggregation & Shared Helpers

Centralized aggregation abstractions in Birko.Data.Stores and refactored all view platform implementations to use shared helpers:
- **New in Birko.Data.Stores** — `AggregateFunction` enum (moved from Birko.Data.Views), `AggregateField` record, `AggregateQuery<T>` (filter, group-by, time bucketing, ordering, paging), `AggregateResult` (dictionary-backed with typed accessors), `IAggregatableStore<T>` / `IAsyncAggregatableStore<T>` (optional store interfaces for server-side aggregation), `AggregateHelper` (LINQ fallback implementation), `TimeIntervalParser` (human-readable interval → TimeSpan), `OrderByHelper` (dynamic `OrderBy<T>` applicator for IQueryable/IEnumerable)
- **Birko.Data.Views** — `AggregateFunction.cs` deleted; `AggregateClause` and `ViewDefinitionBuilder` now import `AggregateFunction` from `Birko.Data.Stores`
- **Birko.Data.SQL.Views** — `SqlViewTranslator` delegates to `AbstractConnectorBase.GetSqlFunctionName()` and `FunctionField.CreateFunctionField()` instead of local dictionary/helpers
- **Birko.Data.SQL.View** — `FunctionField.CreateFunctionField()` static method added for creating typed function fields from function name and source field
- **Platform view refactoring** — MongoDB Views uses `StoreAggregationHelper.BuildGroupStageFromPaths()`; ElasticSearch Views uses `StoreAggregationHelper` for metric creation/extraction; CosmosDB Views uses `CosmosAggregationHelper.BuildAggregateSqlParts()`; RavenDB Views uses `OrderByHelper.ApplyTo()`; all platforms removed hardcoded camelCase field name conversions
- **Design rationale** — Establishes layered aggregation: Birko.Data.Stores (portable abstractions) → Birko.Data.Views (fluent builder using shared types) → platform translators (native aggregation via shared helpers)

## 2026-04-15 — Birko.BackgroundJobs.XML

Added XML-file backend for BackgroundJobs to achieve parity with `Birko.Workflow.XML` and `Birko.Data.Sync.Xml`:
- Uses `AsyncXmlStore` from `Birko.Data.XML` with `[XmlRoot]`/`[XmlElement]` attributes on the model
- Nullable `DateTime?` fields use `IsNullable = true` for proper `xsi:nil` handling
- Job metadata uses a `SerializableMetadata` wrapper (`System.Xml.Serialization` has no native `Dictionary<TKey, TValue>` support)
- Registered in `Birko.Framework.slnx`, `Birko.Framework.code-workspace`, and `Birko.Framework.csproj`

## 2026-04-10 — Store Lazy-Init with Template Method Pattern

Refactored all abstract store base classes to auto-initialize on first CRUD operation:
- **AbstractStore/AbstractAsyncStore** — Public CRUD methods (`Create`, `Read`, `Update`, `Delete`, `Count`) call `EnsureInitialized`/`EnsureInitializedAsync` (double-checked locking, thread-safe) then delegate to `protected abstract *Core` methods
- **AbstractBulkStore/AbstractAsyncBulkStore** — Same pattern for bulk methods (`Create(IEnumerable)`, `Read(filter,orderBy,limit,offset)`, `Update(IEnumerable)`, `Delete(IEnumerable)`)
- **SQL Bulk Stores** — `DataBaseBulkStore`/`AsyncDataBaseBulkStore` also use template method with `protected virtual *Core` methods
- **Breaking change** — Concrete stores must override `*Core` methods instead of public CRUD methods (e.g., `CreateCoreAsync` instead of `CreateAsync`)
- **Cleanup** — Removed duplicate `_initialized`/`EnsureInitializedAsync` boilerplate from 12 Workflow + BackgroundJobs stores (~150 lines removed)
- `Init()`/`InitAsync()` is now idempotent — safe to call multiple times or never (auto-called on first CRUD)
- `Destroy()`/`DestroyAsync()` not affected — still explicit

## 2026-03-31 — AI/LLM Infrastructure

Extracted reusable AI agent framework from DraCode into Birko.AI.* projects:
- **Birko.AI.Contracts** — ILlmProvider interface, Message/ContentBlock/TokenUsage models, Tool base class, AgentOptions, LlmProviderFactory (registration-based, `Birko.AI.Factories` namespace)
- **Birko.AI** — LlmProviderBase (retry, SSE, OpenAI-style helpers), Agent base class (run loop, streaming, tool execution), AgentFactory (registration-based, `Birko.AI.Factories` namespace), 9 default tools
- **Birko.AI.Providers** — 11 LLM providers: Claude, OpenAI, AzureOpenAI, Gemini, Ollama, OpenAiCompatibleBase, LlamaCpp, Vllm, Sglang, GitHubCopilot, ZAi + ProviderRegistration (registers all providers with LlmProviderFactory)
- **Birko.AI.Agents** — CodingAgent base, 10 language agents, 4 task agents (Debug, Refactor, Test, Documentation), 4 media agents, OrchestratorAgent + AgentRegistration (registers all agents with AgentFactory, convenience Create)
- **Birko.AI.Resilience** — ProviderRateLimiter (sliding window), ProviderCircuitBreaker (3-state), CostTrackingService (budget enforcement), TrackedLlmProvider (decorator)
- **Birko.AI.Orchestration** — ITaskDispatcher, DirectTaskDispatcher, ImplementationPlan/Step models, StepDependencyAnalyzer (parallel groups, topological sort), EscalationAlert
- **Birko.Communication.OAuth.Providers** — GitHubOAuthProvider (pre-configured device flow factory using Birko.Communication.OAuth)
- **Birko.Contracts** — RetryPolicy extended with BackoffMultiplier and AddJitter
- **Birko.Helpers** — Added PathHelper (IsPathSafe, IsUnderDirectory, GetCanonicalPath)

## 2026-03-30 — ViewModel Repository MapToModel Refactor

Removed circular `ILoadable<TViewModel>` constraint from `TModel` in all ViewModel repositories:
- **Breaking change** — `TModel` no longer requires `ILoadable<TViewModel>`; Models have no knowledge of ViewModels
- **MapToModel** — New abstract method `MapToModel(TViewModel source, TModel target)` on `AbstractViewModelRepository` and `AbstractAsyncViewModelRepository`; consumer concrete repositories must override it
- **Abstract platform repos** — All platform ViewModel repositories (SQL, MongoDB, ElasticSearch, RavenDB, CosmosDB, JSON, InfluxDB, TimescaleDB) made abstract; consumers must subclass
- **DeleteAsync bug fix** — `AbstractAsyncViewModelRepository.DeleteAsync` no longer creates from `data.GetType()` (wrong); uses `CreateModelInstance()` + `MapToModel`
- Migration notes in [MIGRATION-VIEWMODEL-MAPTOMODEL.md](MIGRATION-VIEWMODEL-MAPTOMODEL.md)

## 2026-03-30 — Phase 1 Test Coverage

Completed core data layer test coverage:
- **Birko.Validation.Tests** (new) — 122 tests: rules (Required, Email, Length, Range, Regex, Custom), fluent AbstractValidator, ValidationResult, store wrapper integration (sync, async, bulk)
- **Birko.Data.Tests** (expanded) — 181 tests: added async soft-delete/audit/timestamp decorators, DefaultStoreWrapper, SluggableStoreWrapper, SlugGenerator, SoftDeleteFilter, UnitOfWork exceptions, PagedResult
- **Birko.Data.Sync.Tests** (new) — 21 tests: SyncProvider (initial/download/upload), SyncQueue (serialization, concurrency), model defaults

## 2026-03-26 — Filter-Based Bulk Operations

Added native filter-based Update/Delete to all bulk stores and repositories:
- **PropertyUpdate\<T\>** — Fluent builder for partial property updates, translated natively by platforms
- **Native implementations** — SQL (`UPDATE SET WHERE`/`DELETE WHERE`), MongoDB (`UpdateMany`/`DeleteMany`), ElasticSearch (`UpdateByQuery`/`DeleteByQuery`)
- **Action\<T\> overload** — Read-modify-save fallback for complex mutations
- All decorators (SoftDelete, Timestamp, Audit, Tenant, EventSourcing, Localization, Telemetry, Validation) updated
- All repositories (AbstractBulk, AsyncBulk, ViewModel) delegate to stores

## 2026-03-23 — Birko.Data.CosmosDB

New Azure Cosmos DB (NoSQL API) store provider:
- **Birko.Data.CosmosDB** — Stores (sync/async), Repositories, UnitOfWork (TransactionalBatch), IndexManagement
- **Birko.Data.Sync.CosmosDB** — Sync knowledge store for Cosmos DB
- **Birko.Data.Migrations.CosmosDB** — Migration framework for Cosmos DB (container, indexing policy, document ops)
- **CosmosDbHealthCheck** added to Birko.Health.Data
- Uses Microsoft.Azure.Cosmos SDK v3 with bulk execution enabled

## 2026-03-22 — Birko.Models Restructuring

Three-phase restructuring of the model layer:
- **Birko.Models.Contracts** — Domain interfaces: ICatalogItem, IPriceable, IVariantable, ICategorizeable, IBatchable, ILocatable, IHierarchical, IDocument/IDocumentLine, IContactable, IAddressable
- **Birko.Models (Value Objects)** — Money, MoneyWithTax, Percentage, PostalAddress, Quantity
- **Birko.Models.Inventory** — Clean replacement for Warehouse: StockItem, StockItemVariant, StorageLocation, StockMovement, InventoryDocument, InventoryDocumentLine
- **Birko.Models.Pricing** — Pricing domain: Currency, Tax, PriceGroup, PriceList, PriceListEntry, Discount
- **Birko.Models.SQL** — Fluent SQL mapping framework: ModelMap\<T\>, IModelMapping\<T\>, ModelMapRegistry
- Existing models implement contracts additively (Product→ICatalogItem+ISluggable, Item→ICatalogItem+ICategorizeable, Address→IAddressable+IContactable, ValueData→IPriceable, AbstractTree→IHierarchical, Category→IHierarchical+ISluggable)

## 2026-03-06 — New Model Projects

Extracted reusable models from FisData.Stock:
- **Birko.Models.Customers** — Address, Customer, InvoiceAddress
- **Birko.Models.Users** — User, Tenant (formerly Agenda), UserTenant
- **Birko.Models** — Added AbstractPercentage, AbstractTree, ValueData
- *(Birko.Models.Accounting was merged into Birko.Models.Pricing during the 2026-03-22 restructuring)*

## 2026-03-05 — Recent Fixes

- Replaced `NativeAsyncDataBaseStore` with `AsyncDataBaseStore` in async stores/repos
- Fixed `AbstractAsyncStore.CreateAsync` return type: `Task` → `Task<Guid>`
- Changed `Connector` property from `private set` to `protected set` in DataBaseStore/AsyncDataBaseStore
- Added parameterless constructor to `DataBaseRepository`
- Fixed PostgreSQL/MySQL stores settings handling
