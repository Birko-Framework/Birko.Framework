using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Configuration;
using Birko.Data.XML.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.XML.Tests;

/// <summary>
/// TASK-1097 (the user's decision: copies + restore). Measured before the fix: the XML stores shared their cached objects
/// with callers — a read returned the cached object, a create or update kept the caller's — and changed the cache before
/// writing the file, so a failed write left the cache holding what the file did not. The one-file-per-entity store writes
/// its own files: there the failure is real, a directory standing where the entity's file goes (it fails on Windows and
/// Linux alike).
/// </summary>
public class Task1097CacheCopyTests : IDisposable
{
    private readonly string _location = $"birko-xml-1097-{Guid.NewGuid():N}";

    public Task1097CacheCopyTests() => Directory.CreateDirectory(Path.GetFullPath(_location));

    public void Dispose() => TestTempDirectory.Delete(Path.GetFullPath(_location));

    private sealed class FailingXmlStore : XmlStore<TestModel>
    {
        public bool Fail { get; set; }

        protected override void SaveData()
        {
            if (Fail) throw new IOException("disk full (test)");
            base.SaveData();
        }
    }

    private sealed class FailingAsyncXmlStore : AsyncXmlStore<TestModel>
    {
        public bool Fail { get; set; }

        protected override Task SaveDataAsync(CancellationToken ct)
            => Fail ? throw new IOException("disk full (test)") : base.SaveDataAsync(ct);
    }

    private sealed class FailingXmlBatchStore : XmlBatchStore<TestModel>
    {
        public bool Fail { get; set; }

        protected override void SaveData()
        {
            if (Fail) throw new IOException("disk full (test)");
            base.SaveData();
        }
    }

    private sealed class FailingAsyncXmlBatchStore : AsyncXmlBatchStore<TestModel>
    {
        public bool Fail { get; set; }

        protected override Task SaveDataAsync(CancellationToken ct)
            => Fail ? throw new IOException("disk full (test)") : base.SaveDataAsync(ct);
    }

    private Settings Plain() => new(_location, "items");
    private BatchSettings Batch() => new() { Location = _location, Name = "items", BatchSize = 2 };

    public static TheoryData<string> Kinds => new() { "single", "separate", "batch" };

    private XmlStore<TestModel> SyncOfKind(string kind)
    {
        XmlStore<TestModel> store = kind switch
        {
            "separate" => new XmlSeparateStore<TestModel>(),
            "batch" => new XmlBatchStore<TestModel>(),
            _ => new XmlStore<TestModel>(),
        };
        store.SetSettings(kind == "batch" ? Batch() : Plain());
        return store;
    }

    private AsyncXmlStore<TestModel> AsyncOfKind(string kind)
    {
        AsyncXmlStore<TestModel> store = kind switch
        {
            "separate" => new AsyncXmlSeparateStore<TestModel>(),
            "batch" => new AsyncXmlBatchStore<TestModel>(),
            _ => new AsyncXmlStore<TestModel>(),
        };
        store.SetSettings(kind == "batch" ? Batch() : Plain());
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
        (await store.ReadAsync(id))!.Name.Should().Be("a");
    }

    // ---- a failed write leaves the cache as it was: the stores that write through SaveData ----

    public static TheoryData<string> SaveDataKinds => new() { "single", "batch" };

