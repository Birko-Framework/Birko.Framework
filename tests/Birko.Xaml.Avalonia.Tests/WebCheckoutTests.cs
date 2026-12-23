using Birko.Xaml.Avalonia.Tests.Parity;
using FluentAssertions;
using System;
using System.IO;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-1119: Birko.Web's unit tests sit beside the code as <c>*.test.ts</c> (TASK-052), and the parity list must not
/// count them as web pieces: the first one made every parity run fail with "commands/entity-search-provider.test exists
/// on the web but has no row". Built on a throwaway checkout, so it does not depend on what the real one holds.
/// </summary>
public sealed class WebCheckoutTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-webcheckout-" + Guid.NewGuid().ToString("N"));

    public WebCheckoutTests()
    {
        foreach (var f in new[]
        {
            "Birko.Web.Components/src/data/b-stat.ts", "Birko.Web.Components/src/data/b-stat.test.ts",
            "Birko.Web.Components/src/data/b-stat.d.ts",
            "Birko.Web.Shell/src/index.ts", "Birko.Web.Shell/src/commands/entity-search-provider.ts",
            "Birko.Web.Shell/src/commands/entity-search-provider.test.ts", "Birko.Web.Shell/src/modules/route-builder.test.ts",
        })
        {
            var path = Path.Combine(_root, f);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
        }
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Component_names_leave_out_unit_tests_and_declarations() =>
        WebCheckout.ComponentNames(_root).Should().BeEquivalentTo("b-stat");

    [Fact]
    public void Shell_names_leave_out_unit_tests_index_and_declarations() =>
        WebCheckout.ShellNames(_root).Should().BeEquivalentTo("commands/entity-search-provider");
}
