using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Configuration;
using Birko.Data.JSON.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.JSON.Tests;

/// <summary>
/// TASK-1097 (the user's decision: copies + restore). Measured before the fix: the JSON stores shared their cached objects
/// with callers — a read returned the cached object, a create or update kept the caller's — and changed the cache before
/// writing the file. So a change to a read result altered the store with no save, the filtered update's action ran on the
/// cached objects, and a failed write left the cache holding what the file did not.
/// </summary>
public class Task1097CacheCopyTests : IDisposable
{
    private readonly string _location = $"birko-json-1097-{Guid.NewGuid():N}";

    public Task1097CacheCopyTests() => Directory.CreateDirectory(Path.GetFullPath(_location));

    /// <summary>The single-file store names its file; the separate and batch stores name a prefix.</summary>
    private Settings SingleFile() => new(_location, "items.json");

    public void Dispose() => TestTempDirectory.Delete(Path.GetFullPath(_location));

    private sealed class FailingJsonStore : JsonStore<TestModel>
    {
        public bool Fail { get; set; }

        protected override void SaveData()
        {
            if (Fail) throw new IOException("disk full (test)");
            base.SaveData();
        }
    }

    private sealed class FailingAsyncJsonStore : AsyncJsonStore<TestModel>
    {
        public bool Fail { get; set; }

        protected override Task SaveDataAsync(CancellationToken ct)
            => Fail ? throw new IOException("disk full (test)") : base.SaveDataAsync(ct);
    }

    private FailingJsonStore Sync()
    {
        var store = new FailingJsonStore();
        store.SetSettings(SingleFile());
        return store;
    }

    private FailingAsyncJsonStore Async()
    {
        var store = new FailingAsyncJsonStore();
        store.SetSettings(SingleFile());
        return store;
    }

    public static TheoryData<string> Kinds => new() { "single", "separate", "batch" };

    private JsonStore<TestModel> SyncOfKind(string kind)
    {
        JsonStore<TestModel> store = kind switch
        {
            "separate" => new JsonSeparateStore<TestModel>(),
            "batch" => new JsonBatchStore<TestModel>(),
            _ => new JsonStore<TestModel>(),
        };
        if (kind == "batch") store.SetSettings(new BatchSettings { Location = _location, Name = "items", BatchSize = 2 });
        else store.SetSettings(kind == "single" ? SingleFile() : new Settings(_location, "items"));
        return store;
    }

    private AsyncJsonStore<TestModel> AsyncOfKind(string kind)
    {
        AsyncJsonStore<TestModel> store = kind switch
        {
            "separate" => new AsyncJsonSeparateStore<TestModel>(),
            "batch" => new AsyncJsonBatchStore<TestModel>(),
            _ => new AsyncJsonStore<TestModel>(),
        };
        if (kind == "batch") store.SetSettings(new BatchSettings { Location = _location, Name = "items", BatchSize = 2 });
        else store.SetSettings(kind == "single" ? SingleFile() : new Settings(_location, "items"));
        return store;
    }

