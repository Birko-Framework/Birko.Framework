using System;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Birko.Logging.File;

/// <summary>
/// An <see cref="ILoggerProvider"/> writing every entry to one file that rolls by size (TASK-1044): when a line would take
/// the file past <see cref="RollingFileLoggerOptions.MaxFileBytes"/>, <c>app.log</c> becomes <c>app.log.1</c>, <c>.1</c>
/// becomes <c>.2</c>, and the oldest beyond <see cref="RollingFileLoggerOptions.RetainedFiles"/> is deleted.
/// </summary>
/// <remarks>
/// One writer per file per process: a second provider on a path still open is refused. Each line is flushed as it is
/// written, so a crash loses at most the line in flight; disposing closes the file. A write it cannot make (a locked file,
/// no permission) drops the line and is reported once through <see cref="RollingFileLoggerOptions.OnWriteError"/>, and the
/// host keeps running. Registered with <c>AddBirkoRollingFile</c>; configured under the alias <c>BirkoRollingFile</c>.
/// </remarks>
[ProviderAlias("BirkoRollingFile")]
public sealed class RollingFileLoggerProvider : ILoggerProvider
{
    private readonly RollingFileWriter _writer;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<string, RollingFileLogger> _loggers = new(StringComparer.Ordinal);

    /// <exception cref="ArgumentException">No path.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A non-positive size limit or a negative generation count.</exception>
    /// <exception cref="InvalidOperationException">The file already has a writer in this process.</exception>
    public RollingFileLoggerProvider(RollingFileLoggerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _time = options.TimeProvider;
        _writer = RollingFileWriter.Acquire(options);
    }

    public ILogger CreateLogger(string categoryName)
        => _loggers.GetOrAdd(categoryName ?? "", name => new RollingFileLogger(name, _writer, _time));

    public void Dispose() => _writer.Dispose();
}
