using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using FluentAssertions;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-1169 (reported by Latent): the closed Birko ComboBox showed the chosen item's ToString(), because its selection
/// presenter had no ContentTemplate; an ItemTemplate reached the drop-down rows only.
/// </summary>
public class Task1169ComboBoxSelectionTemplateTests
{
    public sealed record Theme(string Key, string Label);

    [AvaloniaFact]
    public void The_closed_box_renders_the_selected_item_with_the_item_template()
    {
        var combo = new ComboBox
        {
            Width = 220,
            ItemsSource = new[] { new Theme("dark", "Dark"), new Theme("light", "Light") },
            ItemTemplate = new FuncDataTemplate<Theme>((t, _) => new TextBlock { Text = t?.Label }),
            SelectedIndex = 0,
        };
        var w = new Window { Content = new Border { Background = Brushes.White, Padding = new Thickness(24), Child = combo }, Width = 320, Height = 160 };
        w.Show();
        FocusRingTests.Settle();

        var shown = combo.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.FindAncestorOfType<global::Avalonia.Controls.Primitives.Popup>() == null)
            .Select(t => t.Text).ToList();

        shown.Should().Contain("Dark");
        shown.Should().NotContain(s => s != null && s.Contains("Theme {"), "the record's ToString() must not show in the closed box");
        w.Close();
    }
}
