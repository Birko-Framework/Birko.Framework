using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Birko.Data.Exceptions;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Patterns.Decorators;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Patterns.Tests;

/// <summary>
/// TASK-330 (the user's decision): <c>DefaultStoreWrapper</c> and its async twin declare no all-rows method, yet their
/// refusal of a filter that reduces to every row named <c>UpdateAll(updateAction)</c> / <c>UpdateAllAsync(updateAction)</c>,
/// a method a caller holding the wrapper cannot call. They now say what the tenant, soft-delete and event-sourcing
/// wrappers say, and the message still offers <c>x =&gt; true</c>.
/// </summary>
public class Task330DefaultWrapperRefusalTests
{
    public class Pick : AbstractModel, IDefault
    {
        public string? Name { get; set; }
        public bool IsDefault { get; set; }
    }

    private static readonly List<string> None = new();

    [Fact]
    public void The_sync_wrapper_names_no_method_it_lacks()
    {
        var wrapper = new DefaultStoreWrapper<InMemoryStore<Pick>, Pick>(new InMemoryStore<Pick>());

        var ex = FluentActions.Invoking(() => wrapper.Update(x => !None.Contains(x.Name!), p => p.Name = "x"))
            .Should().Throw<WholeTableWriteException>().Which;

        ex.Message.Should().NotContain("UpdateAll(").And.Contain("a filter that names the rows").And.Contain("x => true");
    }

    [Fact]
    public async Task The_async_wrapper_names_no_method_it_lacks()
    {
        var wrapper = new AsyncDefaultStoreWrapper<AsyncInMemoryStore<Pick>, Pick>(new AsyncInMemoryStore<Pick>());

        var ex = (await FluentActions.Awaiting(() => wrapper.UpdateAsync(x => !None.Contains(x.Name!), p => p.Name = "x"))
            .Should().ThrowAsync<WholeTableWriteException>()).Which;

        ex.Message.Should().NotContain("UpdateAllAsync(").And.Contain("a filter that names the rows").And.Contain("x => true");
    }
}
