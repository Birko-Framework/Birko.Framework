using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Birko.Xaml.Avalonia.Theming;

/// <summary>
/// Keeps the focus ring inside what is visible of its control (TASK-103). The ring is an adorner drawn 2px outside the
/// control, so the adorner layer's own clip (to the control's bounds) has to be off; that also drops the clip of any
/// ScrollViewer around the control, and a focused item scrolled out of view painted its ring over the UI around the
/// list. This clips the ring to what the ScrollViewers around the control show instead.
/// </summary>
public static class FocusRing
{
    public static readonly AttachedProperty<bool> ClipToViewportProperty =
        AvaloniaProperty.RegisterAttached<Border, bool>("ClipToViewport", typeof(FocusRing));

    public static bool GetClipToViewport(Border ring) => ring.GetValue(ClipToViewportProperty);
    public static void SetClipToViewport(Border ring, bool value) => ring.SetValue(ClipToViewportProperty, value);

    static FocusRing()
    {
        ClipToViewportProperty.Changed.AddClassHandler<Border>((ring, e) =>
        {
            if (e.NewValue is true) ring.AttachedToVisualTree += OnRingAttached;
        });
    }

    private static void OnRingAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is not Border ring || AdornerLayer.GetAdornedElement(ring) is not Layoutable control) return;
        // EffectiveViewportChanged fires when a scroll ancestor moves the control; the clip itself is computed from the
        // ScrollContentPresenters only, because the effective viewport also counts every other clipping ancestor, and a
        // parent that clips tightly around its control (the Expander's header, the TimePicker's button) erased the ring.
        void Update(object? s, EventArgs a) => ring.Clip = ClipFor(ScrollViewport(control));
        control.EffectiveViewportChanged += Update;
        control.LayoutUpdated += Update;
        ring.DetachedFromVisualTree += (_, _) => { control.EffectiveViewportChanged -= Update; control.LayoutUpdated -= Update; };
        Update(null, EventArgs.Empty);
    }

    /// <summary>What every scroll viewport around <paramref name="control"/> shows of the world, in its coordinates;
    /// infinite when nothing scrolls.</summary>
    internal static Rect ScrollViewport(Visual control)
    {
        var view = new Rect(double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);
        bool any = false;
        foreach (var presenter in control.GetVisualAncestors().OfType<global::Avalonia.Controls.Presenters.ScrollContentPresenter>())
        {
            if (presenter.TransformToVisual(control) is not { } m) continue;
            var r = new Rect(presenter.Bounds.Size).TransformToAABB(m);
            view = any ? view.Intersect(r) : r;
            any = true;
        }
        return view;
    }

    /// <summary>The viewport, moved into the ring's coordinates (the ring starts <see cref="FocusRingCornerRadius.Gap"/> px
    /// before the control). No finite viewport (nothing scrolls) means no clip.</summary>
    internal static Geometry? ClipFor(Rect viewport)
    {
        if (!double.IsFinite(viewport.X) || !double.IsFinite(viewport.Y) || !double.IsFinite(viewport.Width) || !double.IsFinite(viewport.Height))
            return null;
        if (viewport.Width <= 0 || viewport.Height <= 0) return new RectangleGeometry(default);
        double gap = FocusRingCornerRadius.Gap;
        return new RectangleGeometry(viewport.Translate(new Vector(gap, gap)));
    }
}
