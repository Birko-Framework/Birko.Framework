using System;
using System.Diagnostics;
using System.IO;
using Birko.Helpers;
using Birko.Tests.Shared;
using FluentAssertions;
using Xunit;

namespace Birko.Helpers.Tests;

/// <summary>
/// TASK-1106 (found by TASK-1101's review; the user's decision, on measurement): <see cref="PathHelper.IsUnderDirectory"/>
/// and <see cref="PathHelper.IsPathSafe(string, string)"/> compared paths ignoring case everywhere, so on Linux '/home/u/WS'
/// passed as inside '/home/u/ws', a different directory, for every AI file tool and every <see cref="PathValidator"/> check.
/// Case is now decided by the disk (<see cref="PathHelper.IsSameEntry"/>): measured right on Windows NTFS, a Windows folder
/// made case-sensitive, Linux ext4 and tmpfs.
/// </summary>
public sealed class Task1106PathCaseTests : IDisposable
{
    private readonly string _root = TestTempDirectory.Create("task1106-case");
    private readonly string _workspace;

    public Task1106PathCaseTests() => _workspace = Directory.CreateDirectory(Path.Combine(_root, "ws")).FullName;

    public void Dispose() => TestTempDirectory.Delete(_root);

    // Whether this volume folds case: 'WS' opens the workspace without being a directory of its own.
    private bool Folds() => Directory.Exists(Path.Combine(_root, "WS"));

    [Fact]
    public void The_same_spelling_is_always_inside_and_a_sibling_prefix_never()
    {
        PathHelper.IsUnderDirectory(Path.Combine(_workspace, "a.txt"), _workspace).Should().BeTrue();
        PathHelper.IsUnderDirectory(_workspace + "-evil", _workspace).Should().BeFalse();
    }

    [Fact]
    public void The_workspace_spelled_in_other_case_is_inside_exactly_when_the_volume_folds_case()
    {
        var otherCase = Path.Combine(_root, "WS", "a.txt");

        PathHelper.IsUnderDirectory(otherCase, _workspace).Should().Be(Folds(),
            "on a case-insensitive volume 'WS' is the workspace; on a case-sensitive one it names nothing there");
    }

    [Fact]
    public void A_sibling_differing_only_in_case_is_outside_where_it_is_its_own_directory()
    {
        if (Folds()) return; // a case-insensitive volume: 'WS' is the workspace itself
        var sibling = Directory.CreateDirectory(Path.Combine(_root, "WS")).FullName;
        File.WriteAllText(Path.Combine(sibling, "secret.txt"), "x");

        PathHelper.IsUnderDirectory(Path.Combine(sibling, "secret.txt"), _workspace).Should().BeFalse();
        PathHelper.IsPathSafe(Path.Combine(sibling, "secret.txt"), _workspace).Should().BeFalse();
        PathHelper.IsPathSafe(Path.Combine(_workspace, "mine.txt"), _workspace).Should().BeTrue();
        PathHelper.IsSameEntry(sibling, _workspace).Should().BeFalse();
    }

    [Fact]
    public void PathValidator_judges_a_case_variant_path_by_the_same_rule()
    {
        var act = () => PathValidator.ValidatePath(_workspace, "secret.txt", Path.Combine(_root, "WS", "secret.txt"));

        if (Folds()) act.Should().NotThrow("'WS' is the base directory itself on this volume");
        else act.Should().Throw<ArgumentException>("'WS' is another directory than 'ws'").WithMessage("*traversal*");
    }

    // Review: a root was trimmed on one side only, so '/' was not inside '/'.
    [Fact]
    public void A_file_system_root_is_inside_itself()
    {
        var root = Path.GetPathRoot(_workspace)!;

        PathHelper.IsUnderDirectory(root, root).Should().BeTrue();
        PathHelper.IsUnderDirectory(_workspace, root).Should().BeTrue();
    }

    // Reviews: one spelling existing proves two entries; neither existing (a folder not made yet) asks the nearest folder
    // that exists whether it folds case, which a new folder inherits.
    [Fact]
    public void One_spelling_existing_is_two_entries_and_neither_asks_the_nearest_folder()
    {
        var missing = Path.Combine(_root, "notyet");
        PathHelper.IsUnderDirectory(Path.Combine(_root, "NOTYET", "x"), missing).Should().Be(PathHelper.FoldsCase(_root),
            "neither spelling exists: the folder they would be made in decides");
        PathHelper.FoldsCase(_root).Should().Be(Folds());

        if (Folds()) return;
        PathHelper.IsSameEntry(Path.Combine(_root, "WS"), _workspace).Should().BeFalse("'ws' exists, 'WS' does not: two entries");
    }

    [Fact]
    public void A_name_with_a_backslash_matches_itself_on_linux()
    {
        if (!OperatingSystem.IsLinux()) return;
        var lower = Directory.CreateDirectory(Path.Combine(_root, "a\\b")).FullName;
        var upper = Directory.CreateDirectory(Path.Combine(_root, "A\\B")).FullName;

        PathHelper.IsSameEntry(upper, lower).Should().BeFalse("two folders, each listed under its own name");
    }

    [Fact]
    public void An_empty_directory_contains_nothing()
        => PathHelper.IsUnderDirectory(_workspace, "").Should().BeFalse();

