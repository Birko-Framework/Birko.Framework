using System;

namespace Birko.Logging.File;

/// <summary>Options for <see cref="RollingFileLoggerProvider"/> (TASK-1044).</summary>
public sealed class RollingFileLoggerOptions
{
    /// <summary>The log file. Its folder is created when missing. Rolled generations sit beside it as <c>{Path}.1</c> …</summary>
    public string Path { get; set; } = "";

    /// <summary>
    /// The size a file may reach: a line that would take it past this rolls the file first (default 10 MB). A single line
    /// longer than the limit is still written whole, into a fresh file.
    /// </summary>
    public long MaxFileBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>
    /// How many rolled generations are kept (<c>.1</c> newest … <c>.N</c> oldest; default 3). Rolling past it deletes the
    /// oldest. Zero keeps none: a full file is simply started again.
    /// </summary>
    public int RetainedFiles { get; set; } = 3;

    /// <summary>
    /// Told about a write the writer could not make (a locked file, no permission, a full disk), once until a write
    /// succeeds again. The line is dropped and the host keeps running. Null reports through
    /// <see cref="System.Diagnostics.Trace"/>. An exception the handler throws is swallowed (rule 25).
    /// </summary>
    public Action<Exception>? OnWriteError { get; set; }

    /// <summary>The clock the timestamps come from; <see cref="TimeProvider.System"/> by default.</summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Path))
            throw new ArgumentException("A rolling file logger needs a file path.", nameof(Path));
        if (MaxFileBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(MaxFileBytes), MaxFileBytes, "MaxFileBytes must be positive.");
        if (RetainedFiles < 0)
            throw new ArgumentOutOfRangeException(nameof(RetainedFiles), RetainedFiles, "RetainedFiles cannot be negative.");
        ArgumentNullException.ThrowIfNull(TimeProvider, nameof(TimeProvider));
    }
}
