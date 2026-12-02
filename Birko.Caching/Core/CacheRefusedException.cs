using System;

namespace Birko.Caching;

/// <summary>
/// A cache that refuses an operation because of how it is configured or called, not because its backend is unreachable
/// (TASK-206). A <c>HybridCache</c> lets this through even with <c>FallbackToL1OnL2Failure</c> on: absorbed, a refused
/// L2 clear looked like a successful one (L1 cleared, L2 not, no error). A cache throws a subclass for a refusal its
/// caller must fix, such as <c>RedisCache</c>'s <c>WholeDatabaseDeleteException</c>.
/// </summary>
/// <remarks>Derives from <see cref="InvalidOperationException"/>, so code that caught the refusal by that type still does.</remarks>
public class CacheRefusedException : InvalidOperationException
{
    public CacheRefusedException(string message) : base(message) { }

    public CacheRefusedException(string message, Exception? innerException) : base(message, innerException) { }
}
