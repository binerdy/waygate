using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public static class SearchDialog
{
    private const int Shown = 80;

    public static async Task<T?> ChooseAsync<T>(string title, IReadOnlyList<T> items, Func<T, string> name, Func<T, string> details, Func<T, string> text)
        where T : class
    {
        T? chosen = null;
        var query = string.Empty;
        var list = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, IsTabStop = false };
        var about = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };
        void Fill()
        {
            var found = items.Where(i => name(i).Contains(query, StringComparison.CurrentCultureIgnoreCase) || details(i).Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
            var lines = found.Take(Shown).Select(i => (UIElement)Ui.Pick(Ui.Columns("*,Auto", 8, Ui.Text(name(i)), Ui.Soft(details(i), 12, false).At(maxWidth: 190)), ReferenceEquals(i, chosen), () =>
            {
                chosen = i;
                about.Content = Ui.Scroll(Ui.Soft(text(i))).At(height: 130);
                Fill();
            }, name(i)));
            list.Content = Ui.Scroll(Ui.Column(1, [.. lines, found.Count > Shown ? Ui.Soft(Tr($"{found.Count - Shown} more. Type to narrow it down.")) : null])).At(height: 330);
        }

        Fill();
        var search = Ui.Input(string.Empty, t =>
        {
            query = t.Trim();
            Fill();
        }, Tr("Search"));
        return await Ask.ShowAsync(title, Ui.Column(10, search, list, about).At(width: 500), Tr("Choose")) ? chosen : null;
    }
}
