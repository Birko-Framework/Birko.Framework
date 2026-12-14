---
area: entity-tagging
generated-at: 3b2faa4419475a2f1d44af23139bd43ec72b5b66
generated-on: 2026-12-14
sources:
  - ../Birko.Data.Tagging/Extensions/TaggingExtensions.cs
  - ../Birko.Data.Tagging/Models/EntityTag.cs
  - ../Birko.Data.Tagging/Models/ITaggable.cs
  - ../Birko.Data.Tagging/Models/Tag.cs
  - ../Birko.Data.Tagging/Models/TagIndexes.cs
  - ../Birko.Data.Tagging/Services/CrossTenantTagAccessException.cs
  - ../Birko.Data.Tagging/Services/DuplicateTagNameException.cs
  - ../Birko.Data.Tagging/Services/ITagService.cs
  - ../Birko.Data.Tagging/Services/TagNotFoundException.cs
  - ../Birko.Data.Tagging/Services/TagService.cs
# source-commits: omitted — since the monorepo migration (TASK-457) every source above is inside this
# repo, so `generated-at` covers them (regen step 5c). The old per-sibling shas no longer resolve here.
shaped-by: []
# Evidence pass ran 2026-10-12 over 325 feature-linked tasks: 59 resolved, 266 did not —
# polyrepo-era `pr:` shas the history import rewrote, or no reachable commit whose subject leads with the
# task id; 9 of those are refused by the state gate (todo/cancelled). Earlier entries kept append-only.
# Scoped regen 2026-11-15 (TASK-147): commits since c50ed580 touching these sources checked for new evidence -
# TASK-226 (FEATURE-014) changed only Birko.Data.Tagging/CLAUDE.md, outside `**/*.cs`; TASK-147 has no feature.
# Nothing added; the count above is the 2026-10-12 full pass's.
shaped-by-derived: true
shaped-by-unresolved: 266
---
# Polymorphic, tenant-scoped entity tagging

## Purpose

`Birko.Data.Tagging` provides a reusable, free-form labelling capability that any entity type can opt
into without schema changes of its own. A `Tag` is a named, optionally coloured and grouped label that
belongs to one tenant; an `EntityTag` is a junction record that links one tag to one entity, identified
by a `(EntityType, EntityGuid)` pair where `EntityType` is a plain string discriminator — so a single
junction collection serves every taggable entity in the application.

The capability ships **no persistence of its own**. `TagServiceBase` is an abstract template that owns
all the tagging *logic* — name trimming, name de-duplication, attach/detach idempotency, set
reconciliation, cascade-on-delete, DTO projection, and tenant stamping on inserts — while delegating
every read, write and delete to abstract hooks that a consuming platform implements over its own
repositories. Consumers depend on the `ITagService` interface and its `TagDto` projection; the
`ITaggable` marker interface exists for entities to declare their own discriminator string. Tenant
isolation is layered: this layer stamps the tenant on inserts, and although *reads and deletes carry no
tenant parameter at all*, the base class no longer rests on the platform implementation to filter them —
it re-checks the tenant of every record the hooks return, throwing on a by-identity load and filtering a
collection.

## Requirements

### Requirement: Tenant-scoped tag record shape

The system SHALL model a tag as `Tag : AbstractLogModel, ITenant` carrying `TenantGuid` (`Guid`), `TenantName`
(nullable `string`), `Name` (non-nullable `string`, defaulting to `string.Empty`), `Color` (nullable `string`) and
`TagGroup` (nullable `string`), inheriting `Guid?` (defaulting to `null`), `CreatedAt`, `UpdatedAt` and
`PrevUpdatedAt` from the log-model base. It carries no persistence attributes; its unique `(TenantGuid, Name)` index
is declared in `TagIndexes`, for the implementing platform to create.

#### Scenario: Freshly constructed tag

- **Given** a caller executes `new Tag()`
- **When** the instance is inspected before any store or repository has touched it
- **Then** `Name` is `string.Empty`, `Color` is `null`, `TagGroup` is `null`, `TenantName` is `null`, `TenantGuid` is
  `Guid.Empty` and the inherited `Guid` is `null`

#### Scenario: The uniqueness backstop is declared for the platform to create

- **Given** `TagIndexes.Declared`
- **When** its entries are read
- **Then** `Tag` has one unique index `TagIndexes.TagsByName` over `(TenantGuid, Name)` and `EntityTag` one unique index
  `TagIndexes.EntityTagsByLink` over `(TenantGuid, EntityType, EntityGuid, TagGuid)`; the layer creates neither — the
  platform implementing `TagServiceBase` does, so the service's read-then-write checks have a store-level backstop

### Requirement: Polymorphic junction record keyed by a string discriminator

