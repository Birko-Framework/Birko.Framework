using System.Collections.Generic;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Birko.Xaml.Avalonia.Controls;
using Birko.Xaml.Avalonia.Theming;
using FluentAssertions;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-1151 (FEATURE-015 D19): <see cref="BRating"/>, the desktop twin of the web's <c>b-rating</c>: its value and maximum
/// rules, the radio-group keyboard, pointer picks and hover, read-only and disabled, accessibility, the focus ring and the
/// look (screenshot baselines). Input arrives as real headless keyboard and mouse events at the window.
/// </summary>
public class BRatingTests
{
    private static (Window w, BRating r) Show(BRating rating, global::Avalonia.Styling.ThemeVariant? theme = null)
    {
        Application.Current!.RequestedThemeVariant = theme ?? BirkoThemeVariants.Light;
        var w = new Window { Content = new Border { Background = Brushes.White, Padding = new Thickness(10), Child = rating }, Width = 400, Height = 120 };
        w.Show();
        FocusRingTests.Settle();
        return (w, rating);
    }

    /// <summary>The centre of the 1-based star <paramref name="star"/>, in window coordinates.</summary>
    private static Point Centre(BRating r, Window w, int star) =>
        r.TranslatePoint(new Point((star - 1) * (24 + 2) + 12, 12), w)!.Value;

    private static void Key(Window w, Key key)
    {
        w.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        FocusRingTests.Settle();
    }

    [Fact]
    public void Maximum_and_value_follow_the_web_rules()
    {
        var r = new BRating();
        (r.EffectiveMaximum, r.EffectiveValue).Should().Be((5, 0), "five stars and no rating by default");
        r.Maximum = 0; r.EffectiveMaximum.Should().Be(5, "outside 1-10 is 5");
        r.Maximum = 11; r.EffectiveMaximum.Should().Be(5);
        r.Maximum = 10; r.EffectiveMaximum.Should().Be(10);
        r.Maximum = 5; r.Value = 7;
        r.EffectiveValue.Should().Be(0, "a value above the maximum reads as no rating");
        r.Maximum = 10;
        r.EffectiveValue.Should().Be(7, "kept, so a value set before a larger maximum arrives is not lost (as the web)");
        r.Value = -1; r.EffectiveValue.Should().Be(0);
    }

    [AvaloniaFact]
    public void It_measures_its_stars_from_the_tokens()
    {
        var (w, r) = Show(new BRating());
        r.Bounds.Size.Should().Be(new Size(5 * 24 + 4 * 2, 24), "BSpaceXl stars with BSpace2xs gaps");
        r.StarSize = 16; r.Maximum = 3;
        FocusRingTests.Settle();
        r.Bounds.Size.Should().Be(new Size(3 * 16 + 2 * 2, 16));
        w.Close();
    }

    [AvaloniaFact]
    public void The_keyboard_moves_as_a_radio_group_and_reports_each_pick()
    {
        var (w, r) = Show(new BRating());
        var picks = new List<(int, int)>();
        r.ValueChanged += (_, e) => picks.Add((e.OldValue, e.NewValue));
        r.Focus(NavigationMethod.Tab);

        Key(w, global::Avalonia.Input.Key.Right); r.Value.Should().Be(1, "from no rating, the first");
        Key(w, global::Avalonia.Input.Key.Down); r.Value.Should().Be(2);
        Key(w, global::Avalonia.Input.Key.End); r.Value.Should().Be(5);
        Key(w, global::Avalonia.Input.Key.Right); r.Value.Should().Be(1, "wraps around, as native radios do");
        Key(w, global::Avalonia.Input.Key.Left); r.Value.Should().Be(5, "wraps the other way too");
        Key(w, global::Avalonia.Input.Key.Up); r.Value.Should().Be(4);
        Key(w, global::Avalonia.Input.Key.Home); r.Value.Should().Be(1);
        Key(w, global::Avalonia.Input.Key.Home); // the same value: no pick reported

        picks.Should().Equal((0, 1), (1, 2), (2, 5), (5, 1), (1, 5), (5, 4), (4, 1));
        r.Value = 3;
        picks.Should().HaveCount(7, "a programmatic set raises nothing, as a native input");

        r.Value = 0;
        Key(w, global::Avalonia.Input.Key.Left); r.Value.Should().Be(5, "from no rating, Left takes the last");
        r.Value = 0;
        Key(w, global::Avalonia.Input.Key.Space); r.Value.Should().Be(1, "Space picks the first when nothing is rated");
        w.Close();
    }

    [AvaloniaFact]
    public void A_click_picks_the_star_under_the_pointer_and_the_gap_picks_nothing()
    {
        var (w, r) = Show(new BRating());
        var picks = 0;
        r.ValueChanged += (_, _) => picks++;

        w.MouseDown(Centre(r, w, 3), MouseButton.Left); w.MouseUp(Centre(r, w, 3), MouseButton.Left);
        FocusRingTests.Settle();
        r.Value.Should().Be(3);
        r.IsFocused.Should().BeTrue("a click focuses it");
        r.StarAt(24 + 1).Should().Be(0, "the 2px gap between the first and second star is no star");
        r.StarAt(26 + 12).Should().Be(2);
        r.StarAt(5 * 26).Should().Be(0, "past the last star");
        picks.Should().Be(1);
        w.Close();
    }

    private static void Click(Window w, BRating r, int star)
    {
        w.MouseDown(Centre(r, w, star), MouseButton.Left); w.MouseUp(Centre(r, w, star), MouseButton.Left);
        FocusRingTests.Settle();
    }

