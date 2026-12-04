# Consumer Projects

Birko Framework is consumed by several projects via `.projitems` shared project imports. This document tracks which Birko components each consumer uses.

> ℹ **Lifecycle, recorded 2026-09-19.** **Symbio is the successor product to FisData.Stock.** The
> five `dev.azure.com/FisData/Stock` repositories are being retired, so they are **out of scope for
> workspace hygiene** — their uncommitted and unpushed state is expected and should not be reported as
> debt — and they need no cloning on a new machine. They are the only Azure DevOps remotes in the
> family, so a checkout that skips them needs GitHub auth only. **Affiliate** is *planned* to move onto
> Symbio as its backend **after Symbio v1** (see § Affiliate); until then it is an active, independent
> stack on GitHub (`BirkoWorks/Affiliate`) and is in scope like any other consumer.
>
> Provisional: no retirement date is set, and the sections below are left intact rather than deleted
> so the component inventory survives the wind-down.

---

## Symbio

**Location:** `C:\Source\Birko\Consumers\Symbio`
**Description:** IoT-capable, multi-tenant enterprise platform
**Birko projects referenced:** 50 (unique across all modules)

### Symbio.Domain.Shared (16 projects)
Core domain layer shared across all Symbio modules.

| Project | Purpose |
|---------|---------|
| Birko.Data.Core | Models, ViewModels, Filters, Exceptions |
| Birko.Data.Stores | Store interfaces and abstractions |
| Birko.Data.Repositories | Repository interfaces and abstractions |
| Birko.Data.SQL | SQL base classes |
| Birko.Data.SQL.View | SQL view generation |
| Birko.Data.Patterns | Unit of Work, Soft Delete, Audit, Paging |
| Birko.Data.Tenant | Multi-tenancy support |
| Birko.Helpers | String, HTML, Object, Enumerable utilities |
| Birko.Models.Contracts | Domain interfaces (ICatalogItem, IPriceable, IHierarchical, etc.) |
| Birko.Models | Base models (AbstractPercentage, AbstractTree, ValueData) + Value Objects |
| Birko.Models.Accounting | Currency, Tax, PriceGroup, MeasureUnit |
| Birko.Models.Users | User, Role, RBAC, Tenant, UserTenant |
| Birko.Models.Customers | Address, Customer, InvoiceAddress |
| Birko.Rules | Data-driven rule engine |
| Birko.Serialization | JSON/XML serialization abstraction |
| Birko.Time | Time zones, business calendar, working hours |

### Symbio.DataAccess (19 projects)
Database provider implementations and migrations.

| Project | Purpose |
|---------|---------|
| Birko.Data.SQL.PostgreSQL | PostgreSQL store/repository |
| Birko.Data.SQL.MSSql | SQL Server store/repository |
| Birko.Data.SQL.SqLite | SQLite store/repository |
| Birko.Data.MongoDB | MongoDB store/repository |
| Birko.Data.TimescaleDB | TimescaleDB time-series store |
| Birko.Data.RavenDB | RavenDB document store |
| Birko.Data.ElasticSearch | Elasticsearch store/repository |
| Birko.Data.ViewModel | Base ViewModel repository |
| Birko.Data.SQL.ViewModel | SQL ViewModel repository |
| Birko.Data.Migrations | Migration framework core |
| Birko.Data.Migrations.SQL | SQL migration runner |
| + shared | Serialization, Patterns, Helpers, SQL, SQL.View |

### Symbio.Infrastructure (20 projects)
Cross-cutting infrastructure: security, messaging, caching, telemetry.

