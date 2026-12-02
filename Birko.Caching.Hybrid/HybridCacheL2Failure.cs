using System;

namespace Birko.Caching.Hybrid;

/// <summary>
/// An L2 failure a <see cref="HybridCache"/> absorbed under <see cref="HybridCacheOptions.FallbackToL1OnL2Failure"/>
/// (TASK-206): the call carried on with L1 only and reported success, so this report is the only sign of it.
/// </summary>
/// <param name="Operation">The cache method: <c>Get</c>, <c>Set</c>, <c>Remove</c>, <c>Exists</c>, <c>GetOrSet</c>,
/// <c>RemoveByPrefix</c> or <c>Clear</c>.</param>
/// <param name="Key">The key, or the prefix for <c>RemoveByPrefix</c>; null for <c>Clear</c>.</param>
/// <param name="Exception">What the L2 threw.</param>
public sealed record HybridCacheL2Failure(string Operation, string? Key, Exception Exception);
