using System;
using Birko.Caching;
using Birko.Caching.Redis;
using FluentAssertions;
using Xunit;

namespace Birko.Caching.Redis.Tests;

/// <summary>
/// TASK-206 — the unprefixed-clear refusal (TASK-117) is a <see cref="CacheRefusedException"/>, which a <c>HybridCache</c>
/// does not absorb as an L2 outage, and it is still an <see cref="InvalidOperationException"/> for code that caught it so.
/// </summary>
public sealed class Task206RefusalTypeTests
{
    [Fact]
    public void The_whole_database_refusal_is_a_cache_refusal_and_still_an_invalid_operation()
    {
        var refusal = new WholeDatabaseDeleteException("ClearAsync", 0);

        refusal.Should().BeAssignableTo<CacheRefusedException>();
        refusal.Should().BeAssignableTo<InvalidOperationException>();
    }
}
