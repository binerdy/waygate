using System.Globalization;
using System.Text.RegularExpressions;
using Waygate.Core.Rules;

namespace Waygate.PackImport.Reading;

internal static partial class EffectReader
{
    public static Effect Read(string markdown)
    {
        var text = Emphasis().Replace(markdown, string.Empty);
        var higherLevels = HigherLevels().Match(text);
        var main = higherLevels.Success ? text[..higherLevels.Index] : text;
        var (damage, damageStart, _, damageCount) = DamageReader.Read(main);
        var attack = Attack(main);
        var isAttack = attack.IsAttack;
        var saves = Save().Matches(main).Where(m => !IsBesidesTheEffect(main, m)).ToList();
        var save = saves.Count == 0 ? null : ReadSave(saves[0], main);
        var isDamageFromSave = isAttack && save is not null && damageStart > saves[0].Index;
        var conditions = Conditions(main, isAttack, saves);
        var healing = isAttack || damage.Count > 0 ? null : HealingDice(main);
        var area = (isAttack && save is null) || main.Contains("regurgitate", StringComparison.OrdinalIgnoreCase) ? null : AreaReader.Read(main);
        return attack with
        {
            Save = save,
            Damage = damage,
            Healing = healing,
            Area = isAttack ? null : area?.Area,
            IsAroundSelf = !isAttack && area?.IsAroundSelf == true,
            MaxTargets = area is null ? MaxTargets(main) : 1,
            Conditions = conditions,
            HigherLevelDice = higherLevels.Success ? PerLevelDice(text[higherLevels.Index..]) : null,
            HasMore = isDamageFromSave
                || (area is null && UnreadArea().IsMatch(main))
                || damageCount > damage.Count
                || (healing is null && damage.Count + conditions.Count == 0)
                || (damage.Count == 0 && !isAttack && save is null)
                || (isAttack && save?.HalvesDamage == true)
                || saves.Exists(s => s.Groups["other"].Success)
                || saves.Select(s => s.Groups["ability"].Value.ToUpperInvariant()).Distinct().Count() > 1
                || (healing is not null && ModifierHealing().IsMatch(main))
                || Leftover().IsMatch(BeforeKnownPhrases(main)),
        };
    }

    private static Effect Attack(string text)
    {
        var bonus = ToHit().Match(text);
        var spell = SpellAttack().Match(text);
        var isAttack = bonus.Success || spell.Success;
        var reach = Reach().Match(text);
        var range = Range().Match(text);
        var isMelee = reach.Success || (spell.Success && spell.Groups["kind"].Value.StartsWith('m', StringComparison.Ordinal));
        return new Effect
        {
            IsAttack = isAttack,
            AttackBonus = bonus.Success ? int.Parse(bonus.Groups["bonus"].Value, CultureInfo.InvariantCulture) : null,
            IsRanged = isAttack && !isMelee && (range.Success || spell.Success),
            ReachFeet = reach.Success ? Feet(reach, "feet") : null,
            RangeFeet = range.Success ? Feet(range, "feet") : Distance(text, isAttack),
            LongRangeFeet = range.Success && range.Groups["long"].Success ? Feet(range, "long") : null,
        };
    }

    private static int? Distance(string text, bool isAttack) => !isAttack && Within().Match(text) is { Success: true } match ? Feet(match, "feet") : null;

    private static SaveRequirement ReadSave(Match match, string text) => new(
        Abilities.Parse(match.Groups["ability"].Value)!.Value,
        match.Groups["dc"].Success ? int.Parse(match.Groups["dc"].Value, CultureInfo.InvariantCulture) : null,
        HalfOnSave().IsMatch(text));

    private static List<string> Conditions(string text, bool isAttack, List<Match> saves)
    {
        if (!isAttack && saves.Count == 0)
        {
            return [];
        }

        var start = isAttack ? 0 : saves[0].Index;
        return ConditionReader.InflictedFirst(LateCondition().Replace(text[start..], " "));
    }

