using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public static class RevealDialog
{
    // Campaigns head what is meant for the Dungeon Master alone this way; a hasty click must not give it away.
    private const string SecretTitle = "DM ";

    public static bool IsForDungeonMaster(Snippet snippet) => snippet.Title.StartsWith(SecretTitle, StringComparison.Ordinal);

    public static async Task OpenAsync(GameContext game, string entryId)
    {
        if (game.State.Get<CatalogEntry>(entryId) is not { } entry)
        {
            return;
        }

        if (game.Heroes.Count == 0)
        {
            Toaster.Fail(Tr("There are no characters yet."));
            return;
        }

        List<(string Id, string Text)> parts =
        [
            (Unlock.Name, Tr($"The name: {entry.Name}")),
            .. entry.Snippets.Where(s => s.Title.Length + s.Text.Length > 0).Select(s => (s.Id, s.Title.Length > 0 ? s.Title : Beginning(s.Text))),
            .. entry.PictureIds.Select((id, i) => (id, entry.PictureIds.Count == 1 ? Tr("The picture") : Tr($"Picture {i + 1}"))),
            .. entry.Relations.Select(r => (r.Id, Tr($"The connection with {game.NameOf(r.TargetId)}"))),
        ];
        var secrets = entry.Relations.Select(r => r.Id).Concat(entry.Snippets.Where(IsForDungeonMaster).Select(s => s.Id)).ToHashSet();
        var chosen = parts.Select(p => p.Id).Except(secrets).ToHashSet();
        var people = new HashSet<string>();
        var ticks = parts.Select(p => (UIElement)Ui.Tick(p.Text, chosen.Contains(p.Id), on => _ = on ? chosen.Add(p.Id) : chosen.Remove(p.Id))).ToList();
        var form = Ui.Column(12,
            Ui.Scroll(Ui.Column(0, ticks)).At(maxWidth: 460),
            Ui.Label(Tr("For whom?")),
            new HeroPicker(game, people),
            Ui.Soft(Tr("Nobody chosen means the whole table."))).At(width: 460);
        if (await Ask.ShowAsync(Tr("What do the players learn?"), form, Tr("Unlock")) && chosen.Count > 0)
        {
            await game.SendAsync(new SetUnlocks(entry.Id, [.. chosen], people.Count > 0 ? [.. people] : [.. game.Heroes.Select(h => h.Id)]));
        }
    }

    private static string Beginning(string text)
    {
        const int Enough = 60;
        var plain = ReferenceText.ToPlainText(text).ReplaceLineEndings(" ").Trim();
        return plain.Length <= Enough ? plain : $"{plain[..Enough].TrimEnd()}…";
    }
}
