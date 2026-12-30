namespace Birko.Data.Tagging;

/// <summary>
/// Base tag service with shared logic. Platform implementations provide the data access.
/// This class is abstract — Symbio provides the concrete implementation via its IRepository.
/// </summary>
public abstract class TagServiceBase : ITagService
{
    // ── Abstract data access (implemented by platform) ───────────────────
    //
    // TENANT-SCOPING CONTRACT: this base class stamps TenantGuid = GetCurrentTenantId() on every
    // insert, and the read/delete hooks below receive NO tenant parameter — so implementations SHOULD
    // still scope every one of them to the ambient tenant, for correctness and for the query plan.
    //
    // SH-H019: the base class NO LONGER DEPENDS ON THEM DOING SO. It used to say exactly that
    // ("the base class has no guard"), and everything followed from that sentence being true: one
    // implementation omitting one filter in one hook exposed cross-tenant reads, cross-tenant writes
    // and a cascade delete, across every implementation of this base. The base now re-checks what the
    // hooks return, on two rules:
    //
    //   * loading a tag BY IDENTITY asserts ownership and THROWS CrossTenantTagAccessException — the
    //     caller named one record, so a wrong answer must not be silently downgraded to "not found",
    //     and Update/Delete must not proceed on it;
    //   * enumerating a COLLECTION filters foreign records out — one leaked row must not blank an
    //     entire list, which is what throwing would do to a tag picker.
    //
    // Defence in depth, not a replacement for the filter: a hook that skips it now fails loudly during
    // development instead of leaking in production.

    protected abstract Task<Tag> CreateTagInternalAsync(Tag tag, CancellationToken ct);
    protected abstract Task<Tag?> GetTagByIdAsync(Guid tagId, CancellationToken ct);
    protected abstract Task<Tag?> FindTagByNameAsync(string name, CancellationToken ct);
    protected abstract Task<IReadOnlyList<Tag>> ListAllTagsAsync(CancellationToken ct);
    protected abstract Task<IReadOnlyList<Tag>> SearchTagsByNameAsync(string query, int limit, CancellationToken ct);
    protected abstract Task UpdateTagInternalAsync(Tag tag, CancellationToken ct);
    protected abstract Task DeleteTagInternalAsync(Tag tag, CancellationToken ct);

    protected abstract Task<IReadOnlyList<EntityTag>> GetEntityTagLinksAsync(string entityType, Guid entityId, CancellationToken ct);
    protected abstract Task CreateEntityTagAsync(EntityTag link, CancellationToken ct);
    protected abstract Task DeleteEntityTagAsync(EntityTag link, CancellationToken ct);
    protected abstract Task DeleteAllEntityTagsForTagAsync(Guid tagId, CancellationToken ct);
    protected abstract Task<IReadOnlyList<EntityTag>> GetEntityTagLinksBatchAsync(string entityType, IReadOnlyList<Guid> entityIds, CancellationToken ct);

    /// <summary>The ambient tenant every write is stamped with and every result is checked against.</summary>
    /// <remarks>
    /// SH-M085 (TASK-166): an implementation MUST throw when there is no tenant in scope, as Symbio's does. Returning
    /// <c>Guid.Empty</c> instead would stamp it as a real tenant, one shared bucket every unscoped request writes into.
    /// </remarks>
    protected abstract Guid GetCurrentTenantId();

    /// <summary>The ambient tenant's name, stamped as <see cref="ITenant.TenantName"/> (TASK-166). Null by default.</summary>
    protected virtual string? GetCurrentTenantName() => null;

    /// <summary>
    /// TASK-186, SH-L090: the time the base stamps on a tag's <c>CreatedAt</c> / <c>UpdatedAt</c>. Tags were persisted with
    /// 0001-01-01 unless the implementation composed a Timestamp decorator (which, if present, still overwrites these).
    /// </summary>
    protected virtual DateTime GetUtcNow() => DateTime.UtcNow;

    // ── Input and hook-result checks (TASK-166) ──────────────────────────

