using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public static class ChronicleRow
{
    public static string GlyphFor(ChronicleKind kind) => kind switch
    {
        ChronicleKind.Told => Glyph.Library,
        ChronicleKind.Shown => Glyph.Picture,
        ChronicleKind.Discovered => Glyph.Unlock,
        ChronicleKind.Battle => Glyph.Swords,
        _ => Glyph.Star,
    };

    public static Grid Build(GameContext game, ChronicleEvent moment)
    {
        var content = moment.Kind switch
        {
            ChronicleKind.Shown => Shown(game, moment.First),
            ChronicleKind.Discovered => Discovered(game, moment),
            ChronicleKind.Told => Ui.Rich(moment.First.Text, game.Open, 15),
            _ => Ui.Text(Read(moment.First.Text), 15, isBold: true),
        };
        if (PrivateMark.IsPrivate(moment.First))
        {
            content = PrivateMark.Frame(Ui.Column(4, PrivateMark.Label(game, moment.First), content));
        }

        var time = Ui.Soft(moment.At.ToLocalTime().ToString("t", Words.Culture), 12, false);
        time.VerticalAlignment = VerticalAlignment.Top;
        time.Margin = new Thickness(0, 3, 0, 0);
        return Ui.Columns("62,20,*", 10, time, Ui.Icon(GlyphFor(moment.Kind), 14, "AccentBrush").Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(0, 4), content);
    }

    private static StackPanel Shown(GameContext game, LogEntry entry)
    {
        var caption = Chronicle.CaptionOf(entry);
        var picture = PictureDialog.Opener(game, entry.PictureId!, caption, 190);
        picture.HorizontalAlignment = HorizontalAlignment.Left;
        return Ui.Column(6, picture, caption.Length > 0 ? Ui.Rich(caption, game.Open, 15) : null);
    }

    private static UIElement Discovered(GameContext game, ChronicleEvent moment)
    {
        var known = moment.Entries.Select(e => e.EntryId).OfType<string>().Distinct().Where(id => game.State.Get<CatalogEntry>(id) is not null).ToList();
        var links = known.Select(id =>
        {
            var names = game.IsDungeonMaster ? PrivateMark.NamesOf(game, moment.Entries.Where(e => e.EntryId == id).SelectMany(e => e.CharacterIds)) : string.Empty;
            var link = Ui.Link(game.NameOf(id), () => game.Open(id));
            return names.Length > 0 ? link.Tip(names) : link;
        });
        return known.Count == 0 ? Ui.Rich(Read(moment.First.Text), game.Open, 15) : Ui.Flow(8, [Ui.Soft(Tr("Discovered:"), 14), .. links]);
    }
}
