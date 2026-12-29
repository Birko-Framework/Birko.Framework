using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.CQRS;
using Birko.CQRS.EventSourcing;
using Birko.CQRS.Extensions;
using Birko.Data.EventSourcing.Events;
using Birko.Data.EventSourcing.Models;
using Birko.Data.EventSourcing.Stores;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Birko.CQRS.EventSourcing.Tests;

/// <summary>
/// TASK-1087 (FEATURE-025 D8, D9): commands sent through the mediator with the step registered write events named after
/// the command, carrying only the properties marked for recording; without the step nothing changes. Real mediator, real
/// wrapper, real event store.
/// </summary>
public class Task1087CommandCauseTests
{
    public class Account : AbstractModel, IEventSourced
    {
        public string? Name { get; set; }
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    public sealed class RenameAccount : ICommand
    {
        [RecordInCause] public Guid AccountId { get; init; }
        [RecordInCause] public string NewName { get; init; } = "";
        [RecordInCause] public decimal Fee { get; init; }
        public string Password { get; init; } = ""; // not marked: never recorded
    }

    public sealed class CountAccounts : IQuery<int> { }

    public sealed class Handlers : ICommandHandler<RenameAccount>, IQueryHandler<CountAccounts, int>
    {
        private readonly AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Account>, Account> _store;
        public Handlers(AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Account>, Account> store) => _store = store;

        public async Task<Unit> HandleAsync(RenameAccount request, CancellationToken cancellationToken = default)
        {
            var account = (await _store.ReadAsync(request.AccountId, cancellationToken))!;
            account.Name = request.NewName;
            await _store.UpdateAsync(account, null, cancellationToken);
            return Unit.Value;
        }

        public Task<int> HandleAsync(CountAccounts request, CancellationToken cancellationToken = default)
        {
            EventCauseScope.Current.Should().BeNull("a query runs outside any cause: it writes nothing");
            return Task.FromResult(1);
        }
    }

    private static (IMediator Mediator, AsyncStoreEventStore Events, Account Account) Setup(bool withStep)
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var store = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Account>, Account>(new AsyncInMemoryStore<Account>(), events);
        var account = new Account { Guid = Guid.NewGuid(), Name = "old" };
        store.CreateAsync(account).GetAwaiter().GetResult();

        var services = new ServiceCollection().AddCqrs();
        services.AddSingleton(store);
        services.AddCommandHandler<RenameAccount, Handlers>();
        services.AddQueryHandler<CountAccounts, int, Handlers>();
        if (withStep) services.AddCommandCauses();
        return (services.BuildServiceProvider().GetRequiredService<IMediator>(), events, account);
    }

    [Fact]
    public async Task A_command_writes_events_named_after_it_with_only_its_marked_properties()
    {
        var (mediator, events, account) = Setup(withStep: true);
        await mediator.SendAsync(new RenameAccount { AccountId = account.Guid!.Value, NewName = "new", Fee = 1.5m, Password = "S3CRET" });

        var updated = (await events.ReadAsync(account.Guid.Value)).Last();
        updated.EventType.Should().Be(nameof(RenameAccount));
        var cause = EventMetadata.Read(updated).Cause!;
        cause.Parameters.Should().Equal(new Dictionary<string, string?>
        {
            ["AccountId"] = account.Guid.Value.ToString(),
            ["NewName"] = "new",
            ["Fee"] = "1.5",
        }, "only the marked properties, as invariant text");
        cause.Context["command"].Should().Be(typeof(RenameAccount).FullName);
        updated.Metadata.Should().NotContain("S3CRET", "an unmarked property never reaches the history");
        EventMetadata.Read(updated).Operation.Should().Be(EventOperation.Updated);
    }

    /// <summary>TASK-1164: each command is its own run of the cause, with an id, so its events can be read back alone.</summary>
    [Fact]
    public async Task Each_command_is_a_cause_run_of_its_own_that_can_be_read_back()
    {
        var (mediator, events, account) = Setup(withStep: true);
        await mediator.SendAsync(new RenameAccount { AccountId = account.Guid!.Value, NewName = "first" });
        await mediator.SendAsync(new RenameAccount { AccountId = account.Guid.Value, NewName = "second" });

        var history = (await events.ReadAsync(account.Guid.Value)).ToList();
        var (first, second) = (EventMetadata.Read(history[1]).Cause!, EventMetadata.Read(history[2]).Cause!);
        first.Id.Should().NotBeNull();
        first.Id.Should().NotBe(second.Id!.Value, "two runs of one command are two causes");
        (await events.ReadCauseAsync(first)).Select(e => e.Version).Should().Equal(2);
    }

    [Fact]
    public async Task Without_the_step_nothing_changes_and_queries_pass_through()
    {
        var (mediator, events, account) = Setup(withStep: false);
        await mediator.SendAsync(new RenameAccount { AccountId = account.Guid!.Value, NewName = "new" });
        var updated = (await events.ReadAsync(account.Guid.Value)).Last();
        (updated.EventType, updated.Metadata).Should().Be(("Updated", (string?)null));

        var (withStep, _, _) = Setup(withStep: true);
        (await withStep.SendAsync(new CountAccounts())).Should().Be(1);
    }
}
