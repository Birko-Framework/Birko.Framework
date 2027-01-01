"""TASK-300 (the user's decision): a commit that closes a task must carry the convention gate's record.

PreToolUse hook on Bash. It does nothing unless the command runs `git commit`. Then, for every task file under
Birko.Framework/tasks that differs from HEAD (staged or not) and whose status moves to `done`, it requires either
  Convention gate: <what ran and its result>        written when /verify-conventions (and its Birko extension) ran
  Convention gate skipped: <reason>                 the deliberate, recorded opt-out
and denies the commit naming the tasks that carry neither. It checks the RECORD only: the checks themselves stay in the
verify-conventions skills, which a hook cannot run (criterion 4: no second implementation of the rule list).

Measured before building it: since TASK-267, 39 of 762 closed tasks recorded a gate run, and none of the 68 from
TASK-1100 on. A skill instruction alone did not make the gate run.
"""
import json, os, re, subprocess, sys

COMMIT = re.compile(r"(^|[\s;&|(])git(\s+-C\s+\S+)?(\s+-c\s+\S+)*\s+commit(\s|$)")
TASK = re.compile(r"^Birko\.Framework/tasks/.*TASK-\d+[^/]*\.md$")
RECORD = re.compile(r"^Convention gate: \S", re.M)
OPT_OUT = re.compile(r"^Convention gate skipped: \S", re.M)
STATUS = re.compile(r"^status:\s*(\S+)", re.M)


def git(root, *args):
    return subprocess.run(["git", "-C", root, *args], capture_output=True, text=True, encoding="utf-8")


def status_of(text):
    m = STATUS.search(text or "")
    return m.group(1) if m else None


def check(payload, project):
    """The deny reason for this tool call, or None to let it run."""
    command = (payload.get("tool_input") or {}).get("command") or ""
    if not COMMIT.search(command):
        return None
    top = git(project, "rev-parse", "--show-toplevel")
    if top.returncode != 0:
        return None
    root = top.stdout.strip()

    changed = git(root, "diff", "--name-only", "HEAD", "--", "Birko.Framework/tasks")
    untracked = git(root, "ls-files", "--others", "--exclude-standard", "--", "Birko.Framework/tasks")
    paths = {p for p in (changed.stdout + "\n" + untracked.stdout).splitlines() if TASK.match(p)}

    missing = []
    for path in sorted(paths):
        try:
            with open(os.path.join(root, path), encoding="utf-8") as f:
                now = f.read()
        except OSError:
            continue  # deleted: nothing to close
        if status_of(now) != "done":
            continue
        before = git(root, "show", f"HEAD:{path}")
        if before.returncode == 0 and status_of(before.stdout) == "done":
            continue  # already done at HEAD: this commit does not close it
        if RECORD.search(now) or OPT_OUT.search(now):
            continue
        missing.append(re.search(r"TASK-\d+", path).group(0))

    if not missing:
        return None
    return (
        f"Commit blocked (TASK-300): {', '.join(missing)} move(s) to status: done without the convention gate's record. "
        "Run /verify-conventions on the diff (it hands off to verify-birko-conventions) and add a line "
        "'Convention gate: <result>' to each task file, or, to skip it deliberately, "
        "'Convention gate skipped: <reason>'."
    )


def main():
    try:
        payload = json.load(sys.stdin)
    except Exception:
        return 0
    project = os.environ.get("CLAUDE_PROJECT_DIR") or payload.get("cwd") or os.getcwd()
    reason = check(payload, project)
    if reason:
        print(json.dumps({"hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "permissionDecision": "deny",
            "permissionDecisionReason": reason,
        }}))
    return 0


def self_test():
    """Every path, in a throwaway repo with this repo's layout. Run by the helper-scripts workflow."""
    import tempfile
    commit = {"tool_input": {"command": "git commit -q -m x -- $files"}}
    with tempfile.TemporaryDirectory() as root:
        run = lambda *a: subprocess.run(["git", "-C", root, *a], check=True, capture_output=True)
        run("init", "-q"); run("config", "user.email", "t@t"); run("config", "user.name", "t")
        tasks = os.path.join(root, "Birko.Framework", "tasks", "_loose")
        os.makedirs(tasks)
        task = os.path.join(tasks, "TASK-1-probe.md")
        write = lambda status, body="": open(task, "w", encoding="utf-8").write(f"---\nid: TASK-1\nstatus: {status}\n---\n\n# probe\n{body}")
        write("todo"); run("add", "-A"); run("commit", "-q", "-m", "todo")
        cases = [
            ("done without a record is denied", "done", "", commit, True),
            ("done with a record is allowed", "done", "\nConvention gate: clean\n", commit, False),
            ("done with a reasoned opt-out is allowed", "done", "\nConvention gate skipped: task file only\n", commit, False),
            ("an opt-out without a reason is denied", "done", "\nConvention gate skipped: \n", commit, True),
            ("a task still todo is allowed", "todo", "\nnote\n", commit, False),
            ("a command that is not a commit is allowed", "done", "", {"tool_input": {"command": "git status"}}, False),
        ]
        failed = 0
        for name, status, body, payload, denied in cases:
            write(status, body)
            got = check(payload, root) is not None
            print(("ok   " if got == denied else "FAIL ") + name)
            failed += got != denied
        write("done", "\nConvention gate: clean\n"); run("add", "-A"); run("commit", "-q", "-m", "done")
        write("done", "\nConvention gate: clean\nlater edit, record removed\n".replace("Convention gate: clean\n", ""))
        got = check(commit, root) is not None
        print(("ok   " if not got else "FAIL ") + "a task already done at HEAD is not re-checked")
        failed += got
    print(f"self-test: {'passed' if not failed else f'{failed} FAILED'}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(self_test() if "--self-test" in sys.argv else main())