    [Theory]
    [MemberData(nameof(SaveDataKinds))]
    public void A_failed_write_leaves_the_store_as_it_was(string kind)
    {
        XmlStore<TestModel> store = kind == "batch" ? new FailingXmlBatchStore() : new FailingXmlStore();
        store.SetSettings(kind == "batch" ? Batch() : Plain());
        var id = store.Create(new TestModel { Name = "a", Value = 1 });
        void Arm(bool on) { if (store is FailingXmlStore s) s.Fail = on; else ((FailingXmlBatchStore)store).Fail = on; }
        Arm(true);

        store.Invoking(s => s.Create(new TestModel { Name = "b" })).Should().Throw<IOException>();
        store.Invoking(s => s.Create(new[] { new TestModel { Name = "c" } })).Should().Throw<IOException>();
        store.Invoking(s => s.Update(new TestModel { Guid = id, Name = "updated", Value = 2 })).Should().Throw<IOException>();
        store.Invoking(s => s.Update(x => x.Guid == id, m => m.Value = 99)).Should().Throw<IOException>();
        store.Invoking(s => s.Delete(new TestModel { Guid = id })).Should().Throw<IOException>();
        store.Invoking(s => s.Delete(new[] { new TestModel { Guid = id } })).Should().Throw<IOException>();

        var all = store.Read(x => true).ToList();
        all.Should().ContainSingle();
        all[0].Name.Should().Be("a");
        all[0].Value.Should().Be(1);

        Arm(false);
        store.Update(new TestModel { Guid = id, Name = "updated", Value = 2 });
        store.Read(id)!.Name.Should().Be("updated");
    }

    [Theory]
    [MemberData(nameof(SaveDataKinds))]
    public async Task Async_a_failed_write_leaves_the_store_as_it_was(string kind)
    {
        AsyncXmlStore<TestModel> store = kind == "batch" ? new FailingAsyncXmlBatchStore() : new FailingAsyncXmlStore();
        store.SetSettings(kind == "batch" ? Batch() : Plain());
        var id = await store.CreateAsync(new TestModel { Name = "a", Value = 1 });
        void Arm(bool on) { if (store is FailingAsyncXmlStore s) s.Fail = on; else ((FailingAsyncXmlBatchStore)store).Fail = on; }
        Arm(true);

        await FluentActions.Awaiting(() => store.CreateAsync(new TestModel { Name = "b" })).Should().ThrowAsync<IOException>();
        await FluentActions.Awaiting(() => store.UpdateAsync(new TestModel { Guid = id, Name = "updated" })).Should().ThrowAsync<IOException>();
        await FluentActions.Awaiting(() => store.UpdateAsync(x => x.Guid == id, m => m.Value = 99)).Should().ThrowAsync<IOException>();
        await FluentActions.Awaiting(() => store.DeleteAsync(new TestModel { Guid = id })).Should().ThrowAsync<IOException>();

        var all = (await store.ReadAsync()).ToList();
        all.Should().ContainSingle();
        all[0].Name.Should().Be("a");
        all[0].Value.Should().Be(1);

        Arm(false);
        await store.UpdateAsync(new TestModel { Guid = id, Name = "updated" });
        (await store.ReadAsync(id))!.Name.Should().Be("updated");
    }

    // ---- the one-file-per-entity store: a real failed write ----

    /// <summary>A directory where the entity's file goes makes its write (and its delete) fail.</summary>
    private static void BlockFile(string directory, Guid id)
    {
        var path = Path.Combine(directory, $"items-{id}.xml");
        if (File.Exists(path)) File.Delete(path);
        Directory.CreateDirectory(path);
    }

    [Fact]
    public void Separate_a_failed_file_write_leaves_the_store_as_it_was()
    {
        var store = new XmlSeparateStore<TestModel>();
        store.SetSettings(Plain());
        var kept = store.Create(new TestModel { Name = "a", Value = 1 });
        var blockedNew = Guid.NewGuid();
        BlockFile(store.PathDirectory!, blockedNew);

        store.Invoking(s => s.Create(new TestModel { Guid = blockedNew, Name = "b" })).Should().Throw<Exception>();
        store.Read(blockedNew).Should().BeNull("a create whose file was not written is not stored");

        BlockFile(store.PathDirectory!, kept);
        store.Invoking(s => s.Update(new TestModel { Guid = kept, Name = "updated", Value = 2 })).Should().Throw<Exception>();
        store.Invoking(s => s.Update(x => x.Guid == kept, m => m.Value = 99)).Should().Throw<Exception>();
        store.Read(kept)!.Value.Should().Be(1);
        store.Invoking(s => s.Delete(new TestModel { Guid = kept })).Should().Throw<Exception>();
        store.Read(kept).Should().NotBeNull("a delete whose file was not removed keeps the entity");
    }

