using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Birko.Data.Models;

namespace Birko.Data.Sync.Models;

/// <summary>
/// The stored sync knowledge record, the same on every backend (TASK-1041): one row per synced entity and scope.
/// </summary>
/// <remarks>
/// The table and column names are those of the deleted <c>Birko.Data.Sync.Sql</c> model (<c>SyncKnowledge</c>), so a table it
/// wrote is read as is; that model's auto-increment <c>Id</c> column is not mapped, and an existing table fills it itself.
/// The attributes are <c>System.ComponentModel.DataAnnotations</c> ones, which the SQL mapper reads and the document stores
/// name their collection by (TASK-1024), so Birko.Data.Sync depends on no backend. <see cref="LastSyncedAt"/> stays a wall
/// clock, as it always was on every backend.
/// </remarks>
[Table("SyncKnowledge")]
public class SyncKnowledgeItem : AbstractModel, ISyncKnowledgeItem
{
    [Key]
    public override Guid? Guid { get; set; }

    [Required]
    public Guid EntityGuid { get; set; }

    [Required]
    [MaxLength(100)]
    public string Scope { get; set; } = string.Empty;

    [Required]
    public DateTime LastSyncedAt { get; set; }

    [MaxLength(100)]
    public string? LocalVersion { get; set; }

    [MaxLength(100)]
    public string? RemoteVersion { get; set; }

    [Required]
    public bool IsLocalDeleted { get; set; }

    [Required]
    public bool IsRemoteDeleted { get; set; }

    public string? Metadata { get; set; }
}
