# Birko.Logging.File

A size-rolling file logger provider for `Microsoft.Extensions.Logging`: one plain-text file, rolled by size, safe from
many threads, and never taking the host down when the file cannot be written.

## Features

- `builder.Logging.AddBirkoRollingFile(path, configure)`
- Rolls when a line would pass `MaxFileBytes`: `app.log` → `app.log.1` → `app.log.2` …, keeping `RetainedFiles`
  generations and deleting the oldest
- One line per entry: UTC ISO timestamp, level, category, message; the exception on the lines after it
- Each line flushed as it is written; the folder created when missing
- `Logging:LogLevel` filtering, plus `Logging:BirkoRollingFile:LogLevel` for this provider alone
- A locked or unwritable file drops the line and is reported once (`OnWriteError`, else `Trace`), and logging continues

## Usage

```csharp
builder.Logging.AddBirkoRollingFile("logs/daemon.log", o =>
{
    o.MaxFileBytes = 10 * 1024 * 1024;
    o.RetainedFiles = 3;
    o.OnWriteError = ex => Console.Error.WriteLine($"log file unavailable: {ex.Message}");
});
```

```text
2026-12-02T08:30:15.123Z INFO  Daemon.Worker: started 3 jobs
2026-12-02T08:30:16.004Z ERROR Daemon.Worker: job failed
System.InvalidOperationException: boom
   at ...
```

## Running tests

```sh
cd tests/Birko.Logging.File.Tests
dotnet test --nologo
```

## License

See the repository's root `LICENSE`.
