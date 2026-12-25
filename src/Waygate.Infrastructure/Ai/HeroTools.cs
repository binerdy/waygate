using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Ai;

internal sealed class HeroTools(PlayerDesk desk)
{
    private const int MaxOptions = 60;
    private const int ExtractLength = 160;

    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.ReadHero, "read_my_hero", "Returns the whole character sheet of this player's hero as they are writing it: scores, skills, choices, spells, belongings, texts, what is still open at this level, and the comments of the Dungeon Master with their ids."),
        ToolFactory.Create(this.ListOptions, "list_hero_options", "Lists what the hero may choose from at the current level, as the rules allow it. Use it before propose_hero."),
        ToolFactory.Create(this.ProposeHero, "propose_hero", "Suggests changes to the hero: any part of the sheet, the texts, belongings, and answers to the Dungeon Master's comments. Give only what changes. A second call adds to the suggestion that is still waiting. Nothing changes until the player accepts it."),
        ToolFactory.Create(this.ProposeStep, "propose_hero_step", "Suggests one step on the way to a finished hero, such as rolling the scores or sending the hero to the Dungeon Master for review. Nothing happens until the player accepts it."),
    ];

    private static string Names(IEnumerable<string?> names) => string.Join(", ", names.OfType<string>()) is { Length: > 0 } text ? text : "none";

    private static string Explain(Character hero) => hero.Status switch
    {
        CharacterStatus.Draft => "still being created; not sent to the Dungeon Master yet",
        CharacterStatus.Submitted => "waiting for the review of the Dungeon Master",
        CharacterStatus.ChangesRequested when hero.IsSettled => "a new level is open: choose what is new and send it for review",
        CharacterStatus.ChangesRequested => "the Dungeon Master commented; answer and send it again",
        _ => "in play; changes are suggested to the Dungeon Master and count once they agree",
    };

    private static string About(ReviewComment comment) =>
        $"- [{comment.Id}] {(comment.Topic.Length > 0 ? $"({comment.Topic}) " : string.Empty)}{comment.Text}{(comment.Reply.Length > 0 ? $" | answer: {comment.Reply}" : string.Empty)} | {(comment.IsResolved ? "done" : "OPEN")}";

    private static IEnumerable<HeroDifference> Answers(Character before, Character after)
    {
        var answered = after.Comments.Except(before.Comments).Select(c => string.Join(" → ", new[] { c.Text, c.Reply }.Where(t => t.Length > 0))).ToList();
        return answered.Count == 0 ? [] : [new HeroDifference("Answers", string.Empty, string.Empty, answered, [])];
    }

    private static IEnumerable<string> StillOpen(CharacterSheet sheet) =>
        [.. CharacterAudit.Review(sheet), .. sheet.Character.Comments.Where(c => !c.IsResolved).Select(c => $"Comment of the Dungeon Master: {About(c)[2..]}")];

    private static IEnumerable<string> Texts(Character hero)
    {
        yield return $"Appearance: {hero.Appearance}";
        yield return $"Personality: {hero.Personality}";
        yield return $"Weaknesses: {string.Join("; ", hero.Weaknesses)}";
        yield return $"Background story: {hero.Backstory}";
    }

    private static IEnumerable<string> Sheet(CharacterSheet sheet)
    {
        var hero = sheet.Character;
        var pack = sheet.Pack;
        yield return $"{pack.Term("species", "Species")}: {sheet.Species?.Name ?? "not chosen"}. {pack.Term("class", "Class")}: {sheet.Class?.Name ?? "not chosen"}. Subclass: {sheet.Subclass?.Name ?? "none"}. {pack.Term("background", "Background")}: {sheet.Background?.Name ?? "not chosen"}.";
        yield return $"Abilities with all bonuses: {string.Join(", ", Enum.GetValues<Ability>().Select(a => string.Create(CultureInfo.InvariantCulture, $"{a} {sheet.Abilities[a]} ({sheet.Abilities.Modifier(a):+0;-0;+0})")))}";
        yield return $"Scores before bonuses: {string.Join(", ", Enum.GetValues<Ability>().Select(a => string.Create(CultureInfo.InvariantCulture, $"{a} {hero.BaseAbilities[a]}")))}. Rolled: {(hero.RolledScores.Count > 0 ? string.Join(", ", hero.RolledScores) : "no, the fixed scores apply")}.";
        yield return $"Free species bonuses: {Names(hero.FreeSpeciesBonuses.Select(a => a.ToString()))} of {sheet.Species?.FreeBonusCount ?? 0}. Improvement points: {Names(hero.Improvements.Select(a => a.ToString()))} of {Math.Max(0, sheet.ImprovementPoints)}.";
        yield return $"Chosen skills ({hero.SkillIds.Count} of {sheet.SkillChoices}): {Names(hero.SkillIds.Select(id => pack.FindSkill(id)?.Name))}. Granted: {Names(sheet.GrantedSkills.Select(id => pack.FindSkill(id)?.Name))}. Expertise ({hero.ExpertiseIds.Count} of {sheet.ExpertiseChoices}): {Names(hero.ExpertiseIds.Select(id => pack.FindSkill(id)?.Name))}.";
        foreach (var line in sheet.Choices)
        {
            yield return $"Choice {line.Name} ({line.ChosenIds.Count} of {line.Count}): {Names(line.Options.Where(o => line.ChosenIds.Contains(o.Id)).Select(o => o.Name))}";
        }

        yield return $"Feats: {Names(hero.FeatIds.Select(id => pack.Feats.FirstOrDefault(f => f.Id == id)?.Name))}. More feats to choose: {sheet.FeatsLeft}.";
        if (hero.PowerIds.Count > 0)
        {
            yield return $"{pack.Term("power", "Power")}: {Names(hero.PowerIds.Select(id => pack.Powers.FirstOrDefault(p => p.Id == id)?.Name))}";
        }

        if (sheet.Class?.SpellAbility is not null)
        {
            var spells = hero.SpellIds.Select(pack.FindSpell).OfType<Spell>().ToLookup(s => s.Level == 0);
            yield return $"Cantrips ({spells[true].Count()} of {sheet.CantripChoices ?? 0}): {Names(spells[true].Select(s => s.Name))}. Spells ({spells[false].Count()} of {sheet.SpellChoices?.ToString(CultureInfo.InvariantCulture) ?? "any number"}): {Names(spells[false].Select(s => s.Name))}. Always known: {Names(sheet.GrantedSpells.Select(s => s.Name))}. Highest spell level: {sheet.HighestSpellLevel}.";
        }

        yield return $"Features: {Names(sheet.Features.Select(f => f.Name).Distinct())}";
        yield return $"Belongings: {(hero.Inventory.Count > 0 ? HeroText.Inventory(hero.Inventory) : "none")}. Gold: {hero.Gold}.";
    }

    private string ReadHero([Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var known = desk.Hero(hero);
        var written = HeroPlan.TargetOf(desk.State, known);
        var sheet = new CharacterSheet(written, desk.Session.Pack);
        var lines = new List<string> { $"{written.Name} (id: {known.Id}), level {known.Level}. Status: {Explain(known)}." };
        if (desk.State.Get<HeroChange>(HeroChange.IdOf(known.Id)) is { } change)
        {
            lines.Add($"The player is preparing changes ({(change.IsWaiting ? "sent to the Dungeon Master" : "not sent yet")}). Below is the version with these changes.");
        }

        lines.AddRange(Sheet(sheet));
        lines.AddRange(Texts(written));
        lines.Add($"Hit points now: {known.HitPoints} of {sheet.MaxHitPoints}. Conditions: {Names(known.Conditions)}. AC {sheet.ArmorClass}, speed {sheet.Speed} ft.");
        lines.Add(string.Join('\n', ["Still open:", .. StillOpen(sheet).DefaultIfEmpty("nothing").Select(i => $"- {i}")]));
        if (written.Comments.Count > 0)
        {
            lines.Add(string.Join('\n', ["Comments of the Dungeon Master:", .. written.Comments.Select(About)]));
        }

        if (this.Waiting(known) is { } waiting)
        {
            lines.Add($"A suggestion is already waiting for the player; the next propose_hero adds to it. It changes: {Names(waiting.Changes.Select(c => c.Field))}.");
        }

        return string.Join('\n', lines);
    });

    private Suggestion? Waiting(Character hero) => desk.Suggestions.Open.FirstOrDefault(s => s.Hero?.CharacterId == hero.Id);

    private string ListOptions(
        [Description("What to list.")] HeroOption what,
        [Description("Only options with these words.")] string? query = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var words = TextSearch.Words(query);
        var found = this.Options(what, hero)
            .Where(o => words.Count == 0 || TextSearch.Score(words, o.Name, o.Text) > 0)
            .Select(o => string.Join(": ", new[] { o.Name, TextSearch.Extract(o.Text, words, ExtractLength) }.Where(t => t.Length > 0)))
            .ToList();
        var heading = found.Count > MaxOptions ? $"{found.Count} options, the first {MaxOptions}. Use a query to see others:" : $"{found.Count} options:";
        return found.Count == 0 ? "There is nothing to choose here at the moment." : string.Join('\n', [heading, .. found.Take(MaxOptions).Select(f => $"- {f}")]);
    });

    private IEnumerable<(string Name, string Text)> Options(HeroOption what, string? hero)
    {
        var pack = desk.Session.Pack;
        if (what == HeroOption.Dice)
        {
            return DiceSkin.All.Select(s => (s.Name, s.Theme));
        }

        var sheet = this.Waiting(desk.Hero(hero)) is { Hero: { } plan } ? new CharacterSheet(plan.After, pack) : new CharacterSheet(HeroPlan.TargetOf(desk.State, desk.Hero(hero)), pack);
        return what switch
        {
            HeroOption.Species => pack.Species.Select(s => (s.Name, s.Text)),
            HeroOption.Classes => pack.Classes.Select(c => (c.Name, $"Most important: {Names(c.MainAbilities.Select(a => a.ToString()))}. {c.Text}")),
            HeroOption.Subclasses => sheet.Class is { } chosen && sheet.Character.Level >= chosen.SubclassLevel ? chosen.Subclasses.Select(s => (s.Name, s.Text)) : [],
            HeroOption.Backgrounds => pack.Backgrounds.Select(b => (b.Name, b.Text)),
            HeroOption.Skills => sheet.SkillOptions.Select(s => (s.Name, s.Ability.ToString())),
            HeroOption.Expertise => sheet.ExpertiseChoices > 0 ? sheet.Skills.Where(s => s.IsProficient).Select(s => (s.Name, s.Ability.ToString())) : [],
            HeroOption.Choices => sheet.Choices.SelectMany(c => c.Options.Select(o => ($"{o.Name} [{c.Name}, {c.Count} to choose]", o.Text))),
            HeroOption.Feats => sheet.FeatsLeft > 0 ? pack.Feats.Select(f => (f.Name, f.Prerequisite.Length > 0 ? $"Needs {f.Prerequisite}. {f.Text}" : f.Text)) : [],
            HeroOption.Powers => pack.Powers.Select(p => (p.Name, p.Text)),
            HeroOption.Spells => sheet.SpellOptions.OrderBy(s => s.Level).ThenBy(s => s.Name, StringComparer.Ordinal).Select(s => (string.Create(CultureInfo.InvariantCulture, $"{s.Name} [{(s.Level == 0 ? "cantrip" : $"level {s.Level}")}]"), s.Text)),
            HeroOption.Items => pack.Items.Select(i => (i.Name, string.Join(", ", new[] { i.Category, i.Cost }.Where(t => t.Length > 0)))),
            _ => desk.State.All<Picture>().Select(p => ($"{p.Name} (id: {p.Id})", string.Join(", ", p.Tags))),
        };
    }

    private string ProposeHero(
        [Description("Only the parts that change; leave everything else out.")] HeroEdit changes,
        [Description("One or two sentences for the player: what changes and why it fits.")] string? reason = null,
        [Description("True when the hero should go to the Dungeon Master for review right after the player accepts.")] bool sendForReview = false,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var known = desk.Hero(hero);
        if (known is { Status: CharacterStatus.Submitted, IsSettled: false })
        {
            throw PlayerDesk.No("The Dungeon Master is reviewing this character. The player has to wait for the answer.");
        }

        var waiting = this.Waiting(known);
        var before = HeroPlan.TargetOf(desk.State, known);
        var editor = new HeroEditor(desk, known.IsSettled && HeroPlan.IsDirect(known));
        var after = editor.Apply(waiting?.Hero?.ApplyTo(before) ?? before, changes);
        var differences = HeroComparison.Between(before, after, desk.Session.Pack).Concat(Answers(before, after)).ToList();
        if (differences.Count == 0)
        {
            return string.Join('\n', ["Nothing was proposed: nothing would change.", .. editor.Problems]);
        }

        var plan = new HeroPlan(known.Id, before, after, sendForReview || waiting?.IsSent == true);
        var answer = desk.Put(
            new Suggestion
            {
                Topic = SuggestionTopic.Character,
                Title = after.Name,
                Reason = reason ?? waiting?.Reason ?? string.Empty,
                Changes = differences,
                IsSent = plan.IsSent,
                IsDraft = !plan.IsSent && !HeroPlan.IsDirect(known),
                Hero = plan,
                Commands = plan.Commands,
                StillFits = s => s.Get<Character>(known.Id) is { IsActive: true } now && now.MemberId == known.MemberId,
            },
            waiting?.Id);
        return string.Join('\n', [answer, .. editor.Problems, "Still open after this:", .. StillOpen(new CharacterSheet(after, desk.Session.Pack)).DefaultIfEmpty("nothing").Select(i => $"- {i}")]);
    });

    private string ProposeStep(
        [Description("RollScores and RollHitPoints roll real dice at the table. SendForReview hands the hero to the Dungeon Master. DiscardChanges drops changes to a hero in play that are not decided yet.")] HeroStep step,
        [Description("One sentence for the player.")] string? reason = null,
        [Description("Name of the hero, when the player has several or chooses a new one.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        if (step == HeroStep.ChooseCharacter)
        {
            var free = desk.State.All<Character>().Where(c => c is { IsActive: true, MemberId: null }).ToList();
            var chosen = free.Find(c => PlayerDesk.IsCalled(hero ?? string.Empty, c.Id, c.Name)) ?? throw PlayerDesk.No($"Say which free character: {Names(free.Select(c => c.Name))}.");
            return desk.Suggest($"{chosen.Name}: choose this character", [new ClaimCharacter(chosen.Id)], reason, stillFits: s => s.Get<Character>(chosen.Id) is { MemberId: null });
        }

        var known = desk.Hero(hero);
        return step switch
        {
            HeroStep.LeaveCharacter => desk.Suggest($"{known.Name}: leave this character", [new LeaveCharacter(known.Id)], reason),
            HeroStep.RollScores => desk.Suggest($"{known.Name}: roll the ability scores", [new RollAbilityScores(known.Id)], reason),
            HeroStep.RollHitPoints => desk.Suggest($"{known.Name}: roll hit points", [new RollHitPoints(known.Id)], reason),
            HeroStep.TakeAverageHitPoints => desk.Suggest($"{known.Name}: take the average hit points", [new RollHitPoints(known.Id, true)], reason),
            HeroStep.DiscardChanges => desk.Suggest($"{known.Name}: discard the changes", [new DropHeroChange(known.Id)], reason),
            _ => desk.Suggest($"{known.Name}: send for review", this.Sending(known), reason),
        };
    });

    private IReadOnlyList<Command> Sending(Character hero)
    {
        if (HeroPlan.IsDirect(hero))
        {
            return [new SubmitCharacter(hero.Id)];
        }

        var change = desk.State.Get<HeroChange>(HeroChange.IdOf(hero.Id)) ?? throw PlayerDesk.No("There are no changes to send.");
        return [new SaveHeroChange(change with { Status = CharacterStatus.Submitted })];
    }
}