    [Fact]
    public async Task Async_separate_a_failed_file_write_leaves_the_store_as_it_was()
    {
        var store = new AsyncXmlSeparateStore<TestModel>();
        store.SetSettings(Plain());
        var kept = await store.CreateAsync(new TestModel { Name = "a", Value = 1 });
        var blockedNew = Guid.NewGuid();
        BlockFile(store.PathDirectory!, blockedNew);

        await FluentActions.Awaiting(() => store.CreateAsync(new TestModel { Guid = blockedNew, Name = "b" })).Should().ThrowAsync<Exception>();
        (await store.ReadAsync(blockedNew)).Should().BeNull();

        BlockFile(store.PathDirectory!, kept);
        await FluentActions.Awaiting(() => store.UpdateAsync(new TestModel { Guid = kept, Name = "updated", Value = 2 })).Should().ThrowAsync<Exception>();
        (await store.ReadAsync(kept))!.Value.Should().Be(1);
        await FluentActions.Awaiting(() => store.DeleteAsync(new TestModel { Guid = kept })).Should().ThrowAsync<Exception>();
        (await store.ReadAsync(kept)).Should().NotBeNull();
    }

    /// <summary>
    /// A re-read after a failed write that cannot read every batch file is not trusted: the touched entries are put back
    /// instead, so the entities of the unreadable batch stay in the cache (a partial re-read would let the next save delete
    /// their file).
    /// </summary>
    [Fact]
    public void A_failed_write_whose_re_read_skips_a_batch_keeps_every_entity()
    {
        var store = new FailingXmlBatchStore();
        store.SetSettings(Batch());
        var ids = Enumerable.Range(1, 3).Select(i => store.Create(new TestModel { Name = $"n{i}", Value = i })).ToList();
        var batchFiles = Directory.GetFiles(store.PathDirectory!, "items-*.xml");
        batchFiles.Should().HaveCountGreaterThan(1);
        File.WriteAllText(batchFiles.OrderBy(f => f).Last(), "not xml");
        store.Fail = true;

        store.Invoking(s => s.Update(new TestModel { Guid = ids[0], Name = "changed" })).Should().Throw<IOException>();

        store.Read(x => true).Select(m => m.Guid!.Value).Should().BeEquivalentTo(ids, "no batch is dropped from the cache");
        store.Read(ids[0])!.Name.Should().Be("n1");
    }

    /// <summary>
    /// A file every load skips (corrupt from the start) holds nothing the cache had, so it does not make a re-read after a
    /// failed write untrusted, and the store keeps accepting writes.
    /// </summary>
    [Fact]
    public void A_file_skipped_since_the_first_load_does_not_block_recovery()
    {
        var path = Path.GetFullPath(_location);
        File.WriteAllText(Path.Combine(path, "items-7.xml"), "not xml");
        var store = new FailingXmlBatchStore();
        store.SetSettings(Batch());
        var id = store.Create(new TestModel { Name = "a" });
        store.Fail = true;

        store.Invoking(s => s.Update(new TestModel { Guid = id, Name = "lost" })).Should().Throw<IOException>();

        store.Fail = false;
        store.Update(new TestModel { Guid = id, Name = "b" });
        store.Read(id)!.Name.Should().Be("b");
    }

