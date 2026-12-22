using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Birko.Xaml.Avalonia.Theming;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-103 (FEATURE-015 D17): every focusable Birko control shows the keyboard focus ring, TASK-983's web ring set 2px
/// out from the control, through <c>FocusAdorner</c>. Asserted on the OUTCOME, as TASK-100 learned: Tab focus changes
/// the pixels in a band just outside the control and leaves its bounds alone; a mouse focus draws nothing.
/// </summary>
public class FocusRingTests
{
    /// <summary>Every focusable control the Birko theme styles with the ring; the item types are focused inside their host.</summary>
    public static IEnumerable<object[]> Controls() => new[]
    {
        "Button", "Ghost button", "CheckBox", "RadioButton", "ToggleSwitch", "Slider", "ComboBox", "TimePicker",
        "ListBoxItem", "TabItem", "Expander header", "BToolbarButton", "BToolbarToggle", "BBreadcrumbLink",
    }.Select(n => new object[] { n });

    private static (Control host, Control focus) Build(string name)
    {
        T Themed<T>(T c, string key) where T : Control { c.Theme = (ControlTheme)Application.Current!.FindResource(key)!; return c; }
        switch (name)
        {
            case "Button": return One(new Button { Content = "Save" });
            case "Ghost button": return One(new Button { Content = "Ghost", Background = Brushes.Transparent, Foreground = Brushes.Black });
            case "CheckBox": return One(new CheckBox { Content = "Active", IsChecked = true });
            case "RadioButton": return One(new RadioButton { Content = "Option" });
            case "ToggleSwitch": return One(new ToggleSwitch { IsChecked = true });
            case "Slider": return One(new Slider { Width = 160, Value = 40 });
            case "ComboBox": return One(new ComboBox { Width = 160, ItemsSource = new[] { "First" }, SelectedIndex = 0 });
            case "TimePicker": return One(new TimePicker { SelectedTime = new TimeSpan(9, 30, 0) });
            case "BToolbarButton": return One(Themed(new Button { Content = "Copy" }, "BToolbarButton"));
            case "BToolbarToggle": return One(Themed(new ToggleButton { Content = "Wrap" }, "BToolbarToggle"));
            case "BBreadcrumbLink": return One(Themed(new Button { Content = "Home" }, "BBreadcrumbLink"));
            case "ListBoxItem":
            {
                var list = new ListBox { Width = 180, ItemsSource = new[] { "Alpha", "Beta" } };
                return (list, list);
            }
            case "TabItem":
            {
                var tabs = new TabControl { ItemsSource = new[] { new TabItem { Header = "One", Content = "a" }, new TabItem { Header = "Two", Content = "b" } } };
                return (tabs, tabs);
            }
            case "TreeViewItem":
            {
                var tree = new TreeView { Width = 180, ItemsSource = new[] { new TreeViewItem { Header = "Root" } } };
                return (tree, tree);
            }
            case "Expander header":
            {
                var ex = new Expander { Header = "Details", Content = "Body", Width = 200 };
                return (ex, ex);
            }
            default: throw new ArgumentOutOfRangeException(nameof(name));
        }
        static (Control, Control) One(Control c) => (c, c);
    }

    /// <summary>The element that actually takes focus, once the host is laid out (an item, a header toggle).</summary>
    private static Control FocusTarget(string name, Control focus) => name switch
    {
        "ListBoxItem" => focus.GetVisualDescendants().OfType<ListBoxItem>().First(),
        "TabItem" => focus.GetVisualDescendants().OfType<TabItem>().First(),
        "TreeViewItem" => focus.GetVisualDescendants().OfType<TreeViewItem>().First(),
        "Expander header" => focus.GetVisualDescendants().OfType<ToggleButton>().First(),
        "TimePicker" => focus.GetVisualDescendants().OfType<Button>().First(b => b.Name == "PART_FlyoutButton"),
        _ => focus,
    };

    private static Window Show(Control host)
    {
        var w = new Window { Content = new Border { Background = Brushes.White, Padding = new Thickness(24), Child = new StackPanel { Children = { host } } }, Width = 360, Height = 200 };
        w.Show();
        Settle();
        return w;
    }

    internal static void Settle()
    {
        for (int i = 0; i < 3; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(1); }
    }

    internal static SKBitmap Frame(Window w)
    {
        using var ms = new MemoryStream();
        w.CaptureRenderedFrame()!.Save(ms, PngBitmapEncoderOptions.Default);
        return SKBitmap.Decode(ms.ToArray());
    }

