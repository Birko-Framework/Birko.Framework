using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Exceptions;
using Birko.Data.Tagging;
using Birko.Data.Tenant.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Tagging.Tests;

/// <summary>
/// TASK-166, the medium spec-harvest findings in <c>entity-tagging</c> that held on 2026-12-14 (SH-M086 was already fixed
/// by TASK-147). The double below can enforce the unique indexes <see cref="TagIndexes"/> declares, fail a delete hook,
/// over-fetch in the batch hook, and return records without their Guid — the shapes the findings describe.
/// </summary>
public class Task166TaggingFindingsTests
{
    private sealed class Store : TagServiceBase
    {
        public readonly List<Tag> Tags = new();
        public readonly List<EntityTag> Links = new();
        public Guid Tenant { get; } = Guid.NewGuid();
        public bool EnforceUnique { get; set; }
        public bool CaseInsensitiveUnique { get; set; }
        public int FailTagDeletes { get; set; }
        public Action? BeforeTagUpdateRefuse { get; set; }
        public bool FailLinkDeletes { get; set; }
        public bool FailAllLinksDelete { get; set; }
        public bool OverFetchBatch { get; set; }
        public Action? BeforeTagInsert { get; set; }
        public Action? BeforeLinkInsert { get; set; }
        public Action? BeforeTagUpdate { get; set; }

        protected override string? GetCurrentTenantName() => "acme";
        protected override Guid GetCurrentTenantId() => Tenant;