    /// <summary>SH-M089: a blank name is refused, never stored as an unnamed tag. Returns it trimmed.</summary>
    private static string RequireName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A tag name must not be blank.", nameof(name));
        var trimmed = name.Trim();
        if (trimmed.Length > MaxTextLength)
            throw new ArgumentException($"A tag name may have at most {MaxTextLength} characters.", nameof(name));
        return trimmed;
    }

    /// <summary>The length Tag.Name and EntityTag.EntityType declare, so their unique indexes can be built (TASK-166).</summary>
    private const int MaxTextLength = 255;

    /// <summary>SH-M096 (the user's decision, measured: callers pass constants): a blank entity type is refused; a
    /// non-blank one is stored as given, with no trim and no case change.</summary>
    private static string RequireEntityType(string? entityType)
    {
        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("An entity type must not be blank.", nameof(entityType));
        if (entityType.Length > MaxTextLength)
            throw new ArgumentException($"An entity type may have at most {MaxTextLength} characters.", nameof(entityType));
        return entityType;
    }

    /// <summary>SH-M090: create and update store a blank colour or group the same way, as null.</summary>
    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>
    /// SH-M098: a delete hook is handed a record, so a record a read hook returned without its Guid would be deleted by a
    /// null key, matching nothing while the call reports success. Refused here instead.
    /// </summary>
    private static T WithIdentity<T>(T record) where T : Birko.Data.Models.AbstractModel
        => record.Guid is null || record.Guid == Guid.Empty
            ? throw new InvalidOperationException($"A {typeof(T).Name} read back without its Guid cannot be deleted; the read hook must return it.")
            : record;

    // ── Tenant guards (SH-H019) ──────────────────────────────────────────

    /// <summary>
    /// Asserts that a tag loaded by identity belongs to the ambient tenant, and returns it.
    /// </summary>
    /// <remarks>
    /// The single choke point: <see cref="GetTagAsync"/>, <see cref="UpdateTagAsync"/>,
    /// <see cref="DeleteTagAsync"/> and <see cref="GetEntityTagsAsync"/> all reach their target through
    /// here, so one assertion covers the read, the write and the cascade delete for every implementation
    /// of this base at once — without touching any of them.
    /// </remarks>
    /// <summary>"Not found" for a tag id: update and attach report it the same way.</summary>
    private static TagNotFoundException TagNotFound(Guid tagId) => new(tagId);

    private async Task<Tag?> LoadOwnedTagAsync(Guid tagId, CancellationToken ct)
    {
        var tag = await GetTagByIdAsync(tagId, ct);
        if (tag is null) return null;

        var current = GetCurrentTenantId();
        if (tag.TenantGuid != current)
        {
            throw new CrossTenantTagAccessException(tagId, tag.TenantGuid, current);
        }
        return tag;
    }

    /// <summary>
    /// The by-name twin of <see cref="LoadOwnedTagAsync"/>.
    /// </summary>
    /// <remarks>
    /// Guarded for the same reason and not merely filtered: <see cref="CreateTagAsync"/> returns this
    /// lookup's hit *instead of inserting*, so an unscoped hook would hand the caller another tenant's
    /// tag as though they had just created it — and <see cref="AttachTagByNameAsync"/> would then link a
    /// foreign tag to a local entity.
    /// </remarks>
    private async Task<Tag?> FindOwnedTagByNameAsync(string name, CancellationToken ct)
    {
        var tag = await FindTagByNameAsync(name, ct);
        if (tag is null) return null;

        var current = GetCurrentTenantId();
        if (tag.TenantGuid != current)
        {
            throw new CrossTenantTagAccessException(tag.Guid ?? Guid.Empty, tag.TenantGuid, current);
        }
        return tag;
    }

    /// <summary>
    /// Drops records belonging to another tenant from a collection result.
    /// </summary>
    /// <remarks>
    /// <para><b>Guid.Empty is a tenant value, not a wildcard</b> — deliberately, and pinned by a test. A
    /// tag stamped <c>Guid.Empty</c> is visible only while <see cref="GetCurrentTenantId"/> also returns
    /// <c>Guid.Empty</c>. Treating it as "matches everything" is how a wrapper elsewhere in this family
    /// once returned every tenant's rows to an unconfigured scope; the same accident is not repeated here.
    /// </para>
    /// <para>Filtering rather than throwing, unlike the by-identity path: these results are lists, and one
    /// foreign row must not blank a whole tag picker. The trade is that a broken hook is quieter here —
    /// which is why the by-identity paths, where a single wrong answer is the whole answer, throw.</para>
    /// </remarks>
    private IReadOnlyList<T> OwnedOnly<T>(IReadOnlyList<T> records, Func<T, Guid> tenantOf)
    {
        var current = GetCurrentTenantId();
        var owned = records.Where(r => tenantOf(r) == current).ToList();
        return owned.Count == records.Count ? records : owned;
    }

    // ── Tag CRUD ──────────────────────────────────────────────────────────

    /// <remarks>
    /// SH-M087 (TASK-166, the user's decision): creating a name this tenant already has returns that tag, as it was —
    /// an idempotent create. <paramref name="color"/> and <paramref name="group"/> are NOT applied to it; use
    /// <see cref="UpdateTagAsync"/> for that. A concurrent create of the same name, refused by the store's unique
    /// (TenantGuid, Name) index (<see cref="TagIndexes.TagsByName"/>), returns the tag that won.
    /// </remarks>
    public async Task<TagDto> CreateTagAsync(string name, string? color = null, string? group = null, CancellationToken ct = default)
    {
        var trimmed = RequireName(name);
        var existing = await FindOwnedTagByNameAsync(trimmed, ct);
        if (existing is not null) return ToDto(existing);

        var now = GetUtcNow();
        var tag = new Tag
        {
            TenantGuid = GetCurrentTenantId(),
            TenantName = GetCurrentTenantName(),
            CreatedAt = now,
            UpdatedAt = now,
            Name = trimmed,
            Color = NullIfBlank(color),
            TagGroup = NullIfBlank(group),
        };
        try
        {
            var created = await CreateTagInternalAsync(tag, ct);
            return ToDto(created);
        }
        catch (Birko.Data.Exceptions.StoreUniqueViolationException e)
        {
            var winner = await FindOwnedTagByNameAsync(trimmed, ct);
            if (winner is not null) return ToDto(winner);
            // The index refused a name the exact lookup cannot find: a store whose collation ignores case (SQL Server,
            // MySQL by default) already has the name in another case. Whether names differing only in case may coexist is
            // the store's collation's answer; the caller is told which name clashed rather than handed a raw store error.
            throw new DuplicateTagNameException(trimmed, null, e);
        }
    }

    public async Task<TagDto?> GetTagAsync(Guid tagId, CancellationToken ct = default)
    {
        var tag = await LoadOwnedTagAsync(tagId, ct);
        return tag is null ? null : ToDto(tag);
    }

    public async Task<IReadOnlyList<TagDto>> ListTagsAsync(CancellationToken ct = default)
    {
        var tags = OwnedOnly(await ListAllTagsAsync(ct), t => t.TenantGuid);
        return tags.Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<TagDto>> SearchTagsAsync(string query, int limit = 20, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query); // SH-L091
        if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit), limit, "A search returns at least one tag."); // SH-L092
        var tags = OwnedOnly(await SearchTagsByNameAsync(query.Trim(), limit, ct), t => t.TenantGuid);
        return tags.Select(ToDto).ToList();
    }

    public async Task UpdateTagAsync(Guid tagId, string? name = null, string? color = null, string? group = null, CancellationToken ct = default)
    {
        var tag = await LoadOwnedTagAsync(tagId, ct) ?? throw TagNotFound(tagId);

        var renamed = false;
        if (name is not null)
        {
            // SH-M089: a blank name is refused. SH-M088 (the user's decision): a name another tag of this tenant has is
            // refused, because the name is the de-duplication key create and attach-by-name resolve by.
            var trimmed = RequireName(name);
            if (!string.Equals(trimmed, tag.Name, StringComparison.Ordinal))
            {
                var other = await FindOwnedTagByNameAsync(trimmed, ct);
                if (other is not null && other.Guid != tag.Guid) throw new DuplicateTagNameException(trimmed, other.Guid);
                renamed = true;
            }
            tag.Name = trimmed;
        }
        if (color is not null) tag.Color = NullIfBlank(color);
        if (group is not null) tag.TagGroup = NullIfBlank(group);
        tag.PrevUpdatedAt = tag.UpdatedAt; // SH-L090: the tag was just read from the store, so this is the stored time
        tag.UpdatedAt = GetUtcNow();

        try
        {
            await UpdateTagInternalAsync(tag, ct);
        }
        catch (Birko.Data.Exceptions.StoreUniqueViolationException e) when (renamed)
        {
            // A rename racing another tag to the same name, refused by the (TenantGuid, Name) index. Only a rename: an
            // update that did not change the name rethrows the store's refusal unchanged.
            throw new DuplicateTagNameException(tag.Name, null, e);
        }
    }

    public async Task DeleteTagAsync(Guid tagId, CancellationToken ct = default)
    {
        // The guard runs BEFORE either delete, so a foreign tag never reaches the cascade.
        var tag = await LoadOwnedTagAsync(tagId, ct);
        if (tag is null) return;

        // Links first, then the tag (SH-M091 refuted at TASK-166's review). If the tag delete then fails, the tag is still
        // there and a retry completes the delete; the links it lost belonged to a tag being deleted. The other order left
        // links to a missing tag that a retry could never reach, because the retry finds no tag and returns.
        var owned = WithIdentity(tag); // SH-M098: refused before ANY delete, so a Guid-less read cannot strip the links first
        await DeleteAllEntityTagsForTagAsync(tagId, ct);
        await DeleteTagInternalAsync(owned, ct);
    }

    // ── Entity tagging ───────────────────────────────────────────────────

    public async Task<IReadOnlyList<TagDto>> GetEntityTagsAsync(string entityType, Guid entityId, CancellationToken ct = default)
    {
        RequireEntityType(entityType);
        var links = OwnedOnly(await GetEntityTagLinksAsync(entityType, entityId, ct), l => l.TenantGuid);
        var tags = new List<TagDto>();
        // SH-L094: one lookup per distinct tag, as the batch read does; duplicate links used to repeat the query and the tag.
        foreach (var tagId in links.Select(l => l.TagGuid).Distinct())
        {
            // By-identity, so it throws: a link that survived the tenant filter yet points at another
            // tenant's tag is corrupt data, not a row to skip quietly.
            var tag = await LoadOwnedTagAsync(tagId, ct);
            if (tag is not null) tags.Add(ToDto(tag));
        }
        return tags;
    }

    /// <remarks>
    /// TASK-147 (the user's decision): the tag is loaded and must be this tenant's — another tenant's tag throws
    /// <see cref="CrossTenantTagAccessException"/> as the read paths do, and a tag that does not exist throws — so a
    /// bad link is refused here instead of being stored and poisoning every later read of the entity's tags.
    /// One extra lookup per call.
    /// </remarks>
    public async Task AttachTagAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default)
    {
        RequireEntityType(entityType);
        _ = await LoadOwnedTagAsync(tagId, ct) ?? throw TagNotFound(tagId);
        await AttachOwnedTagAsync(entityType, entityId, tagId, ct);
    }

    /// <summary>Links a tag already proven to be this tenant's (no second lookup).</summary>
    private async Task AttachOwnedTagAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct)
    {
        var links = OwnedOnly(await GetEntityTagLinksAsync(entityType, entityId, ct), l => l.TenantGuid);
        if (links.Any(l => l.TagGuid == tagId)) return; // already attached

        await CreateLinkAsync(entityType, entityId, tagId, ct);
    }

    /// <summary>
    /// SH-M093 (TASK-166): writes one link. The read-then-write above lets two concurrent attaches both pass; the store's
    /// unique link index (<see cref="TagIndexes.EntityTagsByLink"/>) refuses the second, which is an attach that already
    /// happened — but only when the link is there on a read back; any other unique refusal is rethrown.
    /// </summary>
    /// <remarks>Inside a transaction that a refused insert aborts (PostgreSQL), the read back and every later statement
    /// fail; a hook run inside a consumer's unit of work should expect that.</remarks>
    private async Task CreateLinkAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct)
    {
        try
        {
            await CreateEntityTagAsync(new EntityTag
            {
                TenantGuid = GetCurrentTenantId(),
                TenantName = GetCurrentTenantName(),
                TagGuid = tagId,
                EntityGuid = entityId,
                EntityType = entityType,
            }, ct);
        }
        catch (Birko.Data.Exceptions.StoreUniqueViolationException)
        {
            var links = OwnedOnly(await GetEntityTagLinksAsync(entityType, entityId, ct), l => l.TenantGuid);
            if (!links.Any(l => l.TagGuid == tagId)) throw;
            // attached concurrently
        }
    }

    public async Task DetachTagAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default)
    {
        RequireEntityType(entityType);
        var links = OwnedOnly(await GetEntityTagLinksAsync(entityType, entityId, ct), l => l.TenantGuid);
        // SH-M092: every link to the tag, so a duplicate left by a race before the unique index cannot keep it attached.
        foreach (var link in links.Where(l => l.TagGuid == tagId).ToList())
            await DeleteEntityTagAsync(WithIdentity(link), ct);
    }

    public async Task SetEntityTagsAsync(string entityType, Guid entityId, IReadOnlyList<Guid> tagIds, CancellationToken ct = default)
    {
        RequireEntityType(entityType);
        var links = OwnedOnly(await GetEntityTagLinksAsync(entityType, entityId, ct), l => l.TenantGuid);
        ArgumentNullException.ThrowIfNull(tagIds); // SH-L091
        var currentTagIds = links.Select(l => l.TagGuid).ToHashSet();
        var desiredTagIds = tagIds.ToHashSet();
        var toAdd = desiredTagIds.Where(id => !currentTagIds.Contains(id)).ToList();

        // TASK-147: every tag to add must be this tenant's and exist, checked BEFORE anything changes, so a refused
        // call leaves the entity's tags as they were. One listing of the tenant's tags per call however many tags are
        // added: CR-M172 removed a per-tag query from this loop and validation must not bring one back. An id the
        // listing lacks is looked up alone, only to tell "another tenant's" from "does not exist" for the error.
        if (toAdd.Count > 0)
        {
            var owned = OwnedOnly(await ListAllTagsAsync(ct), t => t.TenantGuid)
                .Where(t => t.Guid.HasValue).Select(t => t.Guid!.Value).ToHashSet();
            foreach (var tagId in toAdd.Where(id => !owned.Contains(id)))
            {
                _ = await LoadOwnedTagAsync(tagId, ct) ?? throw TagNotFound(tagId);
            }
        }

        // SH-M097 (TASK-166): add the missing links FIRST, then remove the extra ones. Removing first, a failure (or the
        // token firing) part-way left the entity with neither the old set nor the new; this order leaves at worst both.
        // CR-M172: create the link directly rather than routing through AttachTagAsync — the
        // `!currentTagIds.Contains(id)` filter already proves the link is absent, so AttachTagAsync's own
        // GetEntityTagLinksAsync re-query is redundant I/O (one extra link query per added tag, i.e. N+1).
        foreach (var tagId in toAdd)
            await CreateLinkAsync(entityType, entityId, tagId, ct);

        foreach (var link in links.Where(l => !desiredTagIds.Contains(l.TagGuid)).ToList())
            await DeleteEntityTagAsync(WithIdentity(link), ct);
    }

    public async Task<TagDto> AttachTagByNameAsync(string entityType, Guid entityId, string tagName, string? color = null, CancellationToken ct = default)
    {
        RequireEntityType(entityType);
        var tag = await FindOwnedTagByNameAsync(RequireName(tagName), ct);
        if (tag is null)
        {
            // Deliberately routes through CreateTagAsync, which re-runs FindTagByNameAsync before
            // inserting. The repeated lookup narrows the TOCTOU window: if a concurrent request
            // created the same tag between our miss above and this call, CreateTagAsync returns the
            // existing tag instead of inserting a duplicate, and its unique-name index catch covers the
            // remaining window (TASK-166). Don't "optimize" this to CreateTagInternalAsync.
            var dto = await CreateTagAsync(tagName, color, ct: ct);
            await AttachOwnedTagAsync(entityType, entityId, dto.Guid, ct);
            return dto;
        }

        // Found through the owned by-name lookup, or just created for this tenant: no second lookup (TASK-147).
        await AttachOwnedTagAsync(entityType, entityId, IdOf(tag), ct);
        return ToDto(tag);
    }

    // ── Batch loading ────────────────────────────────────────────────────

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<TagDto>>> GetEntityTagsBatchAsync(
        string entityType, IReadOnlyList<Guid> entityIds, CancellationToken ct = default)
    {
        RequireEntityType(entityType);
        ArgumentNullException.ThrowIfNull(entityIds); // SH-L091
        if (entityIds.Count == 0)
            return new Dictionary<Guid, IReadOnlyList<TagDto>>();

        // SH-M095 (TASK-166): only links of the asked entity type and the asked entities. A hook that over-fetched
        // (an EntityType-only query, an ignored id list) used to add keys for entities the caller never named.
        var requested = entityIds.ToHashSet();
        var links = OwnedOnly(await GetEntityTagLinksBatchAsync(entityType, entityIds, ct), l => l.TenantGuid)
            .Where(l => l.EntityType == entityType && requested.Contains(l.EntityGuid))
            .ToList();

        // Collect unique tag IDs and load all at once
        var tagIds = links.Select(l => l.TagGuid).Distinct().ToList();
        var tagMap = new Dictionary<Guid, Tag>();
        foreach (var tagId in tagIds)
        {
            // By-identity, so guarded and throwing — same rule as the single-entity GetEntityTagsAsync.
            // The ids come from links already filtered to this tenant, so a foreign tag here means the
            // link table and the tag table disagree about ownership; that is corruption worth surfacing,
            // not a row to drop from a batch and leave the caller none the wiser.
            var tag = await LoadOwnedTagAsync(tagId, ct);
            if (tag is not null) tagMap[tagId] = tag;
        }

        // Group by entity
        var result = new Dictionary<Guid, IReadOnlyList<TagDto>>();
        var grouped = links.GroupBy(l => l.EntityGuid);
        foreach (var group in grouped)
        {
            result[group.Key] = group
                .Where(l => tagMap.ContainsKey(l.TagGuid))
                .Select(l => ToDto(tagMap[l.TagGuid]))
                .ToList();
        }

        // Fill in empty lists for entities with no tags
        foreach (var id in entityIds)
        {
            if (!result.ContainsKey(id))
                result[id] = [];
        }

        return result;
    }

    // ── Mapping ──────────────────────────────────────────────────────────

    private static TagDto ToDto(Tag t) => new(IdOf(t), t.Name, t.Color, t.TagGroup);

    /// <summary>
    /// SH-L088: a tag's id, refused by name when a hook returned the tag without one. It was <c>Guid!.Value</c>, which threw
    /// "Nullable object must have a value" with no hint that the create or read hook was at fault.
    /// </summary>
    private static Guid IdOf(Tag t)
        => t.Guid is Guid id && id != Guid.Empty
            ? id
            : throw new InvalidOperationException($"The tag '{t.Name}' came back from a hook without its Guid; CreateTagInternalAsync and the read hooks must return it.");
}
