using System.Globalization;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// For everything the players do that nobody prepared.
public static class QuickEntry
{
    private static readonly string[] Kinds = [EntryKind.Event, EntryKind.Person, EntryKind.Location, EntryKind.Item, EntryKind.Secret, EntryKind.Quest];

    public static async Task<string?> CreateAsync(GameContext game, string? nearId)
    {
        var kind = EntryKind.Event;
        var name = string.Empty;
        var text = string.Empty;
        var tells = false;
        var form = Ui.Column(14,
            Ui.Choice(Kinds, kind, Tr, k => kind = k, Tr("What is it?")),
            Ui.Input(name, t => name = t, Tr("The bridge gives way"), header: Tr("Name")),
            new ReferenceBox(game, text, t => text = t, Tr("What happens or what one can see")),
            Ui.Tick(Tr("Tell it to everyone right away"), tells, on => tells = on),
            nearId is null ? null : Ui.Soft(Tr($"Connected with {game.NameOf(nearId)}."))).At(width: 440);
        if (!await Ask.ShowAsync(Tr("Quick event"), form, Tr("Create")))
        {
            return null;
        }

        var entry = new CatalogEntry
        {
            Kind = kind,
            Name = name.Trim().Length > 0 ? name.Trim() : FirstWords(text),
            Snippets = [new Snippet { Text = text.Trim() }],
            Relations = nearId is null ? [] : [new Relation { TargetId = nearId }],
        };
        if (!(await game.SendAsync(new PutDocument(entry, string.Create(CultureInfo.InvariantCulture, $"Add {entry.Name}")))).IsAccepted)
        {
            return null;
        }

        if (tells && text.Trim().Length > 0)
        {
            await game.SendAsync(new SetUnlocks(entry.Id, [Unlock.Name, .. entry.Snippets.Select(s => s.Id)], [.. game.Heroes.Select(h => h.Id)]));
            await game.SendAsync(new TellStory(text.Trim(), []));
        }

        return entry.Id;
    }

    private static string FirstWords(string text)
    {
        const int Few = 5;
        var words = ReferenceText.ToPlainText(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? Tr("Something unexpected") : string.Join(' ', words.Take(Few));
    }
}
