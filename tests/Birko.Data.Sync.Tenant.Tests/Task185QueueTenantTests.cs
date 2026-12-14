using System;
using Birko.Data.Sync.Tenant;
using Birko.Data.Tenant.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Sync.Tenant.Tests;

/// <summary>
/// TASK-185 / SH-L323: TenantSyncQueue's context was declared nullable though it is never null, and CurrentTenantGuid
/// collapsed "no tenant" into Guid.Empty, a key any caller reading it without HasTenantContext would have queued under.
/// It is now null when there is no tenant.
/// </summary>
public class Task185QueueTenantTests
{
    private sealed class Probe : TenantSyncQueue
    {
        public Probe(ITenantContext context) : base(context) { }
        public object? Current => CurrentTenantGuid;
        public bool Has => HasTenantContext;
    }

    [Fact]
    public void With_no_tenant_the_current_tenant_is_null_not_Guid_Empty()
    {
        var probe = new Probe(new TenantContext());
        probe.Has.Should().BeFalse();
        probe.Current.Should().BeNull();
    }

    [Fact]
    public void With_a_tenant_it_is_that_tenant()
    {
        var tenant = Guid.NewGuid();
        var context = new TenantContext();
        context.SetTenant(tenant);
        var probe = new Probe(context);
        probe.Has.Should().BeTrue();
        probe.Current.Should().Be(tenant);
    }
}
