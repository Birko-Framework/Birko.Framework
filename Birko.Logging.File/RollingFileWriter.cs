using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;

namespace Birko.Logging.File;

/// <summary>
/// The one writer of a log file in this process (TASK-1044): appends whole lines under a lock, flushes each one, and rolls
/// the file by size. A write it cannot make never reaches the caller: the line is dropped and the failure reported once,
/// until a write succeeds again.
/// </summary>
internal sealed class RollingFileWriter : IDisposable
{
    private static readonly ConcurrentDictionary<string, RollingFileWriter> Open =
        new(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly object _gate = new();
    private readonly string _path;
    private readonly long _maxBytes;
    private readonly int _retained;
    private readonly Action<Exception>? _onError;
    private FileStream? _stream;
    private bool _failureReported;
    private bool _disposed;

    private RollingFileWriter(RollingFileLoggerOptions options, string path)
    {
        _path = path;
        _maxBytes = options.MaxFileBytes;
        _retained = options.RetainedFiles;
        _onError = options.OnWriteError;
    }

    /// <summary>The writer for <paramref name="options"/>' path; refused while another one holds it in this process.</summary>
    /// <exception cref="InvalidOperationException">The path already has a writer.</exception>
    public static RollingFileWriter Acquire(RollingFileLoggerOptions options)
    {
        var path = System.IO.Path.GetFullPath(options.Path);
        var writer = new RollingFileWriter(options, path);
        if (!Open.TryAdd(path, writer))
            throw new InvalidOperationException(
                $"'{path}' already has a rolling file logger in this process; one writer per file. Dispose the other first.");
        return writer;
    }

    public void WriteLine(string line)
    {
        var bytes = Utf8.GetBytes(line + Environment.NewLine);
        lock (_gate)
        {
            if (_disposed) return;
            try
            {
                var stream = _stream ??= OpenStream();
                if (stream.Length > 0 && stream.Length + bytes.Length > _maxBytes)
                {
                    stream = Roll();
                }
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
                _failureReported = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                           or System.Security.SecurityException)
            {
                CloseStream();
                Report(ex);
            }
        }
    }

    private FileStream OpenStream()
    {
        var folder = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        // Others may read and tail the file, and a log shipper may move it; only this process writes it.
        return new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
    }

    /// <summary>daemon.log → .1, .1 → .2 …, the oldest kept generation deleted; then a fresh file.</summary>
    private FileStream Roll()
    {
        CloseStream();
        if (_retained == 0)
        {
            System.IO.File.Delete(_path);
        }
        else
        {
            System.IO.File.Delete(Generation(_retained));
            for (var i = _retained - 1; i >= 1; i--)
            {
                if (System.IO.File.Exists(Generation(i))) System.IO.File.Move(Generation(i), Generation(i + 1));
            }
            System.IO.File.Move(_path, Generation(1));
        }
        return _stream = OpenStream();
    }

    private string Generation(int n) => _path + "." + n;

    private void CloseStream()
    {
        try { _stream?.Dispose(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        _stream = null;
    }

    private void Report(Exception ex)
    {
        if (_failureReported) return;
        _failureReported = true;
        try
        {
            if (_onError != null) _onError(ex);
            else System.Diagnostics.Trace.TraceError($"Birko.Logging.File: cannot write '{_path}', lines are dropped until it can: {ex.Message}");
        }
        catch
        {
            // Rule 25: the reporting channel survives its own handler; a logger must never take the host down.
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            CloseStream();
        }
        Open.TryRemove(new System.Collections.Generic.KeyValuePair<string, RollingFileWriter>(_path, this));
    }
}