The system SHALL model the tag-to-entity link as `EntityTag : AbstractLogModel, ITenant` carrying `TenantGuid`,
`TenantName`, `TagGuid`, `EntityGuid` (both `Guid`) and `EntityType` (non-nullable `string`, defaulting to
`string.Empty`), so that one junction collection serves all entity types. It SHALL NOT constrain `EntityType` to any
enumeration, registry or set of known values, but every entity-facing method SHALL refuse a null, blank or longer than
255 characters `entityType` with `ArgumentException` and store a valid one as given (no trim, no case change);
`EntityType` declares `[MaxLength(255)]` so the unique link index can be a key on SQL Server and MySQL.

#### Scenario: Two different entity types share the junction

- **Given** an entity of type `"Building"` with id `B` and an entity of type `"Device"` with id `D`
- **When** both are tagged with the same tag `T`
- **Then** two `EntityTag` records exist, distinguished only by their `EntityType` / `EntityGuid` values,
  both referencing `TagGuid = T`

#### Scenario: Arbitrary discriminator string is accepted

- **Given** a caller invoking `AttachTagAsync("not-a-real-type", entityId, tagId)`
- **When** the call completes
- **Then** an `EntityTag` with `EntityType = "not-a-real-type"` is created — no validation rejects an
  unknown or misspelled discriminator

#### Scenario: A blank discriminator is refused

- **Given** a caller invoking `AttachTagAsync(" ", entityId, tagId)` (or `GetEntityTagsAsync`, `DetachTagAsync`,
  `SetEntityTagsAsync`, `AttachTagByNameAsync`, `GetEntityTagsBatchAsync` with a blank type)
- **When** the call runs
- **Then** `ArgumentException` is thrown before any hook is called

### Requirement: Taggable-entity marker declares its own discriminator

The system SHALL expose `ITaggable` as a marker interface whose sole member is a **static abstract**
`string TagEntityType { get; }`, letting an implementing entity type declare the discriminator used in
the junction record.

#### Scenario: Entity declares its discriminator

- **Given** `public class Building : ITaggable { public static string TagEntityType => "Building"; }`
- **When** a caller reads `Building.TagEntityType`
- **Then** `"Building"` is returned, available without an instance

#### Scenario: The marker is not enforced by the service

- **Given** the whole of `ITagService` and `TagServiceBase`
- **When** they are searched for any reference to `ITaggable` or a generic constraint such as
  `where T : ITaggable`
- **Then** there is none — every entity-facing method takes `entityType` as a raw `string`, so no
  compile-time link exists between an entity's declared `TagEntityType` and the value actually passed

### Requirement: Tag creation trims the name and de-duplicates by name

The system SHALL, in `CreateTagAsync`, refuse a null or blank name with `ArgumentException`, then call
`FindTagByNameAsync(name.Trim())` and, when a tag is found, return that existing tag's DTO **without inserting
anything**; only on a miss SHALL it construct a `Tag` with `TenantGuid = GetCurrentTenantId()`,
`TenantName = GetCurrentTenantName()`, `Name = name.Trim()` and `Color` / `TagGroup` with a null-or-whitespace value
stored as `null`, as `UpdateTagAsync` stores them, and persist it via `CreateTagInternalAsync`. When the store refuses
the insert with `StoreUniqueViolationException` (a concurrent create of the same name), it SHALL return the tag that
won, or — when the exact lookup still finds none, a store whose collation ignores case holding the name in another case —
throw `DuplicateTagNameException`. A name longer than 255 characters (the length `Tag.Name` declares, so its index can
be a key on SQL Server and MySQL) SHALL be refused with `ArgumentException`.

#### Scenario: Creating a genuinely new tag

- **Given** no tag named `"urgent"` exists for the current tenant
- **When** a caller invokes `CreateTagAsync("  urgent  ", "#ff0000", "priority")`
- **Then** a `Tag` with `Name = "urgent"` (trimmed), `Color = "#ff0000"`, `TagGroup = "priority"` and
  `TenantGuid` equal to `GetCurrentTenantId()` is passed to `CreateTagInternalAsync`, and the DTO of the
  value that hook *returns* is returned to the caller

#### Scenario: Creating a tag whose name already exists

- **Given** a tag `"urgent"` already exists with `Color = "#ff0000"` and `TagGroup = "priority"`
- **When** a caller invokes `CreateTagAsync("urgent", "#00ff00", "workflow")`
- **Then** no insert occurs and the DTO of the **pre-existing** tag is returned — an idempotent create: the supplied
  `"#00ff00"` and `"workflow"` are not applied and the stored tag is left unchanged (documented; colour and group are
  changed through `UpdateTagAsync`)

#### Scenario: Blank or null name is refused

- **Given** any tenant state
- **When** a caller invokes `CreateTagAsync("   ")` or `CreateTagAsync(null!)`
- **Then** `ArgumentException` is thrown before any hook is called

#### Scenario: Blank colour and group are stored as null

- **Given** no tag named `"x"` exists for the current tenant
- **When** a caller invokes `CreateTagAsync("x", "  ", "  ")`
- **Then** the constructed tag carries `Color = null` and `TagGroup = null`, as `UpdateTagAsync` stores them

