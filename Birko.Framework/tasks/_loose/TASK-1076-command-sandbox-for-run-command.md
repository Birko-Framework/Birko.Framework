---
id: TASK-1076
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P1
assignee: agent
created: 2026-12-08
depends-on: []
blocks: []
related: [TASK-534]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Commands an agent runs inherit the host's whole environment and see the whole machine

## Context

Asked for by DraCode's session (dracode-f7) for DraCode TASK-245, 2026-12-08 (its user decided the design). Every
`run_command` child inherits the server's environment (JWT secret, master key, provider API keys), and `env` prints
them; and it sees every path the server can. DraCode will give each command a clean environment with a per-project
HOME and TMP, and wrap it in bubblewrap where available.

## Decision (the user's, 2026-12-08)

The sandbox is handed to the `Agent` (`Agent.CommandSandbox`), not put on `AgentOptions`: `AgentOptions` lives in
Birko.AI.Contracts, which is zero-dependency, and the sandbox works on Birko.Helpers' `ProcessRunRequest`. Moving the
request type into the contracts would gain nothing now.

## Acceptance criteria

- [x] `ProcessRunRequest.InheritEnvironment` (default true): when false the child starts with only `Environment`'s
      non-null entries. Test: a variable the parent has is not seen by the child.
- [x] `ICommandSandbox { ProcessRunRequest Prepare(ProcessRunRequest request); }` in Birko.AI; `RunCommandTool` takes an
      optional sandbox and runs what `Prepare` returns; `Agent.CommandSandbox` passes it to the agent's run tool.
- [x] `BubblewrapSandbox : ICommandSandbox` from options (writable and read-only binds, system paths read-only by
      default, fresh /tmp, /dev, /proc, network on or off, `--die-with-parent`, `--new-session`, working directory kept,
      environment passed through, `RawArguments` kept working), and `IsAvailable()` probed once and cached (false on
      Windows or where user namespaces are refused).
- [x] Linux CI tests: a path outside the binds is not visible; a writable bind is writable; network off blocks a
      connect. On Windows `IsAvailable` is false.
- [x] Recent Updates; DraCode told the commit.

## Human test plan

N/A at the framework level: the Linux CI tests exercise bubblewrap; DraCode's TASK-245 has the end-to-end check.

## Progress (2026-12-08)

Built: `ProcessRunRequest.InheritEnvironment` (Birko.Helpers); `ICommandSandbox`, `RunCommandTool(sandbox)` / `.Sandbox`,
`Agent.CommandSandbox` (reaches every RunCommandTool, also after `RebuildTools()`), `BubblewrapSandbox` +
`BubblewrapOptions` (Birko.AI). Found while writing the Linux tests: the fresh `/tmp` was mounted after the binds, which
would have hidden a bound workspace under `/tmp` (bubblewrap mounts in order); it now comes first.

Tests: Birko.Helpers.Tests `Task1076InheritEnvironmentTests` (2: no parent variable reaches the child; inheritance stays
the default), 140/140. Birko.AI.Tests `Task1076CommandSandboxTests` (12: the run tool runs what the sandbox prepared and
the sandbox sees the working directory; the agent's sandbox reaches its run tool after construction and a rebuild; the
exact bwrap argv; network allowed; raw arguments; quoting; not available on Windows) and `Task1076BubblewrapLinuxTests`
(6, Linux: outside path invisible; writable bind writable; read-only bind not writable; network off, only `lo` and a
blocked connect; environment passes through without the parent's; raw arguments under the wrapper), 107/107 on Windows,
where the 6 Linux tests return early. build-and-test installs bubblewrap, allows user namespaces and sets
`BIRKO_REQUIRE_BWRAP=1`, so on the runner they must run. The solution builds; VersionControl.Git 43/43, AI.Agents 86/86.

## Done (2026-12-08)

build-and-test run 48085253669 (commit 91b098df): bubblewrap installed, `bwrap --ro-bind / / true` worked on the
runner, and Birko.AI.Tests passed 107/107 with `BIRKO_REQUIRE_BWRAP=1`, so the six Linux tests ran rather than
returning early. DraCode told; it uses the sandbox on its main (PR 172, its TASK-245/246: a clean environment per
command, bubblewrap where available, the sandbox set on every agent and on its verification steps), suite 1248/1248.
