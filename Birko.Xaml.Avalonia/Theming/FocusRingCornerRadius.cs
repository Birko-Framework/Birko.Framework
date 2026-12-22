using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;

namespace Birko.Xaml.Avalonia.Theming;

/// <summary>
/// The focus ring's corners (TASK-103): the ring is drawn <see cref="Gap"/> px outside the control, so a rounded control
/// gets corners <see cref="Gap"/> px larger, keeping the two curves concentric; a square control (Finstat) stays square.
/// Bound to the adorner's <c>AdornerLayer.AdornedElement</c>; anything without a corner radius gets a square ring.
/// </summary>
public sealed class FocusRingCornerRadius : IValueConverter
{
    /// <summary>The gap between the control and its ring, in px: the ring template's <c>Margin</c> is its negative.</summary>
    public const double Gap = 2;

    public static readonly FocusRingCornerRadius Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var inner = value switch
        {
            TemplatedControl c => c.CornerRadius,
            Border b => b.CornerRadius,
            _ => default,
        };
        static double Out(double r) => r > 0 ? r + Gap : 0;
        return new CornerRadius(Out(inner.TopLeft), Out(inner.TopRight), Out(inner.BottomRight), Out(inner.BottomLeft));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