#### Scenario: A concurrent create of the same name returns the winner

- **Given** a store enforcing `TagIndexes.TagsByName`, and another request creating `"urgent"` between this call's
  lookup and its insert
- **When** the insert is refused with `StoreUniqueViolationException`
- **Then** the name is looked up again and the other request's tag is returned; nothing is inserted twice

### Requirement: Tag lookup by id projects to a DTO or null

The system SHALL, in `GetTagAsync`, delegate to `GetTagByIdAsync(tagId)` and return `null` when the hook
returns `null`, otherwise the tag projected to `TagDto`.

#### Scenario: Known tag id

- **Given** `GetTagByIdAsync` resolves `tagId` to a tag named `"urgent"`
- **When** a caller invokes `GetTagAsync(tagId)`
- **Then** a `TagDto(tagId, "urgent", color, group)` is returned

#### Scenario: Unknown tag id

- **Given** `GetTagByIdAsync` returns `null` for `tagId`
- **When** a caller invokes `GetTagAsync(tagId)`
- **Then** `null` is returned and no exception is raised

### Requirement: Tag listing and search delegate with a trimmed query

The system SHALL, in `ListTagsAsync`, return every tag from `ListAllTagsAsync` projected to DTOs in the
hook's own order, and SHALL, in `SearchTagsAsync`, pass `query.Trim()` and the caller's `limit` (default
`20`) verbatim to `SearchTagsByNameAsync`, applying no additional filtering, ordering or truncation.

#### Scenario: Search trims the query

- **Given** a caller invokes `SearchTagsAsync("  urg ", 5)`
- **When** the call reaches the platform hook
- **Then** `SearchTagsByNameAsync("urg", 5, ct)` is invoked and its results are projected to DTOs
  unchanged in count and order

#### Scenario: Nonsensical limit is passed through unchecked

- **Given** a caller invokes `SearchTagsAsync("urg", -1)`
- **When** the call reaches the platform hook
- **Then** `SearchTagsByNameAsync("urg", -1, ct)` is invoked — the base class validates neither the sign
  nor an upper bound of `limit`

#### Scenario: Null query faults

- **Given** any tenant state
- **When** a caller invokes `SearchTagsAsync(null!)`
- **Then** `query.Trim()` throws `NullReferenceException` before the hook is called

### Requirement: Tag update is a partial patch; a blank name is refused and a taken name is refused

The system SHALL, in `UpdateTagAsync`, load the tag, then apply only the arguments that are **not
`null`**: `Name` is set to `name.Trim()`, refusing a blank name with `ArgumentException` and a name another tag of the
tenant has with `DuplicateTagNameException` (naming the other tag); `Color` and `TagGroup` are each set to `null` when
the supplied value is null-or-whitespace and to the supplied value otherwise; and SHALL then persist the mutated
instance via `UpdateTagInternalAsync`, reporting a `StoreUniqueViolationException` from it (a rename racing another
to the same name) as `DuplicateTagNameException` — only when the call renamed the tag; any other unique refusal is
rethrown unchanged.

#### Scenario: Patching only the colour

- **Given** a tag `"urgent"` with `Color = "#ff0000"` and `TagGroup = "priority"`
- **When** a caller invokes `UpdateTagAsync(tagId, color: "#00ff00")`
- **Then** `Color` becomes `"#00ff00"` while `Name` and `TagGroup` retain their stored values

#### Scenario: Clearing colour and group with a blank string

- **Given** a tag with `Color = "#ff0000"` and `TagGroup = "priority"`
- **When** a caller invokes `UpdateTagAsync(tagId, color: "  ", group: "")`
- **Then** both `Color` and `TagGroup` become `null` — a blank string is the clearing idiom, distinct
  from `null` which means "leave alone"

#### Scenario: Blank name is refused

- **Given** a tag named `"urgent"`
- **When** a caller invokes `UpdateTagAsync(tagId, name: "   ")`
- **Then** `ArgumentException` is thrown and the tag keeps its name

#### Scenario: Renaming to a name another tag has is refused

- **Given** tags `A` named `"urgent"` and `B` named `"later"` in one tenant
- **When** a caller invokes `UpdateTagAsync(B, name: "urgent")`
- **Then** `DuplicateTagNameException` is thrown with `ExistingTagId = A` and `B` is not written; renaming `B` to its
  own name is allowed

#### Scenario: Updating a tag that does not exist

- **Given** `GetTagByIdAsync` returns `null` for `tagId`
- **When** a caller invokes `UpdateTagAsync(tagId, name: "x")`
- **Then** `TagNotFoundException` (an `InvalidOperationException`, `TagId` = `tagId`) is thrown with message
  `"Tag {tagId} not found."` and
  `UpdateTagInternalAsync` is never called

### Requirement: Tag deletion cascades to links, is idempotent and is not transactional