    /// <summary>TASK-1175 (for Latent): with AllowClear a click on the current star clears to 0, raising ValueChanged (3 → 0),
    /// and the peer announces "Not rated"; another star still picks; the keys never clear.</summary>
    [AvaloniaFact]
    public void AllowClear_makes_a_click_on_the_current_star_clear_the_rating()
    {
        var (w, r) = Show(new BRating { Value = 3, AllowClear = true });
        var events = new System.Collections.Generic.List<(int Old, int New)>();
        r.ValueChanged += (_, e) => events.Add((e.OldValue, e.NewValue));
        var peer = ControlAutomationPeer.CreatePeerForElement(r);

        Click(w, r, 3);
        r.Value.Should().Be(0);
        events.Should().Equal((3, 0));
        peer.GetName().Should().Be("Not rated");

        Click(w, r, 2);
        r.Value.Should().Be(2, "another star still picks");

        Key(w, global::Avalonia.Input.Key.Space);
        r.Value.Should().Be(2, "Space does not clear; only the click does");
        w.Close();
    }

    /// <summary>TASK-1175: off by default, a click on the current star changes nothing and raises nothing (the web's rule).</summary>
    [AvaloniaFact]
    public void Without_AllowClear_a_click_on_the_current_star_changes_nothing()
    {
        var (w, r) = Show(new BRating { Value = 3 });
        r.AllowClear.Should().BeFalse("off by default");
        var picks = 0;
        r.ValueChanged += (_, _) => picks++;

        Click(w, r, 3);

        r.Value.Should().Be(3);
        picks.Should().Be(0);
        w.Close();
    }

    [AvaloniaFact]
    public void Read_only_and_disabled_take_no_input()
    {
        var (w, r) = Show(new BRating { Value = 2, IsReadOnly = true });
        r.Focusable.Should().BeFalse("read-only has no tab stop, as the web");
        w.MouseDown(Centre(r, w, 4), MouseButton.Left); w.MouseUp(Centre(r, w, 4), MouseButton.Left);
        FocusRingTests.Settle();
        r.Value.Should().Be(2);

        r.IsReadOnly = false;
        r.IsEnabled = false;
        FocusRingTests.Settle();
        w.MouseDown(Centre(r, w, 4), MouseButton.Left); w.MouseUp(Centre(r, w, 4), MouseButton.Left);
        FocusRingTests.Settle();
        r.Value.Should().Be(2, "disabled takes no picks");
        r.IsOperable.Should().BeFalse();
        w.Close();
    }

    [AvaloniaFact]
    public void It_is_announced_as_the_web_announces_it()
    {
        var (w, r) = Show(new BRating { Value = 3 });
        var peer = ControlAutomationPeer.CreatePeerForElement(r);
        peer.GetName().Should().Be("Rated 3 of 5");
        peer.GetAutomationControlType().Should().Be(AutomationControlType.Slider);
        var range = (IRangeValueProvider)peer.GetProvider<IRangeValueProvider>()!;
        (range.Value, range.Maximum, range.IsReadOnly).Should().Be((3, 5, false));
        range.SetValue(4);
        r.Value.Should().Be(4, "assistive technology can pick");

        r.Value = 0;
        peer.GetName().Should().Be("Not rated");
        r.IsReadOnly = true;
        peer.GetAutomationControlType().Should().Be(AutomationControlType.Image, "read-only is an image named by its rating");
        range.IsReadOnly.Should().BeTrue();
        w.Close();
    }

    [AvaloniaFact]
    public void Keyboard_focus_shows_the_Birko_focus_ring()
    {
        var (w, r) = Show(new BRating());
        r.FocusAdorner.Should().NotBeNull("the theme gives it BFocusAdorner, as every focusable Birko control (TASK-103)");
        r.Focus(NavigationMethod.Tab);
        FocusRingTests.Settle();
        r.Classes.Contains(":focus-visible").Should().BeTrue();
        w.Close();
    }

    [AvaloniaFact]
    public void Capture_rating_screenshot()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        var heart = Geometry.Parse("M12 21s-7.5-4.6-9.6-9.2C1 8.7 3 5 6.6 5c2 0 3.5 1.1 4.4 2.6C11.9 6.1 13.4 5 15.4 5 19 5 21 8.7 19.6 11.8 17.5 16.4 12 21 12 21z");
        var panel = new StackPanel
        {
            Spacing = 10, Margin = new Thickness(16),
            Children =
            {
                new BRating(),
                new BRating { Value = 3 },
                new BRating { Value = 4, IsReadOnly = true },
                new BRating { Value = 2, IsEnabled = false },
                new BRating { Value = 7, Maximum = 10, StarSize = 16 },
                new BRating { Value = 3, Icon = heart },
            },
        };
        var window = new Window { Content = new Border { Background = Brushes.White, Child = panel }, Width = 260, Height = 240 };
        window.Show();
        FocusRingTests.Settle();
        ScreenshotBaseline.Check(window.CaptureRenderedFrame(), "rating.png");
        window.Close();
    }

    [AvaloniaFact]
    public void Capture_rating_dark_screenshot()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Dark;
        try
        {
            var panel = new StackPanel { Spacing = 10, Margin = new Thickness(16), Children = { new BRating(), new BRating { Value = 3 } } };
            var window = new Window
            {
                Content = new Border { Background = (IBrush)Application.Current!.FindResource(BirkoThemeVariants.Dark, "BBgBrush")!, Child = panel },
                Width = 200, Height = 110,
            };
            window.Show();
            FocusRingTests.Settle();
            ScreenshotBaseline.Check(window.CaptureRenderedFrame(), "rating-dark.png");
            window.Close();
        }
        finally
        {
            Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light; // never leak Dark into the next test
        }
    }
}
