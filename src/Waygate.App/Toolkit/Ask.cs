namespace Waygate.App.Toolkit;

public static class Ask
{
    public static UIElement? Host { get; set; }

    public static XamlRoot? Root => Host?.XamlRoot;

    public static async Task<bool> ConfirmAsync(string title, string text, string yes = "Yes") =>
        await ShowAsync(title, Ui.Text(text), yes);

    public static async Task<string?> TextAsync(string title, string placeholder = "", string text = "", string yes = "OK", bool isMultiline = false)
    {
        var typed = text;
        var box = Ui.Input(text, t => typed = t, placeholder, isMultiline).At(width: 420);
        return await ShowAsync(title, box, yes) && typed.Trim().Length > 0 ? typed.Trim() : null;
    }

    public static async Task<bool> ShowAsync(string title, UIElement content, string? yes = "OK", string no = "Cancel")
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
        if (yes is not null)
        {
            dialog.PrimaryButtonText = yes;
        }

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
