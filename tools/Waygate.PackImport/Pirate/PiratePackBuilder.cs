using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Pirate;

internal static partial class PiratePackBuilder
{
    private const string Attribution = """
        Dungeons and Devil Fruits (unofficial One Piece conversion) by Cody (OneWorldHD), https://twitter.com/OneWorldHD
        Encyclopedia written with Anvil, Straw, Kami, Omar and Djinny; edited by Skylarke, Timjo and Alieno.
        Player's Handbook: https://homebrewery.naturalcrit.com/share/ItlMSW6ztZTm
        Dungeon Master's Guide: https://homebrewery.naturalcrit.com/share/sK-UDzk7x8U_
        Devil Fruit Encyclopedia: https://homebrewery.naturalcrit.com/share/24DkobVl8IGZ
        https://discord.gg/2TrWf6FH5e
        Unofficial, non-profit fan content for private use at your own table. One Piece belongs to Eiichiro Oda and Shueisha.
        """;

    public static async Task<RulePack> BuildAsync(string source)
    {
        var player = await BookAsync(source, "Player.txt");
        var master = await BookAsync(source, "Dungeon Master.txt");
        var encyclopedia = await BookAsync(source, "Encyclopedia.txt");
        var races = Chapter(player, "Chapter 2");
        var classChapter = Chapter(player, "Chapter 3");
        var crew = Chapter(player, "Chapter 4");
        var custom = Chapter(player, "Chapter 6");
        var powers = Chapter(player, "Chapter 7");
        var (classIds, backgroundIds) = (new UniqueIds(), new UniqueIds());
        var backgrounds = crew.Children.SkipWhile(s => s.Title != "Backgrounds").Skip(1).TakeWhile(s => s.Title != "Crew Faction").ToList();
        var classes = ClassSpec.All.Select(s => PirateClassReader.Read(classChapter, s, classIds)).ToList();
        return new RulePack
        {
            Id = "pirate",
            Name = "Dungeons & Devil Fruits",
            Description = "Pirates, marines and Devil Fruit powers on the Grand Line: races, classes, crew roles, 240 Devil Fruits, sea monsters and ships.",
            Attribution = Attribution.ReplaceLineEndings("\n"),
            Extends = "base",
            Theme = "pirate",
            Terms = new Dictionary<string, string> { ["species"] = "Race", ["power"] = "Devil Fruit" },
            Species = PirateSpeciesReader.Read(races),
            Classes = classes,
            Backgrounds = [.. backgrounds.Select(b => PirateBackgroundReader.Read(b, backgroundIds))],
            Feats = PirateFeatReader.Read(custom.Require("Feats"), powers),
            Spells = PirateSpellReader.Read(Chapter(player, "Chapter 8")),
            Items = PirateItemReader.Read(Chapter(player, "Chapter 5"), Chapter(master, "Chapter 4")),
            Creatures = Creatures(classChapter, master, encyclopedia),
            Powers = PirateFruitReader.Read(encyclopedia),
            Chapters = Chapters(player, master, encyclopedia, [.. races.Children.Where(IsRace), .. backgrounds]),
        };
    }

    private static IReadOnlyList<RuleText> Chapters(MarkdownSection player, MarkdownSection master, MarkdownSection encyclopedia, IReadOnlyList<MarkdownSection> structured)
    {
        var ids = new UniqueIds();
        var crewRoles = Chapter(player, "Chapter 4").Require("Crew Roles").Children.Where(c => c.Level == 3).ToList();
        var classChapter = Chapter(player, "Chapter 3");
        var classParts = classChapter.Children.Where(c => c.Level == 2).ToList();
        var feats = Chapter(player, "Chapter 6").Require("Feats").Children;
        var spellLists = Chapter(player, "Chapter 8").Children;
        var known = new HashSet<MarkdownSection>([.. structured, .. crewRoles, .. classParts, .. feats, .. spellLists]);
        bool IsElsewhere(MarkdownSection section) => known.Contains(section) || PirateFeatReader.IsAdvancement(section) || section.Title.Equals("Table Of Contents", StringComparison.OrdinalIgnoreCase);
        return
        [
            .. PirateChapterReader.Read(player, string.Empty, IsElsewhere, ids),
            .. crewRoles.Select(r => new RuleText { Id = ids.For(r.Title), Name = r.Title, Category = "Crew role", Text = r.FullText }),
            .. PirateChapterReader.Read(master, "Dungeon Master", IsElsewhere, ids),
            .. PirateChapterReader.Read(WithoutFruits(encyclopedia), "Devil Fruit Encyclopedia", IsElsewhere, ids),
        ];
    }

    private static MarkdownSection WithoutFruits(MarkdownSection encyclopedia)
    {
        var fruits = PirateFruitReader.Sections(encyclopedia).ToHashSet();
        var rest = new MarkdownSection(0, string.Empty);
        rest.Children.AddRange(encyclopedia.Children.Where(c => !c.Descendants.Any(fruits.Contains)));
        return rest;
    }

    private static IReadOnlyList<Creature> Creatures(MarkdownSection classChapter, MarkdownSection master, MarkdownSection encyclopedia)
    {
        var ids = new UniqueIds();
        var manual = Chapter(master, "Chapter 3");
        return
        [
            .. manual.Children.SelectMany(s => StatBlocks.In(s.AllLines).Select(b => PirateCreatureReader.Read(b, s.Title, ids))),
            .. classChapter.Children.Where(s => s.Title.EndsWith("Abominations", StringComparison.Ordinal)).SelectMany(s => StatBlocks.In(s.AllLines).Select(b => PirateCreatureReader.Read(b, s.Title, ids))),
            .. PirateFruitReader.Sections(encyclopedia).SelectMany(s => StatBlocks.In(s.AllLines).Select(b => PirateCreatureReader.Read(b, "Devil Fruit form", ids) with { Text = $"Form granted by the {s.Title}." })),
            .. StatBlocks.In(Chapter(master, "Chapter 2").AllLines).Where(b => b.Parts.Any(p => p.Title.StartsWith("Hull", StringComparison.OrdinalIgnoreCase))).Select(b => ShipReader.Read(b, ids)),
        ];
    }

    private static bool IsRace(MarkdownSection section) => section.Children.Any(c => c.Title.EndsWith("Traits", StringComparison.OrdinalIgnoreCase));

    private static MarkdownSection Chapter(MarkdownSection book, string start) => book.Children.First(c => c.Title.StartsWith(start, StringComparison.OrdinalIgnoreCase));

    private static async Task<MarkdownSection> BookAsync(string source, string file) =>
        MarkdownOutline.Parse(TableOfContents().Replace(HomebreweryText.Cleaned(await File.ReadAllTextAsync(Path.Combine(source, file))), string.Empty));

    [GeneratedRegex(@"^\s*- (\*\*)?\[?.*\(Page \d+\).*$", RegexOptions.Multiline)]
    private static partial Regex TableOfContents();
}
