using System;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.RavenDB.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Raven.Client.Documents;
using Raven.Client.Documents.Operations.Indexes;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Tests.Stores;

/// <summary>
/// TASK-1167: a filtered write on RavenDB found its targets with an ordinary query, which RavenDB answers from an index that
/// may not have caught up. A document the index had not indexed yet was not found, so the write changed nothing and returned
/// as if it had succeeded (rule 22). CI lost 1 of 80 increments twice and 20 of 80 once.
/// The race is made deterministic here: the auto index exists, indexing is paused, the document is written behind the
/// store's back, the filtered write starts, and indexing resumes a second later. The write must wait for the index and
/// reach the document.
/// </summary>
public sealed class Task1167StaleIndexWriteTests : IDisposable
{
    public class Counter : AbstractModel
    {
        public string? Name { get; set; }
        public int Hits { get; set; }
    }

    private readonly RavenLive _live;
    public Task1167StaleIndexWriteTests(ITestOutputHelper output) => _live = new RavenLive(output);
    public void Dispose() => _live.Dispose();

    public enum Write { PropertyUpdate, Action, Delete }

    /// <summary>Warms the auto index on Name, pauses indexing, and writes the target document with the index behind it.</summary>
    private static async Task<(IDocumentStore Admin, string Id)> BehindTheIndex(RavenLive live, Func<Task> warm)
    {
        await warm();
        var admin = live.Admin();
        await admin.Maintenance.SendAsync(new StopIndexingOperation());
        var target = new Counter { Guid = Guid.NewGuid(), Name = "c" };
        var id = RavenDocumentId.For(admin, typeof(Counter), target.Guid!.Value);
        using (var session = admin.OpenAsyncSession())
        {
            await session.StoreAsync(target, id);
            await session.SaveChangesAsync();
        }
        return (admin, id);
    }

    private static async Task ResumeIndexingSoon(IDocumentStore admin)
    {
        await Task.Delay(TimeSpan.FromSeconds(1));
        await admin.Maintenance.SendAsync(new StartIndexingOperation());
    }

    private static async Task<Counter?> Load(IDocumentStore admin, string id)
    {
        using var session = admin.OpenAsyncSession();
        return await session.LoadAsync<Counter>(id);
    }

    [Theory]
    [InlineData(Write.PropertyUpdate)]
    [InlineData(Write.Action)]
    [InlineData(Write.Delete)]
    public async Task A_sync_filtered_write_reaches_a_document_the_index_has_not_caught_up_with(Write write)
    {
        if (!_live.Ready()) return;
        var store = _live.Track((url, db) => new RavenDBStore<Counter>(url, db));
        var (admin, id) = await BehindTheIndex(_live, () =>
        {
            store.Create(new Counter { Name = "warm" });
            store.Read(x => x.Name == "warm", null, null, null).Should().ContainSingle();
            return Task.CompletedTask;
        });
        using var _ = admin;

        var resume = ResumeIndexingSoon(admin);
        await Task.Run(() =>
        {
            switch (write)
            {
                case Write.PropertyUpdate: store.Update(x => x.Name == "c", new PropertyUpdate<Counter>().Increment(x => x.Hits, 1)); break;
                case Write.Action: store.Update(x => x.Name == "c", c => c.Hits += 1); break;
                case Write.Delete: store.Delete(x => x.Name == "c"); break;
            }
        });
        await resume;

        var after = await Load(admin, id);
        if (write == Write.Delete) after.Should().BeNull(_live.Diagnose(id));
        else after!.Hits.Should().Be(1, _live.Diagnose(id));
    }

    [Theory]
    [InlineData(Write.PropertyUpdate)]
    [InlineData(Write.Action)]
    [InlineData(Write.Delete)]
    public async Task An_async_filtered_write_reaches_a_document_the_index_has_not_caught_up_with(Write write)
    {
        if (!_live.Ready()) return;
        var store = _live.Track((url, db) => new AsyncRavenDBStore<Counter>(url, db));
        var (admin, id) = await BehindTheIndex(_live, async () =>
        {
            await store.CreateAsync(new Counter { Name = "warm" });
            (await store.ReadAsync(x => x.Name == "warm", null, null, null)).Should().ContainSingle();
        });
        using var _ = admin;

        var resume = ResumeIndexingSoon(admin);
        switch (write)
        {
            case Write.PropertyUpdate: await store.UpdateAsync(x => x.Name == "c", new PropertyUpdate<Counter>().Increment(x => x.Hits, 1)); break;
            case Write.Action: await store.UpdateAsync(x => x.Name == "c", c => c.Hits += 1); break;
            case Write.Delete: await store.DeleteAsync(x => x.Name == "c"); break;
        }
        await resume;

        var after = await Load(admin, id);
        if (write == Write.Delete) after.Should().BeNull(_live.Diagnose(id));
        else after!.Hits.Should().Be(1, _live.Diagnose(id));
    }

    /// <summary>An index that never catches up refuses the write after the wait, and nothing is written.</summary>
    [Fact]
    public async Task A_write_whose_index_never_catches_up_refuses_and_writes_nothing()
    {
        if (!_live.Ready()) return;
        var store = _live.Track((url, db) => new RavenDBStore<Counter>(url, db));
        var (admin, id) = await BehindTheIndex(_live, () =>
        {
            store.Create(new Counter { Name = "warm" });
            store.Read(x => x.Name == "warm", null, null, null).Should().ContainSingle();
            return Task.CompletedTask;
        });
        using var _ = admin;

        var act = () => Task.Run(() => store.Update(x => x.Name == "c", new PropertyUpdate<Counter>().Increment(x => x.Hits, 1)));

        await act.Should().ThrowAsync<TimeoutException>();
        (await Load(admin, id))!.Hits.Should().Be(0);
        await admin.Maintenance.SendAsync(new StartIndexingOperation());
    }
}
