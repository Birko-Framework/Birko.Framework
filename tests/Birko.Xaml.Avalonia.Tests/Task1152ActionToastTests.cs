using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Birko.Xaml.Avalonia.Dialogs;
using Birko.Xaml.Avalonia.Theming;
using Birko.Xaml.Core.Dialogs;
using Birko.Xaml.Core.Forms;
using FluentAssertions;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-1152 (FEATURE-015 D20, for Latent's undo toast): <c>Notify(message, NotifyAction)</c>, the web's <c>b-toast</c> with
/// an action. The button runs its action once and closes the toast; the toast stays its time, paused while the pointer is
/// on it or keyboard focus is inside it; an implementation that does not override the member refuses by name.
/// </summary>
public class Task1152ActionToastTests
{
    private static (Grid host, DialogService svc, Window window) Setup()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        var host = new Grid { Background = Brushes.White };
        var window = new Window { Content = host, Width = 640, Height = 360 };
        window.Show();
        FocusRingTests.Settle();
        return (host, new DialogService(host), window);
    }

    private static IReadOnlyList<Border> Toasts(Grid host) =>
        host.Children.OfType<StackPanel>().FirstOrDefault(p => p.Name == "PART_ToastContainer")?.Children.OfType<Border>().ToList()
        ?? (IReadOnlyList<Border>)Array.Empty<Border>();

    private static Button ButtonOf(Border toast) => toast.GetVisualDescendants().OfType<Button>().Single();

    /// <summary>
    /// A clock the test moves by hand: the toast's time is kept on <see cref="DialogService.Time"/>, so the tests advance
    /// time instead of waiting for it (the headless platform runs dispatcher timers on its render ticks, not real time).
    /// </summary>
    private sealed class ManualTime : TimeProvider
    {
        private long _ticks;
        private readonly List<ManualTimer> _timers = new();
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddTicks(_ticks);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state);
            timer.Change(dueTime, period);
            _timers.Add(timer);
            return timer;
        }

        public void Advance(int milliseconds)
        {
            _ticks += TimeSpan.FromMilliseconds(milliseconds).Ticks;
            foreach (var timer in _timers.ToList()) timer.FireIfDue(_ticks);
            FocusRingTests.Settle(); // the timer posts the close to the UI thread
        }

        private sealed class ManualTimer : ITimer
        {
            private readonly ManualTime _owner;
            private readonly TimerCallback _callback;
            private readonly object? _state;
            private long? _due;

            public ManualTimer(ManualTime owner, TimerCallback callback, object? state) { _owner = owner; _callback = callback; _state = state; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                _due = dueTime == Timeout.InfiniteTimeSpan ? null : _owner._ticks + dueTime.Ticks;
                return true;
            }

            public void FireIfDue(long now)
            {
                if (_due is not long due || now < due) return;
                _due = null;
                _callback(_state);
            }

            public void Dispose() => _due = null;
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }

    private static void Click(Window w, Control c)
    {
        var at = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), w)!.Value;
        w.MouseDown(at, MouseButton.Left);
        w.MouseUp(at, MouseButton.Left);
        FocusRingTests.Settle();
    }

    [AvaloniaFact]
    public void The_button_reads_Undo_by_default_and_runs_its_action_once_closing_the_toast()
    {
        var (host, svc, w) = Setup();
        var runs = 0;
        svc.Notify("Photo deleted", new NotifyAction(() => runs++));
        FocusRingTests.Settle();
        var toast = Toasts(host).Should().ContainSingle().Subject;
        var button = ButtonOf(toast);
        button.Content.Should().Be("Undo", "the action this exists for, as the web's bwc.common.undo");
        global::Avalonia.Automation.AutomationProperties.GetName(toast).Should().Be("Photo deleted Undo is available.");

        Click(w, button);
        runs.Should().Be(1);
        Toasts(host).Should().BeEmpty("the click closes the toast");
        button.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        runs.Should().Be(1, "the action runs once");

        svc.Notify("Moved", new NotifyAction(() => { }) { Label = "Move back" }, NotifyVariant.Success);
        FocusRingTests.Settle();
        ButtonOf(Toasts(host).Single()).Content.Should().Be("Move back");
        w.Close();
    }

    [AvaloniaFact]
    public void The_keyboard_reaches_the_button_and_Enter_runs_the_action()
    {
        var (host, svc, w) = Setup();
        var runs = 0;
        svc.Notify("Photo deleted", new NotifyAction(() => runs++));
        FocusRingTests.Settle();
        var button = ButtonOf(Toasts(host).Single());
        button.Focusable.Should().BeTrue();
        button.IsTabStop.Should().BeTrue("a keyboard user reaches the action by Tab");
        button.Focus(NavigationMethod.Tab);
        FocusRingTests.Settle();
        button.Classes.Contains(":focus-visible").Should().BeTrue("the Birko focus ring shows");
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        FocusRingTests.Settle();
        runs.Should().Be(1);
        w.Close();
    }

    [AvaloniaFact]
    public void An_action_toast_expires_after_its_time()
    {
        var (host, svc, w) = Setup();
        var clock = new ManualTime();
        svc.Time = clock;
        svc.Notify("Photo deleted", new NotifyAction(() => { }));
        FocusRingTests.Settle();
        clock.Advance(9900);
        Toasts(host).Should().ContainSingle("10 s by default, as the web's action toast");
        clock.Advance(200);
        Toasts(host).Should().BeEmpty();
        w.Close();
    }

    [AvaloniaFact]
    public void Keyboard_focus_inside_pauses_it_and_leaving_resumes_with_the_minimum_left()
    {
        var (host, svc, w) = Setup();
        var clock = new ManualTime();
        svc.Time = clock;
        var elsewhere = new Button { Content = "elsewhere" };
        host.Children.Insert(0, elsewhere);
        svc.Notify("Photo deleted", new NotifyAction(() => { }));
        FocusRingTests.Settle();
        clock.Advance(9500);
        ButtonOf(Toasts(host).Single()).Focus(NavigationMethod.Tab);
        FocusRingTests.Settle();
        clock.Advance(60_000);
        Toasts(host).Should().ContainSingle("it cannot time out while it holds focus");

        elsewhere.Focus(NavigationMethod.Tab);
        FocusRingTests.Settle();
        clock.Advance(900);
        Toasts(host).Should().ContainSingle("0.5 s was left, so it resumes with the 1 s minimum");
        clock.Advance(200);
        Toasts(host).Should().BeEmpty();
        w.Close();
    }

    [AvaloniaFact]
    public void The_pointer_on_it_pauses_it()
    {
        var (host, svc, w) = Setup();
        var clock = new ManualTime();
        svc.Time = clock;
        svc.Notify("Photo deleted", new NotifyAction(() => { }));
        FocusRingTests.Settle();
        clock.Advance(3000);
        var toast = Toasts(host).Single();
        w.MouseMove(toast.TranslatePoint(new Point(10, toast.Bounds.Height / 2), w)!.Value);
        FocusRingTests.Settle();
        clock.Advance(60_000);
        Toasts(host).Should().ContainSingle("it does not disappear under the pointer");

        w.MouseMove(new Point(5, 5));
        FocusRingTests.Settle();
        clock.Advance(6900);
        Toasts(host).Should().ContainSingle("7 s were left when the pointer arrived");
        clock.Advance(200);
        Toasts(host).Should().BeEmpty();
        w.Close();
    }

    [Fact]
    public void An_implementation_without_the_member_refuses_by_name()
    {
        IDialogService other = new OtherDialogs();
        var act = () => other.Notify("Photo deleted", new NotifyAction(() => { }));
        act.Should().Throw<NotSupportedException>().WithMessage("*OtherDialogs*Notify with an action*TASK-1152*");
        var nothing = () => new NotifyAction(null!);
        nothing.Should().Throw<ArgumentNullException>();
    }

    [AvaloniaFact]
    public void Capture_action_toast_screenshot()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light; // the scan wants it in the capture method
        var (host, svc, w) = Setup();
        svc.ActionToastDuration = TimeSpan.FromMinutes(5);
        svc.Notify("Photo deleted", new NotifyAction(() => { }));
        svc.Notify("3 photos moved to Archive", new NotifyAction(() => { }) { Label = "Move back" }, NotifyVariant.Success);
        FocusRingTests.Settle();
        ScreenshotBaseline.Check(w.CaptureRenderedFrame(), "toast-action.png");
        w.Close();
    }

    /// <summary>An IDialogService written before TASK-1152 (as BardStudio's test fake): it does not override the member.</summary>
    private sealed class OtherDialogs : IDialogService
    {
        public Task<bool> ConfirmAsync(string message, ConfirmOptions? options = null) => throw new NotImplementedException();
        public Task<bool> ConfirmDeleteAsync(string message, ConfirmOptions? options = null) => throw new NotImplementedException();
        public Task AlertAsync(string message, string? title = null, string? okText = null) => throw new NotImplementedException();
        public Task<string?> PromptAsync(string message, PromptOptions? options = null) => throw new NotImplementedException();
        public Task<T?> ChooseAsync<T>(string message, IReadOnlyList<ChooseOption<T>> options, string? title = null) => throw new NotImplementedException();
        public Task<T?> PromptFormAsync<T>(T model, IReadOnlyList<FormField> fields, string? title = null) where T : class => throw new NotImplementedException();
        public Task<T> BusyAsync<T>(Func<Task<T>> work, string? message = null) => throw new NotImplementedException();
        public Task BusyAsync(Func<Task> work, string? message = null) => throw new NotImplementedException();
        public void Notify(string message, NotifyVariant variant = NotifyVariant.Info) => throw new NotImplementedException();
    }
}
