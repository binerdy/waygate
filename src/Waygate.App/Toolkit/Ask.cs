namespace Waygate.App.Toolkit;

public static class Ask
{
    public static UIElement? Host { get; set; }

    public static XamlRoot? Root => Host?.XamlRoot;

    public static async Task<bool> ConfirmAsync(string title, string text, string? yes = null) =>
        await ShowAsync(title, Ui.Text(text), yes ?? Tr("Yes"));

    public static async Task<string?> TextAsync(string title, string placeholder = "", string text = "", string? yes = null, bool isMultiline = false, Func<string, bool>? isValid = null, string problem = "")
    {
        var typed = text;
        var hint = Ui.Text(problem);
        hint.Visibility = Visibility.Collapsed;
        var dialog = Dialog(title, Ui.Column(8, Ui.Input(text, t => typed = t, placeholder, isMultiline), hint).At(width: 420), yes ?? Tr("OK"), Tr("Cancel"));
        dialog.PrimaryButtonClick += (_, click) =>
        {
            click.Cancel = isValid?.Invoke(typed) == false;
            hint.Visibility = click.Cancel ? Visibility.Visible : Visibility.Collapsed;
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary && typed.Trim().Length > 0 ? typed.Trim() : null;
    }

    public static async Task<bool> ShowAsync(string title, UIElement content, string? yes = "OK", string? no = null)
    {
        var dialog = Dialog(title, content, yes, no ?? Tr("Cancel"));
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    // Shows all items with a mark on the chosen one; a click chooses and closes.
    public static async Task<string?> ChooseAsync(string title, IReadOnlyList<string> items, string? selected, string empty)
    {
        const int Many = 12;
        string? chosen = null;
        var dialog = Dialog(title, new Border(), null, Tr("Cancel"));
        var rows = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };
        var list = Ui.Scroll(rows).At(height: 400);
        var search = items.Count > Many ? Ui.Input(string.Empty, Show, Tr("Search")) : null;
        dialog.Content = Ui.Column(12, search, list).At(width: 460);
        Show(string.Empty);
        await dialog.ShowAsync();
        return chosen;

        void Show(string filter)
        {
            var found = items.Where(i => i.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
            rows.Content = found.Count == 0 ? Ui.Soft(empty) : Ui.Column(2, found.Select(Row)).Margin(0, 0, 16);
        }

        Button Row(string item)
        {
            var isSelected = item == selected;
            var row = Ui.Pick(Ui.Columns("*,Auto", 8, Ui.Text(item, isBold: isSelected), isSelected ? Ui.Icon(Glyph.Check, 14, "AccentBrush") : null), isSelected, () =>
            {
                chosen = item;
                dialog.Hide();
            }, item);
            if (isSelected)
            {
                row.Loaded += (_, _) => row.StartBringIntoView();
            }

            return row;
        }
    }

    public static ContentDialog Dialog(string title, UIElement content, string? yes, string no)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = Root,
            Title = Ui.Heading(title),
            Content = content,
            CloseButtonText = no,
            DefaultButton = ContentDialogButton.Primary,
            RequestedTheme = ElementTheme.Dark,
        };

        // The usual limit of 548 cuts off wider forms.
        dialog.Resources["ContentDialogMaxWidth"] = 900.0;
        if (yes is not null)
        {
            dialog.PrimaryButtonText = yes;
        }

        return dialog;
    }
}