    private static bool IsBesidesTheEffect(string text, Match save)
    {
        var before = text[..save.Index];
        var sentence = before[(before.LastIndexOfAny(['.', '\n']) + 1)..];
        return OwnSave().IsMatch(sentence + save.Value) || LaterSave().IsMatch(sentence);
    }

    private static string? HealingDice(string text)
    {
        var match = Healing().Match(text);
        return match.Success ? DamageReader.Compact(match.Groups["dice"].Value) : null;
    }

    private static string? PerLevelDice(string text)
    {
        var match = PerLevel().Match(text);
        return match.Success ? DamageReader.Compact(match.Groups["dice"].Value) : null;
    }

    private static int MaxTargets(string text)
    {
        var match = Several().Match(text);
        return match.Success ? Markup.Names.Number(match.Groups["count"].Value) ?? 1 : 1;
    }

    private static string BeforeKnownPhrases(string text) => KnownPhrase().Replace(text, " ");

    private static int Feet(Match match, string group) => Markup.Names.Number(match.Groups[group].Value) ?? 0;

    [GeneratedRegex(@"[*_]+")]
    private static partial Regex Emphasis();

    [GeneratedRegex(@"\bat higher levels?\b|when you cast this (?:spell|\w+) (?:using|with|at) a (?:\w+ )*(?:slot|higher)", RegexOptions.IgnoreCase)]
    private static partial Regex HigherLevels();

    [GeneratedRegex(@"\+\s*(?<bonus>\d+)\s*to\s+hit", RegexOptions.IgnoreCase)]
    private static partial Regex ToHit();

    [GeneratedRegex(@"\b(?:makes?|making|with)\s+(?:an?|one|two|three)?\s*(?<kind>melee|ranged)?\s*spell attacks?\b", RegexOptions.IgnoreCase)]
    private static partial Regex SpellAttack();

    [GeneratedRegex(@"\breach\s+(?<feet>\d+)\s*(?:-?\s*(?:ft|feet|foot))", RegexOptions.IgnoreCase)]
    private static partial Regex Reach();

