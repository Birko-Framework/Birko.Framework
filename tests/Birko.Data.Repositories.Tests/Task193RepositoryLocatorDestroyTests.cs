using Birko.Configuration;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Repositories;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Repositories.Tests;

/// <summary>
/// TASK-193, SH-L199: GetRepository&lt;TRepository, TSettings&gt;(null) caches under the empty key, while
/// Destroy&lt;TRepository, TSettings&gt;(null) looked under the repository's type name, so the destroy found nothing.
/// The repository type is used by this test alone, because the locator is process-wide (rule 61).
/// </summary>
public class Task193RepositoryLocatorDestroyTests
{
    private class Entity : AbstractModel { }

    private sealed class OnlyHere : AbstractBulkRepository<Entity>
    {
        public OnlyHere() : base(new InMemoryStore<Entity>()) { }
    }

    [Fact]
    public void Destroying_with_null_settings_removes_what_null_settings_created()
    {
        var first = RepositoryLocator.GetRepository<OnlyHere, Settings>(null!);

        RepositoryLocator.Destroy<OnlyHere, Settings>(null!);

        RepositoryLocator.GetRepository<OnlyHere, Settings>(null!).Should().NotBeSameAs(first, "the cached repository was destroyed");
    }
}