    // Review: a listing that found neither spelling (a trailing dot Windows drops, a short name) read as "the same".
    [Fact]
    public void A_listing_that_finds_neither_spelling_is_not_evidence()
    {
        if (!OperatingSystem.IsWindows()) return;
        PathHelper.IsSameEntry(_workspace + ".", _workspace.ToUpperInvariant() + ".").Should().BeFalse();
    }

    // Reviews: an empty folder cannot say whether it folds case, and its parent may follow another rule (a folder made
    // case-sensitive under a folding drive), so it is unknown, and both kinds of caller refuse.
    [Fact]
    public void An_empty_folder_cannot_say_and_both_kinds_of_caller_refuse()
    {
        var empty = Directory.CreateDirectory(Path.Combine(_root, "empty")).FullName;
        var path = Path.Combine(empty, "NEW", "x");
        var directory = Path.Combine(empty, "new");

        PathHelper.FoldsCase(empty).Should().BeFalse("unknown reads as no");
        PathHelper.IsUnderDirectory(path, directory).Should().BeFalse("an allow check refuses when unsure");
        PathHelper.IsUnderDirectory(path, directory, whenUnsure: true).Should().BeTrue("a guard refuses when unsure");
    }

    // A pin: a review said the wildcard fallback skipped hidden entries; measured, it did not (both dot-names listed).
    [Fact]
    public void A_hidden_wildcard_named_sibling_is_not_the_same_folder()
    {
        if (!OperatingSystem.IsLinux()) return;
        var lower = Directory.CreateDirectory(Path.Combine(_root, ".w?s")).FullName;
        var upper = Directory.CreateDirectory(Path.Combine(_root, ".W?s")).FullName;
        Directory.CreateDirectory(Path.Combine(_root, "other"));

        PathHelper.IsUnderDirectory(Path.Combine(upper, "secret"), lower).Should().BeFalse();
    }

    // Review: when the disk cannot say (both spellings open, the listing finds neither), each caller chooses: an allow
    // check says "not inside", a guard says "inside"; both refuse.
    [Fact]
    public void When_the_disk_cannot_say_the_caller_chooses()
    {
        if (!OperatingSystem.IsWindows()) return;
        var a = _workspace + ".";
        var b = _workspace.ToUpperInvariant() + ".";

        PathHelper.IsUnderDirectory(a, b).Should().BeFalse("an allow check refuses when unsure");
        PathHelper.IsUnderDirectory(a, b, whenUnsure: true).Should().BeTrue("a guard refuses when unsure");
    }

    // Review: a drive root written with the other separator stopped containing its paths.
    [Fact]
    public void A_root_written_with_either_separator_contains_its_paths()
    {
        if (!OperatingSystem.IsWindows()) return;
        var drive = _workspace[..2];

        PathHelper.IsUnderDirectory(drive + "\\x", drive + "/").Should().BeTrue();
        PathHelper.IsUnderDirectory(drive + "/x", drive + "\\").Should().BeTrue();
    }

    [Fact]
    public void A_drive_letter_is_case_insensitive()
    {
        if (!OperatingSystem.IsWindows()) return;
        var lowerDrive = char.ToLowerInvariant(_workspace[0]) + _workspace[1..];
        var upperDrive = char.ToUpperInvariant(_workspace[0]) + _workspace[1..];

        PathHelper.IsUnderDirectory(Path.Combine(lowerDrive, "a.txt"), upperDrive).Should().BeTrue();
    }

    /// <summary>
    /// A Windows folder made case-sensitive (fsutil, as WSL does): there 'WS' and 'ws' are two folders, which a fixed
    /// "ignore case on Windows" rule got wrong. Runs where fsutil may set the attribute.
    /// </summary>
    [Fact]
    public void A_case_sensitive_windows_folder_is_judged_by_its_own_rule()
    {
        if (!OperatingSystem.IsWindows()) return;
        var folder = Directory.CreateDirectory(Path.Combine(_root, "cs")).FullName;
        var fsutil = Process.Start(new ProcessStartInfo("fsutil.exe", $"file setCaseSensitiveInfo \"{folder}\" enable")
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
        fsutil.WaitForExit();
        if (fsutil.ExitCode != 0) return; // not allowed to set it here
        try
        {
            var ws = Directory.CreateDirectory(Path.Combine(folder, "ws")).FullName;
            var other = Directory.CreateDirectory(Path.Combine(folder, "WS")).FullName;

            PathHelper.IsUnderDirectory(Path.Combine(other, "x"), ws).Should().BeFalse("two folders in a case-sensitive folder");
            PathHelper.FoldsCase(folder).Should().BeFalse("a case-sensitive folder does not fold");
            PathHelper.IsUnderDirectory(Path.Combine(folder, "OUT", "f.txt"), Path.Combine(folder, "out")).Should().BeFalse(
                "neither 'out' nor 'OUT' exists yet, and this folder would make them two folders");
        }
        finally
        {
            Process.Start(new ProcessStartInfo("fsutil.exe", $"file setCaseSensitiveInfo \"{folder}\" disable") { UseShellExecute = false })!.WaitForExit();
        }
    }
}
