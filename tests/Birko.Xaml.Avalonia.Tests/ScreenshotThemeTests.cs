using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Headless.XUnit;
using Birko.Xaml.Avalonia.Theming;
using FluentAssertions;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-1108: a screenshot is compared with a baseline drawn in one theme, and the headless <see cref="Application"/> is
/// shared by every test, so a capture that does not set its theme renders in whatever the previous test left. It
/// passes or fails by test order, with no Birko change. Every capture method sets its theme before its first
/// <c>ScreenshotBaseline.Check</c>, and one that switches away from Light restores it in a <c>finally</c>.
/// </summary>
public class ScreenshotThemeTests
{
    [AvaloniaFact]
    public void A_capture_matches_its_baseline_whatever_theme_the_previous_test_left()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Neon;
        try
        {
            // Without its own theme the equalizer renders in Neon, and slider-equalizer.png (Light) fails.
            new FormFieldTypesTests().Capture_equalizer_screenshot();
        }
        finally
        {
            Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        }
    }

    [Fact]
    public void Every_capture_method_sets_its_theme_before_it_checks()
    {
        var problems = CaptureMethods()
            .SelectMany(m =>
            {
                var issues = new System.Collections.Generic.List<string>();
                var firstCheck = m.Body.IndexOf("ScreenshotBaseline.Check(", System.StringComparison.Ordinal);
                if (!ThemeSet.IsMatch(m.Body[..firstCheck])) issues.Add($"{m.Name}: no theme set before its first Check");
                if (NonLightSet.IsMatch(m.Body) && !m.Body.Contains("finally", System.StringComparison.Ordinal))
                    issues.Add($"{m.Name}: switches away from Light without restoring it in a finally");
                return issues;
            })
            .ToList();

        CaptureMethods().Should().HaveCountGreaterThan(30, "the scan must find the capture methods it is checking");
        problems.Should().BeEmpty(string.Join("\n", problems));
    }

    private static readonly Regex ThemeSet = new(@"RequestedThemeVariant\s*=");
    private static readonly Regex NonLightSet =
        new(@"RequestedThemeVariant\s*=(?!\s*(global::)?(Birko\.Xaml\.Avalonia\.Theming\.)?BirkoThemeVariants\.Light\s*;)");

    private static readonly Regex MethodStart =
        new(@"\n(?<indent>[ \t]*)(public|private|internal|static)[^\n;=]*?(?<name>\w+)\s*\([^)]*\)\s*\n\k<indent>\{");

    private sealed record Method(string Name, string Body);

    private static System.Collections.Generic.IEnumerable<Method> CaptureMethods([CallerFilePath] string here = "")
    {
        var dir = Path.GetDirectoryName(here)!;
        foreach (var file in Directory.GetFiles(dir, "*.cs"))
        {
            var name = Path.GetFileName(file);
            if (name is "ScreenshotBaseline.cs" or "ScreenshotThemeTests.cs") continue;
            var src = File.ReadAllText(file).Replace("\r\n", "\n");
            foreach (Match m in MethodStart.Matches(src))
            {
                int depth = 1, i = m.Index + m.Length;
                int start = i;
                while (depth > 0 && i < src.Length)
                {
                    if (src[i] == '{') depth++;
                    else if (src[i] == '}') depth--;
                    i++;
                }
                var body = src[start..i];
                if (body.Contains("ScreenshotBaseline.Check(", System.StringComparison.Ordinal))
                    yield return new Method($"{name}:{m.Groups["name"].Value}", body);
            }
        }
    }
}
