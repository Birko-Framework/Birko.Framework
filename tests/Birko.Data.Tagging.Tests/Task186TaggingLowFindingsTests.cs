using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Birko.Data.Tagging.Tests;

/// <summary>
/// TASK-186: the low spec-harvest findings in <c>entity-tagging</c> fixed here. Verdicts for all 14 are in
/// SPEC-HARVEST-FINDINGS-2026-07-30.md.
/// </summary>
public class Task186TaggingLowFindingsTests
{
    // ── SH-L088 ──

    [Fact]
    public async Task A_tag_without_its_Guid_is_refused_by_name()
    {
        var service = new InMemoryTagService();
        var tag = new Tag { Name = "orphan" };
        service.SeedTag(tag);
        tag.Guid = null; // as a hook that forgot to return the id

        var list = () => service.ListTagsAsync();
        await list.Should().ThrowAsync<InvalidOperationException>().WithMessage("*'orphan'*without its Guid*");
    }

    // ── SH-L090 ──

    [Fact]
    public async Task Tags_get_their_timestamps_on_create_and_update()
    {
        var service = new InMemoryTagService();
        var before = DateTime.UtcNow.AddSeconds(-1);
        var dto = await service.CreateTagAsync("red");
        var tag = (await service.ListTagsAsync()).Single();
        var stored = service.Stored(dto.Guid);
        stored.CreatedAt.Should().BeAfter(before);
        stored.UpdatedAt.Should().Be(stored.CreatedAt);

        var firstUpdate = stored.UpdatedAt;
        await service.UpdateTagAsync(dto.Guid, color: "#f00");
        stored.PrevUpdatedAt.Should().Be(firstUpdate);
        stored.UpdatedAt.Should().BeOnOrAfter(firstUpdate);
    }

    // ── SH-L091 / SH-L092 ──

    [Fact]
    public async Task Null_inputs_and_a_limit_below_one_are_refused_by_name()
    {
        var service = new InMemoryTagService();
        await ((Func<Task>)(() => service.SearchTagsAsync(null!))).Should().ThrowAsync<ArgumentNullException>().WithParameterName("query");
        await ((Func<Task>)(() => service.SearchTagsAsync("a", 0))).Should().ThrowAsync<ArgumentOutOfRangeException>().WithParameterName("limit");
        await ((Func<Task>)(() => service.SetEntityTagsAsync("Doc", Guid.NewGuid(), null!))).Should().ThrowAsync<ArgumentNullException>().WithParameterName("tagIds");
        await ((Func<Task>)(() => service.GetEntityTagsBatchAsync("Doc", null!))).Should().ThrowAsync<ArgumentNullException>().WithParameterName("entityIds");
    }

    // ── SH-L094 ──

    [Fact]
    public async Task Duplicate_links_read_one_tag_once()
    {
        var service = new InMemoryTagService();
        var tag = new Tag { Name = "dup" };
        service.SeedTag(tag);
        var entity = Guid.NewGuid();
        service.SeedLink(new EntityTag { EntityType = "Doc", EntityGuid = entity, TagGuid = tag.Guid!.Value });
        service.SeedLink(new EntityTag { EntityType = "Doc", EntityGuid = entity, TagGuid = tag.Guid!.Value });

        var tags = await service.GetEntityTagsAsync("Doc", entity);

        tags.Should().ContainSingle();
        service.GetTagByIdCalls.Should().Be(1);
    }

    // ── SH-L100 ──

    [Fact]
    public void Registering_the_tag_service_twice_keeps_one_registration()
    {
        var services = new ServiceCollection();
        services.AddTagService<InMemoryTagService>().AddTagService<InMemoryTagService>();
        services.Count(d => d.ServiceType == typeof(ITagService)).Should().Be(1);
    }
}
