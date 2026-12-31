using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Birko.Xaml.Avalonia.Controls;
using Birko.Xaml.Core.Forms;
using FluentAssertions;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

// Covers the Form field-type parity work (EPIC-016 / TASK-055): the new FieldTypes map to the right
// restyled controls, two-way binding + defaults + numeric clamp + hint all behave.
public class FormFieldTypesTests
{
    private sealed class Model
    {
        public bool Active { get; set; }
        public string? Text { get; set; }
        public string? Color { get; set; }
        public string? Plan { get; set; }
        public double Amount { get; set; }
        public DateTime? Date1 { get; set; }
        public TimeSpan? Time1 { get; set; }
        public DateTime? When1 { get; set; }
        public DateRange? Range1 { get; set; }
        public List<string> Skills { get; set; } = new();
        public List<string>? Labels { get; set; }
        public string? Attachment { get; set; }
    }

    private static Form Show(object model, params FormField[] fields)
    {
        var form = new Form { Model = model, Fields = fields };
        var window = new Window { Content = form, Width = 420, Height = 420 };
        window.Show();
        window.Measure(new global::Avalonia.Size(420, 420));
        window.Arrange(new global::Avalonia.Rect(0, 0, 420, 420));
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return form;
    }

    [AvaloniaFact]
    public void Switch_field_renders_toggleswitch_and_writes_back()
    {
        var model = new Model();
        var form = Show(model, new FormField { Name = nameof(Model.Active), Type = FieldType.Switch });

        var toggle = form.GetVisualDescendants().OfType<ToggleSwitch>().Should().ContainSingle().Subject;
        toggle.IsChecked = true;
        model.Active.Should().BeTrue("toggling the switch writes back to the model");
    }

    [AvaloniaFact]
    public void Markdown_field_renders_markdown_editor()
    {
        var form = Show(new Model(), new FormField { Name = nameof(Model.Text), Type = FieldType.Markdown });
        form.GetVisualDescendants().OfType<MarkdownEditor>().Should().ContainSingle();
    }

    [AvaloniaFact]
    public void Password_field_masks_input()
    {
        var form = Show(new Model(), new FormField { Name = nameof(Model.Text), Type = FieldType.Password });
        var box = form.GetVisualDescendants().OfType<TextBox>().Should().ContainSingle().Subject;
        box.PasswordChar.Should().Be('●');
    }

    [AvaloniaFact]
    public void Radio_field_renders_option_per_choice_and_reflects_the_model()
    {
        var model = new Model { Color = "Green" };
        var form = Show(model, new FormField
        {
            Name = nameof(Model.Color), Type = FieldType.Radio,
            Options = new object[] { "Red", "Green", "Blue" },
        });

        var radios = form.GetVisualDescendants().OfType<RadioButton>().ToList();
        radios.Should().HaveCount(3);
        radios.Single(r => (string?)r.Content == "Green").IsChecked.Should().BeTrue("initial model value selects its radio");

        // Selecting another writes it back.
        radios.Single(r => (string?)r.Content == "Blue").IsChecked = true;
        model.Color.Should().Be("Blue");
    }

    [AvaloniaFact]
    public void OptionGroup_lays_radios_out_horizontally()
    {
        var form = Show(new Model(), new FormField
        {
            Name = nameof(Model.Color), Type = FieldType.OptionGroup,
            Options = new object[] { "A", "B" },
        });
        var panel = form.GetVisualDescendants().OfType<StackPanel>()
            .First(p => p.Children.OfType<RadioButton>().Any()); // the radio-group panel (direct children)
        panel.Orientation.Should().Be(Orientation.Horizontal);
    }

    [AvaloniaFact]
    public void Default_is_applied_when_the_model_property_is_null()
    {
        var model = new Model(); // Plan == null
        Show(model, new FormField { Name = nameof(Model.Plan), Type = FieldType.Text, Default = "Pro" });
        model.Plan.Should().Be("Pro");
    }

