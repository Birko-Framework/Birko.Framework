# Birko Framework

A modular .NET framework providing data access, communication, AI, and model infrastructure. General-purpose — applicable to enterprise back-office, e-commerce, presentation/CMS, desktop, IoT, real-time, and AI-driven applications. Built on .NET 10.0 with shared projects via .projitems.

> ## 📖 [**Read the Wiki →**](https://github.com/Birko-Framework/Birko.Framework/wiki)
>
> The wiki is the **guide**: what Birko is, how to wire it into a project, and how to use each area,
> with examples that were compiled and run before being written down. Start with
> [Getting Started](https://github.com/Birko-Framework/Birko.Framework/wiki/Getting-Started) — working
> CRUD against a real database in about ten minutes.
>
> This README is the **reference index**: what exists, project by project.

## Features

- Multi-database support (SQL Server, PostgreSQL, MySQL, SQLite, MongoDB, RavenDB, Elasticsearch, InfluxDB, TimescaleDB, JSON, XML, Azure Cosmos DB)
- Typed provider settings hierarchy — `MSSqlSettings`, `MySqlSettings`, `PostgreSqlSettings`, `SqLiteSettings`, `TimescaleDBSettings`, CosmosDB/RavenDB/MongoDB/Redis Settings — each layer adds only what it needs (`Settings → PasswordSettings → RemoteSettings → SqlSettings → MSSqlSettings`, etc.). See [docs/configuration.md](docs/configuration.md).
- Sync and async store/repository abstractions with bulk operation support and lazy-init (auto-creates tables/indexes on first use)
- ViewModel layer with model-to-viewmodel mapping
- Database migrations framework (platform-agnostic — write once, run against any provider)
- Data synchronization across stores
- Multi-tenancy support (tenant-scoped stores/repositories, Permissive/Strict isolation modes, and a secure-by-default guard rejecting an `X-Tenant-Id` header that disagrees with the JWT tenant claim)
- Event sourcing pattern
- Communication layer (REST, SOAP, WebSocket, SSE, Bluetooth, Hardware, Network, Modbus, OAuth, **GraphQL** queries/mutations/subscriptions, **gRPC** client/server, Camera, IR, NFC)
- Domain model libraries (Product, Category, SEO, Customers, Users, Inventory, Pricing) with domain contracts
- Fluent validation framework
- Caching with in-memory, Redis, and hybrid (L1+L2) backends
- Security (password hashing with PBKDF2 and BCrypt, AES encryption, JWT tokens, RBAC, ASP.NET Core integration incl. tenant header/claim guard, HashiCorp Vault, Azure Key Vault, NFC authentication)
- Message queue abstractions (pub/sub, point-to-point, serialization, retry, dead letter)
- Event bus (in-process, distributed via MessageQueue, transactional outbox, event sourcing integration)
- Messaging (email via SMTP, SMS and push notification interfaces, string and Razor template engines)
- File/blob storage abstraction (local filesystem, Azure Blob Storage)
- Telemetry (store metrics via System.Diagnostics.Metrics, distributed tracing via ActivitySource, correlation ID middleware)
- OpenTelemetry integration (OTLP + Console exporters, auto-wires Birko meters/activity sources)
- CQRS (Command/Query, mediator, pipeline behaviors)
- Workflow engine (state machines, guards, actions, persistence backends, Mermaid/DOT export)
- Data-driven rules engine (composable rules, groups, contexts, SQL/Specification/Validation integration)
- Generic data processors (XML, CSV, HTTP, ZIP with decorator composition)
- Background job processing with pluggable persistent queues
- Entity tagging system (tenant-scoped tags, polymorphic junction, tag service)
- Fluent view builder (cross-platform views, projections, aggregations)
- Store decorator composition (conditional runtime decorator chains)
- SQL query caching decorator
- Fluent SQL mapping framework (ModelMap, IModelMapping, ModelMapRegistry)
- Localization framework (CLDR pluralization, JSON/RESX/DB providers, entity-level localization)
- Time utilities (business calendar, holidays, working hours, time zones)
- Pluggable RNG (SystemRandom, CryptoRandom, XorShift, MersenneTwister, SplitMix), distributions, sequences, noise
- Serialization abstractions (System.Text.Json, Newtonsoft.Json, MessagePack, Protobuf, YAML)
- Data structures (trees, AVL, interval tree, graphs, heaps, tries, LRU cache, Bloom filter, ring buffer, disjoint set, skip list, deque)
- Web component framework (Shadow DOM, reactive state, HTTP/SSE clients, hash router, unified i18n singleton, 55 components across inputs/layout/data/feedback/nav/command palette, three-level app shell hierarchy `BCoreAppShell → BSidebarAppShell → BAppShell`)
- Desktop / XAML UI framework (Birko.Xaml — Avalonia-first, single-source design tokens shared byte-for-byte with the web CSS, 4 runtime-swappable themes, ~20 restyled controls + Tier-2 composites, Avalonia-free MVVM core, sidebar + ribbon app shell)
- Health checks (disk, memory, SQL, NoSQL, Redis, Azure, MQTT, SMTP, WebSocket, TCP, SSE)
- Helper utilities and extensions (including RFC 4180 CSV parser, PathHelper)
- AI/LLM agent framework (multi-provider, coding/media/task agents, orchestration, resilience)

## Project Structure

### Core

| Project | Description |
|---------|-------------|
| Birko.Framework | Main framework application |
| Birko.Contracts | Pure interfaces (ILoadable, ICopyable, IDefault, ITimestamped) with zero dependencies |
| Birko.Configuration | Settings hierarchy (Settings, PasswordSettings, RemoteSettings) |
| Birko.Data.Core | Models, ViewModels, Filters, Exceptions (foundation layer) |
| Birko.Data.Stores | Store interfaces/abstractions, Settings, OrderBy, StoreLocator, Aggregation (AggregateQuery, AggregateResult, IAggregatableStore) |
| Birko.Data.Repositories | Repository interfaces/abstractions, RepositoryLocator, DI extensions |
| Birko.Models | Base entity and ViewModel classes |

### Data Layer

| Project | Description |
|---------|-------------|
| Birko.Data.SQL | SQL base classes (DataBaseStore, AsyncDataBaseStore, bulk variants) |
| Birko.Data.SQL.MSSql | SQL Server implementation |
| Birko.Data.SQL.PostgreSQL | PostgreSQL implementation |
| Birko.Data.SQL.MySQL | MySQL implementation |
| Birko.Data.SQL.SqLite | SQLite implementation |
| Birko.Data.JSON | JSON file-based storage |
| Birko.Data.XML | XML file-based storage |
| Birko.Data.InMemory | In-memory (ConcurrentDictionary) store — testing / prototyping, no persistence |
| Birko.Data.ElasticSearch | Elasticsearch repository/store |
| Birko.Data.MongoDB | MongoDB repository/store |
| Birko.Data.RavenDB | RavenDB repository/store |
| Birko.Data.InfluxDB | InfluxDB time-series database |
| Birko.Data.TimescaleDB | TimescaleDB implementation |
| Birko.Data.CosmosDB | Azure Cosmos DB (NoSQL API) repository/store |
| Birko.Data.MongoDB.Views | MongoDB platform for fluent views (aggregation pipelines) |
| Birko.Data.ElasticSearch.Views | ElasticSearch platform for fluent views (NEST aggregations) |
| Birko.Data.RavenDB.Views | RavenDB platform for fluent views (Map/Reduce static indexes) |
| Birko.Data.CosmosDB.Views | Cosmos DB platform for fluent views (LINQ + Cosmos SQL) |

### Data Features

| Project | Description |
|---------|-------------|
| Birko.Data.Patterns | Cross-cutting patterns (Unit of Work, Soft Delete, Audit, Sluggable, Paging) + Schema abstractions (FieldType, FieldDescriptor, ISchemaBuilder) |
| Birko.Data.Aggregates | SQL-NoSQL aggregate mapper (flatten/expand for sync) |
| Birko.Data.Tenant | Multi-tenancy support |
| Birko.Data.Composition | Runtime store decorator composition (conditional decorator chains) |
| Birko.Data.Tagging | Entity tagging system (tenant-scoped tags, polymorphic junction) |
| Birko.Data.Views | Unified fluent view builder (cross-platform views, projections, aggregations) |
| Birko.Data.EventSourcing | Event sourcing pattern; one event store for any backend from the store factory (`factory.GetEventStore()`) |
| Birko.Data.EventSourcing.SQL | SQL event store (`SqlEventStore<DB>`, any SQL provider; `o.AddSql()`) |
| Birko.Data.EventSourcing.ElasticSearch | Elasticsearch event store (refresh after each append; `o.AddElasticSearch()`) |
| Birko.Data.EventSourcing.RavenDB | RavenDB event store (a batch saved in one session, all or nothing; `o.AddRavenDB()`) |
| Birko.Data.EventSourcing.MongoDB | MongoDB event store (a batch in one transaction on a replica set or sharded cluster; `o.AddMongoDB()`) |
| Birko.Data.EventSourcing.CosmosDB | Cosmos DB event store (container partitioned by aggregate, a batch is one transactional batch; `o.AddCosmosDB()`) |
| Birko.Data.SQL.Caching | Query caching decorator for SQL stores |

### Migrations

| Project | Description |
|---------|-------------|
| Birko.Data.Migrations | Core migration framework (IMigration, IMigrationContext, AbstractMigration, AbstractMigrationRunner) — platform-agnostic |
| Birko.Data.Migrations.SQL | SQL migration backend (SqlMigrationContext, SqlSchemaBuilder, AbstractConnector-based) |
| Birko.Data.Migrations.ElasticSearch | Elasticsearch index/mapping migrations (ElasticSearchMigrationContext) |
| Birko.Data.Migrations.MongoDB | MongoDB collection/index migrations (MongoMigrationContext) |
| Birko.Data.Migrations.RavenDB | RavenDB collection/index migrations (RavenDBMigrationContext) |
| Birko.Data.Migrations.InfluxDB | InfluxDB bucket/retention migrations (InfluxMigrationContext) |
| Birko.Data.Migrations.TimescaleDB | TimescaleDB hypertable/compression migrations (extends SQL context) |
| Birko.Data.Migrations.CosmosDB | Cosmos DB container/indexing-policy migrations (CosmosDBMigrationContext) |

### Data Sync

| Project | Description |
|---------|-------------|
| Birko.Data.Sync | Core sync framework (SyncProvider, SyncQueue, upload/download) |
| Birko.Data.Sync.Tenant | Tenant-scoped sync decorator |

### SQL View (DDL)

| Project | Description |
|---------|-------------|
| Birko.Data.SQL.View | SQL view generation base (attribute-based view definitions) |
| Birko.Data.SQL.MSSql.View | SQL Server view DDL dialect |
| Birko.Data.SQL.PostgreSQL.View | PostgreSQL view DDL dialect |
| Birko.Data.SQL.MySQL.View | MySQL view DDL dialect |
| Birko.Data.SQL.SqLite.View | SQLite view DDL dialect |
| Birko.Data.SQL.View.Migrations | Integration between SQL View definitions and the Migration framework |
| Birko.Data.SQL.Views | SQL platform for fluent views (translates ViewDefinition to SQL) |

### ViewModel Layer

| Project | Description |
|---------|-------------|
| Birko.Data.ViewModel | Base ViewModel repository abstractions (`AbstractViewModelRepository`, `AbstractAsyncViewModelRepository`, `MapToModel`) |
| Birko.Data.SQL.ViewModel | SQL ViewModel repositories |
| Birko.Data.ElasticSearch.ViewModel | Elasticsearch ViewModel repositories |
| Birko.Data.MongoDB.ViewModel | MongoDB ViewModel repositories |
| Birko.Data.RavenDB.ViewModel | RavenDB ViewModel repositories |
| Birko.Data.CosmosDB.ViewModel | Cosmos DB ViewModel repositories |
| Birko.Data.InfluxDB.ViewModel | InfluxDB ViewModel repositories |
| Birko.Data.TimescaleDB.ViewModel | TimescaleDB ViewModel repositories |
| Birko.Data.JSON.ViewModel | JSON file ViewModel repositories |
| Birko.Data.XML.ViewModel | XML file ViewModel repositories |

### Models

| Project | Description |
|---------|-------------|
| Birko.Models.Contracts | Domain interfaces (ICatalogItem, IPriceable, IHierarchical, etc.) |
| Birko.Models | Base models + Value Objects (Money, MoneyWithTax, Percentage, PostalAddress, Quantity) |
| Birko.Models.Product | Product, variants, images, pricing |
| Birko.Models.Category | Categories with hierarchical tree support |
| Birko.Models.SEO | SEO metadata, URL aliases, sitemaps |
| Birko.Models.Customers | Address, Customer, InvoiceAddress, ContactPerson |
| Birko.Models.Users | User, UserLogin, UserProfile, Role, Tenant, UserTenant |
| Birko.Models.Inventory | StockItem, StockItemVariant, StorageLocation, InventoryDocument |
| Birko.Models.Pricing | Currency, Tax, PriceGroup, PriceList, Discount |
| Birko.Models.SQL | Fluent SQL mapping framework (ModelMap, FieldBuilder, IModelMapping, ModelMapRegistry — uses FieldDescriptor from Data.Patterns). Framework only — canonical mappings live in the `.SQL` siblings below. |
| Birko.Models.Users.SQL | Canonical IModelMapping<T> for User, UserLogin, UserProfile, UserRole, UserTenant, Role, RolePermission, Tenant |
| Birko.Models.Customers.SQL | Canonical IModelMapping<T> for Address, InvoiceAddress, ContactPerson, Customer |
| Birko.Models.Inventory.SQL | Canonical IModelMapping<T> for StockItem, StorageLocation, InventoryDocumentLine |
| Birko.Models.Pricing.SQL | Canonical IModelMapping<T> for Currency, Tax, PriceGroup |
| Birko.Models.Product.SQL | Canonical IModelMapping<T> for MeasureUnit, UnitConversion, ProductPartnerCode |

### Communication

| Project | Description |
|---------|-------------|
| Birko.Communication | Base communication interfaces |
| Birko.Communication.REST | REST API client |
| Birko.Communication.REST.Server | REST API server (HttpListener, routing, middleware, authentication) |
| Birko.Communication.SOAP | SOAP client |
| Birko.Communication.WebSocket | WebSocket implementation |
| Birko.Communication.SSE | Server-Sent Events |
| Birko.Communication.Network | Network communication |
| Birko.Communication.Hardware | Hardware communication |
| Birko.Communication.Bluetooth | Bluetooth communication |
| Birko.Communication.Modbus | Modbus RTU/TCP communication (serial/network, function codes 01-06/15-16) |
| Birko.Communication.OAuth | OAuth2 client (Client Credentials, Auth Code, PKCE, Device Code) |
| Birko.Communication.Camera | Camera frame capture (FFmpeg-based JPEG snapshots) |
| Birko.Communication.IR | Consumer IR (NEC, Samsung, RC5 protocols, pluggable transports) |
| Birko.Communication.NFC | NFC/RFID tag reading (ISO 14443A, NDEF, Serial/HTTP/HID transports) |
| Birko.Communication.OAuth.Providers | Pre-configured OAuth providers (e.g. GitHubOAuthProvider for Device Code flow) |
| Birko.Communication.OAuth.OpenIdConnect | OpenID Connect web sign-in (Google, Microsoft, any OIDC provider) with a verified id_token |
| Birko.Communication.GraphQL | GraphQL client (queries, mutations, subscriptions over HttpClient + ClientWebSocket, zero external deps) |
| Birko.Communication.gRPC | gRPC client (channel pool, typed client factory, auth interceptor, settings over Grpc.Net.Client) |
| Birko.Communication.gRPC.Server | gRPC server (AddBirkoGrpc DI wiring, server auth interceptor over Grpc.AspNetCore) |
| Birko.Communication.AspNetCore | ASP.NET Core minimal-API helpers — owner-scoped CRUD skeleton (MapOwnedCrud + ownership guards, OwnerAccess) |
| Birko.Communication.SSE.AspNetCore | Server-Sent Events as a minimal-API result — heartbeat, terminal stop, proxy-friendly headers |

### AI / LLM

| Project | Description |
|---------|-------------|
| Birko.AI.Contracts | ILlmProvider, Message, ContentBlock, TokenUsage, LlmResponse, LlmStreamingResponse, Tool base, AgentOptions, LlmProviderFactory |
| Birko.AI | LlmProviderBase (retry, SSE, OpenAI helpers), Agent base class (run loop, streaming, tools), AgentFactory (registration-based), 9 default tools |
| Birko.AI.Providers | 11 providers: Claude, OpenAI, AzureOpenAI, Gemini, Ollama, LlamaCpp, Vllm, Sglang, GitHubCopilot, ZAi + ProviderRegistration |
| Birko.AI.Agents | CodingAgent, 10 language agents, 4 task agents, media agents, OrchestratorAgent + AgentRegistration |
| Birko.AI.Resilience | ProviderRateLimiter, ProviderCircuitBreaker, CostTrackingService, TrackedLlmProvider |
| Birko.AI.Resilience.Data | StoreCircuitBreakerStore, StoreUsageRepository — breaker state and usage on any Birko store |
| Birko.AI.Orchestration | ITaskDispatcher, ImplementationPlan, StepDependencyAnalyzer, EscalationAlert |

### Web

| Project | Description |
|---------|-------------|
| Birko.Web.Core | Minimal Web Component framework — Shadow DOM base class, reactive state (Signal/Store), fetch-based HTTP client, SSE client, hash router, **unified i18n singleton** (`i18n`, `t()`, `useI18n()`, `onI18nChange()`, `BaseComponent.label()`). No dependencies. |
| Birko.Web.Components | Component library built on Birko.Web.Core — 55 Shadow DOM web components: 21 inputs (`b-tag-input`, `b-segmented`, `b-markdown-editor` with H1–H6/table/task-list/highlight/sup/sub, `b-datetime-picker`, `b-time`, `b-date-range-picker` with 2-month layout + hover-preview + opt-in presets + `confirm` mode, ...), 9 layout (`b-chat`, `b-split-panel`, ...), 14 data (`b-kanban` with recursive nesting + 3-zone DnD, `b-editable-table`, `b-code-block`, `b-json-viewer`, `b-xml-viewer`, `b-object-tree`, `b-definition-list`, `b-pre`, ...), 6 feedback (`b-progress`, `b-stale-banner`, ...), 4 navigation, 1 command palette. Canonical `bwc.*` i18n keys. |
| Birko.Web.Shell | Application shell framework built on Birko.Web.Core — three-level hierarchy (`BCoreAppShell → BSidebarAppShell → BAppShell`), auth, modules, command palette, notifications, tenants, page bases (`BaseListPage`/`BaseSplitPage`/`BaseDetailPage`/`BaseFormModal`/`BaseDashboardWidget`). Canonical `bws.*` i18n keys with automatic `{entity}` interpolation. |

### Desktop / XAML UI

| Project | Description |
|---------|-------------|
| Birko.DesignTokens | Build-time token generator (`generate`/`verify`/`extract`) — `tokens.json` → **byte-identical** web CSS + Avalonia AXAML, so the web and desktop design systems can't drift |
| Birko.Xaml.Core | Avalonia-free platform core — theming abstractions, i18n, base MVVM ViewModels (CrudViewModelBase, ListPage/DetailPage/SplitPage/ShellViewModel), FormField/Navigation/Command/Kanban/Ribbon/Chart models, `ICrudDataSource<T>` port. Dep: CommunityToolkit.Mvvm |
| Birko.Xaml.Avalonia | Avalonia skin — theme system (4 runtime-swappable variants: light/dark/neon/finstat), ~20 restyled Tier-1 controls, building blocks (Form/Drawer/SplitPanel/Modal/FormModal), 7 Tier-2 composites (tree-menu, command-palette, object/JSON + XML viewers, kanban, markdown-editor, chart-on-LiveCharts2) |
| Birko.Xaml.Shell | Application shell — sidebar + ribbon chrome, ViewLocator, generic list/detail/split page views, command palette (Ctrl+K), user/tenant areas, cross-fade page transitions |

### Workflow

| Project | Description |
|---------|-------------|
| Birko.Workflow | State machine engine (WorkflowBuilder, WorkflowEngine, guards, actions, Mermaid/DOT) |
| Birko.Workflow.Stores | Workflow instance persistence over any backend's `IStoreFactory` (SQL, MongoDB, RavenDB, Cosmos DB, Elasticsearch, JSON, XML, InMemory) |

### Health

| Project | Description |
|---------|-------------|
| Birko.Health | IHealthCheck, HealthCheckRunner, DiskSpace/Memory checks |
| Birko.Health.Data | SQL, Elasticsearch, MongoDB, RavenDB, InfluxDB, TimescaleDB, CosmosDB, Vault, MQTT, SMTP, WebSocket, TCP, SSE checks |
| Birko.Health.Data.ElasticSearch | Elasticsearch mapping drift (an index mapped differently from its store) |
| Birko.Health.Data.IndexManagement | Index declaration drift on MongoDB, RavenDB and Cosmos DB (a declared index missing, over other fields, or of the other uniqueness) |
| Birko.Health.Data.SQL | Schema drift (a column whose stored type is no longer the declared one) + unbuilt indexes |
| Birko.Health.Redis | Redis PING + latency |
| Birko.Health.Security.Grants | Stored resource grants whose role or resource type is no longer declared (they grant nothing) |
| Birko.Health.Azure | Blob Storage, Key Vault checks |

### Cross-Cutting

| Project | Description |
|---------|-------------|
| Birko.Validation | Fluent validation framework |
| Birko.Caching | In-memory caching with ICache interface |
| Birko.Caching.Redis | Redis-backed cache |
| Birko.Caching.Hybrid | L1 memory + L2 distributed two-tier cache |
| Birko.Redis | Shared Redis infrastructure (RedisSettings, RedisConnectionManager) |
| Birko.Security | Password hashing, AES encryption, RBAC interfaces |
| Birko.Security.Jwt | JWT token provider |
| Birko.Security.AspNetCore | ASP.NET Core integration (JWT Bearer auth, ICurrentUser, tenant middleware, permission filters) |
| Birko.Security.BCrypt | BCrypt password hashing (pure C#, configurable work factor) |
| Birko.Security.Vault | HashiCorp Vault secret provider (KV v1/v2, HTTP API) |
| Birko.Security.Desktop | The OS per-user secret store for desktop apps (ISecretProvider; Windows Credential Manager) |
| Birko.Security.Vault.Configuration | Microsoft.Extensions.Configuration integration for any ISecretProvider (Vault, Azure Key Vault, etc.) |
| Birko.Security.AzureKeyVault | Azure Key Vault secret provider (OAuth2, REST API) |
| Birko.Security.NFC | NFC-based authentication (tag-to-user mapping, JWT integration) |
| Birko.Security.OAuth.Server | OAuth2 authorization server (token/authorize/device/registration endpoints; client-credentials, authcode+PKCE, refresh, device-code; persists via Birko.Data.Stores) |
| Birko.Security.OAuth.Server.InMemory | In-memory OAuth server stores + `AddOAuthServerInMemoryStores` |
| Birko.Security.OAuth.Server.AspNetCore | `MapOAuthServer()`: the OAuth server's minimal-API routes with RFC 6749 errors, HTTP Basic, gated registration |
| Birko.Security.Grants | Per-resource access grants (role → action table, owners / editors / viewers on one resource or a whole type, tenant-scoped; share + no-escalation + last-owner rules; email invitations redeemed on verified sign-in; bootstrap admins by provider:subject; persists via Birko.Data.Stores) |
| Birko.Security.Grants.AspNetCore | ASP.NET Core for grants: `RequireGrant` endpoint filter (404 vs 403 by visibility), grant-aware permission resolver, `AddBirkoGrants` DI |
| Birko.Security.Grants.Stores | Grants on any backend that can claim atomically: a store pair over `IStoreFactory`, the lookup indexes |
| Birko.BackgroundJobs | Background job processing framework |
| Birko.BackgroundJobs.Hosting | DI registration and hosted services for the processor and recurring scheduler |
| Birko.BackgroundJobs.SQL | SQL-based persistent job queue |
| Birko.BackgroundJobs.ElasticSearch | Elasticsearch-based persistent job queue |
| Birko.BackgroundJobs.MongoDB | MongoDB-based persistent job queue |
| Birko.BackgroundJobs.RavenDB | RavenDB-based persistent job queue |
| Birko.BackgroundJobs.JSON | JSON file-based job queue (dev/testing) |
| Birko.BackgroundJobs.XML | XML file-based job queue (dev/testing, human-readable audit) |
| Birko.BackgroundJobs.Redis | Redis-based persistent job queue |
| Birko.BackgroundJobs.CosmosDB | Cosmos DB-based persistent job queue |
| Birko.MessageQueue | Core message queue interfaces (pub/sub, point-to-point) |
| Birko.MessageQueue.InMemory | In-memory channel-based queue (testing/development) |
| Birko.MessageQueue.MQTT | MQTT implementation via MQTTnet (IoT, sensors, telemetry) |
| Birko.MessageQueue.Redis | Redis-backed message queue |
| Birko.EventBus | Core event bus (in-process, pipelines, deduplication, DI) |
| Birko.EventBus.MessageQueue | Distributed event bus over MessageQueue providers |
| Birko.EventBus.Outbox | Transactional outbox pattern (at-least-once delivery) |
| Birko.EventBus.Outbox.Stores | The outbox on any backend over `IStoreFactory`, in the business write's transaction on SQL, MongoDB and RavenDB |
| Birko.EventBus.EventSourcing | EventStore-to-EventBus bridge and replay |
| Birko.EventBus.Tenant | Tenant-scope bridge to Birko.Data.Tenant (enricher + scope accessor for background dispatch) |
| Birko.Messaging | Email, SMS, push notification interfaces and SMTP sender |
| Birko.Messaging.Razor | Razor template engine (RazorLight-based, .cshtml templates) |
| Birko.Storage | File/blob storage abstraction (local filesystem) |
| Birko.Storage.AzureBlob | Azure Blob Storage (REST API, OAuth2, SAS) |
| Birko.Telemetry | Store instrumentation (metrics, tracing) |
| Birko.Telemetry.AspNetCore | Correlation ID middleware (ASP.NET Core) |
| Birko.Telemetry.OpenTelemetry | OpenTelemetry SDK integration (OTLP, Console exporters) |
| Birko.Logging.File | Size-rolling file `ILoggerProvider` (`AddBirkoRollingFile`; one file, generations kept, never throws into the host) |
| Birko.CQRS | Command/Query (ICommand, IQuery, IRequestHandler, IPipelineBehavior, IMediator) |
| Birko.CQRS.EventSourcing | A pipeline step naming each command's events after it, with its `[RecordInCause]` properties |
| Birko.Rules | Data-driven rule engine (rules, groups, contexts, evaluator) |
| Birko.Data.Processors | Generic stream processors (XML, CSV, HTTP, ZIP, decorator composition) |
| Birko.Serialization | Serialization abstraction (ISerializer, SystemJsonSerializer, SystemXmlSerializer) |
| Birko.Serialization.Newtonsoft | Newtonsoft.Json serializer |
| Birko.Serialization.MessagePack | MessagePack serializer |
| Birko.Serialization.Protobuf | Protocol Buffers serializer |
| Birko.Serialization.Yaml | YAML serializer (YamlDotNet) |
| Birko.Time.Abstractions | IDateTimeProvider (zero deps) |
| Birko.Time | Time zones, business calendar, holidays, working hours |
| Birko.Localization | Translation framework, CLDR pluralization, JSON/RESX/InMemory providers |
| Birko.Localization.Data | Database-backed translations, namespace scoping, TTL cache |
| Birko.Data.Localization | Entity-level localization (ILocalizable, store decorator wrappers, any `IEntityTranslation` model) |
| Birko.Data.Localization.SQL | SQL schema for translation rows: the table and its unique key, for the default or your own model |
| Birko.Data.Localization.MongoDB | MongoDB indexes for translation rows (the unique key and the value index) and the write boundary that makes an entity and its translations one transaction |
| Birko.Data.Localization.RavenDB | RavenDB write boundary that makes an entity and its translations one cluster-wide session |
| Birko.Random | Pluggable RNG, distributions, sequences (GuidV4/V7, NanoId, Snowflake), noise (Perlin, Simplex) |
| Birko.Structures | Data structures (trees, AVL, interval tree, graphs, heaps, tries, LRU cache, Bloom filter, ring buffer, deque) |
| Birko.Helpers | Utility and extension methods, CsvParser, ProcessRunner |
| Birko.VersionControl.Git | GitService and git agent tools (status, diff, commit, merge) |

### Tests

| Project | Description |
|---------|-------------|
| Birko.Data.Tests | Core store/patterns tests (decorators, paging, specification, concurrency, sluggable, default) |
| Birko.Data.SQL.Tests | SQL connector, strategy, and expression tests |
| Birko.Data.ElasticSearch.Tests | Elasticsearch expression tests |
| Birko.Helpers.Tests | Helper utility tests |
| Birko.VersionControl.Git.Tests | Git service and tools against temporary repositories |
| Birko.Structures.Tests | Tree data structure tests |
| Birko.BackgroundJobs.Tests | Background job processing tests |
| Birko.BackgroundJobs.Hosting.Tests | Hosting: idempotent registration, recurring jobs, leadership, shutdown |
| Birko.Communication.GraphQL.Tests | GraphQL client tests (queries, mutations, subscriptions, request builder) |
| Birko.Communication.gRPC.Tests | gRPC client tests (settings, channel pool, auth interceptor, client factory, exception) |
| Birko.Communication.gRPC.Server.Tests | gRPC server tests (settings, AddBirkoGrpc DI, server auth interceptor) |
| Birko.MessageQueue.Tests | Message queue tests (core, InMemory, MQTT) |
| Birko.EventBus.Tests | Event bus tests (core, distributed, outbox, event sourcing) |
| Birko.Security.AspNetCore.Tests | ASP.NET Core security integration tests (JWT, permissions, tenants) |
| Birko.Storage.Tests | File storage tests (core types, LocalFileStorage, extensions) |
| Birko.Messaging.Tests | Messaging tests (core types, email, templates) |
| Birko.Telemetry.Tests | Telemetry tests (conventions, store wrappers, metrics), built without ASP.NET Core |
| Birko.Telemetry.AspNetCore.Tests | Correlation ID middleware and its registration |
| Birko.Security.BCrypt.Tests | BCrypt password hashing tests |
| Birko.Security.Vault.Tests | Vault secret provider tests |
| Birko.Security.Desktop.Tests | Desktop secret store tests (Credential Manager on Windows, the refusal elsewhere) |
| Birko.Security.AzureKeyVault.Tests | Azure Key Vault secret provider tests |
| Birko.Security.OAuth.Server.Tests | OAuth2 authorization server tests (60 tests; all four grant types + PKCE/consent/registration paths, federated issue) |
| Birko.Security.OAuth.Server.InMemory.Tests | In-memory OAuth stores against the shared store contract (14 tests) |
| Birko.Security.OAuth.Server.AspNetCore.Tests | OAuth server endpoints over TestServer: each endpoint's success and error shape (13 tests) |
| Birko.Security.Grants.Tests | Per-resource grants and ASP.NET companion tests (177 tests; role table, CanAsync, grant/revoke rules, last owner under concurrency, tenant scope, listing, invitations (verified-only, single use), bootstrap and last admin) |
| Birko.Security.Grants.Stores.Tests | The grant stores on every backend: the two-instance invitation claim, lookups, refusals, a database the old SQL package wrote |
| Birko.Rules.Tests | Rule engine tests (core types, contexts, evaluator) |
| Birko.Data.Processors.Tests | Data processor tests (CSV parser, XML/CSV/ZIP processors, HTTP transport) |
| Birko.Telemetry.OpenTelemetry.Tests | OpenTelemetry integration tests (options, DI, providers) |
| Birko.Logging.File.Tests | Rolling file logger tests (rolling, generations, concurrent writers, write failures, filtering) |
| Birko.Communication.Modbus.Tests | Modbus communication tests (RTU/TCP framing, CRC, error handling) |
| Birko.Communication.OAuth.Tests | OAuth2 client tests (settings, token, PKCE, flows) |
| Birko.Communication.IR.Tests | IR communication tests (NEC/Samsung/RC5 encode/decode, IrTiming) |
| Birko.Communication.NFC.Tests | NFC communication tests (tag data, NDEF parsing, ISO 14443A, HID transport) |
| Birko.Security.NFC.Tests | NFC authentication tests (enroll/authenticate/revoke, normalization, store) |
| Birko.Data.MongoDB.Tests | MongoDB store/repository tests |
| Birko.Data.RavenDB.Tests | RavenDB store/repository tests |
| Birko.Data.CosmosDB.Tests | Cosmos DB store/repository tests |
| Birko.Data.TimescaleDB.Tests | TimescaleDB store/repository tests |
| Birko.Data.InfluxDB.Tests | InfluxDB store/repository tests |
| Birko.Data.JSON.Tests | JSON file store tests |
| Birko.Data.Views.Tests | Fluent view builder tests |
| Birko.Random.Tests | RNG providers, distributions, sequences tests |
| Birko.Validation.Tests | Fluent validation rules, validator composition, store wrapper integration tests |
| Birko.Data.Sync.Tests | Data sync framework tests (SyncProvider, SyncQueue, models) |
| Birko.BackgroundJobs.SQL.Tests | SQL job queue model mapping tests (JobDescriptorModel) |
| Birko.Workflow.Stores.Tests | The workflow instance store contract on every backend, and a table the old SQL package wrote |
| Birko.EventBus.Outbox.Stores.Tests | The outbox on every backend: claims, leases, marks, a rollback per backend, a table the old SQL package wrote |
| Birko.Communication.Camera.Tests | Camera communication tests (CapturedFrame, settings, source state) |
| Birko.Data.Migrations.SQL.Tests | SQL migration tests (MigrationResult, SqlMigration, settings) |
| Birko.Caching.Tests | Core caching tests (CacheResult, CacheEntryOptions, MemoryCache) |
| Birko.Communication.REST.Tests | REST client tests (BuildUri, HttpMethod, event args, defaults) |
| Birko.Communication.WebSocket.Tests | WebSocket settings and configuration tests |
| Birko.Caching.Hybrid.Tests | Hybrid two-tier cache tests (L1/L2 sync, eviction, TTL) |
| Birko.CQRS.Tests | CQRS tests (commands, queries, pipeline behaviors, mediator) |
| Birko.CQRS.EventSourcing.Tests | Command-cause step tests (through the mediator, a wrapper and an event store) |
| Birko.Data.Aggregates.Tests | Aggregate mapper tests (flatten/expand, sync integration) |
| Birko.Data.Localization.Tests | Entity-level localization tests (ILocalizable, store decorators) |
| Birko.Data.Localization.SQL.Tests | Translation table on SQLite, live PostgreSQL / SQL Server / MySQL (unique key, racing writers, batched reads) |
| Birko.Data.Localization.MongoDB.Tests | Translation indexes and the write boundary on live MongoDB (query plan before/after, unique key, races, rollback, joining a unit of work) |
| Birko.Data.Localization.RavenDB.Tests | The write boundary on live RavenDB (rollback, joining a unit of work, a race at save) |
| Birko.Data.XML.Tests | XML file store tests |
| Birko.Health.Tests | Health check tests (runner, disk space, memory) |
| Birko.Health.Azure.Tests | Azure health check tests (Blob Storage, Key Vault) |
| Birko.Health.Data.ElasticSearch.Tests | The Elasticsearch mapping-drift health check, offline and live |
| Birko.Health.Data.IndexManagement.Tests | Index declaration drift detection and its health check, offline |
| Birko.Health.Data.SQL.Tests | Schema-drift detection + the health check that reports it |
| Birko.Health.Security.Grants.Tests | The stale-grant health check, offline |
| Birko.Localization.Tests | Localization tests (CLDR pluralization, JSON/RESX providers) |
| Birko.Localization.Data.Tests | Database-backed localization tests (namespace scoping, TTL cache) |
| Birko.MessageQueue.Redis.Tests | Redis message queue tests |
| Birko.Messaging.Razor.Tests | Razor template engine tests (.cshtml rendering) |
| Birko.Serialization.Tests | Serialization tests (System.Text.Json, System.Xml) |
| Birko.Storage.AzureBlob.Tests | Azure Blob Storage tests (REST API, SAS, presigned URLs) |
| Birko.Time.Tests | Time utility tests (calendar, holidays, working hours, zones) |
| Birko.Workflow.Tests | Workflow engine tests (state machine, guards, actions, Mermaid/DOT) |
| Birko.DesignTokens.Tests | Token generator tests (CSS byte-parity round-trip, extractor, AXAML per-variant resolution, cross-theme key parity) |
| Birko.Xaml.Core.Tests | XAML core tests (i18n, CRUD ViewModels over a fake port, permission gating, Avalonia-free enforcement) |
| Birko.Xaml.Avalonia.Tests | Avalonia skin tests (headless + Skia — theme system, all controls, per-theme parity screenshots) |

## Architecture

### Store Hierarchy

```
AbstractStore -> AbstractBulkStore (sync)
AbstractAsyncStore -> AbstractAsyncBulkStore (async)
```

### SQL Store Hierarchy

```
DataBaseStore<DB,T> -> DataBaseBulkStore<DB,T> (sync)
AsyncDataBaseStore<DB,T> -> AsyncDataBaseBulkStore<DB,T> (async)
```

### Repository Hierarchy

```
AbstractRepository -> AbstractBulkRepository (sync)
AbstractAsyncRepository -> AbstractAsyncBulkRepository (async)
```

## Usage in Consumer Solutions

**Full walkthrough: [Getting Started](https://github.com/Birko-Framework/Birko.Framework/wiki/Getting-Started).**

The short version:

1. **`Directory.Build.props`** at your repo root sets `$(BirkoSrc)` — CLI parameter, then `BIRKO_SRC`,
   then a relative default — so CI and Docker can point elsewhere without editing files. `BIRKO_SRC` names the
   **Framework** checkout. A frontend `build.js` finds the separate `Birko\Web` checkout through `BIRKO_WEB_SRC`, else
   the `Web` bucket beside `BIRKO_SRC`, else a walk-up, so one `BIRKO_SRC` serves both builds.
2. **One aggregator project** imports the `Birko.*` `.projitems`; your other projects reference *it*.
   Importing overlapping `.projitems` into several projects compiles the same types twice and produces
   `CS0433` / `CS0436`.
3. **Start from the full import list**, not a minimal one. The dependency graph is dense — asking for
   SQLite stores pulls in models, view-models, serialization and rules, and you discover it one
   compiler error at a time. [Birko.Sandbox's aggregator](https://github.com/Birko-Framework/Birko.Sandbox/blob/main/Birko.Framework/Birko.Framework.csproj)
   is a known-good 163-import list; remove entries from it rather than building one up.

Split into several aggregators (`{Solution}.Birko.Core`, `.Edge`, `.Ai`) only when a real problem shows
up — a heavy dependency such as camera or hardware libraries leaking into projects that do not need it.

## Getting Started

```bash
# Clone and build
dotnet build Birko.Framework.slnx
```

## Running Tests

```bash
dotnet test
```

## Documentation

- [Architecture](docs/architecture.md)
- [Configuration Guide](docs/configuration.md) (Settings hierarchy, provider-specific settings for SQL/Cosmos/Raven/SQLite/Timescale, `ILoadable<T>` layering)
- [Store Implementation Guide](docs/store-implementation.md)
- [Repository Implementation Guide](docs/repository-implementation.md)
- [Store Composition Guide](docs/composition.md) (Runtime decorator composition — `StoreWrapperBuilder`)
- [Migration Guide](docs/migrations.md)
- [Data Patterns Guide](docs/patterns.md) (Unit of Work, Soft Delete, Audit, Paging, Specifications, Concurrency)
- [Domain Models Guide](docs/models.md) (Contracts, Value Objects, Customers, Users, Inventory, Pricing, Product, Category, SEO, fluent SQL mapping)
- [Validation Guide](docs/validation.md)
- [Caching Guide](docs/caching.md)
- [Security Guide](docs/security.md) (Password hashing, AES encryption, JWT, ASP.NET Core integration)
- [Background Jobs Guide](docs/background-jobs.md)
- [Message Queue Guide](docs/message-queue.md)
- [Event Bus Guide](docs/event-bus.md) (In-process, Distributed, Outbox, Event Sourcing integration)
- [Event Sourcing Guide](docs/event-sourcing.md)
- [Storage Guide](docs/storage.md) (Local filesystem, cloud providers)
- [Messaging Guide](docs/messaging.md) (Email, SMS, Push, Templates)
- [Communication Guide](docs/communication.md) (REST, SOAP, WebSocket, SSE, Modbus, OAuth, IR, NFC)
- [Data Synchronization Guide](docs/sync.md)
- [Aggregates Guide](docs/aggregates.md) (SQL ↔ NoSQL flatten/expand for cross-store sync)
- [Multi-Tenancy Guide](docs/tenant.md)
- [Telemetry Guide](docs/telemetry.md) (Store metrics, distributed tracing, correlation ID)
- [CQRS Guide](docs/cqrs.md) (Command/Query, Mediator, Pipeline behaviors)
- [Workflow Guide](docs/workflow.md) (State machines, guards, actions, persistence)
- [Rules Engine Guide](docs/rules.md) (Data-driven rules, groups, contexts, SQL/Spec/Validation integration)
- [Data Processors Guide](docs/processors.md) (XML, CSV, HTTP, ZIP, decorator composition)
- [Tagging Guide](docs/tagging.md) (Entity tagging, polymorphic junction, tenant-scoped tags)
- [Views Guide](docs/views.md) (Fluent view builder, cross-platform projections, aggregations)
- [Serialization Guide](docs/serialization.md) (System.Text.Json, Newtonsoft, MessagePack, Protobuf, YAML)
- [Localization Guide](docs/localization.md) (Translations, CLDR pluralization, entity-level)
- [Time Guide](docs/time.md) (Business calendar, holidays, working hours, time zones)
- [Random Guide](docs/random.md) (RNG providers, distributions, sequences, noise)
- [Data Structures Guide](docs/structures.md) (Trees, graphs, heaps, tries, LRU, Bloom filter, skip list)
- [Health Guide](docs/health.md) (Health checks, runners, platform probes)
- [AI / LLM Guide](docs/ai.md) (Multi-provider LLM, agents, orchestration, resilience)
- [Web Components Guide](docs/web.md) (`Birko.Web.Core`/`.Components`/`.Shell` — Shadow DOM, Signal/Store, ribbon shell)
- [XAML / Desktop UI Guide](docs/xaml.md) (`Birko.DesignTokens` + `Birko.Xaml.Core`/`.Avalonia`/`.Shell` — Avalonia skin, single-source design tokens, theme system, MVVM shell)
- [Dependencies Guide](docs/dependencies.md)
- [Consumers Guide](docs/consumers.md)
- [Open backlog](tasks/README.md) — hierarchical task tracker (Epics → Stories → Tasks) managed by the `/tasks` Claude Code skill

## License

Part of the Birko Framework.
