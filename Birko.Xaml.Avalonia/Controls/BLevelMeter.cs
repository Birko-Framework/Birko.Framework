using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Automation.Peers;
using Avalonia.Layout;
using Avalonia.Media;

namespace Birko.Xaml.Avalonia.Controls;

/// <summary>
/// One zone of a <see cref="BLevelMeter"/> (FEATURE-015 D18): from <see cref="Start"/> (0–1) up to the next zone's start,
/// segments are drawn in <see cref="Brush"/>. An <see cref="AvaloniaObject"/>, so the brush can be a
/// <c>{DynamicResource}</c> and follow the theme.
/// </summary>
public sealed class LevelZone : AvaloniaObject
{
    public static readonly StyledProperty<double> StartProperty = AvaloniaProperty.Register<LevelZone, double>(nameof(Start));
    public static readonly StyledProperty<IBrush?> BrushProperty = AvaloniaProperty.Register<LevelZone, IBrush?>(nameof(Brush));

    /// <summary>Where the zone begins, 0 (empty) to 1 (full).</summary>
    public double Start { get => GetValue(StartProperty); set => SetValue(StartProperty, value); }

    /// <summary>The colour of the zone's segments.</summary>
    public IBrush? Brush { get => GetValue(BrushProperty); set => SetValue(BrushProperty, value); }
}

/// <summary>
/// A segmented level meter with a peak hold (TASK-672, FEATURE-015 D18; the web's <c>b-level-meter</c>, TASK-1114). Shows
/// <see cref="Level"/> as lit segments coloured by <see cref="Zones"/>, and <see cref="PeakLevel"/> as a line. For audio,
/// and for any "how full / how high" value: a quota, a load, a reversed "bad when low" gauge (a zone list that starts red).
/// With no zones set it uses green / yellow / red at 0 / 0.6 / 0.85 from the success / warning / danger tokens.
/// </summary>
public class BLevelMeter : Control
{
    public static readonly StyledProperty<double> LevelProperty = AvaloniaProperty.Register<BLevelMeter, double>(nameof(Level));
    public static readonly StyledProperty<double> PeakLevelProperty = AvaloniaProperty.Register<BLevelMeter, double>(nameof(PeakLevel));
    public static readonly StyledProperty<int> SegmentCountProperty = AvaloniaProperty.Register<BLevelMeter, int>(nameof(SegmentCount), 16);
    public static readonly StyledProperty<Orientation> OrientationProperty =
        AvaloniaProperty.Register<BLevelMeter, Orientation>(nameof(Orientation), Orientation.Vertical);
    public static readonly StyledProperty<IBrush?> PeakBrushProperty = AvaloniaProperty.Register<BLevelMeter, IBrush?>(nameof(PeakBrush));
    public static readonly StyledProperty<IBrush?> TrackBrushProperty = AvaloniaProperty.Register<BLevelMeter, IBrush?>(nameof(TrackBrush));
    public static readonly StyledProperty<double> UnlitOpacityProperty = AvaloniaProperty.Register<BLevelMeter, double>(nameof(UnlitOpacity), 0.18);

    /// <summary>The current level, 0–1 (clamped).</summary>
    public double Level { get => GetValue(LevelProperty); set => SetValue(LevelProperty, value); }

    /// <summary>The held peak, 0–1 (clamped); 0 draws no peak line.</summary>
    public double PeakLevel { get => GetValue(PeakLevelProperty); set => SetValue(PeakLevelProperty, value); }

    /// <summary>How many segments the meter has (at least 1).</summary>
    public int SegmentCount { get => GetValue(SegmentCountProperty); set => SetValue(SegmentCountProperty, value); }