    [AvaloniaFact]
    public void Number_field_clamps_to_min_max_on_commit()
    {
        var model = new Model();
        var form = Show(model, new FormField
        {
            Name = nameof(Model.Amount), Type = FieldType.Number, Min = 0, Max = 100,
        });
        var box = form.GetVisualDescendants().OfType<TextBox>().Single();

        box.Text = "150";
        box.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        box.Text.Should().Be("100", "over-max input clamps to Max on commit");
        model.Amount.Should().Be(100);
    }

    [AvaloniaFact]
    public void Range_field_renders_slider_and_binds()
    {
        var model = new Model();
        var form = Show(model, new FormField
        {
            Name = nameof(Model.Amount), Type = FieldType.Range, Min = 0, Max = 10, Step = 1,
        });

        var slider = form.GetVisualDescendants().OfType<Slider>().Should().ContainSingle().Subject;
        slider.Minimum.Should().Be(0);
        slider.Maximum.Should().Be(10);

        slider.Value = 7;
        model.Amount.Should().Be(7, "dragging the slider writes back to the model");
    }

    [AvaloniaTheory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void Slider_uses_the_birko_template(Orientation orientation)
    {
        var slider = new Slider { Orientation = orientation, Minimum = 0, Maximum = 100, Value = 50, Width = 200, Height = 200 };
        var window = new Window { Content = slider, Width = 240, Height = 240 };
        window.Show();
        window.Measure(new global::Avalonia.Size(240, 240));
        window.Arrange(new global::Avalonia.Rect(0, 0, 240, 240));
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        // The Birko ControlTheme names its rail Border "rail" — its presence proves our theme won over Fluent's.
        slider.GetVisualDescendants().OfType<Border>().Any(b => b.Name == "rail").Should().BeTrue();
        slider.GetVisualDescendants().OfType<Thumb>().Should().ContainSingle("the slider template must expose a draggable thumb");
    }

    [AvaloniaFact]
    public void Date_field_renders_calendar_picker_and_binds()
    {
        var model = new Model();
        var form = Show(model, new FormField { Name = nameof(Model.Date1), Type = FieldType.Date });

        var picker = form.GetVisualDescendants().OfType<CalendarDatePicker>().Should().ContainSingle().Subject;
        picker.SelectedDate = new DateTime(2026, 1, 5);
        model.Date1.Should().Be(new DateTime(2026, 1, 5));
    }

    [AvaloniaFact]
    public void Time_field_renders_time_picker_and_binds()
    {
        var model = new Model();
        var form = Show(model, new FormField { Name = nameof(Model.Time1), Type = FieldType.Time });

        var picker = form.GetVisualDescendants().OfType<TimePicker>().Should().ContainSingle().Subject;
        picker.SelectedTime = new TimeSpan(9, 30, 0);
        model.Time1.Should().Be(new TimeSpan(9, 30, 0));
    }

    [AvaloniaFact]
    public void DateTime_field_combines_date_and_time_into_the_model()
    {
        var model = new Model();
        var form = Show(model, new FormField { Name = nameof(Model.When1), Type = FieldType.DateTime });

        var date = form.GetVisualDescendants().OfType<CalendarDatePicker>().Single();
        var time = form.GetVisualDescendants().OfType<TimePicker>().Single();
        date.SelectedDate = new DateTime(2026, 1, 5);
        time.SelectedTime = new TimeSpan(9, 30, 0);

        model.When1.Should().Be(new DateTime(2026, 1, 5, 9, 30, 0));
    }

    [AvaloniaFact]
    public void DateRange_field_seeds_a_range_and_writes_both_ends()
    {
        var model = new Model(); // Range1 == null
        var form = Show(model, new FormField { Name = nameof(Model.Range1), Type = FieldType.DateRange });

        model.Range1.Should().NotBeNull("the field seeds a DateRange when the model prop is null");
        var pickers = form.GetVisualDescendants().OfType<CalendarDatePicker>().ToList();
        pickers.Should().HaveCount(2);
        pickers[0].SelectedDate = new DateTime(2026, 1, 1);
        pickers[1].SelectedDate = new DateTime(2026, 1, 31);

        model.Range1!.From.Should().Be(new DateTime(2026, 1, 1));
        model.Range1!.To.Should().Be(new DateTime(2026, 1, 31));
    }

    [AvaloniaFact]
    public void MultiSelect_syncs_selection_to_the_model_list()
    {
        var model = new Model { Skills = new List<string> { "b" } };
        var form = Show(model, new FormField
        {
            Name = nameof(Model.Skills), Type = FieldType.MultiSelect,
            Options = new object[] { "a", "b", "c" },
        });

        var list = form.GetVisualDescendants().OfType<ListBox>().Should().ContainSingle().Subject;
        list.SelectedItems!.Contains("b").Should().BeTrue("the initial model selection is reflected");

        list.SelectedItems.Add("a");
        model.Skills.Should().BeEquivalentTo(new[] { "a", "b" });
    }

    [AvaloniaFact]
    public void Tags_seeds_the_list_and_adds_on_enter()
    {
        var model = new Model(); // Labels == null
        var form = Show(model, new FormField { Name = nameof(Model.Labels), Type = FieldType.Tags });

        model.Labels.Should().NotBeNull("the tags field seeds the list when the model prop is null");
        var input = form.GetVisualDescendants().OfType<TextBox>().Should().ContainSingle().Subject;
        input.Text = "design";
        input.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

        model.Labels!.Should().Contain("design");
    }

    [AvaloniaFact]
    public void Tags_renders_a_chip_per_existing_tag()
    {
        var model = new Model { Labels = new List<string> { "p", "q" } };
        var form = Show(model, new FormField { Name = nameof(Model.Labels), Type = FieldType.Tags });

        var texts = form.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        texts.Should().Contain("p").And.Contain("q");
    }

    [AvaloniaFact]
    public void Each_tag_chips_remove_button_says_which_tag_it_removes()
    {
        // A glyph is not a name. This button's content is "✕", so that is what a screen reader announced —
        // and a tag list renders one per tag, giving a row of identical anonymous buttons with no way to tell
        // which one removes which tag. Found by sweeping the skin after the ribbon's commands turned out to be
        // anonymous for a related reason (panel content instead of string content).
        var model = new Model { Labels = new List<string> { "p", "q" } };
        var form = Show(model, new FormField { Name = nameof(Model.Labels), Type = FieldType.Tags });

        var names = form.GetVisualDescendants().OfType<Button>()
            .Where(b => (string?)b.Content == "✕")
            .Select(b => global::Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(b).GetName())
            .ToList();

        names.Should().HaveCount(2, "one remove button per tag, or this test is not looking at them");
        names.Should().BeEquivalentTo(new[] { "Remove p", "Remove q" });
    }

    [AvaloniaFact]
    public void File_field_renders_path_box_and_browse_button()
    {
        var form = Show(new Model(), new FormField { Name = nameof(Model.Attachment), Type = FieldType.File });

        form.GetVisualDescendants().OfType<Button>().Any(b => (string?)b.Content == "Browse…").Should().BeTrue();
        form.GetVisualDescendants().OfType<TextBox>().Any(t => t.IsReadOnly).Should().BeTrue();
    }

    [AvaloniaFact]
    public void Capture_equalizer_screenshot()
    {
        global::Avalonia.Application.Current!.RequestedThemeVariant = global::Birko.Xaml.Avalonia.Theming.BirkoThemeVariants.Light;
        var bank = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Margin = new global::Avalonia.Thickness(20) };
        foreach (var v in new double[] { 30, 55, 80, 45, 65, 20 })
            bank.Children.Add(new Slider { Orientation = Orientation.Vertical, Minimum = 0, Maximum = 100, Value = v });
        var window = new Window { Content = bank, Width = 260, Height = 220 };
        window.Show();
        window.Measure(new global::Avalonia.Size(260, 220));
        window.Arrange(new global::Avalonia.Rect(0, 0, 260, 220));
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window);
        ScreenshotBaseline.Check(frame, "slider-equalizer.png");
        bank.GetVisualDescendants().OfType<Slider>().Should().HaveCount(6);
    }

    /// <summary>
    /// TASK-1170: the Fluent CalendarDatePicker's button draws today's day of the month (a TextBlock in PART_Button), so a
    /// baseline taken one day failed the next. The capture pins that number; everything else in the frame is still compared.
    /// Refuses when a picker has no such TextBlock, so a template change cannot quietly turn the pin into a no-op.
    /// </summary>
    internal static void PinCalendarIconDay(Control root, int day)
    {
        var pickers = root.GetVisualDescendants().OfType<CalendarDatePicker>().ToList();
        pickers.Should().NotBeEmpty("the frame has date pickers to pin");
        foreach (var picker in pickers)
        {
            var button = picker.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "PART_Button")
                ?? throw new InvalidOperationException("CalendarDatePicker has no PART_Button; TASK-1170's pin needs revisiting.");
            var icon = button.GetVisualDescendants().OfType<TextBlock>().SingleOrDefault()
                ?? throw new InvalidOperationException("CalendarDatePicker's button has no single day TextBlock; TASK-1170's pin needs revisiting.");
            icon.Text = day.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void Capture_datetime_fields_screenshot()
    {
        global::Avalonia.Application.Current!.RequestedThemeVariant = global::Birko.Xaml.Avalonia.Theming.BirkoThemeVariants.Light;
        var model = new Model { Date1 = new DateTime(2026, 1, 5), Time1 = new TimeSpan(9, 30, 0), When1 = new DateTime(2026, 1, 5, 14, 0, 0) };
        var form = new Form
        {
            Model = model,
            Fields = new[]
            {
                new FormField { Name = nameof(Model.Date1), Label = "Date", Type = FieldType.Date },
                new FormField { Name = nameof(Model.Time1), Label = "Time", Type = FieldType.Time },
                new FormField { Name = nameof(Model.When1), Label = "Date + time", Type = FieldType.DateTime },
                new FormField { Name = nameof(Model.Range1), Label = "Date range", Type = FieldType.DateRange },
            },
        };
        var window = new Window { Content = form, Width = 380, Height = 420 };
        window.Show();
        window.Measure(new global::Avalonia.Size(380, 420));
        window.Arrange(new global::Avalonia.Rect(0, 0, 380, 420));
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        PinCalendarIconDay(form, 5);

        var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window);
        ScreenshotBaseline.Check(frame, "datetime-fields.png");
        form.GetVisualDescendants().OfType<CalendarDatePicker>().Should().HaveCountGreaterThanOrEqualTo(3);
    }

    [AvaloniaFact]
    public void Capture_multiselect_tags_file_screenshot()
    {
        global::Avalonia.Application.Current!.RequestedThemeVariant = global::Birko.Xaml.Avalonia.Theming.BirkoThemeVariants.Light;
        var model = new Model { Skills = new List<string> { "Music", "Tech" }, Labels = new List<string> { "birko", "xaml", "forms" } };
        var form = new Form
        {
            Model = model,
            Fields = new[]
            {
                new FormField { Name = nameof(Model.Skills), Label = "Interests", Type = FieldType.MultiSelect, Options = new object[] { "Music", "Sports", "Travel", "Tech" } },
                new FormField { Name = nameof(Model.Labels), Label = "Keywords", Type = FieldType.Tags },
                new FormField { Name = nameof(Model.Attachment), Label = "Résumé", Type = FieldType.File },
            },
        };
        var window = new Window { Content = form, Width = 360, Height = 360 };
        window.Show();
        window.Measure(new global::Avalonia.Size(360, 360));
        window.Arrange(new global::Avalonia.Rect(0, 0, 360, 360));
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window);
        ScreenshotBaseline.Check(frame, "multiselect-tags-file.png");
        form.GetVisualDescendants().OfType<ListBox>().Should().ContainSingle();
    }

    [AvaloniaFact]
    public void Hint_is_rendered_under_the_field()
    {
        var form = Show(new Model(), new FormField { Name = nameof(Model.Text), Type = FieldType.Text, Hint = "we never share it" });
        form.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "we never share it").Should().BeTrue();
    }

    /// <summary>
    /// TASK-1110: Fluent stretches the TimePicker's hour / minute text to the button's height and draws it from the top.
    /// Its own 32px height hid that; at the Birko control height (38px) the digits sat at the top of the box. Each shown
    /// part's text must be vertically centred in its host.
    /// </summary>
    [AvaloniaFact]
    public void A_time_pickers_digits_are_vertically_centred()
    {
        global::Avalonia.Application.Current!.RequestedThemeVariant = global::Birko.Xaml.Avalonia.Theming.BirkoThemeVariants.Light;
        var picker = new TimePicker { SelectedTime = new TimeSpan(9, 30, 0) };
        var window = new Window { Content = new StackPanel { Children = { picker } }, Width = 400, Height = 200 };
        window.Show();
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        picker.Bounds.Height.Should().BeGreaterThan(32, "precondition: taller than Fluent's own height, where the defect shows");
        var digits = picker.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.Name is "PART_HourTextBlock" or "PART_MinuteTextBlock").ToList();
        digits.Should().HaveCount(2);
        foreach (var text in digits)
        {
            var host = (Control)text.GetVisualParent()!;
            var middle = text.Bounds.Y + text.Bounds.Height / 2;
            middle.Should().BeApproximately(host.Bounds.Height / 2, 1, $"{text.Name} '{text.Text}' is centred in its box");
            text.Bounds.Height.Should().BeLessThan(host.Bounds.Height, $"{text.Name} is sized to its text, not stretched to the box");
        }
        window.Close();
    }

    /// <summary>
    /// TASK-1112 (the user's decision): the TimePicker's border, background, corners and the divider between hours and
    /// minutes use the Birko tokens, as the date picker does. Fluent's were a dark border (#99000000) and grey dividers.
    /// </summary>
    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void A_time_picker_uses_the_theme_border_and_surface(string theme)
    {
        var app = global::Avalonia.Application.Current!;
        var variant = theme == "Dark" ? global::Birko.Xaml.Avalonia.Theming.BirkoThemeVariants.Dark : global::Birko.Xaml.Avalonia.Theming.BirkoThemeVariants.Light;
        app.RequestedThemeVariant = variant;
        try
        {
            var picker = new TimePicker { SelectedTime = new TimeSpan(9, 30, 0) };
            var window = new Window { Content = new StackPanel { Children = { picker } }, Width = 400, Height = 200 };
            window.Show();
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            global::Avalonia.Media.Color Token(string key) => ((global::Avalonia.Media.ISolidColorBrush)app.FindResource(variant, key)!).Color;
            global::Avalonia.Media.Color Of(global::Avalonia.Media.IBrush? b) => ((global::Avalonia.Media.ISolidColorBrush)b!).Color;

            Of(picker.BorderBrush).Should().Be(Token("BBorderBrush"));
            Of(picker.Background).Should().Be(Token("BBgBrush"));
            picker.CornerRadius.Should().Be(new global::Avalonia.CornerRadius(6));
            var divider = picker.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Rectangle>().Single(r => r.Name == "PART_FirstColumnDivider");
            Of(divider.Fill).Should().Be(Token("BBorderBrush"), "the line between hours and minutes is a border too");
            window.Close();
        }
        finally { app.RequestedThemeVariant = global::Birko.Xaml.Avalonia.Theming.BirkoThemeVariants.Light; }
    }
}
