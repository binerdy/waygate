using System.Diagnostics;
using Waygate.App.Services;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;

namespace Waygate.App.Printing;

public static class HeroExport
{
    public const string Extension = ".pdf";

    public static async Task SaveAsync(GameContext game, IReadOnlyList<Character> heroes)
    {
        if (heroes.Count == 0)
        {
            Toaster.Fail(Tr("There is no character to print yet."));
            return;
        }

        var name = heroes is [var only] ? only.Name : Tr($"{game.State.Info.Name}, characters");
        if (await Files.PickTargetAsync(string.Join('_', name.Split(Path.GetInvalidFileNameChars())), Extension, Tr("PDF file")) is not { } path)
        {
            return;
        }

        await File.WriteAllBytesAsync(path, await CreateAsync(game, name, heroes));
        Toaster.Say(Tr("The character sheet is saved."));
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
    }

    public static async Task<byte[]> CreateAsync(GameContext game, string name, IReadOnlyList<Character> heroes)
    {
        ArgumentNullException.ThrowIfNull(heroes);
        var printed = new List<PrintedHero>();
        foreach (var hero in heroes)
        {
            var portrait = hero.PortraitId is { } id ? await game.PictureBytesAsync(id) : null;
            printed.Add(new PrintedHero(game.SheetOf(hero), game.State.Get<Member>(hero.MemberId)?.Name ?? string.Empty, portrait ?? []));
        }

        return await Task.Run(() => HeroPrint.Create(name, printed));
    }
}
