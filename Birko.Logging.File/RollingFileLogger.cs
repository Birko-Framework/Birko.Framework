using System;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Birko.Logging.File;

/// <summary>
/// One category's logger: formats an entry as one line (UTC ISO timestamp, level, category, message) and the exception, if
/// any, on the lines after it, then hands it to the file's single writer. Level filtering is the logging framework's
/// (<c>Logging:LogLevel</c>, or <c>Logging:BirkoRollingFile:LogLevel</c> for this provider alone).
/// </summary>
internal sealed class RollingFileLogger : ILogger
{
    private readonly string _category;
    private readonly RollingFileWriter _writer;
    private readonly TimeProvider _time;

    public RollingFileLogger(string category, RollingFileWriter writer, TimeProvider time)
    {
        _category = category;
        _writer = writer;
        _time = time;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;
        ArgumentNullException.ThrowIfNull(formatter);
        var message = formatter(state, exception);
        if (string.IsNullOrEmpty(message) && exception == null) return;

        var line = new StringBuilder(64 + _category.Length + (message?.Length ?? 0))
            .Append(_time.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture))
            .Append(' ').Append(Level(logLevel))
            .Append(' ').Append(_category)
            .Append(": ").Append(message);
        if (exception != null) line.Append(Environment.NewLine).Append(exception);
        _writer.WriteLine(line.ToString());
    }

    private static string Level(LogLevel level) => level switch
    {
        LogLevel.Trace => "TRACE",
        LogLevel.Debug => "DEBUG",
        LogLevel.Information => "INFO ",
        LogLevel.Warning => "WARN ",
        LogLevel.Error => "ERROR",
        LogLevel.Critical => "CRIT ",
        _ => level.ToString().ToUpperInvariant(),
    };
}
