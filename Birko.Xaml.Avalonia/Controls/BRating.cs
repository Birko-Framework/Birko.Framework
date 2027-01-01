using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Automation.Peers;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Birko.Xaml.Avalonia.Controls;

/// <summary>Raised by <see cref="BRating"/> when the user picks a rating (never for a programmatic <see cref="BRating.Value"/> set).</summary>
public sealed class RatingChangedEventArgs : RoutedEventArgs
{
    public RatingChangedEventArgs(RoutedEvent routedEvent, int oldValue, int newValue) : base(routedEvent)
    {
        OldValue = oldValue;
        NewValue = newValue;
    }

    public int OldValue { get; }
    public int NewValue { get; }
}

/// <summary>
/// A whole-star rating (TASK-1151, FEATURE-015 D19, for Latent's photo workspace): the desktop twin of the web's
/// <c>b-rating</c> (TASK-579 / TASK-592), with its API: <see cref="Value"/> 1–<see cref="Maximum"/> or 0 for no rating,
/// <see cref="Maximum"/> 1–10 (else 5), <see cref="IsReadOnly"/>, the icon (<see cref="Icon"/>, a star by default) and the
/// fill colour from the <c>--b-rating-color</c> token (<c>BRatingColorBrush</c>).
/// <para>
/// Input as the web's radio group: one tab stop; Right / Down pick the next star and Left / Up the previous one, wrapping
/// around as native radios do; Home / End the first and last; Space picks the first when nothing is rated. A click picks
/// the star under the pointer, and hovering previews it (the star and every star before it). <see cref="ValueChanged"/> is
/// raised for a user pick only. By default, as on the web, no gesture clears a rating: clearing is setting
/// <see cref="Value"/> to 0. With <see cref="AllowClear"/> (TASK-1175, web <c>allow-clear</c>) a click on the star that is
/// already the rating clears it; the keys never clear. Read-only shows the rating without a tab stop, pointer feedback or picks, and is announced as
/// "Rated 3 of 5" or "Not rated"; disabled is drawn at the disabled opacity and takes no input.
/// </para>
/// </summary>
public class BRating : Control
{
    /// <summary>The web's star: a 24 x 24 outline (b-rating's <c>STAR</c>).</summary>
    public static readonly Geometry StarGeometry =
        Geometry.Parse("M12 2.6l2.9 6.2 6.8.8-5 4.6 1.3 6.7L12 17.6l-6 3.3 1.3-6.7-5-4.6 6.8-.8z");

    public static readonly StyledProperty<int> ValueProperty = AvaloniaProperty.Register<BRating, int>(nameof(Value));
    public static readonly StyledProperty<int> MaximumProperty = AvaloniaProperty.Register<BRating, int>(nameof(Maximum), 5);
    public static readonly StyledProperty<bool> IsReadOnlyProperty = AvaloniaProperty.Register<BRating, bool>(nameof(IsReadOnly));
    public static readonly StyledProperty<bool> AllowClearProperty = AvaloniaProperty.Register<BRating, bool>(nameof(AllowClear));
    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<BRating, Geometry?>(nameof(Icon));
    public static readonly StyledProperty<double> StarSizeProperty = AvaloniaProperty.Register<BRating, double>(nameof(StarSize), double.NaN);
    public static readonly StyledProperty<IBrush?> FilledBrushProperty = AvaloniaProperty.Register<BRating, IBrush?>(nameof(FilledBrush));
    public static readonly StyledProperty<IBrush?> EmptyBrushProperty = AvaloniaProperty.Register<BRating, IBrush?>(nameof(EmptyBrush));

    public static readonly RoutedEvent<RatingChangedEventArgs> ValueChangedEvent =
        RoutedEvent.Register<BRating, RatingChangedEventArgs>(nameof(ValueChanged), RoutingStrategies.Bubble);

