using System;
using System.Threading.Tasks;
using Birko.Data.Tenant.Models;
using Birko.EventBus;
using Birko.EventBus.Tenant;
using FluentAssertions;
using Xunit;

namespace Birko.EventBus.Tenant.Tests;

/// <summary>
/// TASK-185 / SH-L324: EnrichAsync and RunWithScopeAsync accepted a null EventContext at runtime but declared it
/// non-nullable, so a caller holding an <c>EventContext?</c> needed a suppression. They now declare <c>EventContext?</c>.
/// These calls pass a plain null with no <c>!</c>: on the old signatures they compile only with a CS8625 warning, which
/// the project forbids; at runtime they behaved the same before and after (contract pins, not evidence of a fix).
/// </summary>
public class Task185NullableContextTests
{
    private sealed record Thing : EventBase
    {
        public override string Source => "test";
    }

    [Fact]
    public async Task EnrichAsync_accepts_a_null_context()
    {
        var context = new TenantContext();
        context.SetTenant(Guid.NewGuid());
        EventContext? none = null;

        var act = () => new TenantEventEnricher(context).EnrichAsync(new Thing(), none);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task RunWithScopeAsync_runs_the_body_with_a_null_context()
    {
        var ran = false;
        EventContext? none = null;

        await new TenantEventScopeAccessor(new TenantContext()).RunWithScopeAsync(none, () => { ran = true; return Task.CompletedTask; });

        ran.Should().BeTrue();
    }
}
