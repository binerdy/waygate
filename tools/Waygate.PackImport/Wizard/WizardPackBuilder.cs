using Waygate.Core.Rules;
using Waygate.PackImport.Markup;
using Waygate.PackImport.Reading;

namespace Waygate.PackImport.Wizard;

internal static class WizardPackBuilder
{
    private const string Attribution = """
        Wands & Wizards v1.4 by u/Murphen44 (r/WandsAndWizards), with work by MadManNBlueBox.
        https://www.gmbinder.com/share/-LsXE64qLDdLgBczM2kA
        https://www.gmbinder.com/share/-M-WtrKeZNFdEXq0MKXw
        https://discord.gg/zcmbyMt
        Digital edition: W.A.N.D.S. by Wizzlethorpe Labs, https://wands.wizzlethorpe.com
        Unofficial fan content for private use at your own table.
        """;

    public static async Task<RulePack> BuildAsync(string source)
    {
        var features = await Compendium.ReadAsync(source, "Features");
        var chapters = await ChaptersAsync(source);
        var tableIds = new UniqueIds();
        var tables = (await Compendium.ReadAsync(source, "Roll Tables")).Select(t => RollTableReader.Read(t, tableIds)).ToList();
        var schools = WizardSchoolReader.Read(chapters["Chapter 3 - Schools of Magic"].Outline);
        var cloaks = MarkdownTables.Read(chapters["Chapter 5 - Equipment"].Outline.Require("Cloaks (Armor)").Lines)[0];
        var (speciesIds, backgroundIds, spellIds, itemIds) = (new UniqueIds(), new UniqueIds(), new UniqueIds(), new UniqueIds());
        var chapterIds = new UniqueIds();
        return new RulePack
        {
            Id = "wizard",
            Name = "Wands & Wizards",
            Description = "Young witches and wizards at a school of magic: houses, casting styles, schools of magic, spells and magical creatures.",
            Attribution = Attribution.ReplaceLineEndings("\n"),
            Extends = "base",
            Theme = "wizard",
            Terms = new Dictionary<string, string> { ["species"] = "House", ["class"] = "Casting style", ["subclass"] = "School of magic", ["dm"] = "Headmaster" },
            Skills = WizardSkills.New,
            Species = [.. (await Compendium.ReadAsync(source, "Houses")).Select(h => WizardSpeciesReader.Read(h, speciesIds))],
            Classes = WizardClassReader.Read(chapters["Chapter 2 - Casting Styles"].Outline, schools),
            Backgrounds = [.. (await Compendium.ReadAsync(source, "Backgrounds")).Select(b => WizardBackgroundReader.Read(b, features, tables, backgroundIds))],
            Feats = WizardFeatReader.Read(chapters["Chapter 6 - Feats"].Outline, features),
            Spells = [.. (await Compendium.ReadAsync(source, "Spells")).Select(s => WizardSpellReader.Read(s, spellIds))],
            Items = [.. (await Compendium.ReadAsync(source, "Items")).Select(i => WizardItemReader.Read(i, cloaks, itemIds))],
            Creatures = await CreaturesAsync(source, chapters["Chapter 3 - Schools of Magic"].Outline),
            Chapters =
            [
                .. chapters.Values.Select(c => new RuleText { Id = chapterIds.For(c.Title), Name = c.Title, Category = c.Title.StartsWith("Appendix", StringComparison.Ordinal) ? "Appendix" : "Rules", Text = c.Text }),
                .. tables,
            ],
        };
    }

    private static async Task<IReadOnlyList<Creature>> CreaturesAsync(string source, MarkdownSection schools)
    {
        var ids = new UniqueIds();
        return
        [
            .. (await Compendium.ReadAsync(source, "Creatures")).Select(c => WizardCreatureReader.Read(c, "Creature", ids)),
            .. (await Compendium.ReadAsync(source, "Magical Pets")).Select(c => WizardCreatureReader.Read(c, "Magical pet", ids)),
            .. (await Compendium.ReadAsync(source, "Animagus Forms")).Select(c => WizardCreatureReader.Read(c, "Animagus form", ids, FoundryFormula.AnimagusProficiency, AnimagusArmor(c.Title, schools))),
        ];
    }

    private static int AnimagusArmor(string title, MarkdownSection schools)
    {
        var text = schools.Require($"{title.Split(' ')[0]} Form").Body;
        return Facts.FirstNumber(text[text.IndexOf("Armor Class", StringComparison.Ordinal)..]) + FoundryFormula.AnimagusProficiency;
    }

    private static async Task<SortedDictionary<string, (string Title, string Text, MarkdownSection Outline)>> ChaptersAsync(string source)
    {
        var result = new SortedDictionary<string, (string Title, string Text, MarkdownSection Outline)>(new ChapterOrder());
        foreach (var file in Directory.EnumerateFiles(Path.Combine(source, "Rules"), "*.md").Where(f => Path.GetFileName(f) != "index.md"))
        {
            var (meta, body) = FrontMatter.Split(await File.ReadAllTextAsync(file));
            var text = WikiText.Cleaned(body);
            result[Path.GetFileNameWithoutExtension(file)] = (meta["title"], text, MarkdownOutline.Parse(text));
        }

        return result;
    }
}