The system SHALL, in `DeleteTagAsync`, load the tag and return silently when it is absent; when present,
it SHALL first call `DeleteAllEntityTagsForTagAsync(tagId)` and only then `DeleteTagInternalAsync(tag)` (refusing a tag
read back without its `Guid` with `InvalidOperationException`), as two independent awaited calls with no surrounding
transaction or compensation — an order that lets a retry complete a delete that failed part-way.

#### Scenario: Deleting a tag that is attached to entities

- **Given** tag `T` is attached to three entities
- **When** a caller invokes `DeleteTagAsync(T)`
- **Then** `DeleteAllEntityTagsForTagAsync(T)` runs first, then `DeleteTagInternalAsync`, leaving no
  dangling `EntityTag` rows

#### Scenario: Deleting an unknown tag

- **Given** `GetTagByIdAsync` returns `null` for `tagId`
- **When** a caller invokes `DeleteTagAsync(tagId)`
- **Then** the call completes with no exception and neither delete hook is invoked

#### Scenario: Tag delete fails after the links were removed, and a retry completes it

- **Given** tag `T` is attached to entities and `DeleteTagInternalAsync` throws once (for example a store failure)
- **When** a caller invokes `DeleteTagAsync(T)` and then invokes it again
- **Then** the first call propagates the exception with the links already deleted and the tag still there; the second
  finds the tag and deletes it — the links lost belonged to a tag the caller was deleting

### Requirement: Attaching a tag validates it and is idempotent per link

The system SHALL, in `AttachTagAsync`, first load the tag by identity (one `GetTagByIdAsync` call, through the
ownership assertion): a tag that belongs to another tenant SHALL raise `CrossTenantTagAccessException`, and a tag
that does not exist SHALL raise `TagNotFoundException` (an `InvalidOperationException` carrying `TagId`;
`"Tag {id} not found."`, the message
`UpdateTagAsync` gives), in both cases before any link is written. It SHALL then read the entity's existing links
via `GetEntityTagLinksAsync(entityType, entityId)` and return without writing when any link already has the
given `TagGuid`; otherwise it SHALL create an `EntityTag` stamped with
`TenantGuid = GetCurrentTenantId()`, `TenantName = GetCurrentTenantName()`, `TagGuid`, `EntityGuid` and `EntityType`,
treating a `StoreUniqueViolationException` from that insert (the link was created concurrently) as already attached.

#### Scenario: Attaching a tag twice

- **Given** entity `("Building", B)` already has a link to tag `T`
- **When** a caller invokes `AttachTagAsync("Building", B, T)` again
- **Then** no new `EntityTag` is created and the call returns successfully

#### Scenario: Attaching a nonexistent tag id

- **Given** no tag with id `X` exists anywhere
- **When** a caller invokes `AttachTagAsync("Building", B, X)`
- **Then** `TagNotFoundException` (`"Tag X not found."`, `TagId` = `X`) is raised and no `EntityTag` is created

#### Scenario: Concurrent attaches of the same tag

- **Given** two concurrent requests both invoke `AttachTagAsync("Building", B, T)` and both complete
  their `GetEntityTagLinksAsync` read before either writes
- **When** both proceed past the `links.Any(...)` guard
- **Then** with the platform's unique link index (`TagIndexes.EntityTagsByLink`) in place, the store refuses the
  second insert and, the link being there on a read back, that attach completes as already attached, leaving one link;
  a unique refusal with no such link (another index, a duplicate Guid) is rethrown; without the index both inserts
  succeed — the service's check is read-then-write

### Requirement: Detaching removes every link to the tag

The system SHALL, in `DetachTagAsync`, read the entity's links and delete **every** one whose `TagGuid` matches via
`DeleteEntityTagAsync` (refusing a link read back without its `Guid` with `InvalidOperationException`, before the
hook); when no link matches it SHALL return silently.

#### Scenario: Detaching an attached tag

- **Given** entity `("Building", B)` has exactly one link to tag `T`
- **When** a caller invokes `DetachTagAsync("Building", B, T)`
- **Then** that `EntityTag` is passed to `DeleteEntityTagAsync` and the entity no longer carries the tag

#### Scenario: Detaching a tag that is not attached

- **Given** entity `("Building", B)` has no link to tag `T`
- **When** a caller invokes `DetachTagAsync("Building", B, T)`
- **Then** the call completes with no exception and `DeleteEntityTagAsync` is never invoked

#### Scenario: Detaching when duplicate links exist

- **Given** entity `("Building", B)` has **two** links to tag `T` (produced by a concurrent attach)
- **When** a caller invokes `DetachTagAsync("Building", B, T)`
- **Then** both links are deleted and the entity no longer reads as tagged with `T`

#### Scenario: A link read back without its Guid

- **Given** the link hook returns a link to `T` whose `Guid` is `null`
- **When** a caller invokes `DetachTagAsync("Building", B, T)`
- **Then** `InvalidOperationException` is thrown and the delete hook is never called with a null key

