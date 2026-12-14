using Birko.Data.Patterns.IndexManagement;

namespace Birko.Data.Tagging;

/// <summary>
/// The unique indexes the tagging invariants rest on (SH-M093 / SH-M094, TASK-166, the user's decision). Tagging has no
/// stores of its own: the consumer that implements <see cref="TagServiceBase"/> creates these on its tag and link
/// tables (Symbio through its declared indexes), so a duplicate is refused by the store instead of only by the service's
/// read-then-write check. The service treats that refusal as the duplicate it is: a concurrent create returns the tag
/// that won, a concurrent attach is already attached, a rename is a <see cref="DuplicateTagNameException"/>.
/// </summary>
public static class TagIndexes
{
    /// <summary>(TenantGuid, Name), unique: one tag per name in a tenant.</summary>
    public const string TagsByName = "UX_Tags_TenantGuid_Name";

    /// <summary>(TenantGuid, EntityType, EntityGuid, TagGuid), unique: one link per entity and tag.</summary>
    public const string EntityTagsByLink = "UX_EntityTags_Link";

    private static IndexDefinition Unique(string name, params string[] fields) =>
        new() { Name = name, Unique = true, Fields = fields.Select(IndexField.Ascending).ToArray() };

    /// <summary>The declared indexes, per stored type.</summary>
    public static IReadOnlyDictionary<Type, IReadOnlyList<IndexDefinition>> Declared { get; } =
        new Dictionary<Type, IReadOnlyList<IndexDefinition>>
        {
            [typeof(Tag)] = new[] { Unique(TagsByName, nameof(Tag.TenantGuid), nameof(Tag.Name)) },
            [typeof(EntityTag)] = new[]
            {
                Unique(EntityTagsByLink, nameof(EntityTag.TenantGuid), nameof(EntityTag.EntityType),
                    nameof(EntityTag.EntityGuid), nameof(EntityTag.TagGuid)),
            },
        };
}
