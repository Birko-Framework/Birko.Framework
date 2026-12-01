using System;
using System.IO;
using Birko.Helpers;
using Birko.Tests.Shared;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Helpers.Tests;

/// <summary>
/// TASK-1038: <see cref="PathHelper.IsPathSafe(string, string)"/> judges a path by where the filesystem takes it, through
/// symlinks and junctions, not by its text. A link inside the workspace pointing outside it was read as safe, and the
/// Birko.AI file tools sandbox an agent with this check.
/// </summary>
/// <remarks>
/// Junctions are Windows-only and need no privilege; symlinks need developer mode or admin on Windows and work anywhere
/// else (CI is Linux). A symlink test that cannot create its link says so in its output: it is the Linux run that covers
/// it. Every target, the "outside" one included, is a temp directory; links are removed before the tree, without
/// recursing, so cleanup never follows a link into its target.
/// </remarks>
public sealed class PathHelperLinkTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly string _root = TestTempDirectory.Create("task1038-links");
    private readonly string _workspace;
    private readonly string _outside;
    private readonly System.Collections.Generic.List<string> _links = new();

    public PathHelperLinkTests(ITestOutputHelper output)
    {
        _output = output;
        _workspace = Directory.CreateDirectory(Path.Combine(_root, "workspace")).FullName;
        _outside = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
        File.WriteAllText(Path.Combine(_outside, "secret.txt"), "secret");
        Directory.CreateDirectory(Path.Combine(_workspace, "inner"));
    }

    public void Dispose()
    {
        foreach (var link in _links)
        {
            try { Directory.Delete(link, recursive: false); } catch { /* best effort; never recurse into a target */ }
        }
        TestTempDirectory.Delete(_root);
    }

    /// <summary>A junction (Windows) at <paramref name="at"/>, or null where junctions do not exist.</summary>
    private string? Junction(string at, string target)
    {
        if (!OperatingSystem.IsWindows()) return null;
        // Only stderr is redirected, and read before waiting, so a full pipe cannot hang the test.
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{at}\" \"{target}\" >NUL")
        {
            RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        using var p = System.Diagnostics.Process.Start(psi)!;
        var error = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException("mklink /J failed: " + error);
        _links.Add(at);
        return at;
    }

    /// <summary>A directory symlink at <paramref name="at"/>, or null where the process may not create one.</summary>
    private string? Symlink(string at, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(at, target);
            _links.Add(at);
            return at;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            _output.WriteLine($"NOT RUN here: cannot create a symlink ({ex.Message}); the Linux CI run covers it.");
            return null;
        }
    }

    private void EachLinkKind(string name, string target, Action<string> check)
    {
        var ran = false;
        if (Junction(Path.Combine(_workspace, name + "_j"), target) is { } junction) { check(junction); ran = true; }
        if (Symlink(Path.Combine(_workspace, name + "_s"), target) is { } symlink) { check(symlink); ran = true; }
        ran.Should().BeTrue("at least one link kind exists on every platform this runs on (a junction on Windows, a symlink elsewhere)");
    }

    [Fact]
    public void A_link_inside_the_workspace_pointing_outside_is_refused()
    {
        EachLinkKind("escape", _outside, link =>
        {
            PathHelper.IsPathSafe(Path.Combine(link, "secret.txt"), _workspace).Should().BeFalse(
                "the path's text is under the workspace, the file it opens is not");
            PathHelper.IsPathSafe(link, _workspace).Should().BeFalse("the link itself resolves outside");
            PathHelper.IsPathSafe(Path.Combine(link, "secret.txt"), _workspace, Array.Empty<string>()).Should().BeFalse();
        });
    }

    [Fact]
    public void A_link_pointing_inside_the_workspace_stays_allowed()
    {
        EachLinkKind("alias", Path.Combine(_workspace, "inner"), link =>
            PathHelper.IsPathSafe(Path.Combine(link, "file.txt"), _workspace).Should().BeTrue());
    }

    [Fact]
    public void A_file_that_does_not_exist_yet_is_judged_by_its_linked_parent()
    {
        EachLinkKind("future", _outside, link =>
            PathHelper.IsPathSafe(Path.Combine(link, "new", "file.txt"), _workspace).Should().BeFalse(
                "a write would create the file in the link's target"));
    }

    [Fact]
    public void Dot_dot_after_a_link_is_not_a_way_back_in_or_out()
    {
        EachLinkKind("hop", _outside, link =>
        {
            // Judged as the OS opens it. Linux resolves link/.. against the link's target, so this is <root>/outside: refused.
            // Windows normalizes the text first, so it is <workspace>\outside\secret.txt, which is inside: allowed, and
            // that is what a read would open.
            PathHelper.IsPathSafe(Path.Combine(link, "..", "outside", "secret.txt"), _workspace)
                .Should().Be(OperatingSystem.IsWindows());
        });
    }

    [Fact]
    public void Dot_dot_after_an_inner_link_is_judged_as_the_OS_applies_it()
    {
        // A link deep inside the workspace: on Windows, ".." is applied to the text before any link is followed, so
        // ws\L\..\..\outside opens <root>\outside, which a links-first resolution would place inside the workspace.
        var deep = Directory.CreateDirectory(Path.Combine(_workspace, "a", "b", "c")).FullName;
        // The answer is what the OS opens. Windows normalizes the text first: <root>\outside\secret.txt, outside, refused.
        // Linux climbs from the link's target a/b/c: <workspace>/a/outside/secret.txt, inside, allowed.
        EachLinkKind("deep", deep, link =>
            PathHelper.IsPathSafe(Path.Combine(link, "..", "..", "outside", "secret.txt"), _workspace)
                .Should().Be(!OperatingSystem.IsWindows()));
    }

    [Fact]
    public void A_link_loop_is_refused_not_followed_forever()
    {
        var a = Path.Combine(_workspace, "loop_a");
        var b = Path.Combine(_workspace, "loop_b");
        var made = OperatingSystem.IsWindows()
            ? Junction(a, b) != null && Junction(b, a) != null
            : Symlink(a, b) != null && Symlink(b, a) != null;
        if (!made) return;

        var resolve = () => PathHelper.ResolveLinks(Path.Combine(a, "x"));
        resolve.Should().Throw<IOException>().WithMessage("*Too many*");
        PathHelper.IsPathSafe(Path.Combine(a, "x"), _workspace).Should().BeFalse("what cannot be resolved is refused");
    }

    [Fact]
    public void A_dangling_link_pointing_outside_is_judged_by_its_target()
    {
        EachLinkKind("dangling", Path.Combine(_outside, "not-yet"), link =>
            PathHelper.IsPathSafe(Path.Combine(link, "file.txt"), _workspace).Should().BeFalse(
                "a write through it would create the target outside"));
    }

    [Fact]
    public void A_relative_link_target_resolves_against_the_links_directory()
    {
        if (OperatingSystem.IsWindows()) return;   // junctions are absolute; the relative case is a symlink, run on Linux
        var link = Path.Combine(_workspace, "rel");
        Directory.CreateSymbolicLink(link, Path.Combine("..", "outside"));
        _links.Add(link);

        PathHelper.ResolveLinks(link).Should().Be(_outside);
        PathHelper.IsPathSafe(Path.Combine(link, "secret.txt"), _workspace).Should().BeFalse();
    }

    [Fact]
    public void An_allowed_external_root_reached_through_a_link_still_works()
    {
        EachLinkKind("shared", _outside, link =>
            PathHelper.IsPathSafe(Path.Combine(link, "secret.txt"), _workspace, new[] { _outside }).Should().BeTrue(
                "the link resolves into an allowed root"));
    }

    [Fact]
    public void A_workspace_that_is_itself_reached_through_a_link_still_contains_its_files()
    {
        var linkedWorkspace = Junction(Path.Combine(_root, "ws_link_j"), _workspace)
            ?? Symlink(Path.Combine(_root, "ws_link_s"), _workspace)
            ?? throw new InvalidOperationException("no link kind available on this platform");

        PathHelper.IsPathSafe(Path.Combine(_workspace, "inner", "a.txt"), linkedWorkspace).Should().BeTrue();
        PathHelper.IsPathSafe(Path.Combine(linkedWorkspace, "inner", "a.txt"), _workspace).Should().BeTrue();
    }

    [Fact]
    public void Ordinary_paths_are_judged_as_before()
    {
        PathHelper.IsPathSafe(Path.Combine(_workspace, "inner", "a.txt"), _workspace).Should().BeTrue();
        PathHelper.IsPathSafe(Path.Combine(_workspace, "..", "outside", "secret.txt"), _workspace).Should().BeFalse();
        PathHelper.IsPathSafe(_workspace + "-sibling", _workspace).Should().BeFalse("a sibling that shares the prefix is not inside");
    }
}