| Project | Purpose |
|---------|---------|
| Birko.Communication | Base communication interfaces |
| Birko.Communication.WebSocket | WebSocket implementation |
| Birko.Communication.SSE | Server-Sent Events |
| Birko.Security | Password hashing, AES-256-GCM, RBAC |
| Birko.Security.Jwt | JWT token provider |
| Birko.Security.AspNetCore | JWT auth, claims, tenant resolution |
| Birko.Data.EventSourcing | Event sourcing pattern |
| Birko.Caching | ICache with MemoryCache |
| Birko.Validation | Fluent validation framework |
| Birko.BackgroundJobs | Job queue and scheduler |
| Birko.MessageQueue | Message queue core interfaces |
| Birko.EventBus | In-process event bus |
| Birko.EventBus.Outbox | Transactional outbox pattern |
| Birko.Messaging | Email, SMS, Push, templates |
| Birko.Storage | File/blob storage abstraction |
| Birko.Telemetry | Store metrics and tracing |
| Birko.Telemetry.AspNetCore | Correlation-ID middleware (`AddBirkoTelemetry`, `UseBirkoCorrelationId`) |
| Birko.Health | Health check framework |
| Birko.Health.Data | Database health checks |
| + shared | Data.Tenant, Serialization, Helpers |

### Symbio.Edge.IoT (6 projects)
Edge device communication for IoT sensors and hardware.

| Project | Purpose |
|---------|---------|
| Birko.Communication.Network | TCP/UDP networking |
| Birko.Communication.Hardware | Serial/GPIO communication |
| Birko.Communication.Bluetooth | Bluetooth communication |
| Birko.Communication.Modbus | Modbus RTU/TCP (industrial) |
| Birko.Communication.Camera | FFmpeg-based frame capture |
| + shared | Communication base |

### Symbio.Module.IoT (2 projects)
IoT module with MQTT messaging.

| Project | Purpose |
|---------|---------|
| Birko.MessageQueue.MQTT | MQTT broker integration |
| + shared | Communication, Network, Hardware, Bluetooth |

### Symbio.Module.Warehouse (3 projects)
Warehouse/inventory module with clean Birko model projects.

| Project | Purpose |
|---------|---------|
| Birko.Models.Inventory | StockItem, StorageLocation, InventoryDocument (clean, no SQL attrs) |
| Birko.Models.Pricing | Currency, Tax, PriceGroup, PriceList, Discount (clean, no SQL attrs) |
| Birko.Models.SQL | Fluent SQL mapping framework |

### Symbio-specific features (not in Birko scope)
- Module discovery/registration (IModule, ModuleRegistrar, dependency graph)
- Unified real-time notifier (SSE + WebSocket combined, tenant-aware)
- Time-series store abstraction (generic over TimescaleDB)
- Module-aware migration runner (topological dependency sorting)
- SQL dialect abstraction (PostgreSqlDialect, MsSqlDialect)

---

## DraCode

**Location:** `C:\Source\Birko\Consumers\DraCode`
**Description:** Game/application platform using SQLite, WebSocket real-time, and event sourcing
**Birko projects referenced:** 26 (unique across all modules)

### DraCode.KoboldLair (19 projects)
Main application with SQLite data layer and event sourcing.

| Project | Purpose |
|---------|---------|
| Birko.Data.Core | Models, ViewModels, Filters |
| Birko.Data.Stores | Store interfaces |
| Birko.Data.Repositories | Repository interfaces |
| Birko.Data.SQL | SQL base classes |
| Birko.Data.SQL.View | SQL view generation |
| Birko.Data.SQL.SqLite | SQLite provider |
| Birko.Data.SQL.ViewModel | SQL ViewModel repository |
| Birko.Data.ViewModel | Base ViewModel repository |
| Birko.Data.Patterns | Unit of Work, Soft Delete, Audit |
| Birko.Data.EventSourcing | Event sourcing pattern |
| Birko.Caching | In-memory caching |
| Birko.EventBus | In-process event bus |
| Birko.Helpers | Utility helpers |
| Birko.Models.Contracts | Domain interfaces |
| Birko.Models | Base models |
| Birko.Rules | Rule engine |
| Birko.Serialization | Serialization abstraction |
| Birko.Time | Time utilities |
| Birko.MessageQueue | Message queue core |
| Birko.Validation | Fluent validation |