    /// <summary>Vertical fills bottom to top (the default); horizontal fills left to right.</summary>
    public Orientation Orientation { get => GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

    /// <summary>The peak line's colour; the theme's text colour when unset.</summary>
    public IBrush? PeakBrush { get => GetValue(PeakBrushProperty); set => SetValue(PeakBrushProperty, value); }

    /// <summary>The background behind the segments; the theme's tertiary surface when unset.</summary>
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    /// <summary>How visible an unlit segment is, 0–1: its zone colour at this opacity.</summary>
    public double UnlitOpacity { get => GetValue(UnlitOpacityProperty); set => SetValue(UnlitOpacityProperty, value); }

    /// <summary>The zones, in any order; a segment takes the zone with the highest start it has reached. Empty: the default three.</summary>
    public AvaloniaList<LevelZone> Zones { get; } = new();

    private const double Gap = 2;
    private const double Inset = 2;

    static BLevelMeter()
    {
        AffectsRender<BLevelMeter>(LevelProperty, PeakLevelProperty, SegmentCountProperty, OrientationProperty, PeakBrushProperty,
            TrackBrushProperty, UnlitOpacityProperty);
        LevelProperty.Changed.AddClassHandler<BLevelMeter>((m, _) => m.RaiseLevelChanged());
    }

    public BLevelMeter()
    {
        // Clear() must report what it removed, or the zones it drops stay subscribed and keep this meter alive.
        Zones.ResetBehavior = ResetBehavior.Remove;
        Zones.CollectionChanged += OnZonesChanged;
        // Resource lookups (the default zones, the track, the peak line) re-resolve on a theme switch.
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    private void OnZonesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (LevelZone z in e.OldItems ?? Array.Empty<LevelZone>()) z.PropertyChanged -= OnZoneChanged;
        foreach (LevelZone z in e.NewItems ?? Array.Empty<LevelZone>()) z.PropertyChanged += OnZoneChanged;
        InvalidateVisual();
    }

    private void OnZoneChanged(object? sender, AvaloniaPropertyChangedEventArgs e) => InvalidateVisual();

    /// <summary>How many segments <see cref="Level"/> lights.</summary>
    public int LitSegments => Lit(Level, Segments);

    /// <summary>The segment whose far edge the peak line marks, or -1 for no peak.</summary>
    public int PeakSegment => Clamp01(PeakLevel) <= 0 ? -1 : Math.Max(0, (int)Math.Ceiling(Clamp01(PeakLevel) * Segments - 1e-9) - 1);

    private int Segments => Math.Max(1, SegmentCount);

    private static double Clamp01(double v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1);
    private static int Lit(double level, int segments) => (int)Math.Floor(Clamp01(level) * segments + 1e-9);

    /// <summary>The brush of segment <paramref name="index"/> (0 = the empty end), by the zone its start has reached.</summary>
    public IBrush? ZoneBrushFor(int index)
    {
        double at = (double)index / Segments;
        var zones = Zones.Count > 0 ? Zones.Select(z => (z.Start, z.Brush)) : DefaultZones();
        IBrush? brush = null;
        bool reached = false;
        double best = double.NegativeInfinity;
        foreach (var (start, b) in zones)
            if (start <= at + 1e-9 && start > best) { best = start; brush = b; reached = true; }
        // A reached zone with no brush yet (unset, or a resource still resolving) leaves its segments undrawn. Only a
        // segment below every zone's start takes the lowest zone, so a list that starts above 0 still colours it.
        return reached ? brush : zones.OrderBy(z => z.Item1).Select(z => z.Item2).FirstOrDefault();
    }

    private IEnumerable<(double, IBrush?)> DefaultZones()
    {
        yield return (0, Resource("BColorSuccessBrush"));
        yield return (0.6, Resource("BColorWarningBrush"));
        yield return (0.85, Resource("BColorDangerBrush"));
    }

    private IBrush? Resource(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var r) ? r as IBrush : null;

    protected override Size MeasureOverride(Size availableSize) =>
        Orientation == Orientation.Vertical ? new Size(14, 120) : new Size(160, 14);

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0) return;
        bool vertical = Orientation == Orientation.Vertical;
        double length = vertical ? size.Height : size.Width;
        double cross = vertical ? size.Width : size.Height;
        int n = Segments;
        double seg = (length - 2 * Inset - Gap * (n - 1)) / n;
        if (seg <= 0) return;

        context.FillRectangle(TrackBrush ?? Resource("BBgTertiaryBrush") ?? Brushes.Transparent, new Rect(size), 3f);

        int lit = LitSegments;
        double unlit = Math.Clamp(UnlitOpacity, 0, 1);
        for (int i = 0; i < n; i++)
        {
            var brush = ZoneBrushFor(i);
            if (brush is null) continue;
            using (i < lit ? default(DrawingContext.PushedState?) : context.PushOpacity(unlit))
                context.FillRectangle(brush, SegmentRect(i, seg, length, cross, vertical), 1.5f);
        }

        int peak = PeakSegment;
        if (peak < 0) return;
        double edge = Inset + (peak + 1) * seg + peak * Gap;
        var line = vertical
            ? new Rect(1, length - edge - 1, cross - 2, 2)
            : new Rect(edge - 1, 1, 2, cross - 2);
        context.FillRectangle(PeakBrush ?? Resource("BTextBrush") ?? Brushes.Black, line);
    }

    private static Rect SegmentRect(int i, double seg, double length, double cross, bool vertical)
    {
        double at = Inset + i * (seg + Gap);
        return vertical
            ? new Rect(Inset, length - at - seg, cross - 2 * Inset, seg)
            : new Rect(at, Inset, seg, cross - 2 * Inset);
    }

    // ── Accessibility: a read-only level, as the web's role="meter" ──

    private LevelMeterAutomationPeer? _peer;

    protected override AutomationPeer OnCreateAutomationPeer() => _peer = new LevelMeterAutomationPeer(this);

    private void RaiseLevelChanged() => _peer?.RaiseLevelChanged();

    private sealed class LevelMeterAutomationPeer : ControlAutomationPeer, IRangeValueProvider
    {
        private double _last;
        public LevelMeterAutomationPeer(BLevelMeter owner) : base(owner) => _last = Value;
        private BLevelMeter Meter => (BLevelMeter)Owner;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ProgressBar;
        protected override bool IsContentElementCore() => true;
        protected override bool IsControlElementCore() => true;
        public bool IsReadOnly => true;
        public double Minimum => 0;
        public double Maximum => 100;
        public double Value => Math.Round(Clamp01(Meter.Level) * 100, 1);
        public double SmallChange => 0;
        public double LargeChange => 0;
        public void SetValue(double value) => throw new InvalidOperationException("A level meter is read-only.");

        public void RaiseLevelChanged()
        {
            var now = Value;
            RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, _last, now);
            _last = now;
        }
    }
}
