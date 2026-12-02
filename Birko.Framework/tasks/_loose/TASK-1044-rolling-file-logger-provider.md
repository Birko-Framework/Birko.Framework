---
id: TASK-1044
parent: EPIC-019
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] A new project (the new-birko-subproject skill: `.shproj`/`.projitems`, CLAUDE.md, README, registrations) with
      `ILoggingBuilder.AddBirkoRollingFile(path, configure)` and options `MaxFileBytes`, `RetainedFiles`
- [ ] Size rolling with generation shifting and deletion of the oldest; folder created; UTC ISO line format with the
      exception on following lines; `Logging:LogLevel` filtering honoured (the provider registers under an alias)
- [ ] One writer per process, thread-safe; each line flushed promptly; dispose flushes
- [ ] A write failure (locked file, no permission) never throws into the host and is reported once (rule 25: the
      reporting channel survives its own failure)
- [ ] Tests: rolling at the limit, generation count, concurrent writers, a failing write that does not throw
- [ ] DraCode told the project, the API and the commit; `CLAUDE.md` § Recent Updates names it

## Out of scope

- Date-based rolling, structured (JSON) output, multi-process writers.

## Human test plan

To be written at planning: run DraCode's daemon detached with a small `MaxFileBytes`, watch the files roll, lock the file
and confirm the daemon keeps running.

## Implementation plan

_Populated by `/tasks plan TASK-1044` — leave empty until then._