### DraCode.KoboldLair.Server (7 projects)
Server-side with WebSocket/SSE real-time and security.

| Project | Purpose |
|---------|---------|
| Birko.Communication | Base communication |
| Birko.Communication.WebSocket | WebSocket real-time |
| Birko.Communication.SSE | Server-Sent Events |
| Birko.Security | Password hashing, encryption |
| Birko.Security.Jwt | JWT authentication |
| Birko.BackgroundJobs | Background job processing |
| Birko.MessageQueue.InMemory | In-process message queue |

### DraCode.WebSocket (6 projects)
Standalone WebSocket client library.

| Project | Purpose |
|---------|---------|
| Birko.Communication | Base communication |
| Birko.Communication.WebSocket | WebSocket implementation |
| Birko.Security | Encryption utilities |
| Birko.EventBus | Event dispatching |
| Birko.Time | Time utilities |
| Birko.Validation | Input validation |

> **Note:** DraCode.WebSocket excludes Birko.Validation store wrappers and Birko.EventBus RuleFilterBehavior since it doesn't import Birko.Data or Birko.Rules.

---

## Affiliate

> ℹ **Planned: re-platforming onto Symbio, after Symbio v1** (decided 2026-09-19, scheduled
> 2026-09-24) — not started. Affiliate still runs its own stack (ElasticSearch, importer, MVC web) and
> the component list below is current. Once moved, it will consume Symbio as its backend; its
> `$(BirkoSrc)` wiring is expected to survive, this component list is not. Symbio-side work is tracked
> in Symbio EPIC-033.

**Location:** `C:\Source\Birko\Consumers\Affiliate`
**Description:** Product/category aggregation platform using Elasticsearch and InfluxDB
**Birko projects referenced:** 22 (unique across all modules)

### Affiliate (18 projects)
Main application with Elasticsearch data layer and caching.

| Project | Purpose |
|---------|---------|
| Birko.Data.Core | Models, ViewModels, Filters |
| Birko.Data.Stores | Store interfaces |
| Birko.Data.Repositories | Repository interfaces |
| Birko.Data.Patterns | Unit of Work, decorators |
| Birko.Data.ElasticSearch | Elasticsearch store/repository |
| Birko.Data.InfluxDB | InfluxDB time-series store |
| Birko.Data.ViewModel | Base ViewModel repository |
| Birko.Data.ElasticSearch.ViewModel | ES ViewModel repository |
| Birko.Data.InfluxDB.ViewModel | InfluxDB ViewModel repository |
| Birko.Caching | In-memory caching |
| Birko.Helpers | Utility helpers |
| Birko.Models.Contracts | Domain interfaces |
| Birko.Models | Base models |
| Birko.Models.Category | Category models |
| Birko.Models.Product | Product models |
| Birko.Models.SEO | SEO models |
| Birko.Rules | Rule engine |
| Birko.Serialization | Serialization abstraction |
| Birko.Time | Time utilities |

### Affiliate.Import (21 projects)
Data import pipeline with JSON and CSV processing.

| Project | Purpose |
|---------|---------|
| *(all from Affiliate above, minus Birko.Caching, plus:)* | |
| Birko.Structures | Tree data structures |
| Birko.Data.JSON | JSON file-based storage |
| Birko.Data.Processors | CSV/XML/HTTP/ZIP stream processors |

---

## FisData.Stock

> ⚠ **Retired — succeeded by Symbio (2026-09-19).** Kept for the record of which models were
> extracted into `Birko.Models.*`, which is the part that outlived the product.

**Location:** `C:\Source\Birko\Consumers\FisData.Stock`
**Description:** Stock/inventory management (currently inactive — models extracted to Birko.Models.*)
**Birko projects referenced:** 0 (empty solution)

FisData.Stock.Core models were refactored in March 2026 to extend Birko.Models.* equivalents. The solution is currently empty pending reconfiguration.