### Requirement: Set-entity-tags reconciles to exactly the desired set

The system SHALL, in `SetEntityTagsAsync`, read the current links once, materialise the current and
desired tag ids as hash sets, and, when any desired id is not yet linked, validate every such id **before any
change**: one `ListAllTagsAsync` call (foreign rows filtered out) gives the tenant's tag ids, and an id missing
from it is loaded alone through the ownership assertion, so another tenant's tag raises
`CrossTenantTagAccessException` and a nonexistent one raises `TagNotFoundException` (`"Tag {id} not
found."`). Only then SHALL it create one `EntityTag` for each desired id not present in the current set (as
`AttachTagAsync` writes a link, a concurrent duplicate being already attached) and **after that** delete every link
whose `TagGuid` is not in the desired set — adding before removing, so a failure part-way leaves at most both sets,
never neither — creating links directly rather than routing through `AttachTagAsync`, and without any enclosing
transaction.

#### Scenario: Replacing a tag set

- **Given** entity `("Building", B)` is linked to tags `{T1, T2}`
- **When** a caller invokes `SetEntityTagsAsync("Building", B, [T2, T3])`
- **Then** the link to `T1` is deleted, the link to `T2` is left untouched, and one new link to `T3` is
  created

#### Scenario: Clearing all tags

- **Given** entity `("Building", B)` is linked to tags `{T1, T2}`
- **When** a caller invokes `SetEntityTagsAsync("Building", B, [])`
- **Then** both links are deleted and no link is created

#### Scenario: Duplicate ids in the desired list collapse

- **Given** entity `("Building", B)` has no links
- **When** a caller invokes `SetEntityTagsAsync("Building", B, [T1, T1, T1])`
- **Then** `desiredTagIds.ToHashSet()` collapses the input and exactly one `EntityTag` for `T1` is
  created

#### Scenario: Pre-existing duplicate links to a desired tag are not repaired

- **Given** entity `("Building", B)` has two links to `T1`
- **When** a caller invokes `SetEntityTagsAsync("Building", B, [T1])`
- **Then** neither link is deleted (both are in the desired set) and none is created — the duplicate
  survives; reconciliation removes only *undesired* links, it does not deduplicate

#### Scenario: No round-trip per added tag

- **Given** entity `("Building", B)` has no links and three new tags of this tenant are requested
- **When** `SetEntityTagsAsync` adds them
- **Then** `GetEntityTagLinksAsync` is invoked exactly **once** and `ListAllTagsAsync` exactly **once** for the
  whole operation, and `GetTagByIdAsync` not at all (not once per added tag), because the add path validates
  against one listing and calls `CreateEntityTagAsync` directly

#### Scenario: A refused tag leaves the set unchanged

- **Given** entity `("Building", B)` is linked to `{T1, T2}`, and `T9` belongs to another tenant (or does not
  exist)
- **When** a caller invokes `SetEntityTagsAsync("Building", B, [T1, T3, T9])`
- **Then** `CrossTenantTagAccessException` (or `TagNotFoundException`) is raised, the link to `T2` is not
  deleted and no link to `T3` or `T9` is created

#### Scenario: A failure part-way keeps the added tags

- **Given** entity `("Building", B)` is linked to `{T1}` and the link delete hook fails
- **When** a caller invokes `SetEntityTagsAsync("Building", B, [T2])`
- **Then** the exception propagates after the link to `T2` was created; the entity carries `{T1, T2}`, not `{}`

#### Scenario: Removal only does not list tags

- **Given** entity `("Building", B)` is linked to `{T1}`
- **When** a caller invokes `SetEntityTagsAsync("Building", B, [])`
- **Then** `ListAllTagsAsync` is not called — there is nothing to add, so nothing to validate

### Requirement: Reading an entity's tags resolves each link individually and drops unresolvable ones

The system SHALL, in `GetEntityTagsAsync`, fetch the entity's links and then call `GetTagByIdAsync` once
per link in link order, appending the DTO when the tag resolves and **silently skipping** the link when
`GetTagByIdAsync` returns `null`.

#### Scenario: Entity with two resolvable tags

- **Given** entity `("Building", B)` has links to `T1` then `T2`, both resolvable
- **When** a caller invokes `GetEntityTagsAsync("Building", B)`
- **Then** two DTOs are returned in link order, and `GetTagByIdAsync` was called twice — one query per
  link, an N+1 read pattern

#### Scenario: Entity with a dangling link