    /// <summary>
    /// Skipped files are compared by path, not count: a file repaired since the load while another batch is left unreadable
    /// by the failure still makes the re-read untrusted, so no entity is dropped.
    /// </summary>
    [Fact]
    public void A_repaired_file_does_not_hide_a_newly_unreadable_batch()
    {
        var path = Path.GetFullPath(_location);
        File.WriteAllText(Path.Combine(path, "items-7.xml"), "not xml");
        var store = new FailingXmlBatchStore();
        store.SetSettings(Batch());
        var ids = Enumerable.Range(1, 3).Select(i => store.Create(new TestModel { Name = $"n{i}" })).ToList();
        var batches = Directory.GetFiles(path, "items-*.xml").Where(f => !f.EndsWith("items-7.xml")).OrderBy(f => f).ToList();
        File.WriteAllText(Path.Combine(path, "items-7.xml"), File.ReadAllText(batches[0]).Replace("n1", "x").Replace("n2", "y")
            .Replace(ids[0].ToString(), Guid.NewGuid().ToString()).Replace(ids[1].ToString(), Guid.NewGuid().ToString()));
        File.WriteAllText(batches.Last(), "not xml");
        store.Fail = true;

        store.Invoking(s => s.Update(new TestModel { Guid = ids[0], Name = "changed" })).Should().Throw<IOException>();

        store.Read(x => true).Select(m => m.Guid!.Value).Should().Contain(ids, "the batch skipped only now is not dropped");
    }

    /// <summary>
    /// A file the first load skipped, then filled by a save, holds entities: when a later failed write cannot read it back,
    /// the re-read is not trusted (the baseline is cleared on every successful save), so those entities stay.
    /// </summary>
    [Fact]
    public void A_file_skipped_at_load_and_since_written_is_not_dropped_later()
    {
        var path = Path.GetFullPath(_location);
        File.WriteAllText(Path.Combine(path, "items-1.xml"), "not xml");
        var store = new FailingXmlBatchStore();
        store.SetSettings(Batch());
        var ids = Enumerable.Range(1, 3).Select(i => store.Create(new TestModel { Name = $"n{i}" })).ToList();
        File.ReadAllText(Path.Combine(path, "items-1.xml")).Should().Contain(ids[2].ToString(), "the save filled the file");
        File.WriteAllText(Path.Combine(path, "items-1.xml"), "not xml");
        store.Fail = true;

        store.Invoking(s => s.Update(new TestModel { Guid = ids[0], Name = "changed" })).Should().Throw<IOException>();

        store.Read(x => true).Select(m => m.Guid!.Value).Should().BeEquivalentTo(ids);
    }

    private sealed class PartialBatchStore : XmlBatchStore<TestModel>
    {
        public bool LoseLastBatch { get; set; }

        protected override void SaveData()
        {
            if (!LoseLastBatch) { base.SaveData(); return; }
            // As a save that wrote the first batch and failed before the rest, with entities moved between files: the
            // last batch's entities end up in no file.
            base.SaveData();
            var last = Directory.GetFiles(PathDirectory!, "items-*.xml").OrderBy(f => f).Last();
            File.Delete(last);
            throw new IOException("failed partway (test)");
        }
    }

    /// <summary>
    /// A re-read must hold every entity the failed write did not touch; one that read back without them is refused and the
    /// touched entries are put back, so an untouched entity is never dropped (the next save would delete it for good).
    /// </summary>
    [Fact]
    public void A_partial_batch_save_that_loses_an_untouched_entity_keeps_it()
    {
        var store = new PartialBatchStore();
        store.SetSettings(Batch());
        var ids = Enumerable.Range(1, 4).Select(i => store.Create(new TestModel { Name = $"n{i}" })).ToList();
        store.LoseLastBatch = true;

        store.Invoking(s => s.Update(new TestModel { Guid = ids[0], Name = "changed" })).Should().Throw<IOException>();

        store.Read(x => true).Select(m => m.Guid!.Value).Should().BeEquivalentTo(ids, "no untouched entity is dropped");
        store.LoseLastBatch = false;
        store.Update(new TestModel { Guid = ids[0], Name = "changed" });
        var reloaded = new XmlBatchStore<TestModel>();
        reloaded.SetSettings(Batch());
        reloaded.Read(x => true).Should().HaveCount(4, "the next save wrote every entity back");
    }
}
