using System;

namespace Birko.Data.Tenant.Models;

/// <summary>
/// Interface for tenant-aware entities
/// </summary>
/// <remarks>
/// TASK-166 (the user's decision): it lives in Birko.Data.Core, keeping its <c>Birko.Data.Tenant.Models</c> namespace, so a
/// backend-neutral model project (Birko.Data.Tagging) can implement it without depending on Birko.Data.Tenant and the
/// ASP.NET Core middleware that project carries. Every project importing Birko.Data.Tenant already imports Birko.Data.Core.
/// </remarks>
public interface ITenant
{
    /// <summary>
    /// Unique identifier for the tenant
    /// </summary>
    Guid TenantGuid { get; set; }

    /// <summary>
    /// Optional tenant name for display purposes
    /// </summary>
    string? TenantName { get; set; }
}
