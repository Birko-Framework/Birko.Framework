#!/usr/bin/env dotnet
// spec-coverage — lists, or checks, every tracked file that no spec area covers and the map does not ignore (TASK-142).
//
// Run:  dotnet run spec-coverage.cs              list the unmapped files (exit 0)
//       dotnet run spec-coverage.cs -- --check   exit 1 when any file is unmapped, naming each
//
// Run from Birko.Framework/ (or anywhere below the repo root: it walks up to docs/specs/.map.yml).
//
// WHY: a /specs regen diff is a fix's evidence and an unintended-change detector, but over a file no area reaches it is
// neither: a clean diff reads "nothing changed" when it means "nothing was looked at". Three fixes landed that way
// (TASK-109, TASK-110, and SH-H040's SSE authentication gate, TASK-312). The user decided (TASK-142, 2027-01-02) that CI
// fails on an unmapped file, rather than a report someone must read or a periodic sweep.
//
// THE RULE IS THE SPECS SKILL'S, NOT A NEW ONE: every file git tracks is matched by some area's `sources:` or by
// `ignore:`, with `.gitignore`, `.gitattributes` and `.editorconfig` skipped. The globs are matched BY GIT as `:(glob)`
// pathspecs, resolved from this directory, exactly as spec-links.cs and /specs match them, so the three cannot disagree
// about what a glob reaches. A deliberate exclusion belongs in `ignore:` with its reason, as the map's header asks.

using System.Diagnostics;
using System.Text.RegularExpressions;

var check = args.Contains("--check");

var framework = FindFramework(Directory.GetCurrentDirectory())
    ?? FailValue<string>("Cannot find docs/specs/.map.yml above the current directory. Run from Birko.Framework/.");
var map = Path.Combine(framework, "docs", "specs", ".map.yml");
var (areaGlobs, ignoreGlobs) = ReadMap(map);
if (areaGlobs.Count == 0) Fail("The map has no area sources: refusing to report every file as unmapped.");
if (ignoreGlobs.Count == 0) Fail("The map has no ignore entries: it cannot be this map.");

var tracked = GitLsFiles(framework, new List<string> { "../**" }).ToHashSet(StringComparer.Ordinal);
var covered = new HashSet<string>(StringComparer.Ordinal);
foreach (var chunk in areaGlobs.Chunk(200)) covered.UnionWith(GitLsFiles(framework, chunk.ToList()));
foreach (var chunk in ignoreGlobs.Chunk(200)) covered.UnionWith(GitLsFiles(framework, chunk.ToList()));

var skipped = new HashSet<string>(StringComparer.Ordinal) { ".gitignore", ".gitattributes", ".editorconfig" };
var unmapped = tracked.Where(f => !covered.Contains(f) && !skipped.Contains(Path.GetFileName(f)))
    .OrderBy(f => f, StringComparer.Ordinal).ToList();

Console.WriteLine($"area globs: {areaGlobs.Count}, ignore globs: {ignoreGlobs.Count}, tracked: {tracked.Count}, unmapped: {unmapped.Count}");
foreach (var f in unmapped) Console.WriteLine($"  {f}");
if (check && unmapped.Count > 0)
{
    Console.Error.WriteLine(
        $"spec-coverage: {unmapped.Count} tracked file(s) are matched by no spec area and no ignore entry in " +
        "docs/specs/.map.yml. Add each to the area whose behaviour it carries, or to ignore: with the reason (TASK-142).");
    Environment.Exit(1);
}

static (List<string> Areas, List<string> Ignore) ReadMap(string mapPath)
{
    // The map is hand-edited YAML of a fixed shape. Parsed by its shape, as spec-links.cs parses it, so the script needs
    // no package: `areas:` holds `- name:` entries with `sources:` lists, and `ignore:` is a top-level list.
    var areas = new List<string>();
    var ignore = new List<string>();
    var section = "";
    var inSources = false;
    foreach (var raw in File.ReadLines(mapPath))
    {
        var line = StripComment(raw);
        if (line.Trim().Length == 0) continue;
        if (!char.IsWhiteSpace(line[0])) { section = line.Split(':')[0]; inSources = false; continue; }
        var t = line.Trim();
        if (section == "ignore")
        {
            if (t.StartsWith("- ", StringComparison.Ordinal)) ignore.Add(t[2..].Trim().Trim('"', '\''));
            continue;
        }
        if (section != "areas") continue;
        if (Regex.IsMatch(t, @"^- name:")) { inSources = false; continue; }
        if (t.StartsWith("sources:", StringComparison.Ordinal)) { inSources = true; continue; }
        if (Regex.IsMatch(t, @"^[a-z-]+:")) { inSources = false; continue; }
        if (inSources && t.StartsWith("- ", StringComparison.Ordinal)) areas.Add(t[2..].Trim().Trim('"', '\''));
    }
    return (areas, ignore);
}

static string StripComment(string line)
{
    var i = line.IndexOf(" #", StringComparison.Ordinal);
    if (line.TrimStart().StartsWith('#')) return "";
    return i >= 0 ? line[..i] : line;
}

static IEnumerable<string> GitLsFiles(string cwd, List<string> globs)
{
    var psi = new ProcessStartInfo("git") { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true };
    psi.ArgumentList.Add("ls-files"); psi.ArgumentList.Add("-z"); psi.ArgumentList.Add("--full-name"); psi.ArgumentList.Add("--");
    foreach (var g in globs) psi.ArgumentList.Add(":(glob)" + g);
    using var p = Process.Start(psi)!;
    var output = p.StandardOutput.ReadToEnd();
    var error = p.StandardError.ReadToEnd();
    p.WaitForExit();
    if (p.ExitCode != 0) Fail($"git ls-files failed: {error.Trim()}");
    return output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
}

static string? FindFramework(string from)
{
    for (var d = new DirectoryInfo(from); d != null; d = d.Parent)
    {
        if (File.Exists(Path.Combine(d.FullName, "docs", "specs", ".map.yml"))) return d.FullName;
        var nested = Path.Combine(d.FullName, "Birko.Framework");
        if (File.Exists(Path.Combine(nested, "docs", "specs", ".map.yml"))) return nested;
    }
    return null;
}

static T FailValue<T>(string message) { Console.Error.WriteLine($"spec-coverage: {message}"); Environment.Exit(2); return default!; }
static void Fail(string message) => FailValue<int>(message);