    /// <summary>Pixels that differ in a band 1–4px outside <paramref name="target"/>'s bounds: where the ring is drawn.</summary>
    internal static int BandChanges(SKBitmap before, SKBitmap after, Rect r)
    {
        int changed = 0;
        for (int y = (int)r.Top - 4; y < (int)Math.Ceiling(r.Bottom) + 4; y++)
        for (int x = (int)r.Left - 4; x < (int)Math.Ceiling(r.Right) + 4; x++)
        {
            bool inside = x >= r.Left - 1 && x < r.Right + 1 && y >= r.Top - 1 && y < r.Bottom + 1;
            if (inside || x < 0 || y < 0 || x >= before.Width || y >= before.Height) continue;
            var a = before.GetPixel(x, y); var b = after.GetPixel(x, y);
            if (Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue) > 60) changed++;
        }
        return changed;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Controls))]
    public void Keyboard_focus_draws_a_ring_outside_the_control_and_moves_nothing(string name)
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        var (host, focus) = Build(name);
        var w = Show(host);
        var target = FocusTarget(name, focus);
        var bounds = target.Bounds;
        var at = target.TranslatePoint(default, w)!.Value;
        var before = Frame(w);

        target.Focus(NavigationMethod.Tab).Should().BeTrue($"{name} must take keyboard focus");
        Settle();
        var after = Frame(w);

        var rect = new Rect(at, bounds.Size);
        BandChanges(before, after, rect).Should().BeGreaterThan((int)(rect.Width + rect.Height),
            $"{name}: a ring is drawn around the control, not nothing");
        target.Bounds.Should().Be(bounds, $"{name}: the ring must not resize the control");
        target.TranslatePoint(default, w)!.Value.Should().Be(at, $"{name}: nor move it");
        w.Close();
    }

    [AvaloniaTheory]
    [InlineData("Button")]
    [InlineData("CheckBox")]
    [InlineData("TabItem")]
    public void A_mouse_focus_draws_no_ring(string name)
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        var (host, focus) = Build(name);
        var w = Show(host);
        var target = FocusTarget(name, focus);
        var rect = new Rect(target.TranslatePoint(default, w)!.Value, target.Bounds.Size);
        var before = Frame(w);

        target.Focus(NavigationMethod.Pointer);
        Settle();

        BandChanges(before, Frame(w), rect).Should().Be(0, $"{name}: as the web's :focus-visible, a click leaves no ring");
        w.Close();
    }

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    [InlineData("Neon")]
    [InlineData("Finstat")]
    public void The_ring_is_the_theme_token(string theme)
    {
        var variant = theme switch { "Dark" => BirkoThemeVariants.Dark, "Neon" => BirkoThemeVariants.Neon, "Finstat" => BirkoThemeVariants.Finstat, _ => BirkoThemeVariants.Light };
        var ring = (BoxShadows)Application.Current!.FindResource(variant, "BFocusRingLine")!;
        ring.Count.Should().Be(2, "TASK-983's ring: a line and a glow");
        var line = ring[1];
        line.Spread.Should().Be(1);
        line.Blur.Should().Be(0);
        line.Color.A.Should().Be(255, "the solid line carries the contrast");
    }

    private static int Changes(SKBitmap a, SKBitmap b, Rect region, Rect? except = null)
    {
        int n = 0;
        for (int y = Math.Max(0, (int)region.Top); y < Math.Min(a.Height, (int)Math.Ceiling(region.Bottom)); y++)
        for (int x = Math.Max(0, (int)region.Left); x < Math.Min(a.Width, (int)Math.Ceiling(region.Right)); x++)
        {
            if (except is { } e && e.Contains(new Point(x, y))) continue;
            var p = a.GetPixel(x, y); var q = b.GetPixel(x, y);
            if (Math.Abs(p.Red - q.Red) + Math.Abs(p.Green - q.Green) + Math.Abs(p.Blue - q.Blue) > 60) n++;
        }
        return n;
    }

    /// <summary>Review finding: an expanded tree node's bounds include its children, so an adorner ringed the whole subtree.
    /// The ring is around the header row: the children's rows do not change.</summary>
    [AvaloniaFact]
    public void An_expanded_tree_node_rings_its_own_row_not_its_children()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        var root = new TreeViewItem { Header = "Root", IsExpanded = true, ItemsSource = new[] { "Child one", "Child two", "Child three" } };
        var tree = new TreeView { Width = 200, ItemsSource = new[] { root } };
        var w = Show(tree);
        var item = tree.GetVisualDescendants().OfType<TreeViewItem>().First();
        var header = item.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_Header");
        var headerRect = new Rect(header.TranslatePoint(default, w)!.Value, header.Bounds.Size);
        var itemRect = new Rect(item.TranslatePoint(default, w)!.Value, item.Bounds.Size);
        itemRect.Height.Should().BeGreaterThan(headerRect.Height * 2, "precondition: the node is expanded, its children inside its bounds");
        var before = Frame(w);

        item.Focus(NavigationMethod.Tab).Should().BeTrue();
        Settle();
        var after = Frame(w);

        Changes(before, after, headerRect).Should().BeGreaterThan((int)(headerRect.Width + headerRect.Height), "the header row is ringed, inside it");
        var below = new Rect(itemRect.Left - 4, headerRect.Bottom + 4, itemRect.Width + 8, itemRect.Bottom + 4 - (headerRect.Bottom + 4));
        Changes(before, after, below).Should().Be(0, "the children's rows are not inside the ring");
        w.Close();
    }

    /// <summary>Review finding: with the adorner layer's clip off, a focused item scrolled out of view painted its ring
    /// over the UI around the list. The ring is clipped to what is visible of the control.</summary>
    [AvaloniaFact]
    public void A_focused_item_scrolled_partly_out_of_view_paints_no_ring_outside_the_list()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        (Window w, ListBox list) Make()
        {
            var lb = new ListBox { Height = 120, Width = 200, ItemsSource = Enumerable.Range(1, 100).Select(i => $"Item {i}").ToArray() };
            var win = new Window { Width = 360, Height = 260, Content = new StackPanel { Background = Brushes.White, Children =
                { new Border { Height = 40, Background = Brushes.White }, lb, new Border { Height = 60, Background = Brushes.White } } } };
            win.Show(); Settle();
            return (win, lb);
        }
        // Partly out of view: an item scrolled far away is recycled, ring and all; one half-hidden keeps its focus and ring.
        void ScrollDown(ListBox lb) { lb.GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 14); Settle(); }

        var (plain, plainList) = Make();
        ScrollDown(plainList);
        var expected = Frame(plain);
        var listRect = new Rect(plainList.TranslatePoint(default, plain)!.Value, plainList.Bounds.Size);

        var (focusedWin, list) = Make();
        list.GetVisualDescendants().OfType<ListBoxItem>().First().Focus(NavigationMethod.Tab).Should().BeTrue();
        Settle();
        ScrollDown(list);
        var actual = Frame(focusedWin);

        Changes(expected, actual, new Rect(0, 0, expected.Width, expected.Height), except: listRect)
            .Should().Be(0, "nothing of the half-hidden item's ring shows outside the list");
        plain.Close(); focusedWin.Close();
    }

    /// <summary>Review finding: the ribbon's code-built buttons must never end up with no indicator when the Birko controls
    /// are not merged; they fall back to a built-in ring.</summary>
    [AvaloniaFact]
    public void Without_the_theme_the_ribbon_still_has_a_ring()
    {
        var pick = typeof(global::Birko.Xaml.Avalonia.Controls.Ribbon).GetMethod("FocusAdornerOrFallback",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        object Pick(object? resource) => pick.Invoke(null, new[] { resource })!;
        var fallback = Pick(null);
        var ring = (Border)fallback.GetType().GetMethod("Build", Type.EmptyTypes)!.Invoke(fallback, null)!;
        ring.BoxShadow.Count.Should().Be(2, "the light theme's line and glow");
        ring.Margin.Should().Be(new Thickness(-2), "outside the button, as the theme's");
        var themed = Application.Current!.FindResource("BFocusAdorner");
        Pick(themed).Should().BeSameAs(themed, "the theme's ring when there is one");
    }

    /// <summary>
    /// TASK-672's review asked whether the ribbon's focus helper (clear, then focus again with the last input's method) can
    /// leave nothing focused when its control can no longer take focus. It clears only a control that has focus, and this
    /// pins why that is safe: Avalonia drops focus from a control the moment it is disabled, hidden or removed. If that
    /// ever changes, this fails before keyboard users lose focus.
    /// </summary>
    [AvaloniaTheory]
    [InlineData("disabled")]
    [InlineData("hidden")]
    [InlineData("removed")]
    public void A_control_that_cannot_take_focus_no_longer_has_it(string how)
    {
        var a = new Button { Content = "a" };
        var panel = new StackPanel { Children = { a, new Button { Content = "b" } } };
        var w = new Window { Content = panel };
        w.Show();
        Settle();
        a.Focus(NavigationMethod.Tab).Should().BeTrue();
        Settle();

        switch (how)
        {
            case "disabled": a.IsEnabled = false; break;
            case "hidden": a.IsVisible = false; break;
            default: panel.Children.Remove(a); break;
        }
        Settle();

        a.IsFocused.Should().BeFalse($"a {how} control has lost focus, so the helper never clears focus to give it back");
        w.Close();
    }
}
