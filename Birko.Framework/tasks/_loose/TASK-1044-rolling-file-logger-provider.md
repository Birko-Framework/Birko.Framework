---
id: TASK-1044
parent: EPIC-019
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# A size-rolling file ILoggerProvider, for DraCode's detached daemon

## Context

Requested by DraCode (session dracode-9f, its TASK-047, daemon mode), 2026-12-02. DraCode's user chose "Birko first"
over a local copy. Birko has no logging provider today (no project, no `ILoggerProvider` anywhere). The daemon runs
detached with no console, so this file is its only log. The request, as sent:

> - An ILoggingBuilder extension (something like AddBirkoRollingFile(path, configure)) writing every log line to one
>   file. The project and naming are yours to pick.
> - Roll by size: when the file passes MaxFileBytes (DraCode will use 10 MB), daemon.log becomes daemon.log.1, .1 becomes
>   .2, and so on, keeping RetainedFiles generations (DraCode: 3). The oldest is deleted. No date-based rolling needed.
> - Safe from many threads. One writer per process. Lines go out promptly, so a crash loses at most the last line or
>   two, and disposing flushes.
> - Respects the usual Logging:LogLevel filtering. Plain text, one line per entry: timestamp (UTC, ISO), level,
>   category, message, then the exception on the following lines.
> - Creates the folder if it is missing. A file it cannot write (locked or no permission) must not crash the host.
>   Report it once, through whatever Birko uses for that, and keep going.
> - Tests: rolling at the limit, generation count, concurrent writers, and a write failure that doesn't throw.

## Acceptance criteria

- [x] A new project (the new-birko-subproject skill: `.shproj`/`.projitems`, CLAUDE.md, README, registrations) with
      `ILoggingBuilder.AddBirkoRollingFile(path, configure)` and options `MaxFileBytes`, `RetainedFiles`
- [x] Size rolling with generation shifting and deletion of the oldest; folder created; UTC ISO line format with the
      exception on following lines; `Logging:LogLevel` filtering honoured (the provider registers under an alias)
- [x] One writer per process, thread-safe; each line flushed promptly; dispose flushes
- [x] A write failure (locked file, no permission) never throws into the host and is reported once (rule 25: the
      reporting channel survives its own failure)
- [x] Tests: rolling at the limit, generation count, concurrent writers, a failing write that does not throw
- [x] DraCode told the project, the API and the commit (7e3456f0); `CLAUDE.md` § Recent Updates names it

## Out of scope

- Date-based rolling, structured (JSON) output, multi-process writers.

## Human test plan

Run by DraCode, in its own repo, against this commit:

1. Start the daemon detached with `AddBirkoRollingFile("logs/daemon.log", o => { o.MaxFileBytes = 20_000; o.RetainedFiles = 3; })`.
   Confirm that `logs/` is created and lines appear in `daemon.log` while the daemon runs (`tail -f` works).
2. Drive enough work to pass 20 KB several times. Confirm that `daemon.log.1` … `.3` appear, that no `.4` ever exists,
   and that the newest lines are in `daemon.log`.
3. Break the file while the daemon runs (Windows: open `daemon.log` exclusively in another process; Linux: `chmod 0`
   it). Confirm the daemon keeps working and one write-failure report appears where `OnWriteError` points. Then restore
   the file and confirm logging resumes.
4. Set `Logging:LogLevel:Default=Warning` and confirm Information lines stop.

## Implementation plan

Drafted 2026-12-02 at pick (the user: "ok", after the recommendation to take it first). A new shared project
`Birko.Logging.File`, group Telemetry, scaffolded per new-birko-subproject. One lock-guarded writer per file per process,
flushing each line. It rolls before a line that would pass the limit and shifts the generations. Failures are caught at
the writer, reported once through `OnWriteError` (else `Trace`), and the report re-arms after a success. The provider
is registered under the alias `BirkoRollingFile`.

## Outcome (2026-12-02)

- Project `Birko.Logging.File`:
  - `AddBirkoRollingFile(path, configure?)`, `RollingFileLoggerOptions` (`Path`, `MaxFileBytes` 10 MB, `RetainedFiles`
    3, `OnWriteError`, `TimeProvider`), and `RollingFileLoggerProvider` (`[ProviderAlias("BirkoRollingFile")]`).
  - Internal: the logger and the writer.
  - Dependency: NuGet `Microsoft.Extensions.Logging` only, versioned or central as Telemetry.OpenTelemetry does it.
- Line: `2026-12-02T08:30:15.123Z INFO  Category: message`, with the exception on the next lines. Scopes are not written.
- One writer per file: a second provider on an open path is refused. Each line is flushed, and the file is opened with
  `FileShare.ReadWrite | Delete` so it can be tailed.
- A failed write (locked, no permission, a folder at the path, a full disk) drops the line, closes the file and is
  reported once. The next write reopens it, and a success re-arms the report. A handler that throws is swallowed
  (rule 25).
- Tests: `RollingFileLoggerTests` (15). The code was written with them, so instead of red first, two mutations were
  checked:
  - Never rolling failed the 4 rolling tests.
  - A failure escaping the writer failed the 4 failure tests.
- Green: 15/15 on Windows and on Linux (the `dotnet/sdk:10.0` container). Birko.Sandbox: 20 verified, 0 failed.
- Registered: `.slnx` (Telemetry and Tests), the workspace, the Sandbox aggregator (Consumers repo, its own commit),
  README, CLAUDE-projects (index and dependency flow), `docs/telemetry.md`, and the spec map (ignored for now, with the
  reason). The spec-links check passes.
- At `verify`: the human test plan above is DraCode's to run, and DraCode was told.
- **Human test passed (2026-12-02, DraCode, run by its session on DraCode's detached daemon, Windows, Birko 7e3456f0):**
  1. Started detached with MaxFileBytes 20000 and RetainedFiles 3. The folder was created and lines appeared as they
     were written.
  2. About 900 requests in three rounds: `daemon.log` stayed under 20 KB, `.1` to `.3` were each about 19.9 KB, there
     was never a `.4`, and the newest lines were in `daemon.log`.
  3. Windows refuses an exclusive open while the writer holds the file, so a byte range was locked instead. 40 requests
     ran meanwhile: the daemon kept answering, their lines were dropped, and `OnWriteError` fired exactly once. After
     the unlock, logging resumed.
  4. `Logging:LogLevel:Default=Warning` stopped the Microsoft.* Information lines, and
     `Logging:BirkoRollingFile:LogLevel:Default=Error` left the file empty.
  Done.
