using System.Globalization;
using Microsoft.UI.Text;
using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.Core.Catalog;

namespace Waygate.App.Toolkit;

// The building blocks of every screen. Screens are plain functions of the campaign state.
public static class Ui
{
    private static readonly FontFamily BodyFont = new("ms-appx:///Uno.Fonts.Inter/Fonts/Inter.ttf#Inter");

    public static SolidColorBrush Brush(string key) => ThemeService.Brush(key);

    public static TextBlock Text(string text, double size = 14, string brush = "TextBrush", bool isBold = false, bool wraps = true) => new()
    {
        Text = text,
        FontFamily = BodyFont,
        FontSize = size,
        Foreground = Brush(brush),
        FontWeight = isBold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = wraps ? TextWrapping.Wrap : TextWrapping.NoWrap,
        TextTrimming = wraps ? TextTrimming.None : TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Soft(string text, double size = 13, bool wraps = true) => Text(text, size, "TextSoftBrush", wraps: wraps);

    public static TextBlock Title(string text) => Display(text, 30);

    public static TextBlock Heading(string text) => Display(text, 19);

    public static TextBlock Display(string text, double size, string brush = "TextBrush")
    {
        var block = Text(text, size, brush, true);
        block.FontFamily = new FontFamily(ThemeService.Current.DisplayFont);
        return block;
    }

    public static TextBlock Label(string text)
    {
        var block = Text(text.ToUpper(Words.Culture), 11, "TextSoftBrush", true, false);
        block.CharacterSpacing = 60;
        return block;
    }

    public static StackPanel Column(double spacing, params IEnumerable<UIElement?> children) => Stack(Orientation.Vertical, spacing, children);

    public static StackPanel Row(double spacing, params IEnumerable<UIElement?> children) => Stack(Orientation.Horizontal, spacing, children);

    public static FlowPanel Flow(double spacing, params IEnumerable<UIElement?> children)
    {
        var panel = new FlowPanel { Spacing = spacing };
        AddAll(panel, children);
        return panel;
    }

    // Columns like "240,*,Auto"; the children fill them from left to right.
    public static Grid Columns(string widths, double spacing, params IEnumerable<UIElement?> children)
    {
        var grid = new Grid { ColumnSpacing = spacing };
        foreach (var width in widths.Split(','))
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = LengthOf(width) });
        }

        var index = 0;
        foreach (var child in children)
        {
            if (child is FrameworkElement element)
            {
                Grid.SetColumn(element, index);
                grid.Children.Add(element);
            }

            index++;
        }

        return grid;
    }

    public static Grid Rows(string heights, double spacing, params IEnumerable<UIElement?> children)
    {
        var grid = new Grid { RowSpacing = spacing };
        foreach (var height in heights.Split(','))
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = LengthOf(height) });
        }

        var index = 0;
        foreach (var child in children)
        {
            if (child is FrameworkElement element)
            {
                Grid.SetRow(element, index);
                grid.Children.Add(element);
            }

            index++;
        }

        return grid;
    }

    public static Grid Layers(params IEnumerable<UIElement?> children)
    {
        var grid = new Grid();
        AddAll(grid, children);
        return grid;
    }

    public static Border Card(UIElement? child, double padding = 16, string brush = "PanelBrush") => new()
    {
        Child = child,
        Padding = new Thickness(padding),
        Background = Brush(brush),
        BorderBrush = Brush("LineBrush"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
    };

    public static Border Section(string title, UIElement? child, params IEnumerable<UIElement?> tools) =>
        Card(Column(12, Columns("*,Auto", 8, Heading(title), Row(6, tools)), child));

    public static Border Chip(string text, string brush = "AccentSoftBrush", string ink = "TextBrush") => new()
    {
        Background = Brush(brush),
        CornerRadius = new CornerRadius(9),
        Padding = new Thickness(8, 2, 8, 3),
        VerticalAlignment = VerticalAlignment.Center,
        Child = Text(text, 12, ink, wraps: false),
    };

    public static ScrollViewer Scroll(UIElement child, double padding = 0) => new()
    {
        Content = child,
        Padding = new Thickness(padding),
        HorizontalScrollMode = ScrollMode.Disabled,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    };

    public static FontIcon Icon(string glyph, double size = 16, string brush = "TextBrush") => new() { Glyph = glyph, FontSize = size, Foreground = Brush(brush) };

    public static Button Primary(string text, Func<Task> action, string? glyph = null)
    {
        var button = Button(text, action, glyph, "OnAccentBrush");
        button.Background = Brush("AccentBrush");
        button.BorderBrush = Brush("AccentBrush");
        return button;
    }

    public static Button Button(string text, Func<Task> action, string? glyph = null, string ink = "TextBrush")
    {
        var label = Text(text, 14, ink, wraps: false);
        var button = new Button { Content = glyph is null ? label : Row(8, Icon(glyph, 14, ink), label), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 7, 14, 8) };
        AutomationName(button, text);
        button.Click += async (_, _) => await RunAsync(button, action);
        return button;
    }

    public static Button Button(string text, Action action, string? glyph = null, string ink = "TextBrush") => Button(text, AsTask(action), glyph, ink);

    public static Button Danger(string text, Func<Task> action, string? glyph = null) => Button(text, action, glyph, "DangerBrush");

    public static Button Ghost(UIElement content, Func<Task> action, string? name = null)
    {
        var button = new Button
        {
            Content = content,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 6, 8, 6),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        if (name is not null)
        {
            AutomationName(button, name);
        }

        button.Click += async (_, _) => await RunAsync(button, action);
        return button;
    }

    public static Button Ghost(UIElement content, Action action, string? name = null) => Ghost(content, AsTask(action), name);

    public static Button IconButton(string glyph, string tip, Func<Task> action, string brush = "TextSoftBrush")
    {
        var button = Ghost(Icon(glyph, 15, brush), action, tip);
        button.VerticalAlignment = VerticalAlignment.Center;
        ToolTipService.SetToolTip(button, tip);
        return button;
    }

    public static Button IconButton(string glyph, string tip, Action action, string brush = "TextSoftBrush") => IconButton(glyph, tip, AsTask(action), brush);

    public static Button Link(string text, Action action)
    {
        var button = Ghost(Text(text, 14, "AccentBrush", wraps: false), action, text);
        button.Padding = new Thickness(2, 0, 2, 0);
        return button;
    }

    // A row that shows whether it is the selected one.
    public static Button Pick(UIElement content, bool isSelected, Action action, string? name = null)
    {
        var button = Ghost(content, action, name);
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        if (isSelected)
        {
            button.Background = Brush("AccentSoftBrush");
        }

        return button;
    }

    public static TextBox Input(string text, Action<string> changed, string placeholder = "", bool isMultiline = false, string? header = null)
    {
        var box = new TextBox
        {
            Text = text.ReplaceLineEndings("\r"),
            PlaceholderText = placeholder,
            AcceptsReturn = isMultiline,
            TextWrapping = isMultiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            CornerRadius = new CornerRadius(8),
            IsSpellCheckEnabled = false,
            Header = header is null ? null : Soft(header, 12),
        };
        if (isMultiline)
        {
            box.MinHeight = 84;
        }

        AutomationName(box, header ?? placeholder);
        var known = box.Text;
        box.TextChanged += (_, _) =>
        {
            // A new box reports its first text as a change too.
            if (box.Text != known)
            {
                known = box.Text;
                changed(known.ReplaceLineEndings("\n"));
            }
        };
        return box;
    }

    public static TextBox Number(double? value, Action<double?> changed, string? header = null, double width = 88)
    {
        var box = Input(value?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty, t =>
        {
            if (t.Length == 0)
            {
                changed(null);
            }
            else if (double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number))
            {
                changed(number);
            }
        }, header: header);
        box.Width = width;
        box.HorizontalAlignment = HorizontalAlignment.Left;
        return box;
    }

    public static ToggleSwitch Toggle(string text, bool isOn, Action<bool> changed)
    {
        var toggle = new ToggleSwitch { IsOn = isOn, OnContent = Text(text), OffContent = Text(text) };
        AutomationName(toggle, text);
        toggle.Toggled += (_, _) => changed(toggle.IsOn);
        return toggle;
    }

    public static CheckBox Tick(string text, bool isOn, Action<bool> changed)
    {
        var box = new CheckBox { IsChecked = isOn, Content = Text(text), MinWidth = 0 };
        AutomationName(box, text);
        box.Checked += (_, _) => changed(true);
        box.Unchecked += (_, _) => changed(false);
        return box;
    }

    public static ComboBox Choice<T>(IReadOnlyList<T> items, T? selected, Func<T, string> label, Action<T> changed, string? header = null, string placeholder = "")
    {
        var box = new ComboBox { PlaceholderText = placeholder, CornerRadius = new CornerRadius(8), MinWidth = 140, Header = header is null ? null : Soft(header, 12) };
        foreach (var item in items)
        {
            box.Items.Add(new ComboBoxItem { Content = label(item) });
        }

        box.SelectedIndex = items.Index().Where(i => Equals(i.Item, selected)).Select(i => i.Index).DefaultIfEmpty(-1).First();
        AutomationName(box, header ?? placeholder);
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0)
            {
                changed(items[box.SelectedIndex]);
            }
        };
        return box;
    }

    public static Border Meter(double share, string brush = "SuccessBrush", double height = 7)
    {
        var filled = Math.Clamp(share, 0, 1);
        var bar = new Border { Background = Brush(brush), CornerRadius = new CornerRadius(height / 2) };
        var track = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(filled, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(1 - filled, GridUnitType.Star) } } };
        track.Children.Add(bar);
        return new Border { Child = track, Height = height, Background = Brush("StageDeepBrush"), CornerRadius = new CornerRadius(height / 2) };
    }

    // Text with @references as links.
    public static TextBlock Rich(string text, Action<string> open, double size = 14, string brush = "TextBrush")
    {
        var block = Text(string.Empty, size, brush);
        block.VerticalAlignment = VerticalAlignment.Top;
        block.LineHeight = size * 1.5;
        foreach (var part in ReferenceText.Split(text))
        {
            if (part.TargetId is not { } target)
            {
                AddPlain(block, part.Text.Replace(ReferenceText.Unknown, Tr("someone or something unknown"), StringComparison.Ordinal));
                continue;
            }

            var run = new Microsoft.UI.Xaml.Documents.Run { Text = Words.Known(part.Text) };
            var link = new Microsoft.UI.Xaml.Documents.Hyperlink { Foreground = Brush("AccentBrush"), UnderlineStyle = Microsoft.UI.Xaml.Documents.UnderlineStyle.None };
            run.FontWeight = FontWeights.SemiBold;
            link.Inlines.Add(run);
            link.Click += (_, _) => open(target);
            block.Inlines.Add(link);
        }

        return block;
    }

    public static UIElement Empty(string glyph, string title, string text, UIElement? action = null)
    {
        var column = Column(10, Icon(glyph, 34, "AccentBrush"), Heading(title), Soft(text), action);
        column.MaxWidth = 420;
        column.HorizontalAlignment = HorizontalAlignment.Center;
        column.VerticalAlignment = VerticalAlignment.Center;
        column.Margin = new Thickness(24);
        foreach (var child in column.Children.OfType<FrameworkElement>())
        {
            child.HorizontalAlignment = HorizontalAlignment.Center;
        }

        foreach (var block in column.Children.OfType<TextBlock>())
        {
            block.TextAlignment = TextAlignment.Center;
        }

        return column;
    }

    public static Border Line() => new() { Height = 1, Background = Brush("LineBrush"), HorizontalAlignment = HorizontalAlignment.Stretch };

    public static T At<T>(this T element, double width = double.NaN, double height = double.NaN, double maxWidth = double.PositiveInfinity)
        where T : FrameworkElement
    {
        element.Width = width;
        element.Height = height;
        element.MaxWidth = maxWidth;
        return element;
    }

    public static T Margin<T>(this T element, double left, double top = 0, double right = 0, double bottom = 0)
        where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }

    public static T Align<T>(this T element, HorizontalAlignment horizontal, VerticalAlignment vertical = VerticalAlignment.Center)
        where T : FrameworkElement
    {
        element.HorizontalAlignment = horizontal;
        element.VerticalAlignment = vertical;
        return element;
    }

    public static T Enabled<T>(this T element, bool isEnabled)
        where T : Control
    {
        element.IsEnabled = isEnabled;
        return element;
    }

    public static T Tip<T>(this T element, string text)
        where T : FrameworkElement
    {
        ToolTipService.SetToolTip(element, new ToolTip { Content = Text(text).At(maxWidth: 360) });
        return element;
    }

    public static string WithSign(int number) => number.ToString("+0;-0;+0", CultureInfo.InvariantCulture);

    public static async Task RunAsync(Control? source, Func<Task> action)
    {
        source?.IsEnabled = false;
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is Core.RuleException or HttpRequestException or IOException or InvalidOperationException or OperationCanceledException or UnauthorizedAccessException)
        {
            Toaster.Fail(exception.Message);
        }
        finally
        {
            source?.IsEnabled = true;
        }
    }

    private static Func<Task> AsTask(Action action) => () =>
    {
        action();
        return Task.CompletedTask;
    };

    private static void AutomationName(FrameworkElement element, string name) => Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(element, name);

    private static StackPanel Stack(Orientation orientation, double spacing, IEnumerable<UIElement?> children)
    {
        var panel = new StackPanel { Orientation = orientation, Spacing = spacing };
        AddAll(panel, children);
        return panel;
    }

    private static void AddPlain(TextBlock block, string text)
    {
        foreach (var (words, isBold) in Markdown.Split(text).Where(p => p.Text.Length > 0))
        {
            var run = new Microsoft.UI.Xaml.Documents.Run { Text = words };
            if (isBold)
            {
                run.FontWeight = FontWeights.Bold;
            }

            block.Inlines.Add(run);
        }
    }

    private static void AddAll(Panel panel, IEnumerable<UIElement?> children)
    {
        foreach (var child in children.OfType<UIElement>())
        {
            panel.Children.Add(child);
        }
    }

    private static GridLength LengthOf(string text) => text switch
    {
        "Auto" => GridLength.Auto,
        "*" => new GridLength(1, GridUnitType.Star),
        [.., '*'] => new GridLength(double.Parse(text[..^1], CultureInfo.InvariantCulture), GridUnitType.Star),
        _ => new GridLength(double.Parse(text, CultureInfo.InvariantCulture)),
    };
}
