namespace Birko.Data.Tagging;

/// <summary>
/// Tag DTO returned by the tag service.
/// </summary>
public sealed record TagDto(Guid Guid, string Name, string? Color, string? TagGroup);

/// <summary>
/// Service for managing tags and attaching/detaching them to/from entities, within the current tenant.
/// <see cref="TagServiceBase"/> stamps <c>TenantGuid</c> on every insert and re-checks what its read hooks return: a tag
/// loaded by id that belongs to another tenant throws <see cref="CrossTenantTagAccessException"/>, and another tenant's rows
/// are dropped from a list (SH-H019). Implementations should still filter every read hook to the ambient tenant, for the
/// query plan; the base no longer depends on it (TASK-186, SH-L097 corrected this summary, which said reads were unguarded).
/// </summary>
public interface ITagService
{
    // ── Tag CRUD ──────────────────────────────────────────────────────────

    /// <summary>
    /// Gets or creates the tenant's tag with this name (trimmed). When a tag of that name exists, it is returned as it is:
    /// <paramref name="color"/> and <paramref name="group"/> are ignored, and the returned id is the existing tag's
    /// (TASK-186, SH-L098). Use <see cref="UpdateTagAsync"/> to change an existing tag.
    /// </summary>
    Task<TagDto> CreateTagAsync(string name, string? color = null, string? group = null, CancellationToken ct = default);
    Task<TagDto?> GetTagAsync(Guid tagId, CancellationToken ct = default);
    Task<IReadOnlyList<TagDto>> ListTagsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<TagDto>> SearchTagsAsync(string query, int limit = 20, CancellationToken ct = default);
    Task UpdateTagAsync(Guid tagId, string? name = null, string? color = null, string? group = null, CancellationToken ct = default);
    Task DeleteTagAsync(Guid tagId, CancellationToken ct = default);

    // ── Entity tagging ───────────────────────────────────────────────────

    Task<IReadOnlyList<TagDto>> GetEntityTagsAsync(string entityType, Guid entityId, CancellationToken ct = default);
    Task AttachTagAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default);
    Task DetachTagAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default);

    /// <summary>
    /// Sync entity tags — sets the entity's tags to exactly the given set.
    /// Adds missing, removes extra.
    /// </summary>
    Task SetEntityTagsAsync(string entityType, Guid entityId, IReadOnlyList<Guid> tagIds, CancellationToken ct = default);

    /// <summary>
    /// Attach tag by name — creates the tag if it doesn't exist yet (for quick-tag UX). An existing tag is attached as it is,
    /// keeping its own colour (<paramref name="color"/> applies only to a tag this call creates), and a created tag has no
    /// group (TASK-186, SH-L099).
    /// </summary>
    Task<TagDto> AttachTagByNameAsync(string entityType, Guid entityId, string tagName, string? color = null, CancellationToken ct = default);

    /// <summary>
    /// Bulk-load tags for multiple entities of the same type in one call.
    /// Returns a dictionary keyed by entityId.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<TagDto>>> GetEntityTagsBatchAsync(
        string entityType, IReadOnlyList<Guid> entityIds, CancellationToken ct = default);
}
