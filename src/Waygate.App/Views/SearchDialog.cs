using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public static class SearchDialog
{
    private const int Shown = 80;

    public static async Task<T?> ChooseAsync<T>(string title, IReadOnlyList<T> items, Func<T, string> name, Func<T, string> details, Func<T, string> text)
        where T : class => await ShowAsync(title, items, name, details, text, 1) is [var chosen, ..] ? chosen : null;

    public static Task<IReadOnlyList<T>> ChooseManyAsync<T>(string title, IReadOnlyList<T> items, Func<T, string> name, Func<T, string> details, Func<T, string> text, Func<T, IReadOnlyList<T>, bool>? fits = null)
        where T : class => ShowAsync(title, items, name, details, text, int.MaxValue, fits);

    private static async Task<IReadOnlyList<T>> ShowAsync<T>(string title, IReadOnlyList<T> items, Func<T, string> name, Func<T, string> details, Func<T, string> text, int limit, Func<T, IReadOnlyList<T>, bool>? fits = null)
        where T : class
    {
        var chosen = new List<T>();
        var query = string.Empty;
        var list = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, IsTabStop = false };
        var about = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false, Height = 150, Content = Ui.Soft(Tr("Choose one to read about it.")) };
        void Choose(T item)
        {
            if (!chosen.Remove(item))
            {
                if (chosen.Count >= limit)
                {
                    chosen.Clear();
                }

                chosen.Add(item);
            }

            about.Content = Ui.Scroll(Ui.Column(4, Ui.Text(name(item), isBold: true), Ui.Soft(text(item))));
            Fill();
        }

        void Fill()
        {
            var found = items.Where(i => name(i).Contains(query, StringComparison.CurrentCultureIgnoreCase) || details(i).Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
            var lines = found.Take(Shown).Select(i =>
            {
                var isChosen = chosen.Contains(i);
                return (UIElement)Ui.Pick(Ui.Columns("18,*,Auto", 8, isChosen ? Ui.Icon(Glyph.Check, 13, "AccentBrush") : new Grid(), Ui.Text(name(i)), Ui.Soft(details(i), 12, false).At(maxWidth: 190)), isChosen, () => Choose(i), name(i)).Enabled(isChosen || fits?.Invoke(i, chosen) != false);
            });
            list.Content = Ui.Scroll(Ui.Column(1, [.. lines, found.Count > Shown ? Ui.Soft(Tr($"{found.Count - Shown} more. Type to narrow it down.")) : null])).At(height: 330);
        }

        Fill();
        var search = Ui.Input(string.Empty, t =>
        {
            query = t.Trim();
            Fill();
        }, Tr("Search"));
        return await Ask.ShowAsync(title, Ui.Column(10, search, list, about).At(width: 500), Tr("Choose")) ? chosen : [];
    }
}
