using System;
using Birko.EventBus;
using Birko.EventBus.Outbox;
using Birko.EventBus.Outbox.Extensions;
using Birko.EventBus.Outbox.Publishing;
using Birko.EventBus.Outbox.Stores;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Birko.EventBus.Outbox.Tests;

/// <summary>
/// The <c>AddOutbox(Func&lt;IServiceProvider, IOutboxStore&gt;, …)</c> overload, for a store the container cannot activate
/// (TASK-231). These tests lived in the removed <c>Birko.EventBus.Outbox.SQL.Tests</c> and moved here with TASK-1043; the
/// overload is core, so they run over the in-memory store.
/// </summary>
public sealed class AddOutboxStoreFactoryTests
{
    private static IOutboxStore Build(IServiceProvider _) => new InMemoryOutboxStore();

    /// <summary>The outbox registration does not choose a transport, so a test that constructs the processor supplies one.</summary>
    private sealed class NoOpEventBus : IEventBus
    {
        public System.Threading.Tasks.Task PublishAsync<TEvent>(TEvent @event, System.Threading.CancellationToken cancellationToken = default)
            where TEvent : IEvent
            => System.Threading.Tasks.Task.CompletedTask;

        public IEventSubscription Subscribe<TEvent>(IEventHandler<TEvent> handler) where TEvent : IEvent
            => throw new NotSupportedException("the outbox processor only publishes");

        public void Dispose() { }
    }

    [Fact]
    public void The_factory_overload_resolves_the_built_store()
    {
        using var sp = new ServiceCollection().AddOutbox(Build).BuildServiceProvider();

        sp.GetRequiredService<IOutboxStore>().Should().BeOfType<InMemoryOutboxStore>();
    }

    [Fact]
    public void The_factory_overload_registers_the_processor_and_its_hosted_service()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventBus, NoOpEventBus>();
        services.AddOutbox(Build);

        using var sp = services.BuildServiceProvider();

        sp.GetRequiredService<OutboxProcessor>().Should().NotBeNull();
        sp.GetServices<IHostedService>().Should().NotBeEmpty();
    }

    [Fact]
    public void The_processor_is_registered_but_needs_the_host_to_supply_an_event_bus()
    {
        using var sp = new ServiceCollection().AddOutbox(Build).BuildServiceProvider();

        FluentActions.Invoking(() => sp.GetRequiredService<OutboxProcessor>())
            .Should().Throw<InvalidOperationException>().WithMessage("*IEventBus*",
                "pinned so a future change that silently registers a default bus is noticed");
    }

    [Fact]
    public void The_factory_overload_honours_the_options_callback_and_defaults_without_one()
    {
        using (var sp = new ServiceCollection().AddOutbox(Build, o => o.BatchSize = 7).BuildServiceProvider())
            sp.GetRequiredService<OutboxOptions>().BatchSize.Should().Be(7);

        using (var sp = new ServiceCollection().AddOutbox(Build).BuildServiceProvider())
            sp.GetRequiredService<OutboxOptions>().Should().NotBeNull();
    }

    [Fact]
    public void A_null_factory_is_rejected_at_registration_rather_than_at_resolution()
    {
        FluentActions.Invoking(() => new ServiceCollection().AddOutbox((Func<IServiceProvider, IOutboxStore>)null!))
            .Should().Throw<ArgumentNullException>().WithParameterName("storeFactory");
    }
}
