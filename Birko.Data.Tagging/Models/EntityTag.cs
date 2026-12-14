using Birko.Data.Models;

namespace Birko.Data.Tagging;

/// <summary>
/// Junction record linking a Tag to an entity.
/// Uses EntityType as a string discriminator so one table serves all entity types.
/// </summary>
[Birko.Data.Models.UtcTimestamps]
public class EntityTag : AbstractLogModel, Birko.Data.Tenant.Models.ITenant
{
    /// <summary>The owning tenant.</summary>
    public Guid TenantGuid { get; set; }

    /// <summary>
    /// SH-M084 (TASK-166, the user's decision): the tenant's name, so the model is an <c>ITenant</c> and the framework's
    /// tenant store wrapper can scope it. A new column: an existing table needs it added before this ships.
    /// </summary>
    public string? TenantName { get; set; }
    public Guid TagGuid { get; set; }
    public Guid EntityGuid { get; set; }
    /// <remarks>A length, so the unique link index can be built on SQL Server and MySQL (TASK-166).</remarks>
    [System.ComponentModel.DataAnnotations.MaxLength(255)]
    public string EntityType { get; set; } = string.Empty;
}
