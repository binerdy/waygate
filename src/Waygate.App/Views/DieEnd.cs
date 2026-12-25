using System.Globalization;
using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Dice;

namespace Waygate.App.Views;

// The last column of a way: the die to click, and what it is thrown with.
internal static class DieEnd
{
    public static WayColumn Of(GameContext game, string formula, RollMode mode, double? chance, bool allowsRealDie, ChallengeDraft draft, Func<int?, Task> roll)
    {
        var die = new DiePreview { Sides = 20, SkinId = game.Services.Settings.DiceSkinId, IsInviting = true, Width = 150, Height = 150 };
        var button = Ui.Ghost(die, () => roll(null), Tr("Roll the die"));
        button.HorizontalAlignment = HorizontalAlignment.Center;
        var column = Ui.Column(
            2,
            Centered(Ui.Text(formula, 15, isBold: true)),
            mode == RollMode.Normal ? null : Centered(Ui.Text(Tr(mode), 13, "AccentBrush")),
            button,
            chance is { } likely ? Centered(Ui.Text(Percent(likely), 20, "AccentBrush", true)) : null,
            allowsRealDie ? RealDie(draft, roll) : null);
        return new WayColumn(Tr("Click your die"), []) { End = column.At(width: 190).Align(HorizontalAlignment.Center) };
    }

    public static string Percent(double chance) => chance.ToString("P0", Words.Culture);

    public static TextBlock Centered(TextBlock text)
    {
        text.TextAlignment = TextAlignment.Center;
        text.HorizontalAlignment = HorizontalAlignment.Center;
        return text;
    }

    private static StackPanel RealDie(ChallengeDraft draft, Func<int?, Task> roll)
    {
        var input = Ui.Input(draft.Natural, t => draft.Natural = t, "1–20").At(width: 70);
        var done = Ui.IconButton(Glyph.Check, Tr("I rolled a real die"), () => int.TryParse(draft.Natural, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? roll(number) : Task.CompletedTask);
        return Ui.Column(4, Centered(Ui.Soft(Tr("or with a real die"), 11)), Ui.Row(6, input, done).Align(HorizontalAlignment.Center));
    }
}