        protected override Task<Tag> CreateTagInternalAsync(Tag tag, CancellationToken ct)
        {
            BeforeTagInsert?.Invoke();
            if (EnforceUnique && Tags.Any(t => t.TenantGuid == tag.TenantGuid && string.Equals(t.Name, tag.Name,
                    CaseInsensitiveUnique ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
                throw StoreException.UniqueViolation(typeof(Tag));
            tag.Guid ??= Guid.NewGuid();
            Tags.Add(tag);
            return Task.FromResult(tag);
        }

        public Action<Tag?>? AfterGetTagById { get; set; }

        protected override Task<Tag?> GetTagByIdAsync(Guid tagId, CancellationToken ct)
        {
            var tag = Tags.FirstOrDefault(t => t.Guid == tagId);
            AfterGetTagById?.Invoke(tag);
            return Task.FromResult(tag);
        }
        protected override Task<Tag?> FindTagByNameAsync(string name, CancellationToken ct) => Task.FromResult(Tags.FirstOrDefault(t => t.Name == name));
        protected override Task<IReadOnlyList<Tag>> ListAllTagsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Tag>>(Tags.ToList());
        protected override Task<IReadOnlyList<Tag>> SearchTagsByNameAsync(string query, int limit, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<Tag>>(Tags.Where(t => t.Name.Contains(query)).Take(limit).ToList());

        protected override Task UpdateTagInternalAsync(Tag tag, CancellationToken ct)
        {
            BeforeTagUpdate?.Invoke();
            if (BeforeTagUpdateRefuse is not null) { BeforeTagUpdateRefuse(); throw StoreException.UniqueViolation(typeof(Tag)); }
            if (EnforceUnique && Tags.Any(t => t.Guid != tag.Guid && t.TenantGuid == tag.TenantGuid && t.Name == tag.Name))
                throw StoreException.UniqueViolation(typeof(Tag));
            return Task.CompletedTask;
        }

        protected override Task DeleteTagInternalAsync(Tag tag, CancellationToken ct)
        {
            if (FailTagDeletes > 0) { FailTagDeletes--; throw new InvalidOperationException("tag store down"); }
            Tags.RemoveAll(t => t.Guid == tag.Guid);
            return Task.CompletedTask;
        }

        protected override Task<IReadOnlyList<EntityTag>> GetEntityTagLinksAsync(string entityType, Guid entityId, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<EntityTag>>(Links.Where(l => l.EntityType == entityType && l.EntityGuid == entityId).ToList());

        protected override Task CreateEntityTagAsync(EntityTag link, CancellationToken ct)
        {
            BeforeLinkInsert?.Invoke();
            if (EnforceUnique && Links.Any(l => l.TenantGuid == link.TenantGuid && l.EntityType == link.EntityType
                                               && l.EntityGuid == link.EntityGuid && l.TagGuid == link.TagGuid))
                throw StoreException.UniqueViolation(typeof(EntityTag));
            link.Guid ??= Guid.NewGuid();
            Links.Add(link);
            return Task.CompletedTask;
        }

        protected override Task DeleteEntityTagAsync(EntityTag link, CancellationToken ct)
        {
            if (FailLinkDeletes) throw new InvalidOperationException("link store down");
            Links.RemoveAll(l => l.Guid == link.Guid);
            return Task.CompletedTask;
        }

        protected override Task DeleteAllEntityTagsForTagAsync(Guid tagId, CancellationToken ct)
        {
            if (FailAllLinksDelete) throw new InvalidOperationException("link store down");
            Links.RemoveAll(l => l.TagGuid == tagId);
            return Task.CompletedTask;
        }

        protected override Task<IReadOnlyList<EntityTag>> GetEntityTagLinksBatchAsync(string entityType, IReadOnlyList<Guid> entityIds, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<EntityTag>>(OverFetchBatch
                ? Links.ToList()
                : Links.Where(l => l.EntityType == entityType && entityIds.Contains(l.EntityGuid)).ToList());

        public Tag Seed(string name) { var t = new Tag { Guid = Guid.NewGuid(), TenantGuid = Tenant, Name = name }; Tags.Add(t); return t; }

        public EntityTag Link(string type, Guid entity, Guid tag, Guid? guid = null)
        {
            var l = new EntityTag { Guid = guid, TenantGuid = Tenant, EntityType = type, EntityGuid = entity, TagGuid = tag };
            Links.Add(l);
            return l;
        }
    }

    // ── SH-M084 ──

    /// <summary>SH-M084: the models are ITenant (TenantName added), and the service stamps the tenant's name.</summary>
    [Fact]
    public async Task Tags_and_links_are_ITenant_and_carry_the_tenant_name()
    {
        typeof(ITenant).IsAssignableFrom(typeof(Tag)).Should().BeTrue();
        typeof(ITenant).IsAssignableFrom(typeof(EntityTag)).Should().BeTrue();
        var s = new Store();

        var tag = await s.CreateTagAsync("urgent");
        await s.AttachTagAsync("Building", Guid.NewGuid(), tag.Guid);

        s.Tags.Single().TenantName.Should().Be("acme");
        s.Links.Single().TenantName.Should().Be("acme");
    }

    // ── SH-M087 / SH-M088 / SH-M089 / SH-M090 ──

    [Fact]
    public async Task Creating_an_existing_name_returns_that_tag_unchanged()
    {
        var s = new Store();
        var first = await s.CreateTagAsync("urgent", "#ff0000", "a");

        var again = await s.CreateTagAsync("urgent", "#00ff00", "b");

        again.Guid.Should().Be(first.Guid);
        again.Color.Should().Be("#ff0000");
        s.Tags.Should().ContainSingle();
    }

    /// <summary>SH-M088 (the user's decision): a rename to a name another tag has is refused.</summary>
    [Fact]
    public async Task Renaming_to_another_tags_name_is_refused()
    {
        var s = new Store();
        var a = s.Seed("urgent");
        var b = s.Seed("later");

        var act = () => s.UpdateTagAsync(b.Guid!.Value, name: " urgent ");

        (await act.Should().ThrowAsync<DuplicateTagNameException>()).Which.ExistingTagId.Should().Be(a.Guid);
        b.Name.Should().Be("later");
        await s.UpdateTagAsync(b.Guid!.Value, name: "later"); // its own name is fine
    }

    /// <summary>SH-M088: a rename that races another tag to the same name is refused by the store's unique index, and
    /// reported as the duplicate name it is.</summary>
    [Fact]
    public async Task A_rename_refused_by_the_unique_index_is_a_duplicate_name()
    {
        var s = new Store { EnforceUnique = true };
        var b = s.Seed("later");
        s.BeforeTagUpdate = () => { s.BeforeTagUpdate = null; s.Seed("urgent"); }; // free at the check, taken at the write

        var act = () => s.UpdateTagAsync(b.Guid!.Value, name: "urgent");

        (await act.Should().ThrowAsync<DuplicateTagNameException>()).Which.InnerException.Should().BeOfType<StoreUniqueViolationException>();
    }

    /// <summary>SH-M089: a blank name is refused on create and on update, never stored as an unnamed tag.</summary>
    [Fact]
    public async Task A_blank_name_is_refused()
    {
        var s = new Store();
        var t = s.Seed("x");

        await s.Invoking(x => x.UpdateTagAsync(t.Guid!.Value, name: "   ")).Should().ThrowAsync<ArgumentException>();
        await s.Invoking(x => x.CreateTagAsync("  ")).Should().ThrowAsync<ArgumentException>();
        t.Name.Should().Be("x");
    }

    /// <summary>SH-M090: create stores a blank colour or group as null, as update does.</summary>
    [Fact]
    public async Task Create_stores_a_blank_colour_and_group_as_null()
    {
        var s = new Store();
        var dto = await s.CreateTagAsync("x", "  ", "\t");
        dto.Color.Should().BeNull();
        dto.TagGroup.Should().BeNull();
    }

    // ── SH-M091 (refuted at review) ──

    /// <summary>SH-M091 was refuted at TASK-166's review: links are deleted before the tag, so a failed tag delete leaves the
    /// tag in place and a retry completes it. Deleting the tag first left links no retry could reach.</summary>
    [Fact]
    public async Task A_failed_tag_delete_can_be_retried_to_completion()
    {
        var s = new Store { FailTagDeletes = 1 };
        var t = s.Seed("x");
        s.Link("Building", Guid.NewGuid(), t.Guid!.Value, Guid.NewGuid());

        await s.Invoking(x => x.DeleteTagAsync(t.Guid!.Value)).Should().ThrowAsync<InvalidOperationException>();
        s.Tags.Should().ContainSingle("the tag survives the failure, so the retry can find it");

        await s.DeleteTagAsync(t.Guid!.Value);

        s.Tags.Should().BeEmpty();
        s.Links.Should().BeEmpty();
    }

    // ── SH-M092 / SH-M093 ──

    /// <summary>SH-M092: detach removes every link to the tag, so a duplicate cannot keep it attached.</summary>
    [Fact]
    public async Task Detach_removes_duplicate_links()
    {
        var s = new Store();
        var t = s.Seed("x");
        var entity = Guid.NewGuid();
        s.Link("Building", entity, t.Guid!.Value, Guid.NewGuid());
        s.Link("Building", entity, t.Guid!.Value, Guid.NewGuid());

        await s.DetachTagAsync("Building", entity, t.Guid!.Value);

        s.Links.Should().BeEmpty();
    }

    /// <summary>SH-M093: an attach the unique link index refuses (attached concurrently) is not an error.</summary>
    [Fact]
    public async Task An_attach_refused_by_the_unique_link_index_is_already_attached()
    {
        var s = new Store { EnforceUnique = true };
        var t = s.Seed("x");
        var entity = Guid.NewGuid();
        s.BeforeLinkInsert = () => { s.BeforeLinkInsert = null; s.Link("Building", entity, t.Guid!.Value, Guid.NewGuid()); };

        await s.Invoking(x => x.AttachTagAsync("Building", entity, t.Guid!.Value)).Should().NotThrowAsync();

        s.Links.Should().ContainSingle();
    }

    /// <summary>SH-M093: a create the unique name index refuses (created concurrently) returns the tag that won.</summary>
    [Fact]
    public async Task A_create_refused_by_the_unique_name_index_returns_the_winner()
    {
        var s = new Store { EnforceUnique = true };
        Tag? winner = null;
        s.BeforeTagInsert = () => { s.BeforeTagInsert = null; winner = s.Seed("urgent"); };

        var dto = await s.CreateTagAsync("urgent");

        dto.Guid.Should().Be(winner!.Guid!.Value);
        s.Tags.Should().ContainSingle();
    }

    // ── SH-M094 ──

    [Fact]
    public void The_unique_indexes_are_declared()
    {
        var tag = TagIndexes.Declared[typeof(Tag)].Single();
        tag.Name.Should().Be(TagIndexes.TagsByName);
        tag.Unique.Should().BeTrue();
        tag.Fields.Select(f => f.Name).Should().Equal(nameof(Tag.TenantGuid), nameof(Tag.Name));

        var link = TagIndexes.Declared[typeof(EntityTag)].Single();
        link.Unique.Should().BeTrue();
        link.Fields.Select(f => f.Name).Should().Equal(nameof(EntityTag.TenantGuid), nameof(EntityTag.EntityType),
            nameof(EntityTag.EntityGuid), nameof(EntityTag.TagGuid));
    }

    // ── SH-M095 ──

    /// <summary>SH-M095: a batch hook that over-fetches does not add entities, or links of another type, to the result.</summary>
    [Fact]
    public async Task A_batch_answers_only_for_the_requested_entities_and_type()
    {
        var s = new Store { OverFetchBatch = true };
        var t = s.Seed("x");
        var asked = Guid.NewGuid();
        var notAsked = Guid.NewGuid();
        s.Link("Building", asked, t.Guid!.Value, Guid.NewGuid());
        s.Link("Building", notAsked, t.Guid!.Value, Guid.NewGuid());
        s.Link("Device", asked, t.Guid!.Value, Guid.NewGuid());

        var result = await s.GetEntityTagsBatchAsync("Building", new[] { asked });

        result.Keys.Should().Equal(asked);
        result[asked].Should().ContainSingle();
    }

    // ── SH-M096 ──

    /// <summary>SH-M096 (the user's decision): a blank entity type is refused; a non-blank one is stored as given.</summary>
    [Fact]
    public async Task A_blank_entity_type_is_refused_and_a_given_one_kept_as_is()
    {
        var s = new Store();
        var t = s.Seed("x");
        var e = Guid.NewGuid();

        await s.Invoking(x => x.AttachTagAsync(" ", e, t.Guid!.Value)).Should().ThrowAsync<ArgumentException>();
        await s.Invoking(x => x.GetEntityTagsAsync("", e)).Should().ThrowAsync<ArgumentException>();
        await s.Invoking(x => x.SetEntityTagsAsync(" ", e, new[] { t.Guid!.Value })).Should().ThrowAsync<ArgumentException>();
        await s.Invoking(x => x.GetEntityTagsBatchAsync(" ", new[] { e })).Should().ThrowAsync<ArgumentException>();
        s.Links.Should().BeEmpty();

        await s.AttachTagAsync("Building", e, t.Guid!.Value);
        s.Links.Single().EntityType.Should().Be("Building");
    }

    // ── SH-M097 ──

    /// <summary>SH-M097: set adds before it removes, so a failure part-way loses no tag the caller wanted.</summary>
    [Fact]
    public async Task A_set_that_fails_part_way_keeps_the_tags_it_adds()
    {
        var s = new Store { FailLinkDeletes = true };
        var old = s.Seed("old");
        var keep = s.Seed("new");
        var e = Guid.NewGuid();
        s.Link("Building", e, old.Guid!.Value, Guid.NewGuid());

        await s.Invoking(x => x.SetEntityTagsAsync("Building", e, new[] { keep.Guid!.Value })).Should().ThrowAsync<InvalidOperationException>();

        s.Links.Select(l => l.TagGuid).Should().Contain(keep.Guid!.Value, "the addition ran before the failing removal");
    }

    // ── SH-M098 ──

    /// <summary>SH-M098: a link read back without its Guid is refused before the delete hook, not deleted by a null key.</summary>
    [Fact]
    public async Task A_link_without_its_Guid_is_refused_before_the_delete_hook()
    {
        var s = new Store();
        var t = s.Seed("x");
        var e = Guid.NewGuid();
        s.Link("Building", e, t.Guid!.Value, guid: null);

        await s.Invoking(x => x.DetachTagAsync("Building", e, t.Guid!.Value)).Should().ThrowAsync<InvalidOperationException>();
    }

    // ── Review findings (TASK-166's merge gate) ──

    /// <summary>A unique refusal on attach is "attached concurrently" only when the link is there on a read back; any other
    /// unique refusal (a duplicate Guid, a consumer's own index) is rethrown.</summary>
    [Fact]
    public async Task An_attach_refusal_with_no_link_present_is_rethrown()
    {
        var s = new Store();
        var t = s.Seed("x");
        s.BeforeLinkInsert = () => throw StoreException.UniqueViolation(typeof(EntityTag));

        await s.Invoking(x => x.AttachTagAsync("Building", Guid.NewGuid(), t.Guid!.Value)).Should().ThrowAsync<StoreUniqueViolationException>();
    }

    /// <summary>A store whose collation ignores case refuses "urgent" beside "Urgent" while the exact lookup misses: the
    /// caller gets a DuplicateTagNameException naming the clash, not a raw store error.</summary>
    [Fact]
    public async Task A_case_only_name_clash_on_a_case_insensitive_store_is_a_duplicate_name()
    {
        var s = new Store { EnforceUnique = true, CaseInsensitiveUnique = true };
        s.Seed("Urgent");

        var act = () => s.CreateTagAsync("urgent");

        (await act.Should().ThrowAsync<DuplicateTagNameException>()).Which.Name.Should().Be("urgent");
    }

    /// <summary>An update that did not change the name rethrows a store's unique refusal unchanged.</summary>
    [Fact]
    public async Task A_unique_refusal_on_an_update_without_a_rename_is_not_a_duplicate_name()
    {
        var s = new Store { BeforeTagUpdateRefuse = () => { } };
        var t = s.Seed("x");

        await s.Invoking(x => x.UpdateTagAsync(t.Guid!.Value, color: "#f00")).Should().ThrowAsync<StoreUniqueViolationException>();
    }

    /// <summary>Name and EntityType carry a length so the unique indexes can be keys on SQL Server and MySQL; longer values
    /// are refused up front.</summary>
    [Fact]
    public async Task Name_and_entity_type_are_bounded_for_their_indexes()
    {
        static int? Max(Type t, string p) => ((System.ComponentModel.DataAnnotations.MaxLengthAttribute?)Attribute.GetCustomAttribute(
            t.GetProperty(p)!, typeof(System.ComponentModel.DataAnnotations.MaxLengthAttribute)))?.Length;
        Max(typeof(Tag), nameof(Tag.Name)).Should().Be(255);
        Max(typeof(EntityTag), nameof(EntityTag.EntityType)).Should().Be(255);

        var s = new Store();
        var t = s.Seed("x");
        await s.Invoking(x => x.CreateTagAsync(new string('a', 256))).Should().ThrowAsync<ArgumentException>();
        await s.Invoking(x => x.AttachTagAsync(new string('b', 256), Guid.NewGuid(), t.Guid!.Value)).Should().ThrowAsync<ArgumentException>();
    }

    /// <summary>SH-M098 on delete (the merge gate's second pass): a tag read back without its Guid is refused before any delete,
    /// so its links are not removed first and a retry is not a repeat of the damage.</summary>
    [Fact]
    public async Task A_tag_without_its_Guid_is_refused_before_its_links_are_deleted()
    {
        var s = new Store();
        var t = s.Seed("x");
        var id = t.Guid!.Value;
        s.Link("Building", Guid.NewGuid(), id, Guid.NewGuid());
        var lookups = 0;
        s.AfterGetTagById = tag => { if (tag is not null && ++lookups == 1) tag.Guid = null; };

        await s.Invoking(x => x.DeleteTagAsync(id)).Should().ThrowAsync<InvalidOperationException>();

        s.Links.Should().ContainSingle("nothing was deleted");
    }
}
