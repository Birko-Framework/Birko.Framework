using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// The element Tab would move focus to from <paramref name="from"/>. Avalonia 12 made
/// <c>KeyboardNavigationHandler.GetNext</c> internal; the focus manager's
/// <c>FindNextElement</c> is the public form of the same lookup (TASK-092).
/// </summary>
internal static class NextTab
{
    public static IInputElement? From(IInputElement from, NavigationDirection direction = NavigationDirection.Next) =>
        TopLevel.GetTopLevel((Visual)from)?.FocusManager?.FindNextElement(
            direction, new FindNextElementOptions { FocusedElement = from });
}