**Models extracted to Birko Framework:**
- Birko.Models.Accounting (Currency, Tax, PriceGroup, MeasureUnit)
- Birko.Models.Customers (Address, Customer, InvoiceAddress)
- Birko.Models.Users (User, Tenant, UserTenant)
- Birko.Models.Inventory (StockItem, StockItemVariant, StorageLocation, InventoryDocument — replaced Warehouse)

**FisData-specific models** (not in Birko): UserAuthentication, CustomerInvoiceAddress, Property, ItemRepositoryInventory/Movement variants.

---

## Presenter

**Location:** `C:\Source\Birko\Consumers\Presenter`
**Description:** Web app that renders markdown files as slide decks with a paired-mobile remote. ASP.NET Core host + esbuild TypeScript SPA.
**Birko projects referenced:** 20 (18 backend + 2 frontend)

### Presenter.Birko.Core (18 projects)
Single backend aggregator for the Kestrel host. SQLite-backed persistence for saved presentations.

| Project | Purpose |
|---------|---------|
| Birko.Helpers | String, HTML, Object, Enumerable utilities |
| Birko.Random | Random value generation |
| Birko.Time.Abstractions | `IDateTimeProvider` for testable time |
| Birko.Serialization | Serialization abstraction |
| Birko.Serialization.Yaml | YamlDotNet-backed `ISerializer` (deck front-matter) |
| Birko.Caching | `ICache` with MemoryCache (MD fetch cache) |
| Birko.Rules | Data-driven rule engine (transitive dep of Data.Patterns + Data.SQL) |
| Birko.Data.Core | Models, ViewModels, Filters, Exceptions |
| Birko.Data.Stores | Store interfaces and abstractions |
| Birko.Data.Repositories | Repository interfaces |
| Birko.Data.Patterns | Unit of Work, Soft Delete, Audit, Paging |
| Birko.Data.ViewModel | Base ViewModel repository |
| Birko.Data.SQL | SQL base classes |
| Birko.Data.SQL.View | SQL view generation |
| Birko.Data.SQL.ViewModel | SQL ViewModel repository |
| Birko.Data.SQL.SqLite | SQLite store/repository (saved decks) |
| Birko.Models.Contracts | Domain interfaces |
| Birko.Models | Base models (AbstractPercentage, AbstractTree, ValueData) + Value Objects |

> Birko.Contracts and Birko.Configuration are pulled in transitively via `Birko.Data.Stores.projitems`.

### Presenter.Web (2 projects)
TypeScript SPA bundled by esbuild; resolves Birko.Web.* sources via the same `BIRKO_SRC` env var as the MSBuild aggregator.

| Project | Purpose |
|---------|---------|
| Birko.Web.Core | i18n, state, http, router primitives |
| Birko.Web.Components | `b-*` Shadow DOM component library |

---

## Gameshow

