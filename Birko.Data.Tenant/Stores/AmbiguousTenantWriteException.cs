using System;

namespace Birko.Data.Tenant.Stores;

/// <summary>
/// Thrown by the tenant bulk store wrappers when a FILTERED write (<c>Update(filter, …)</c>, <c>Delete(filter)</c>) runs
/// inside <c>WithAllTenants</c> while a tenant is also in scope (TASK-127, the user's decision 2026-12-01).
/// </summary>
/// <remarks>
/// <para>
/// <b>Why it refuses rather than picking a tenant.</b> In that scope a read or count spans every tenant, while a write
/// must not (a tenant taken from a request plus an admin scope must not add up to a cross-tenant write). Narrowing the
/// write to the ambient tenant silently would make one block give two answers: <c>Count(expired)</c> sees every
/// tenant's rows, <c>Delete(expired)</c> removes one tenant's and reports success. So the write is refused, naming the
/// way to say which tenant is meant: nest <c>WithTenant(target, …)</c> inside the scope, or leave the scope.
/// </para>
/// <para>
/// Distinct from <see cref="TenantScopeRequiredException"/> (no tenant in scope, a request-shaped 400) and
/// <see cref="TenantMismatchException"/> (a row of another tenant, a 403): here the scope itself is contradictory, which
/// is a defect in the calling code. It derives from <see cref="InvalidOperationException"/> so an existing catch keeps
/// working.
/// </para>
/// </remarks>
public class AmbiguousTenantWriteException : InvalidOperationException
{
    /// <summary>The refused operation: <c>update</c> or <c>delete</c>.</summary>
    public string Operation { get; }

    /// <summary>Name of the entity type the write targeted.</summary>
    public string? EntityType { get; }

    /// <summary>The tenant in scope when the write was refused.</summary>
    public Guid? AmbientTenantGuid { get; }

    public AmbiguousTenantWriteException(string operation, string? entityType, Guid? ambientTenantGuid)
        // No tenant id in the message: like TenantMismatchException, the detail travels in properties, so a host that
        // surfaces the message does not leak a tenant id.
        : base($"A filtered {operation} on {entityType} inside WithAllTenants with a tenant also in scope is ambiguous: "
             + "reads there span every tenant, writes must not. Nest WithTenant(target, ...) to write into one tenant, "
             + "or run the write outside WithAllTenants. (TASK-127)")
    {
        Operation = operation;
        EntityType = entityType;
        AmbientTenantGuid = ambientTenantGuid;
    }
}