    // ---- copies ----

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_created_or_read_entity_is_a_copy(string kind)
    {
        var store = SyncOfKind(kind);
        var created = new TestModel { Name = "a", Value = 1 };
        var id = store.Create(created);

        created.Name = "changed after create";
        var read = store.Read(id)!;
        read.Name.Should().Be("a");
        read.Name = "changed after read";
        store.ReadFirst(x => x.Guid == id)!.Name.Should().Be("a");
        store.Read(x => true).Single().Name.Should().Be("a");
        store.Read(id).Should().NotBeSameAs(store.Read(id));
        created.Guid.Should().Be(id, "the caller's object still gets its Guid");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Async_a_created_or_read_entity_is_a_copy(string kind)
    {
        var store = AsyncOfKind(kind);
        var created = new TestModel { Name = "a", Value = 1 };
        var id = await store.CreateAsync(created);

        created.Name = "changed after create";
        var read = (await store.ReadAsync(id))!;
        read.Name.Should().Be("a");
        read.Name = "changed after read";
        (await store.ReadAsync(x => x.Guid == id, null, null, null)).Single().Name.Should().Be("a");
        (await store.ReadAsync(id))!.Name.Should().Be("a");
    }

    // ---- a failed write leaves the cache as it was ----

    [Fact]
    public void A_failed_write_leaves_the_store_as_it_was()
    {
        var store = Sync();
        var id = store.Create(new TestModel { Name = "a", Value = 1 });
        store.Fail = true;

        store.Invoking(s => s.Create(new TestModel { Name = "b" })).Should().Throw<IOException>();
        store.Invoking(s => s.Create(new[] { new TestModel { Name = "c" }, new TestModel { Name = "d" } })).Should().Throw<IOException>();
        store.Invoking(s => s.Update(new TestModel { Guid = id, Name = "updated", Value = 2 })).Should().Throw<IOException>();
        store.Invoking(s => s.Update(x => x.Guid == id, m => m.Value = 99)).Should().Throw<IOException>();
        store.Invoking(s => s.Delete(new TestModel { Guid = id })).Should().Throw<IOException>();
        store.Invoking(s => s.Delete(new[] { new TestModel { Guid = id } })).Should().Throw<IOException>();

        var all = store.Read(x => true).ToList();
        all.Should().ContainSingle();
        all[0].Name.Should().Be("a");
        all[0].Value.Should().Be(1);

        store.Fail = false;
        store.Update(new TestModel { Guid = id, Name = "updated", Value = 2 });
        store.Read(id)!.Name.Should().Be("updated", "a retry once the disk is back applies");
    }

    [Fact]
    public async Task Async_a_failed_write_leaves_the_store_as_it_was()
    {
        var store = Async();
        var id = await store.CreateAsync(new TestModel { Name = "a", Value = 1 });
        store.Fail = true;

        await FluentActions.Awaiting(() => store.CreateAsync(new TestModel { Name = "b" })).Should().ThrowAsync<IOException>();
        await FluentActions.Awaiting(() => store.CreateAsync(new[] { new TestModel { Name = "c" } })).Should().ThrowAsync<IOException>();
        await FluentActions.Awaiting(() => store.UpdateAsync(new TestModel { Guid = id, Name = "updated" })).Should().ThrowAsync<IOException>();
        await FluentActions.Awaiting(() => store.UpdateAsync(x => x.Guid == id, m => m.Value = 99)).Should().ThrowAsync<IOException>();
        await FluentActions.Awaiting(() => store.DeleteAsync(new TestModel { Guid = id })).Should().ThrowAsync<IOException>();
        await FluentActions.Awaiting(() => store.DeleteAsync(new[] { new TestModel { Guid = id } })).Should().ThrowAsync<IOException>();

        var all = (await store.ReadAsync()).ToList();
        all.Should().ContainSingle();
        all[0].Name.Should().Be("a");
        all[0].Value.Should().Be(1);

        store.Fail = false;
        await store.UpdateAsync(new TestModel { Guid = id, Name = "updated" });
        (await store.ReadAsync(id))!.Name.Should().Be("updated");
    }

    /// <summary>A reloaded store reads exactly what the copies wrote: the file and the cache agree.</summary>
    [Fact]
    public void The_file_holds_what_the_cache_holds_after_a_failure_and_a_retry()
    {
        var store = Sync();
        var id = store.Create(new TestModel { Name = "a" });
        store.Fail = true;
        store.Invoking(s => s.Update(new TestModel { Guid = id, Name = "lost" })).Should().Throw<IOException>();
        store.Fail = false;

        var reloaded = new JsonStore<TestModel>();
        reloaded.SetSettings(SingleFile());
        reloaded.Read(id)!.Name.Should().Be("a");
        store.Read(id)!.Name.Should().Be("a");
    }

    private sealed class FailingAfterWriteSeparateStore : JsonSeparateStore<TestModel>
    {
        public bool FailAfterWrite { get; set; }

        protected override void SaveData()
        {
            base.SaveData();
            if (FailAfterWrite) throw new IOException("failed after the files were written (test)");
        }
    }

    /// <summary>
    /// A save of several files can fail partway with some written; the cache is then re-read from the files, so it shows
    /// what the disk holds — not the state before the save, which the disk no longer has.
    /// </summary>
    [Fact]
    public void After_a_save_that_failed_partway_the_cache_shows_what_the_files_hold()
    {
        var store = new FailingAfterWriteSeparateStore();
        store.SetSettings(new Settings(_location, "items"));
        var id = store.Create(new TestModel { Name = "a" });
        store.FailAfterWrite = true;

        store.Invoking(s => s.Update(new TestModel { Guid = id, Name = "written" })).Should().Throw<IOException>();

        store.Read(id)!.Name.Should().Be("written", "the file was written before the failure");
        var reloaded = new JsonSeparateStore<TestModel>();
        reloaded.SetSettings(new Settings(_location, "items"));
        reloaded.Read(id)!.Name.Should().Be("written");
    }

    public class DerivedModel : TestModel
    {
        public string Extra { get; set; } = string.Empty;
    }

    /// <summary>
    /// The copy is made as the declared type, which is what the file hands back after a reload (the declared-type rule
    /// TASK-167 chose for the serializers): a subclass's own members are not kept, now at once rather than only after a
    /// restart.
    /// </summary>
    [Fact]
    public void A_subclass_is_kept_as_the_declared_type_as_a_reload_would()
    {
        var store = SyncOfKind("single");
        var id = store.Create(new DerivedModel { Name = "a", Extra = "x" });

        var read = store.Read(id)!;
        read.Should().BeOfType<TestModel>();
        read.Name.Should().Be("a");
    }

    private sealed class DoubleFailureSeparateStore : JsonSeparateStore<TestModel>
    {
        public bool FailAfterWrite { get; set; }
        public bool FailLoad { get; set; }

        protected override void SaveData()
        {
            base.SaveData();
            if (FailAfterWrite) throw new IOException("failed after the files were written (test)");
        }

        protected override void LoadData()
        {
            if (FailLoad) throw new IOException("files unreadable (test)");
            base.LoadData();
        }
    }

    /// <summary>
    /// A write that fails after landing a file, whose re-read fails too: the touched entry is put back, nothing is refused,
    /// and the next successful save rewrites every file from the cache — undoing on disk the update the caller was told
    /// failed. (A lock-out until the files were readable was tried and rejected at the merge gate: one corrupt or
    /// duplicated file wedged every later write.)
    /// </summary>
    [Fact]
    public void After_a_failed_write_and_a_failed_re_read_the_next_save_restores_the_files()
    {
        var store = new DoubleFailureSeparateStore();
        store.SetSettings(new Settings(_location, "items"));
        var id = store.Create(new TestModel { Name = "a" });
        store.FailAfterWrite = true;
        store.FailLoad = true;

        store.Invoking(s => s.Update(new TestModel { Guid = id, Name = "written" })).Should().Throw<IOException>();
        store.Read(id)!.Name.Should().Be("a", "the update was reported as failed");

        store.FailAfterWrite = false;
        store.FailLoad = false;
        store.Create(new TestModel { Name = "c" });

        var reloaded = new JsonSeparateStore<TestModel>();
        reloaded.SetSettings(new Settings(_location, "items"));
        reloaded.Read(id)!.Name.Should().Be("a", "the next save rewrote the file from the cache");
        reloaded.Read(x => true).Select(m => m.Name).Should().BeEquivalentTo(new[] { "a", "c" });
    }

    /// <summary>
    /// Every call on a store takes turns (the user's decision): callers sharing one store, as the store factory shares it,
    /// lose no write and see no torn cache.
    /// </summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Concurrent_calls_on_a_shared_store_lose_nothing(string kind)
    {
        var store = AsyncOfKind(kind);
        var writers = Enumerable.Range(0, 6).Select(w => Task.Run(async () =>
        {
            for (var i = 0; i < 5; i++)
            {
                var id = await store.CreateAsync(new TestModel { Name = $"w{w}-{i}", Value = i });
                await store.UpdateAsync(new TestModel { Guid = id, Name = $"w{w}-{i}", Value = i + 1 });
            }
        }));
        var readers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            for (var i = 0; i < 10; i++)
            {
                (await store.ReadAsync()).Should().OnlyContain(m => m.Name.StartsWith("w"));
                await store.CountAsync();
            }
        }));

        await Task.WhenAll(writers.Concat(readers));

        (await store.CountAsync()).Should().Be(30);
        (await store.ReadAsync()).Should().OnlyContain(m => m.Value >= 1);
    }

    [Fact]
    public void Concurrent_sync_calls_on_a_shared_store_lose_nothing()
    {
        var store = SyncOfKind("single");
        System.Threading.Tasks.Parallel.For(0, 60, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            var id = store.Create(new TestModel { Name = $"n{i}" });
            store.Read(id).Should().NotBeNull();
            store.Count();
        });

        store.Count().Should().Be(60);
    }

    /// <summary>A store delegate that reads the same async store runs in its operation's turn instead of waiting forever.</summary>
    [Fact]
    public async Task A_store_delegate_that_reads_the_store_completes()
    {
        var store = AsyncOfKind("single");
        await store.CreateAsync(new TestModel { Name = "first" });

        var create = store.CreateAsync(new TestModel { Name = "second" }, m =>
        {
            m.Value = (int)store.CountAsync().GetAwaiter().GetResult() + 1;
            return m;
        });

        (await Task.WhenAny(create, Task.Delay(TimeSpan.FromSeconds(10)))).Should().BeSameAs(create, "the callback re-enters the turn");
        var id = await create;
        (await store.ReadAsync(id))!.Value.Should().Be(2);
    }

    /// <summary>Concurrent increments on a shared store all land: the filtered update is one turn of the gate.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Concurrent_increments_all_land(string kind)
    {
        var store = AsyncOfKind(kind);
        var id = await store.CreateAsync(new TestModel { Name = "counter", Value = 0 });

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() =>
            store.UpdateAsync(x => x.Guid == id, new Birko.Data.Stores.PropertyUpdate<TestModel>().Increment(m => m.Value, 1)))));

        (await store.ReadAsync(id))!.Value.Should().Be(20);
    }

    [Fact]
    public void Concurrent_sync_increments_all_land()
    {
        var store = SyncOfKind("single");
        var id = store.Create(new TestModel { Name = "counter", Value = 0 });

        System.Threading.Tasks.Parallel.For(0, 20, _ =>
            store.Update(x => x.Guid == id, new Birko.Data.Stores.PropertyUpdate<TestModel>().Increment(m => m.Value, 1)));

        store.Read(id)!.Value.Should().Be(20);
    }

    private sealed class VanishingDirectoryStore : JsonSeparateStore<TestModel>
    {
        public string? Hidden { get; private set; }
        public bool Vanish { get; set; }

        protected override void SaveData()
        {
            if (!Vanish) { base.SaveData(); return; }
            Hidden = PathDirectory!.TrimEnd(System.IO.Path.DirectorySeparatorChar) + "-away";
            Directory.Move(PathDirectory!, Hidden);   // a share that dropped: the write fails and the re-read finds nothing
            throw new IOException("the share dropped (test)");
        }
    }

    /// <summary>
    /// A re-read that finds the store's directory gone reads as empty; accepting it would make the next save delete every
    /// record. It is refused: the cache is kept, and the next save once the directory is back writes every record.
    /// </summary>
    [Fact]
    public void An_unreachable_directory_after_a_failed_write_does_not_empty_the_store()
    {
        var store = new VanishingDirectoryStore();
        store.SetSettings(new Settings(_location, "items"));
        var a = store.Create(new TestModel { Name = "a" });
        var b = store.Create(new TestModel { Name = "b" });
        var directory = store.PathDirectory!;
        store.Vanish = true;

        store.Invoking(s => s.Create(new TestModel { Name = "c" })).Should().Throw<IOException>();
        store.Count().Should().Be(2, "the empty re-read was not trusted");

        Directory.Move(store.Hidden!, directory);
        store.Vanish = false;
        store.Create(new TestModel { Name = "d" });

        var reloaded = new JsonSeparateStore<TestModel>();
        reloaded.SetSettings(new Settings(_location, "items"));
        reloaded.Read(x => true).Select(m => m.Name).Should().BeEquivalentTo(new[] { "a", "b", "d" });
    }

    /// <summary>
    /// A task started inside one operation and calling the store after it ended is not part of a later turn: it waits for
    /// the gate like any caller (a re-entry flag that flowed into it would let it run beside another operation).
    /// </summary>
    [Fact]
    public async Task A_task_started_in_an_operation_waits_its_turn_later()
    {
        var store = AsyncOfKind("single");
        var later = new TaskCompletionSource();
        Task? leaked = null;
        await store.CreateAsync(new TestModel { Name = "a" }, m =>
        {
            leaked = Task.Run(async () => { await later.Task; await store.CreateAsync(new TestModel { Name = "leaked" }); });
            return m;
        });

        var holding = new TaskCompletionSource();
        var release = new ManualResetEventSlim();
        var other = Task.Run(() => store.CreateAsync(new TestModel { Name = "other" }, m =>
        {
            holding.SetResult();
            release.Wait(TimeSpan.FromSeconds(10));
            return m;
        }));
        await holding.Task;
        later.SetResult();

        (await Task.WhenAny(leaked!, Task.Delay(500))).Should().NotBeSameAs(leaked, "the leaked task waits while another operation holds the gate");
        release.Set();
        await Task.WhenAll(leaked!, other);
        (await store.CountAsync()).Should().Be(3);
    }

    /// <summary>
    /// A failed delete of the last entity, whose re-read finds the directory gone, is not taken as an emptied store: the
    /// guard compares with what the cache held before the change, so the entity stays, as the failure reported.
    /// </summary>
    [Fact]
    public void A_failed_delete_of_the_last_entity_on_a_dropped_directory_keeps_it()
    {
        var store = new VanishingDirectoryStore();
        store.SetSettings(new Settings(_location, "items"));
        var a = store.Create(new TestModel { Name = "a" });
        var directory = store.PathDirectory!;
        store.Vanish = true;

        store.Invoking(s => s.Delete(new TestModel { Guid = a })).Should().Throw<IOException>();

        store.Read(a).Should().NotBeNull("the delete was reported as failed");
        Directory.Move(store.Hidden!, directory);
    }
}
