using Birko.Data.Models;

namespace Birko.Data.Tagging;

/// <summary>
/// A reusable tag that can be attached to any ITaggable entity.
/// Tags are tenant-scoped — each tenant has its own tag namespace.
/// </summary>
[Birko.Data.Models.UtcTimestamps]
public class Tag : AbstractLogModel, Birko.Data.Tenant.Models.ITenant
{
    /// <summary>The owning tenant.</summary>
    public Guid TenantGuid { get; set; }

    /// <summary>
    /// SH-M084 (TASK-166, the user's decision): the tenant's name, so the model is an <c>ITenant</c> and the framework's
    /// tenant store wrapper can scope it. A new column: an existing table needs it added before this ships.
    /// </summary>
    public string? TenantName { get; set; }
    /// <remarks>A length, so the unique (TenantGuid, Name) index can be built on SQL Server and MySQL, which cannot index an
    /// unbounded string (TASK-166, as TASK-1046 did for <c>Invitation.ResourceType</c>).</remarks>
    [System.ComponentModel.DataAnnotations.MaxLength(255)]
    public string Name { get; set; } = string.Empty;
    public string? Color { get; set; }
    public string? TagGroup { get; set; }
}
