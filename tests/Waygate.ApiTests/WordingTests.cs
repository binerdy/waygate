using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Dice;
using Waygate.Core.Localization;
using Waygate.Core.Rules;

namespace Waygate.ApiTests;

public sealed partial class WordingTests
{
    public static TheoryData<string> Languages { get; } = [.. Wording.Languages.Where(l => l != Wording.English)];

    private static IEnumerable<string> Terms =>
    [
        .. Enum.GetNames<Ability>(), .. Enum.GetNames<Difficulty>(), .. Enum.GetNames<RollMode>(), .. Enum.GetNames<ActionCost>().Except(["BonusAction"]), .. Enum.GetNames<AreaShape>(),
        .. EntryKind.BuiltIn, EntryKind.Hero, EntryKind.Battle, EntryKind.Note, .. LookAnimation.All, .. DiceSkin.All.Select(s => s.Name), "Tavern", "Pirate", "Wizard",
        "Story", "Abilities", "Class and skills", "Spells", "Equipment", "Something else", "Rules",
        "Name", "Species", "Class", "Subclass", "Background", "Ability bonuses", "Ability improvements", "Skills", "Expertise", "Choices", "Feats", "Power", "Belongings", "Equipped", "Gold", "Rolled hit points", "Portrait", "Appearance", "Background story", "Personality", "Weaknesses",
        "Answers", "Hit points", "Temporary hit points", "Hit dice used", "Spell slots used", "Uses spent", "Conditions", "Targets", "Place", "With the help of", "Idea", "What for", "Dice", "Picture",
        "Acrobatics", "Animal Handling", "Arcana", "Athletics", "Deception", "History", "Insight", "Intimidation", "Investigation", "Medicine", "Nature", "Perception", "Performance", "Persuasion", "Religion", "Sleight of Hand", "Stealth", "Survival",
        "Blinded", "Charmed", "Deafened", "Exhaustion", "Frightened", "Grappled", "Hidden", "Incapacitated", "Invisible", "Paralyzed", "Petrified", "Poisoned", "Prone", "Restrained", "Stunned", "Unconscious", "Concentration",
        "acid", "bludgeoning", "cold", "fire", "force", "lightning", "necrotic", "piercing", "poison", "psychic", "radiant", "slashing", "thunder",
    ];

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryTextOfTheAppIsTranslated(string language)
    {
        var texts = Wording.For(CultureInfo.GetCultureInfo(language)).Texts;
        var wanted = SourceWords.OfTheApp().Concat(Terms).Distinct().ToList();
        NoneOf("Missing", wanted.Where(t => t.Any(char.IsLetter)).Except(texts.Keys).Concat(texts.Keys.Except(wanted).Select(t => $"(unused) {t}")));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void EverySentenceOfTheTableIsTranslated(string language)
    {
        var wording = Wording.For(CultureInfo.GetCultureInfo(language));
        NoneOf("Missing", SourceWords.OfTheTable().Where(s => !wording.Sentences.ContainsKey(s) && wording.Read(s) == s));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void TranslationsKeepTheirHoles(string language)
    {
        var wording = Wording.For(CultureInfo.GetCultureInfo(language));
        Assert.Equal([], wording.Texts.Concat(wording.Sentences).Where(w => !Holes(w.Key).SetEquals(Holes(w.Value))).Select(w => w.Key));
        Assert.Equal([], wording.Texts.Concat(wording.Sentences).Where(w => string.IsNullOrWhiteSpace(w.Value) && w.Key.Trim().Length > 0).Select(w => w.Key));
    }

    [Theory]
    [InlineData("Ilva attacks Goblin with Longsword: 17, hit.", "Ilva greift Goblin mit Longsword an: 17, Treffer.")]
    [InlineData("Ilva takes 5 fire and 3 cold damage.", "Ilva erleidet Schaden: 5 Feuer und 3 Kälte.")]
    [InlineData("Ilva regains 7 hit points.", "Ilva erhält 7 Trefferpunkte zurück.")]
    [InlineData("Ilva: 2 successes, 1 failure.", "Ilva: 2 Erfolge, 1 Fehlschlag.")]
    [InlineData("Ilva is now poisoned, prone.", "Ilva ist jetzt vergiftet, liegend.")]
    [InlineData("Ilva: Dexterity check 17 – Success (physical die)", "Ilva: Geschicklichkeit-Probe 17 – Erfolg (echter Würfel)")]
    [InlineData("Strength check: Ilva 15, Bram 9", "Stärke-Probe: Ilva 15, Bram 9")]
    [InlineData("Ilva resists Dark Whisper (Recharge 5–6) (Wisdom 16 against 11).", "Ilva widersteht Dark Whisper (Recharge 5–6) (Weisheit 16 gegen 11).")]
    [InlineData("Ilva finishes a long rest.", "Ilva beendet eine lange Rast.")]
    [InlineData("Fireball: action already used.", "Fireball: Aktion schon verbraucht.")]
    [InlineData("The old mill burns.", "The old mill burns.")]
    public void FinishedSentencesAreReadInTheLanguageOfThePlayer(string english, string german) =>
        Assert.Equal(german, Wording.For(CultureInfo.GetCultureInfo("de-DE")).Read(english));

    [Fact]
    public void AnUnknownLanguageFallsBackToEnglish()
    {
        Assert.Equal(Wording.English, Wording.For(CultureInfo.GetCultureInfo("ja-JP")).Language);
        Assert.DoesNotContain(Wording.For(CultureInfo.GetCultureInfo("de-CH")).Texts.Values, t => t.Contains('ß', StringComparison.Ordinal));
    }

    private static HashSet<string> Holes(string text) => [.. Hole().Matches(text).Select(m => m.Groups[1].Value)];

    // The runner shortens the items of a collection, and these have to be read in full.
    private static void NoneOf(string problem, IEnumerable<string> texts)
    {
        var found = texts.Order(StringComparer.Ordinal).ToList();
        Assert.True(found.Count == 0, $"{problem}:\n{string.Join('\n', found)}");
    }

    [GeneratedRegex(@"\{(\d)(?::0)?\}")]
    private static partial Regex Hole();
}
