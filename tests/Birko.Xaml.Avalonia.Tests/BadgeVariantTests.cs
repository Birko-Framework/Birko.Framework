using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Birko.Xaml.Avalonia.Theming;
using FluentAssertions;
using System.Linq;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-1118 (the user's decision: a full-hue edge, no glyph) on top of TASK-599's stronger pair: BBadgeDanger and
/// BBadgeWarning paint the badge's own background and text and a 1px border in the theme's full hue, per theme, and
/// keep BBadge's size (the padding gives back what the border takes, as the web's inset ring does).
/// </summary>
public class BadgeVariantTests
{
    private static Application App => Application.Current!;

    private static Color Token(string key, ThemeVariant v) => (Color)App.FindResource(v, key)!;

    private static (ContentControl badge, Border chrome) Show(string themeKey)
    {
        var badge = new ContentControl { Theme = (ControlTheme)App.FindResource(themeKey)!, Content = "Overdue", FontSize = 12 };
        var window = new Window { Content = new StackPanel { Children = { badge } } };
        window.Show();
        badge.ApplyTemplate();
        var chrome = badge.GetVisualDescendants().OfType<Border>().First();
        return (badge, chrome);
    }

    [AvaloniaTheory]
    [InlineData("BBadgeDanger", "BBadgeDangerBg", "BBadgeDangerText", "BBadgeDangerBorder", "Light")]
    [InlineData("BBadgeDanger", "BBadgeDangerBg", "BBadgeDangerText", "BBadgeDangerBorder", "Dark")]
    [InlineData("BBadgeDanger", "BBadgeDangerBg", "BBadgeDangerText", "BBadgeDangerBorder", "Finstat")]
    [InlineData("BBadgeWarning", "BBadgeWarningBg", "BBadgeWarningText", "BBadgeWarningBorder", "Light")]
    [InlineData("BBadgeWarning", "BBadgeWarningBg", "BBadgeWarningText", "BBadgeWarningBorder", "Dark")]
    [InlineData("BBadgeWarning", "BBadgeWarningBg", "BBadgeWarningText", "BBadgeWarningBorder", "Finstat")]
    public void A_status_badge_paints_its_pair_and_a_full_hue_edge_per_theme(string theme, string bg, string fg, string border, string variant)
    {
        var v = variant switch { "Dark" => BirkoThemeVariants.Dark, "Finstat" => BirkoThemeVariants.Finstat, _ => BirkoThemeVariants.Light };
        App.RequestedThemeVariant = v;
        var (badge, chrome) = Show(theme);

        (chrome.Background as ISolidColorBrush)!.Color.Should().Be(Token(bg, v));
        (badge.Foreground as ISolidColorBrush)!.Color.Should().Be(Token(fg, v));
        (chrome.BorderBrush as ISolidColorBrush)!.Color.Should().Be(Token(border, v));
        chrome.BorderThickness.Should().Be(new Thickness(1));
        App.RequestedThemeVariant = BirkoThemeVariants.Light;
    }

    [AvaloniaFact]
    public void The_edge_is_the_theme_full_hue()
    {
        Token("BBadgeDangerBorder", BirkoThemeVariants.Light).Should().Be(Token("BColorDanger", BirkoThemeVariants.Light));
        Token("BBadgeWarningBorder", BirkoThemeVariants.Light).Should().Be(Token("BColorWarning", BirkoThemeVariants.Light));
        Token("BBadgeDangerBorder", BirkoThemeVariants.Finstat).Should().Be(Token("BColorDanger", BirkoThemeVariants.Finstat));
    }

    [AvaloniaFact]
    public void A_status_badge_keeps_the_primary_badge_size_and_the_primary_badge_has_no_edge()
    {
        App.RequestedThemeVariant = BirkoThemeVariants.Light;
        var primary = new ContentControl { Theme = (ControlTheme)App.FindResource("BBadge")!, Content = "Overdue", FontSize = 12 };
        var danger = new ContentControl { Theme = (ControlTheme)App.FindResource("BBadgeDanger")!, Content = "Overdue", FontSize = 12 };
        var window = new Window { Content = new StackPanel { Children = { primary, danger } } };
        window.Show();
        window.UpdateLayout();

        danger.Bounds.Height.Should().Be(primary.Bounds.Height);
        danger.Bounds.Width.Should().Be(primary.Bounds.Width);
        primary.GetVisualDescendants().OfType<Border>().First().BorderThickness.Should().Be(new Thickness(0));
    }
}