    /// <summary>The rating, 1–<see cref="Maximum"/>; 0 (or anything outside that range) is no rating.</summary>
    public int Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    /// <summary>The number of stars, 1–10; anything else is 5, as the web's <c>max</c>.</summary>
    public int Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    /// <summary>Shows the rating only: no tab stop, no pointer feedback, no picks.</summary>
    public bool IsReadOnly { get => GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

    /// <summary>
    /// TASK-1175 (for Latent): a click on the star that is already the rating clears it to 0 and raises
    /// <see cref="ValueChanged"/>. Off by default, as the web's <c>allow-clear</c>; the keys never clear.
    /// </summary>
    public bool AllowClear { get => GetValue(AllowClearProperty); set => SetValue(AllowClearProperty, value); }

    /// <summary>The icon of each star, in a 24 x 24 box; <see cref="StarGeometry"/> when unset (the web's icon slot).</summary>
    public Geometry? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    /// <summary>A star's size; the <c>BSpaceXl</c> token (24) when unset, as the web's <c>--b-rating-star</c>.</summary>
    public double StarSize { get => GetValue(StarSizeProperty); set => SetValue(StarSizeProperty, value); }

    /// <summary>A filled star's colour; <c>BRatingColorBrush</c> when unset.</summary>
    public IBrush? FilledBrush { get => GetValue(FilledBrushProperty); set => SetValue(FilledBrushProperty, value); }

    /// <summary>An empty star's outline; <c>BTextSecondaryBrush</c> when unset.</summary>
    public IBrush? EmptyBrush { get => GetValue(EmptyBrushProperty); set => SetValue(EmptyBrushProperty, value); }

    /// <summary>A user pick (a click or a key), with the old and new value; never raised for a programmatic set.</summary>
    public event EventHandler<RatingChangedEventArgs>? ValueChanged
    {
        add => AddHandler(ValueChangedEvent, value);
        remove => RemoveHandler(ValueChangedEvent, value);
    }

    private int _hover; // the star under the pointer, 1-based; 0 for none

    static BRating()
    {
        AffectsRender<BRating>(ValueProperty, MaximumProperty, IsReadOnlyProperty, IconProperty, FilledBrushProperty, EmptyBrushProperty);
        AffectsMeasure<BRating>(MaximumProperty, StarSizeProperty);
        FocusableProperty.OverrideDefaultValue<BRating>(true);
        IsReadOnlyProperty.Changed.AddClassHandler<BRating>((r, _) => r.UpdateFocusable());
        IsEnabledProperty.Changed.AddClassHandler<BRating>((r, _) => r.UpdateFocusable());
        ValueProperty.Changed.AddClassHandler<BRating>((r, e) => r._peer?.RaiseValueChanged());
    }

    public BRating()
    {
        ActualThemeVariantChanged += (_, _) => { InvalidateMeasure(); InvalidateVisual(); };
    }

    /// <summary>The number of stars drawn: <see cref="Maximum"/> when it is 1–10, else 5.</summary>
    public int EffectiveMaximum => Maximum is >= 1 and <= 10 ? Maximum : 5;

    /// <summary>The rating as drawn: <see cref="Value"/> when it is 1–<see cref="EffectiveMaximum"/>, else 0.</summary>
    public int EffectiveValue => Value >= 1 && Value <= EffectiveMaximum ? Value : 0;

    /// <summary>Whether the user can pick: enabled and not read-only.</summary>
    public bool IsOperable => IsEffectivelyEnabled && !IsReadOnly;

    private void UpdateFocusable()
    {
        Focusable = !IsReadOnly; // a disabled control takes no focus anyway
        if (!IsOperable) _hover = 0;
        InvalidateVisual();
    }

    private double Star => !double.IsNaN(StarSize) && StarSize > 0 ? StarSize : ResourceDouble("BSpaceXl", 24);
    private double Gap => ResourceDouble("BSpace2xs", 2);

    private double ResourceDouble(string key, double fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out var r) && r is double d ? d : fallback;

    private IBrush? Resource(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var r) ? r as IBrush : null;

    protected override Size MeasureOverride(Size availableSize)
    {
        var n = EffectiveMaximum;
        return new Size(n * Star + (n - 1) * Gap, Star);
    }

    /// <summary>The 1-based star at <paramref name="x"/> (a position in this control), or 0 outside every star.</summary>
    public int StarAt(double x)
    {
        if (x < 0) return 0;
        var pitch = Star + Gap;
        var index = (int)(x / pitch);
        if (index >= EffectiveMaximum || x - index * pitch > Star) return 0;
        return index + 1;
    }

    public override void Render(DrawingContext context)
    {
        var n = EffectiveMaximum;
        var star = Star;
        var shown = IsOperable && _hover > 0 ? _hover : EffectiveValue; // hover previews the pick
        var fill = FilledBrush ?? Resource("BRatingColorBrush") ?? Brushes.Goldenrod;
        var outline = new Pen(EmptyBrush ?? Resource("BTextSecondaryBrush") ?? Brushes.Gray, 1.5, lineJoin: PenLineJoin.Round);
        var filledPen = new Pen(fill, 1.5, lineJoin: PenLineJoin.Round);
        var icon = Icon ?? StarGeometry;
        var scale = star / 24.0;
        // A transparent fill over the whole control, so the pointer is tracked between the stars too (hit testing
        // follows what is drawn).
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        using var dim = IsEffectivelyEnabled ? default(DrawingContext.PushedState?) : context.PushOpacity(ResourceDouble("BDisabledOpacity", 0.5));
        for (var i = 0; i < n; i++)
        {
            var at = i * (star + Gap);
            using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(at, 0)))
            {
                var filled = i < shown;
                // The pens are in icon units: a 1.5 stroke at 24 px, scaled with the star as the web's SVG stroke is.
                context.DrawGeometry(filled ? fill : null, filled ? filledPen : outline, icon);
            }
        }
    }

    // ── Input ──

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        SetHover(IsOperable ? StarAt(e.GetPosition(this).X) : 0);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHover(0);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!IsOperable || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var star = StarAt(e.GetPosition(this).X);
        if (star == 0) return;
        Focus(NavigationMethod.Pointer);
        Pick(AllowClear && star == EffectiveValue ? 0 : star); // TASK-1175: the current star clears, when allowed
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!IsOperable || e.Handled) return;
        var n = EffectiveMaximum;
        var current = EffectiveValue;
        int? next = e.Key switch
        {
            // As a native radio group: next / previous, wrapping; from no rating, the first / the last.
            Key.Right or Key.Down => current >= n ? 1 : current + 1,
            Key.Left or Key.Up => current <= 1 ? n : current - 1,
            Key.Home => 1,
            Key.End => n,
            Key.Space when current == 0 => 1,
            _ => null,
        };
        if (next is not int value) return;
        Pick(value);
        e.Handled = true;
    }

    private void SetHover(int star)
    {
        if (star == _hover) return;
        _hover = star;
        InvalidateVisual();
    }

    /// <summary>A user's pick: sets <see cref="Value"/> and raises <see cref="ValueChanged"/> when it changed.</summary>
    private void Pick(int value)
    {
        var old = EffectiveValue;
        if (value == old) return;
        SetCurrentValue(ValueProperty, value);
        RaiseEvent(new RatingChangedEventArgs(ValueChangedEvent, old, value));
    }

    // ── Accessibility: the web's radio group ("3 of 5"), or an image named by the rating when read-only ──

    private RatingAutomationPeer? _peer;

    protected override AutomationPeer OnCreateAutomationPeer() => _peer = new RatingAutomationPeer(this);

    /// <summary>What a screen reader announces: "Rated 3 of 5", or "Not rated".</summary>
    public string AccessibleName => EffectiveValue > 0 ? $"Rated {EffectiveValue} of {EffectiveMaximum}" : "Not rated";

    private sealed class RatingAutomationPeer : ControlAutomationPeer, IRangeValueProvider
    {
        private double _last;
        public RatingAutomationPeer(BRating owner) : base(owner) => _last = Value;
        private BRating Rating => (BRating)Owner;
        protected override AutomationControlType GetAutomationControlTypeCore() =>
            Rating.IsReadOnly ? AutomationControlType.Image : AutomationControlType.Slider;
        protected override string? GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : Rating.AccessibleName;
        protected override bool IsContentElementCore() => true;
        protected override bool IsControlElementCore() => true;
        public bool IsReadOnly => !Rating.IsOperable;
        public double Minimum => 0;
        public double Maximum => Rating.EffectiveMaximum;
        public double Value => Rating.EffectiveValue;
        public double SmallChange => 1;
        public double LargeChange => 1;

        public void SetValue(double value)
        {
            if (!Rating.IsOperable) throw new InvalidOperationException("The rating is read-only or disabled.");
            var star = (int)Math.Round(value);
            if (star < 1 || star > Rating.EffectiveMaximum) throw new ArgumentOutOfRangeException(nameof(value));
            Rating.Pick(star);
        }

        public void RaiseValueChanged()
        {
            var now = Value;
            RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, _last, now);
            _last = now;
        }
    }
}
