using System;

namespace Birko.Time;

/// <summary>
/// Controllable clock for unit tests. Allows freezing and advancing time.
/// </summary>
public sealed class TestDateTimeProvider : IDateTimeProvider
{
    // SH-L311: a DateTimeOffset write is not atomic, and the clock is advanced from tests while decorators read it.
    private readonly object _gate = new();
    private DateTimeOffset _current;

    public TestDateTimeProvider(DateTimeOffset? initialTime = null)
    {
        _current = initialTime ?? new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }

    public DateTime UtcNow { get { lock (_gate) return _current.UtcDateTime; } }
    public DateTimeOffset OffsetUtcNow { get { lock (_gate) return _current; } }
    public DateOnly Today { get { lock (_gate) return DateOnly.FromDateTime(_current.UtcDateTime); } }

    /// <summary>
    /// Sets the clock to a specific time.
    /// </summary>
    public void SetTime(DateTimeOffset time)
    {
        lock (_gate) _current = time;
    }

    /// <summary>
    /// Advances the clock by the given duration.
    /// </summary>
    public void Advance(TimeSpan duration)
    {
        lock (_gate) _current = _current.Add(duration);
    }
}
