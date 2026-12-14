using System;
using FluentAssertions;
using Birko.Security.AspNetCore;
using Xunit;

namespace Birko.Security.AspNetCore.Tests.Tenant;

/// <summary>
/// TASK-185 / SH-L325: TenantContextAdapter and SubdomainTenantResolver stored a null dependency, so the failure came as
/// an NRE on the first tenant read or the first subdomain request rather than at construction, unlike every other type
/// in the tenant area.
/// </summary>
public class Task185ConstructorGuardTests
{
    [Fact]
    public void TenantContextAdapter_refuses_a_null_context()
    {
        var act = () => new TenantContextAdapter(null!);
        act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("birkoContext");
    }

    [Fact]
    public void SubdomainTenantResolver_refuses_a_null_lookup()
    {
        var act = () => new SubdomainTenantResolver(null!);
        act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("lookupAsync");
    }
}