    [GeneratedRegex(@"\brange\s*(?:of\s+)?(?<feet>[\d,]+)(?:\s*(?:ft\.?|feet)?\s*/\s*(?<long>[\d,]+))?\s*(?:ft|feet)|\breach\s+(?<feet>\d+)\s*/\s*(?<long>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Range();

    [GeneratedRegex(@"\bcreatures? (?:in|inside) (?:the|that|its) (?:area|wall)", RegexOptions.IgnoreCase)]
    private static partial Regex UnreadArea();

    [GeneratedRegex(@"\b(?:within|up to)\s+(?:it\s+)?(?<feet>\d+)\s*(?:feet|foot|ft)\b(?!\s+(?:high|long|wide|tall|in ))", RegexOptions.IgnoreCase)]
    private static partial Regex Within();

    [GeneratedRegex(@"\b(?:DC\s*(?<dc>\d+)\s+)?(?<ability>" + Abilities.Pattern + @")\s+(?:(?<other>or\s+(?:" + Abilities.Pattern + @"))\s+)?(?:saving throws?|saves?\b)|(?<ability>" + Abilities.Pattern + @")\s+saving throws?\s*\(DC\s*(?<dc>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Save();

    [GeneratedRegex(@"(?:advantage|disadvantage|proficien\w+|bonus|immun\w+|resist\w*|automatically|penalty|subtract\w*)\b[^.]*$|\byou (?:must |can |may )?(?:make|succeed)|\bto (?:strength|dexterity|constitution|intelligence|wisdom|charisma) (?:checks|saving)|(?:its|your|their|all)\s+(?:strength|dexterity|constitution|intelligence|wisdom|charisma)\s+sav\w+(?: throws?)?$", RegexOptions.IgnoreCase)]
    private static partial Regex OwnSave();

    [GeneratedRegex(@"\b(?:tries|attempts?|tried) to\b|(?:start|end) of (?:each|its|every)|(?:as an|its|an) action,? (?:the|a|an|it|that|to)\b(?! you)|\beach time|\bwhenever\b|\bto end the\b|\bevery (?:\w+ )?(?:hours?|days?|minutes?)|\bafter (?:each|every|\d+)|\brepeat|\btakes \d+ (?:points of )?damage or more", RegexOptions.IgnoreCase)]
    private static partial Regex LaterSave();

    [GeneratedRegex(@"half (?:as much|the |of |that |damage|its )|\bhalf on a success|halves|(?:or|for) half\b", RegexOptions.IgnoreCase)]
    private static partial Regex HalfOnSave();

    [GeneratedRegex(@"[^.\n]*(?:fails? (?:the|its|this|a|their) (?:saving throw|save|second|third)\s*(?:throw )?by \d+|by 5 or more|natural 1\b|three (?:times|failures)|fails? (?:three|a second|its second)|third failure|second failure|at the (?:start|end) of (?:its|each|the) next)[^.\n]*", RegexOptions.IgnoreCase)]
    private static partial Regex LateCondition();

    [GeneratedRegex(@"(?:regains?|restores?|healed? for|heals?|recovers?)\s+(?:a number of\s+|an amount of\s+)?(?:(?:hit points|HP|health)\s+equal to\s+)?(?:\d+\s*)?(?:[a-z ]{0,60}\+\s*)?\(?(?<dice>\d+d\d+(?:\s*\+\s*\d+(?!d))?)", RegexOptions.IgnoreCase)]
    private static partial Regex Healing();

    [GeneratedRegex(@"(?:hit points|HP)[^.]*(?:modifier|\d+d\d+\s*\+\s*your|[×x]\s*your)|\d+d\d+\s*\+\s*(?:\d+\s*[×x]\s*)?(?:your|the)", RegexOptions.IgnoreCase)]
    private static partial Regex ModifierHealing();

    [GeneratedRegex(@"(?:damage|healing|hit points|roll)[^.]*?increases?\s+by\s+(?<dice>\d+d\d+)[^.]*?\bfor (?:each|every) (?:\w+ )?(?:slot )?levels? above", RegexOptions.IgnoreCase)]
    private static partial Regex PerLevel();

    [GeneratedRegex(@"\bup to (?<count>two|three|four|five|six|seven|eight|nine|ten|twelve)\b(?: \w+){0,2} (?:creatures|targets|beasts|humanoids|people)", RegexOptions.IgnoreCase)]
    private static partial Regex Several();

    [GeneratedRegex(@"\bat the end of each of its turns,? (?:the|a|an) [\w-]+ (?:can|may) (?:make|repeat|attempt)[^.]*\.|\b(?:it|someone|the|a|an|another) ?(?:[\w-]+ ){0,8}(?:can|may) (?:use|take) (?:its|an|their) action to[^.]*\.|\b(?:repeat(?:s|ing)? (?:the|its|this) sav\w+(?: throw)?[^.]*|make another[^.]*sav\w+ throw[^.]*|ending the (?:effect|condition)[^.]*|can't be (?:charmed|frightened)[^.]*|until (?:this|the) grapple ends|advantage on the attack roll)", RegexOptions.IgnoreCase)]
    private static partial Regex KnownPhrase();

    [GeneratedRegex(@"\+\s*your\b|\b(?:pushed|pulled|knocked back|hurled|shoved|moved|subtracts?|penalty|additionally|in addition|thrown|flung|teleport\w*|speed|disadvantage|advantage|additional|extra|summon\w*|swallow\w*|instead|at the (?:start|end) of (?:each|its|the|every)|for the first|following (?:effects|options|ways)|enters? the|ends? its turn|moves? into|each time|whenever|per round|once per|hit point maximum|temporary hit points|difficult terrain|reduced to 0|half its|disarm\w*|drops? (?:whatever|what|everything|one)|can't (?:speak|take|use|make|cast|move|regain)|cannot (?:speak|take|use|make|cast|move|regain)|by \d+ or more|as an? (?:bonus )?action|subsequent|recharge\w*|attach\w*|curse\w*|disease\w*|exhaustion|immune to|vulnerab\w+|ability score|dispel\w*|dies|destroyed)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Leftover();
}
