using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Birko.Data.Models;

namespace Birko.Security.Grants.Models;

/// <summary>
/// An offer of a role on a resource to someone identified only by email, redeemed when they first sign in with that
/// email verified. Only <see cref="TokenHash"/> is stored; the token itself is returned once, at creation.
/// </summary>
/// <remarks>
/// TASK-1042: the storage shape is declared with <c>System.ComponentModel.DataAnnotations</c>, as on
/// <see cref="ResourceGrant"/>: the deleted SQL mapping's table, key and required columns, and the indexed strings bounded
/// to 255. <see cref="TokenHash"/>'s uniqueness is an index the factory stores ensure (<c>GrantStoreIndexes</c>).
/// </remarks>
[Table("BirkoInvitations")]
public class Invitation : AbstractModel
{
    [Key]
    public override Guid? Guid { get; set; }

    /// <summary>Trimmed and lower-cased (invariant) at creation; compared the same way at sign-in.</summary>
    [Required]
    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;

    /// <summary>Bounded to 255 since TASK-1046 indexes it (with <see cref="ResourceId"/>): SQL Server and MySQL cannot index an unbounded string.</summary>
    [Required]
    [MaxLength(255)]
    public string ResourceType { get; set; } = string.Empty;

    /// <summary>The resource, or <c>null</c> for a type-wide grant.</summary>
    public Guid? ResourceId { get; set; }

    [Required]
    public string Role { get; set; } = string.Empty;

    public Guid? TenantGuid { get; set; }

    /// <summary>SHA-256 of the invitation token, upper-case hex.</summary>
    [Required]
    [MaxLength(255)]
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>Who invited; the grant is written as granted by them, and only while they may still grant it.</summary>
    public Guid InvitedBy { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RedeemedAt { get; set; }
    public Guid? RedeemedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
}
