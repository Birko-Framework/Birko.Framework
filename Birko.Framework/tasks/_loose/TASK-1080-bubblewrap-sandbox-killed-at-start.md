---
id: TASK-1080
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: []
blocks: []
related: [TASK-1076]
findings: [FIELD-1080]
pr: null
github-issue: null
jira-key: null
---

# A command in the bubblewrap sandbox is sometimes killed (exit 137) as it starts

## Context

build-and-test run 48941827019 (commit `cc57859d`, 2026-12-12), Linux runner:
`Task1076BubblewrapLinuxTests.A_writable_bind_is_writable_and_the_write_reaches_the_host` failed with
`Expected result.ExitCode to be 0, but found 137` (SIGKILL), empty stderr, the whole test 0.1 s. The command was
`echo written > out.txt && pwd` in a writable bind. The test passed on every earlier push since TASK-1076
(`91b098df` … `81aac936`), and the other sandbox tests passed in the same run: intermittent.

For DraCode (TASK-245) this is an agent's sandboxed command dying at random.

## Cause (reproduced 2026-12-12)

`BubblewrapSandbox` passes `--die-with-parent`, which is `prctl(PR_SET_PDEATHSIG, SIGKILL)`. The kernel sends that
signal when the parent **thread** that created the process exits, not only when the parent process does. .NET forks
the child from the thread that calls `Process.Start`; if that is a thread that ends soon after (a thread-pool thread
retiring), the sandboxed command is killed at once.

## Acceptance criteria

- [x] The hypothesis is reproduced on Linux, or falsified and recorded, before anything is changed.
- [x] If reproduced: the sandbox no longer depends on the starting thread's lifetime, and a parent that dies still
      takes the sandbox with it (or the gap is recorded as the user's decision).
- [x] A regression test that fails with the old runner.

## Human test plan

N/A — covered by automated tests on the Linux runner.

## Reproduction (Linux container, `mcr.microsoft.com/dotnet/sdk:10.0` privileged, bubblewrap 0.9.0)

A small program started `bwrap --ro-bind / / [--die-with-parent] -- sh -c "sleep 0.3; echo ok"` from a new thread,
50 times per variant:

| `--die-with-parent` | starting thread | killed (137) |
|---|---|---|
| yes | exits at once | 1/50 (it races bwrap's `prctl`: CI's case) |
| yes | exits after 100 ms | **50/50** |
| no | exits after 100 ms | 0/50 |
| yes | stays alive | 0/50 |

## Done (2026-12-12)

`ProcessRunner` starts every child from one dedicated background thread (`Spawner`) that lives as long as the
process, so a parent-death signal fires only when the process ends, which is what `--die-with-parent` is for; the
sandbox still dies with its host. A start failure is passed back to the caller as before. The sandbox's argument list
is unchanged.

Regression test `Task1076BubblewrapLinuxTests.A_sandbox_started_from_a_thread_that_exits_keeps_running`: runs the
sandbox from a thread that ends 150 ms in; on Linux it fails with the old runner and passes with the fix. With the fix
the sandbox tests passed 20 of 20 runs; on Linux the AI (108) and Helpers (139) suites pass, on Windows the Helpers
(140), AI (108) and VersionControl.Git (43) suites.