- **Given** entity `("Building", B)` has links to `T1` (resolvable) and `X` (deleted, or belonging to
  another tenant and filtered out by the implementation's read hook)
- **When** a caller invokes `GetEntityTagsAsync("Building", B)`
- **Then** only `T1`'s DTO is returned; the unresolvable link produces neither an entry nor an error

#### Scenario: Entity with duplicate links to the same tag

- **Given** entity `("Building", B)` has two links to tag `T1`
- **When** a caller invokes `GetEntityTagsAsync("Building", B)`
- **Then** the same tag appears **twice** in the returned list — the result is not deduplicated

#### Scenario: Untagged entity

- **Given** entity `("Building", B)` has no links
- **When** a caller invokes `GetEntityTagsAsync("Building", B)`
- **Then** an empty list is returned and `GetTagByIdAsync` is never called

### Requirement: Attach-by-name creates the tag on a miss via the de-duplicating create path

The system SHALL, in `AttachTagByNameAsync`, look the tag up by `tagName.Trim()`; on a hit it SHALL
attach `tag.Guid!.Value` and return that tag's DTO; on a miss it SHALL call `CreateTagAsync(tagName,
color)` — deliberately re-running the name lookup inside that call to narrow the create-create race —
then attach the resulting id and return the created DTO. Either way the tag is already proven to be this
tenant's, so it SHALL link it without loading it again by identity. It SHALL NOT pass a tag group.

#### Scenario: Quick-tagging with an existing name

- **Given** a tag `"urgent"` exists with `Color = "#ff0000"`
- **When** a caller invokes `AttachTagByNameAsync("Building", B, "  urgent ", "#00ff00")`
- **Then** the existing tag is attached, its unchanged DTO (still `"#ff0000"`) is returned, and no tag is
  created — the supplied colour is ignored

#### Scenario: Quick-tagging with a new name

- **Given** no tag named `"needs-review"` exists
- **When** a caller invokes `AttachTagByNameAsync("Device", D, "needs-review", "#0000ff")`
- **Then** `CreateTagAsync("needs-review", "#0000ff")` runs (performing its own `FindTagByNameAsync`
  re-check), the new tag is attached to `("Device", D)`, and the created DTO is returned with
  `TagGroup = null`

#### Scenario: Concurrent quick-tagging of the same new name

- **Given** two concurrent calls to `AttachTagByNameAsync(..., "needs-review")` both miss on their first
  lookup
- **When** the second reaches `CreateTagAsync` after the first has inserted
- **Then** `CreateTagAsync`'s own `FindTagByNameAsync` finds the tag and returns it instead of inserting
  a duplicate — the window is narrowed but not closed, since there is no unique-name constraint at this
  layer to fall back on

### Requirement: Batch tag loading returns an entry for every requested entity

The system SHALL, in `GetEntityTagsBatchAsync`, return an empty dictionary immediately when `entityIds`
is empty (issuing no query at all); otherwise it SHALL fetch links via `GetEntityTagLinksBatchAsync`, keep only those
of the requested `entityType` and for a requested entity id, load each **distinct** `TagGuid` once via
`GetTagByIdAsync`, group the links by `EntityGuid`, project each
group's resolvable tags to DTOs, and finally add an empty list for every requested entity id absent from
the grouping.

#### Scenario: Mixed batch

- **Given** entities `B1` (tags `T1`, `T2`), `B2` (tag `T1`) and `B3` (no tags)
- **When** a caller invokes `GetEntityTagsBatchAsync("Building", [B1, B2, B3])`
- **Then** the result has three keys: `B1 → [T1, T2]`, `B2 → [T1]`, `B3 → []`, and `GetTagByIdAsync` was
  called **twice** (once per distinct tag, not once per link)

#### Scenario: Empty request short-circuits

- **Given** any tenant state
- **When** a caller invokes `GetEntityTagsBatchAsync("Building", [])`
- **Then** an empty dictionary is returned and `GetEntityTagLinksBatchAsync` is never invoked

#### Scenario: Dangling links in a batch

- **Given** entity `B1` has links to `T1` (resolvable) and `X` (unresolvable)
- **When** the batch is loaded
- **Then** `B1` maps to `[T1]` only; if *all* of an entity's links are unresolvable the entity's key is
  still present from the grouping, mapping to an empty list

#### Scenario: Hook returns links for entities that were not requested

- **Given** a platform implementation whose `GetEntityTagLinksBatchAsync` returns links for entity `B9`
  in addition to the requested `[B1]`
- **When** the batch is loaded
- **Then** the returned dictionary has only the `B1` key — links for entities that were not requested, or of
  another entity type, are dropped before grouping

### Requirement: DTO projection requires a persisted identity

The system SHALL project a `Tag` to the immutable `sealed record TagDto(Guid Guid, string Name, string?
Color, string? TagGroup)` by dereferencing `t.Guid!.Value`, exposing neither `TenantGuid` nor any
timestamp, and SHALL therefore throw when a tag whose inherited `Guid` is still `null` is projected.

#### Scenario: Projecting a persisted tag

- **Given** a `Tag` whose `Guid` has been assigned by the store
- **When** any service method projects it
- **Then** a `TagDto` carrying that `Guid` as `Guid`, plus `Name`, `Color` and `TagGroup`, is returned, with
  `TenantGuid`, `CreatedAt`, `UpdatedAt` and `PrevUpdatedAt` deliberately not exposed

#### Scenario: Implementation hook returns a tag with no assigned Guid

- **Given** a platform whose `CreateTagInternalAsync` returns the `Tag` it was handed without the store
  having populated `Guid` (which defaults to `null` on `AbstractModel`)
- **When** `CreateTagAsync` projects that result
- **Then** `t.Guid!.Value` throws `InvalidOperationException` ("Nullable object must have a value") —
  there is no null guard and no clearer diagnostic

### Requirement: Tenant scoping is stamped on inserts and re-checked on every record the hooks return

The system SHALL stamp `TenantGuid = GetCurrentTenantId()` on every record it inserts — the `Tag` in
`CreateTagAsync` and the `EntityTag` in `AttachTagAsync` and `SetEntityTagsAsync`.

Every read and delete hook (`GetTagByIdAsync`, `FindTagByNameAsync`, `ListAllTagsAsync`,
`SearchTagsByNameAsync`, `GetEntityTagLinksAsync`, `GetEntityTagLinksBatchAsync`, …) SHALL continue to be
declared **without a tenant parameter**, and implementations SHALL still scope their own queries. But the
base class SHALL NOT depend on their doing so: it SHALL re-check what they return, on two rules chosen by
failure mode.

- **A tag loaded by identity SHALL be asserted, and a foreign record SHALL raise
  `CrossTenantTagAccessException`** (an `InvalidOperationException`) carrying the tag id, the record's
  tenant and the current tenant. This covers `GetTagAsync`, `UpdateTagAsync`, `DeleteTagAsync`,
  `GetEntityTagsAsync` and `AttachTagAsync`, which all reach their target through one call, plus the by-name
  lookup behind `CreateTagAsync` and `AttachTagByNameAsync`, and each id `SetEntityTagsAsync` would add that
  its one listing of the tenant's tags does not contain. It SHALL NOT be downgraded to "not found": the caller named
  one record, and a null would hide an isolation breach as an ordinary miss.
- **A collection result SHALL have foreign records filtered out**, not raise. One leaked row must not
  blank an entire tag picker. The trade is accepted deliberately: a broken hook is quieter on the
  collection paths than on the by-identity ones, which is why the latter throw.

`Guid.Empty` SHALL be treated as an ordinary tenant value, never as a wildcard — a record stamped
`Guid.Empty` is visible only while `GetCurrentTenantId()` also returns `Guid.Empty`.

`Tag` / `EntityTag` SHALL continue to declare `TenantGuid` as a bare `Guid` rather than through
`Birko.Data.Tenant.Models.ITenant`.

#### Scenario: Inserts are stamped

- **Given** `GetCurrentTenantId()` returns tenant `A`
- **When** a caller invokes `CreateTagAsync("urgent")` and then `AttachTagAsync("Building", B, tagId)`
- **Then** both the `Tag` and the `EntityTag` handed to the platform hooks carry `TenantGuid = A` and `TenantName = GetCurrentTenantName()`

#### Scenario: A cross-tenant read is refused, not returned

- **Given** current tenant `A`, and an implementation whose `GetTagByIdAsync` looks up by primary key
  alone without a tenant filter
- **When** a caller invokes `GetTagAsync(tagIdOwnedByTenantB)`
- **Then** `CrossTenantTagAccessException` is raised and no tag is returned

#### Scenario: A cross-tenant update does not write

- **Given** the same unfiltered implementation and current tenant `A`
- **When** a caller invokes `UpdateTagAsync(tagIdOwnedByTenantB, name: "hijacked")`
- **Then** the call raises and tenant `B`'s tag is unmodified

#### Scenario: A cross-tenant delete never reaches the link cascade

- **Given** the same unfiltered implementation and current tenant `A`
- **When** a caller invokes `DeleteTagAsync(tagIdOwnedByTenantB)`
- **Then** the call raises **before** `DeleteAllEntityTagsForTagAsync` is invoked, so the other tenant's
  entity links are untouched — the guard is placed ahead of the cascade precisely because the cascade was
  the most destructive of the three paths through this choke point

#### Scenario: A by-name miss cannot return another tenant's tag as newly created

- **Given** the same unfiltered implementation and a tag named `"urgent"` owned by tenant `B`
- **When** tenant `A` invokes `CreateTagAsync("urgent")`, whose de-duplication returns an existing hit
  instead of inserting
- **Then** the call raises rather than handing tenant `A` a tag it does not own and did not create; the
  same applies to `AttachTagByNameAsync`, which would otherwise link a foreign tag to a local entity

#### Scenario: Listing and searching drop foreign records silently by design

- **Given** the same unfiltered implementation, one tag owned by `A` and one by `B`
- **When** tenant `A` invokes `ListTagsAsync()` or `SearchTagsAsync(...)`
- **Then** only `A`'s tags are returned and no exception is raised

#### Scenario: An empty tenant is a value, not a wildcard

- **Given** a record stamped `TenantGuid = Guid.Empty` and a current tenant that is a real Guid
- **When** the record is listed
- **Then** it is filtered out — `Guid.Empty` matches only an ambient tenant that is also `Guid.Empty`

#### Scenario: A correctly-scoped implementation is unaffected

- **Given** an implementation that does filter every hook to the ambient tenant
- **When** the full create / read / list / search / update / attach / batch / delete surface is exercised
- **Then** behaviour is unchanged — the guard removes the leak without narrowing anything legitimate

#### Scenario: Attaching another tenant's tag is refused

- **Given** current tenant `A` and a tag id `T` owned by tenant `B`
- **When** a caller invokes `AttachTagAsync("Building", B_entity, T)` (or `SetEntityTagsAsync` with `T`
  among the ids to add)
- **Then** `CrossTenantTagAccessException` is raised and no `EntityTag` is created. A foreign link stored
  before this check (older data) still raises when that entity's tags are read, because the link survives the
  tenant filter and then resolves a foreign tag by identity

#### Scenario: The models can be wrapped by the framework's tenant store wrapper

- **Given** `TenantStoreWrapper<TStore, T>` is constrained `where T : AbstractModel, ITenant`
- **When** a platform wraps its `Tag` or `EntityTag` store to obtain that wrapper's automatic tenant read-filtering
- **Then** it can: both models implement `ITenant` (declared in Birko.Data.Core, so Tagging takes no dependency on
  Birko.Data.Tenant); the base class still re-checks the returned records whether or not the wrapper is used

#### Scenario: No tenant in scope

- **Given** an implementation of `GetCurrentTenantId`
- **When** no tenant is in scope
- **Then** it must throw, as its documented contract says (Symbio's does), so `Guid.Empty` is never stamped as a tenant

### Requirement: Log-model timestamps are never populated by this layer

The system SHALL leave the `CreatedAt` / `UpdatedAt` (non-nullable `DateTime`) and `PrevUpdatedAt`
(`DateTime?`) fields that `Tag` and `EntityTag` inherit from `AbstractLogModel` untouched — setting none
of them on the records it constructs in `CreateTagAsync`, `AttachTagAsync` and `SetEntityTagsAsync`, and
neither advancing `UpdatedAt` nor rolling `PrevUpdatedAt` in `UpdateTagAsync` — so every log field is
whatever the platform hook or a store decorator around it supplies.

#### Scenario: Inserted records carry default timestamps

- **Given** a platform whose `CreateTagInternalAsync` persists the instance exactly as handed to it
- **When** a caller invokes `CreateTagAsync("urgent")`
- **Then** the record carries `TenantGuid = GetCurrentTenantId()` but `CreatedAt` and `UpdatedAt` at
  `default(DateTime)` and `PrevUpdatedAt` at `null` — the base class stamps the tenant and no timestamp

#### Scenario: Update does not advance UpdatedAt

- **Given** a stored tag whose `CreatedAt` / `UpdatedAt` were populated by something outside this layer
- **When** a caller invokes `UpdateTagAsync(tagId, name: "renamed")`
- **Then** the instance handed to `UpdateTagInternalAsync` carries the same `UpdatedAt` and
  `PrevUpdatedAt` it was loaded with, alongside the new `Name`

### Requirement: Scoped DI registration of the tag service

The system SHALL provide `TaggingExtensions.AddTagService<TImpl>()` which registers `TImpl` as the
`ITagService` implementation with **scoped** lifetime via `services.AddScoped<ITagService, TImpl>()` and
returns the same `IServiceCollection` for chaining, constraining `TImpl` to `class, ITagService`, and
SHALL NOT register the `Tag` / `EntityTag` repositories the implementation depends on.

#### Scenario: Registering a platform implementation

- **Given** an `IServiceCollection` and a `SymbioTagService : TagServiceBase`
- **When** `services.AddTagService<SymbioTagService>()` is called
- **Then** resolving `ITagService` from a scope yields a `SymbioTagService`, one instance per scope, and
  the same collection instance is returned for further chaining

#### Scenario: Repositories must be registered separately

- **Given** a service collection where only `AddTagService<SymbioTagService>()` has been called
- **When** `ITagService` is resolved and the implementation's constructor requires repositories for `Tag`
  and `EntityTag`
- **Then** resolution fails with the container's missing-dependency error — the extension registers only
  the service itself

#### Scenario: Repeated registration is not idempotent

- **Given** `services.AddTagService<ImplA>()` followed by `services.AddTagService<ImplB>()`
- **When** the descriptors are inspected
- **Then** two `ITagService` descriptors exist (`AddScoped`, not `TryAddScoped`), and a single-service
  resolution returns `ImplB` — the last registration wins while `IEnumerable<ITagService>` yields both
