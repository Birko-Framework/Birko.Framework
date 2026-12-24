using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>
/// TASK-306: every live test class in this suite runs in a database of its own (`LiveDatabase.Dedicated`), never in the
/// run database it would share with ~20 sibling classes running in parallel. Shared, their DDL contended for the same
/// catalogue locks: measured on SQL Server under CPU load, a deadlock victim in 1 of 12 runs (0 of 12 idle). A database per
/// class removes the contention by construction, so this guard pins the shape rather than a rate: a class that builds its
/// settings from `LiveDatabase.Name("MYSQL")` fails here, a deterministic check where a before/after of a few runs could not
/// tell the fix from luck.
/// </summary>
public sealed class Task306DedicatedDatabasePerClassTests
{
    /// <summary>Uses that are deliberate: an admin connection that creates other databases, and the TASK-276 class that
    /// proves it does NOT share the run database's connector, so it must name it.</summary>
    private static readonly string[] Allowed = { "var admin = LiveDatabase.Name(", "SharedDatabase => LiveDatabase.Name(" };

    private static string ProjectRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !dir.GetFiles("*.csproj").Any()) dir = dir.Parent;
        dir.Should().NotBeNull("the test project root must be findable from the test binary");
        return dir!.FullName;
    }

    [Fact]
    public void No_test_class_builds_its_database_from_the_shared_run_name()
    {
        var shared = new Regex(@"LiveDatabase\.Name\(\s*""MYSQL""\s*\)");
        var offenders = Directory.EnumerateFiles(ProjectRoot(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .SelectMany(f => File.ReadAllLines(f).Select((line, i) => (File: Path.GetFileName(f), Line: i + 1, Text: line)))
            .Where(l => shared.IsMatch(l.Text) && !Allowed.Any(a => l.Text.Contains(a)) && !l.Text.TrimStart().StartsWith("///"))
            .Select(l => $"{l.File}:{l.Line}")
            .ToList();

        offenders.Should().BeEmpty("each live class runs in LiveDatabase.Dedicated(\"MYSQL\", \"<class>\") (TASK-306)");
    }

    [Fact]
    public void The_scan_sees_the_suite()
        => Directory.EnumerateFiles(ProjectRoot(), "*LiveTests.cs", SearchOption.AllDirectories).Should().HaveCountGreaterThan(10);
}
