using System;
using System.Collections.Generic;

namespace Birko.VersionControl.Git
{
    /// <summary>Settings of <see cref="GitService"/>.</summary>
    public sealed class GitServiceOptions
    {
        /// <summary>The git executable, resolved through PATH.</summary>
        public string GitExecutable { get; init; } = "git";

        /// <summary>How long one git command may run before it is killed.</summary>
        public TimeSpan CommandTimeout { get; init; } = TimeSpan.FromMinutes(2);

        /// <summary>The branch <c>InitAsync</c> creates and the default merge / diff target.</summary>
        public string DefaultBranch { get; init; } = "main";

        /// <summary>Written as the repository's <c>user.name</c> by <c>InitAsync</c>, and the commit author when both are set.</summary>
        public string? AuthorName { get; init; }

        /// <summary>Written as the repository's <c>user.email</c> by <c>InitAsync</c>, and the commit author when both are set.</summary>
        public string? AuthorEmail { get; init; }

        /// <summary>
        /// The identity every commit and merge commit is made as (TASK-1091, for DraCode, whose server user has no git
        /// config, so every commit failed with "Committer identity unknown"). Used when both are set, otherwise
        /// <see cref="AuthorName"/> / <see cref="AuthorEmail"/> when both of those are; with neither, git's own config
        /// decides, as before. When set it always applies, over any <c>user.name</c> / <c>user.email</c> the machine or
        /// the repository has. A commit's author passed to <c>CommitAsync</c> stays that commit's author.
        /// </summary>
        public string? CommitterName { get; init; }

        /// <inheritdoc cref="CommitterName"/>
        public string? CommitterEmail { get; init; }

        /// <summary>
        /// When true, <c>MergeAsync</c> (and so <c>GitMergeTool</c>) merges with uncommitted changes in the working tree and
        /// lets git judge them (TASK-1051, for DraCode, whose project folders always hold changing tracked files): unrelated
        /// changes are left as they are, and when the checkout of the target or the merge would overwrite one, git refuses
        /// before changing anything and <c>MergeAsync</c> throws <see cref="GitCommandException"/> with git's message.
        /// Off by default: a dirty working tree is refused with <see cref="InvalidOperationException"/>.
        /// </summary>
        public bool MergeWithLocalChanges { get; init; }
    }

    /// <summary>A git command that exited with an error.</summary>
    public sealed class GitCommandException : Exception
    {
        public GitCommandException(IReadOnlyList<string> arguments, int exitCode, string standardError)
            : base($"git {string.Join(' ', arguments)} failed ({exitCode}): {standardError}")
        {
            Arguments = arguments;
            ExitCode = exitCode;
            StandardError = standardError;
        }

        public IReadOnlyList<string> Arguments { get; }
        public int ExitCode { get; }
        public string StandardError { get; }
    }

    /// <summary>The outcome of <see cref="GitService.CommitAsync"/>; a failure throws.</summary>
    public enum CommitOutcome
    {
        Committed,
        /// <summary>Nothing was staged, so no commit was made.</summary>
        NoChanges,
    }

    /// <summary>One line of <c>git status --porcelain</c>: the index and working-tree states and the path.</summary>
    public sealed record GitStatusEntry(string Path, char Index, char WorkTree)
    {
        public bool IsUntracked => Index == '?';
        public bool IsStaged => Index is not (' ' or '?' or '!');
    }

    public sealed record GitCommit(string Sha, string Subject, string Author, DateTimeOffset Date);

    public sealed record GitBranchDiff(string Diff, string Stat, int FilesChanged);

    /// <param name="CommitsToMerge">Commits on the source the target does not have.</param>
    /// <param name="Conflicts">The paths that would conflict; empty when <paramref name="CanMerge"/>.</param>
    public sealed record GitMergeCheck(bool CanMerge, bool CanFastForward, int CommitsToMerge, IReadOnlyList<string> Conflicts);

    public sealed record GitMergeResult(bool Merged, string? MergeCommitSha, IReadOnlyList<string> Conflicts);

    /// <summary>
    /// One local branch against the base (TASK-1049): <paramref name="Ahead"/> commits the base does not have,
    /// <paramref name="Behind"/> commits it lacks from the base, and its last commit.
    /// </summary>
    public sealed record GitBranchSummary(string Name, int Ahead, int Behind, string LastCommitSha, string LastCommitSubject,
        DateTimeOffset LastCommitDate);

    /// <summary>How a file changed on a branch, from <c>git diff --name-status</c>.</summary>
    public enum GitFileChangeStatus
    {
        Added,
        Modified,
        Deleted,
        Renamed,
        Copied,
        /// <summary>Its type changed (a file became a symlink, or the reverse).</summary>
        TypeChanged,
        /// <summary>A status git reports that none of the above names.</summary>
        Other,
    }

    /// <summary>
    /// One file a branch changed against the merge base (TASK-1049). <paramref name="OldPath"/> is set for a rename or copy.
    /// <paramref name="Added"/> / <paramref name="Deleted"/> are line counts, 0 for a <paramref name="Binary"/> file.
    /// <paramref name="Patch"/> is that file's part of the unified diff; <paramref name="Truncated"/> says it was cut to the
    /// per-file cap or left out because the total cap was reached.
    /// </summary>
    public sealed record GitBranchFileChange(string Path, string? OldPath, GitFileChangeStatus Status, int Added, int Deleted,
        bool Binary, string Patch, bool Truncated);

    /// <summary>
    /// A branch's changes against the merge base with the base, file by file (TASK-1049). <paramref name="Truncated"/> is
    /// true when any file's patch was cut or left out.
    /// </summary>
    public sealed record GitBranchFiles(string Branch, string Base, IReadOnlyList<GitBranchFileChange> Files, bool Truncated);

    /// <summary>
    /// What <see cref="Tools.GitMergeTool"/>'s after-merge hook is told (TASK-1049): the project (null when the tool resolves
    /// no project), the merged branch, the branch it was merged into, the merge commit and the repository path.
    /// </summary>
    public sealed record GitMerged(string? Project, string Branch, string Target, string? MergeCommitSha, string RepositoryPath);
}
