using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;

namespace Waygate.App.Views;

public static class PrivateMark
{
    public const string Brush = "SecretBrush";

    public static bool IsPrivate(LogEntry entry) => entry is { Kind: LogKind.Story, IsForEveryone: false };

    public static string TextFor(GameContext game, LogEntry entry)
    {
        if (!game.IsDungeonMaster)
        {
            return entry.IsForOthersToo ? Tr("Not for everyone") : Tr("Only for you");
        }

        var names = NamesOf(game, entry.CharacterIds);
        return names.Length > 0 ? Tr($"Only for {names}") : Tr("Only you see it");
    }

    // Seats that were removed meanwhile are nobody's business any more.
    public static string NamesOf(GameContext game, IEnumerable<string> characterIds) => string.Join(", ", game.Heroes.Where(h => characterIds.Contains(h.Id)).Select(h => h.Name));

    public static UIElement Label(GameContext game, LogEntry entry) => Ui.Row(6, Ui.Icon(Glyph.Lock, 11, Brush), Ui.Text(TextFor(game, entry), 12, Brush, true, false));

    public static Grid Frame(UIElement content) => Ui.Layers(
        new Border { Background = Ui.Brush(Brush), Opacity = 0.13, CornerRadius = new CornerRadius(8) },
        new Border { Child = content, BorderBrush = Ui.Brush(Brush), BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 6, 10, 8) });
}