**Location:** `C:\Source\Birko\Consumers\gameshow-app`
**Description:** Convention gameshow control + display server. Single ASP.NET host serving an OBS browser-source display, a Birko.Web operator UI, and authoritative WebSocket state. Replaces a legacy React app, which no longer exists on disk (it occupied `C:\Source\gameshow-app` before the bucket reorg; the name was inherited by the replacement's own folder).
**Birko projects referenced:** 15 (12 backend + 3 frontend)

> ℹ The directory and repository keep the **legacy** name `gameshow-app` while holding the ASP.NET
> host that replaced it — `Gameshow.slnx`, `Gameshow.Birko`, `Gameshow.Web`. Verified 2026-09-19.

### Gameshow.Birko (12 projects)
Single lean aggregator for the host. No data store — game state lives in-memory and is broadcast over WebSockets; the existing CRUD backend is proxied via REST.

| Project | Purpose |
|---------|---------|
| Birko.Contracts | Zero-dep contracts (ILoadable, ICopyable, IGuidEntity, RetryPolicy) |
| Birko.Configuration | Settings hierarchy |
| Birko.Data.Core | Models, ViewModels, Filters |
| Birko.Data.Stores | Store interfaces |
| Birko.Helpers | Utility helpers |
| Birko.Serialization | Serialization abstraction (WebSocket frame payloads) |
| Birko.Time | Time utilities, calendars |
| Birko.Health | Health check framework |
| Birko.Security | Password hashing, AES-256-GCM, RBAC |
| Birko.Communication | Base communication interfaces |
| Birko.Communication.REST | REST client (proxy to upstream consiteinfo backend) |
| Birko.Communication.WebSocket | WebSocket real-time (`/ws/display`, `/ws/control`) |

### Gameshow.Web (3 projects)
TypeScript bundle for the operator UI; the display surface is plain HTML/CSS/JS with no framework runtime.

| Project | Purpose |
|---------|---------|
| Birko.Web.Core | i18n, state, http, router primitives |
| Birko.Web.Components | `b-*` Shadow DOM component library |
| Birko.Web.Shell | Application shell (ribbon, modules, base CRUD/list/detail pages) |

---

## WebFinstatApiTester

**Location:** `C:\Source\ClientApi.CSharp\Tester\WebFinstatApiTester`
**Description:** ASP.NET Core web tester for the public FinStat / FinStat.cz APIs (`FinStatApi` / `FinStatApiCZ`). Browser UI for exercising every endpoint of the C# client. Companion to the WPF `DesktopFinstatApiTester` (which uses no Birko projects).
**Birko projects referenced:** 11 (8 backend + 3 frontend)

> ℹ **Deliberately outside the `Birko\Consumers` bucket** — it is a FinStat repository that happens
> to consume Birko, not a Birko-family product, and ADR-001 keeps the FinStat repos flat at the root.
> Verified 2026-09-19; do not "correct" this path to a bucket path.

> **No aggregator.** The csproj imports the lean Birko subset directly — the project is small enough that overlapping-import risk is nil. Used in the framework README as the canonical example of skipping the aggregator pattern.

### WebFinstatApiTester (8 backend projects)
Backend uses Birko.Security.Vault to load the dev client-cert fingerprint at startup, plus health/validation primitives.

| Project | Purpose |
|---------|---------|
| Birko.Contracts | Zero-dep contracts (Data.Models interfaces) |
| Birko.Configuration | Settings hierarchy (Vault `PasswordSettings` lives here) |
| Birko.Serialization | `ISerializer` + `SystemJsonSerializer` |
| Birko.Security | Password hashing, AES-256-GCM, RBAC |
| Birko.Security.Vault | HashiCorp Vault secret loader |
| Birko.Security.Vault.Configuration | Vault-backed configuration provider |
| Birko.Health | Health check framework — powers `/health` (disk/memory + FinStat outbound reachability) |
| Birko.Validation *(cherry-picked)* | `Core/`, `Rules/`, `Fluent/` only — `Integration/*.cs` is skipped to avoid pulling in `Birko.Data.Stores` + `Birko.Rules` |

> The Birko.Validation cherry-pick uses direct `<Compile Include="$(BirkoSrc)\Birko.Validation\…\*.cs">` items instead of importing `Birko.Validation.projitems`. The rest are normal `projitems` imports.

### WebFinstatApiTester wwwroot (3 frontend projects)
TypeScript SPA bundled by esbuild; copies `Birko.Web.Components/css/tokens.css` and `reset.css` into `wwwroot/css/` and uses asset hashing for cache busting.

| Project | Purpose |
|---------|---------|
| Birko.Web.Core | i18n, state, http, router, offline primitives |
| Birko.Web.Components | `b-*` Shadow DOM component library |
| Birko.Web.Shell | Application shell (ribbon, modules, base CRUD/list/detail pages) |

---

## Latent

**Location:** `C:\Source\Birko\Consumers\Latent`
**Description:** RAW photo auto-correction — parallel batch CLI + Avalonia desktop UI over a Magick.NET decode/correct/encode pipeline. No data store; works directly on the filesystem.
**Birko projects referenced:** 3 (1 shared projitems + 2 Xaml assemblies)

### Latent.Birko (1 project)
Single lean aggregator consumed by `Latent.Core`.

| Project | Purpose |
|---------|---------|
| Birko.Helpers | `PathValidator.CombineAndValidateUnchecked` for traversal-safe batch output paths |

### Latent.Ui (2 projects)
Avalonia desktop app; references the Xaml assemblies directly via `$(BirkoSrc)` `ProjectReference` (not projitems), registered in `Latent.slnx` under `/birko-xaml/`.

| Project | Purpose |
|---------|---------|
| Birko.Xaml.Core | `IThemeManager`/`BirkoThemes` metadata, platform-neutral MVVM core |
| Birko.Xaml.Avalonia | Design tokens (`BirkoTheme.axaml`), restyled controls, runtime theme switching (light/dark/neon/finstat) |

> Deliberately skipped: `Birko.Xaml.Shell` (CRUD list/detail shell — wrong shape for a single-workspace tool) and all `Birko.Data.*` (no entity store). The imaging pipeline itself (Magick.NET, planned LibRaw P/Invoke) has no framework counterpart and stays app-local.

---

## BardStudio

**Location:** `C:\Source\Birko\Consumers\BardStudio`
**Description:** Avalonia desktop application — AI/LLM-assisted, with SQLite-backed persistence, GitHub OAuth device flow, background jobs, and the Birko.Xaml Avalonia UI. *(Prose inferred from the referenced projects; project lists below are derived from the aggregator/UI `.csproj` imports.)*
**Birko projects referenced:** 31 (29 projitems + 2 Xaml assemblies)

### BardStudio.Birko (29 projects)
Single lean aggregator for the app core (`src/BardStudio.Birko/BardStudio.Birko.csproj`).

| Project | Purpose |
|---------|---------|
| Birko.AI | LLM provider base, Agent base, default tools |
| Birko.AI.Contracts | Zero-dep LLM contracts (ILlmProvider, Message, Tool) |
| Birko.AI.Providers | Concrete LLM providers (Claude/OpenAI/…) |
| Birko.BackgroundJobs | Job queue and scheduler |
| Birko.BackgroundJobs.JSON | JSON-file job backend |
| Birko.BackgroundJobs.SQL | SQL job backend |
| Birko.Communication.OAuth | OAuth client (device flow) |
| Birko.Communication.OAuth.Providers | GitHub OAuth device-flow provider |
| Birko.Communication.REST | REST client |
| Birko.Configuration | Settings hierarchy |
| Birko.Data.Core | Models, ViewModels, Filters, Exceptions |
| Birko.Data.JSON | JSON file-based storage |
| Birko.Data.Migrations | Migration framework core |
| Birko.Data.Migrations.SQL | SQL migration runner (+ SqlScriptMigration) |
| Birko.Data.Patterns | Unit of Work, Soft Delete, Audit, Paging |
| Birko.Data.Repositories | Repository interfaces |
| Birko.Data.SQL | SQL base classes |
| Birko.Data.SQL.SqLite | SQLite store/repository |
| Birko.Data.SQL.View | SQL view generation |
| Birko.Data.SQL.ViewModel | SQL ViewModel repository |
| Birko.Data.Stores | Store interfaces and abstractions |
| Birko.Data.ViewModel | Base ViewModel repository |
| Birko.Helpers | Utility helpers |
| Birko.Models | Base models + Value Objects |
| Birko.Models.Contracts | Domain interfaces |
| Birko.Rules | Data-driven rule engine |
| Birko.Serialization | Serialization abstraction |
| Birko.Structures | Tree/graph/trie data structures |
| Birko.Time | Time zones, calendars, working hours |

### BardStudio.UI (2 projects)
Avalonia desktop UI; references the Xaml assemblies directly via `$(BirkoSrc)` `ProjectReference` (not projitems), as in Latent.

| Project | Purpose |
|---------|---------|
| Birko.Xaml.Core | `IThemeManager`/`BirkoThemes` metadata, platform-neutral MVVM core |
| Birko.Xaml.Avalonia | Design tokens (`BirkoTheme.axaml`), restyled controls, runtime theme switching |

---

## WorkoutTracker

**Location:** `C:\Source\Birko\Consumers\WorkoutTracker`
**Description:** Workout / reps tracking app with a SQLite data layer and user/RBAC models. *(Prose inferred from the referenced projects; project list below is derived from the aggregator `.csproj` imports.)*
**Birko projects referenced:** 20

### Reps.Birko (20 projects)
Single lean aggregator (`Reps.Birko/Reps.Birko.csproj`) consumed by `Reps.Domain`. No Xaml / no frontend Birko projects.

| Project | Purpose |
|---------|---------|
| Birko.Data.Core | Models, ViewModels, Filters, Exceptions |
| Birko.Data.Migrations | Migration framework core |
| Birko.Data.Migrations.SQL | SQL migration runner |
| Birko.Data.Patterns | Unit of Work, Soft Delete, Audit, Paging |
| Birko.Data.Repositories | Repository interfaces |
| Birko.Data.SQL | SQL base classes |
| Birko.Data.SQL.SqLite | SQLite store/repository |
| Birko.Data.SQL.View | SQL view generation |
| Birko.Data.SQL.ViewModel | SQL ViewModel repository |
| Birko.Data.Stores | Store interfaces and abstractions |
| Birko.Data.ViewModel | Base ViewModel repository |
| Birko.Helpers | Utility helpers |
| Birko.Models | Base models + Value Objects |
| Birko.Models.Contracts | Domain interfaces |
| Birko.Models.SQL | Fluent SQL mapping framework (ModelMap<T>) |
| Birko.Models.Users | User, Role, RBAC, Tenant, UserTenant |
| Birko.Models.Users.SQL | Pre-built User/Role/Tenant `IModelMapping<T>` |
| Birko.Rules | Data-driven rule engine |
| Birko.Serialization | Serialization abstraction |
| Birko.Time | Time utilities, calendars |

---

## Summary

| Consumer | Birko Projects | Primary Data Store | Key Features Used |
|----------|---------------|-------------------|-------------------|
| Symbio | 50 | PostgreSQL, MSSql, MongoDB, TimescaleDB, RavenDB, ES | Full stack: IoT, multi-tenant, event sourcing, health, telemetry |
| BardStudio | 31 | SQLite | AI/LLM agents, GitHub OAuth, background jobs, Birko.Xaml Avalonia UI |
| DraCode | 26 | SQLite | WebSocket real-time, event sourcing, in-memory messaging |
| Affiliate ⚠ | 22 | Elasticsearch, InfluxDB | Product aggregation, data import/processing |
| Presenter | 20 | SQLite | Markdown slide rendering, YAML deck metadata, Birko.Web SPA |
| WorkoutTracker | 20 | SQLite | User/RBAC models, SQL migrations |
| Gameshow | 15 | *(in-memory + REST proxy)* | Authoritative WebSocket state, Birko.Web.Shell operator UI |
| WebFinstatApiTester | 11 | *(none — calls public APIs)* | Vault-backed secrets, health checks, Birko.Web.Shell test harness |
| Latent | 3 | *(none — filesystem batch tool)* | Birko.Xaml Avalonia UI (tokens/themes), Helpers path safety |
| FisData.Stock ⚠ | 0 | *(inactive)* | Models extracted to Birko.Models.* |

⚠ = winding down; see the Lifecycle note at the top.

**`Location:` paths verified against disk 2026-09-19.** Nine of the ten consumers live under
`C:\Source\Birko\Consumers\`; `WebFinstatApiTester` is the documented exception and is not a mistake.
