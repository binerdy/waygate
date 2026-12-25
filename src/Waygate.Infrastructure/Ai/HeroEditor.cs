using System.Globalization;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.Infrastructure.Ai;

// Writes down what the model wants for a hero, as far as level, class and rule book allow it.
internal sealed class HeroEditor(PlayerDesk desk, bool isOriginFixed)
{
    private const int MaxName = 120;
    private const int MaxText = 8000;
    private const int MaxNames = 12;

    private static readonly int[] FixedScores = [8, 10, 12, 13, 14, 15];

    private readonly RulePack pack = desk.Session.Pack;
    private readonly List<string> refused = [];

    public IReadOnlyList<string> Problems => this.refused;

    public Character Apply(Character hero, HeroEdit edit)
    {
        var changed = this.WithScores(this.WithOrigin(hero, edit), edit);
        changed = this.WithTalents(this.WithSkills(changed, edit), edit);
        changed = this.WithBelongings(this.WithSpells(changed, edit), edit);
        return this.WithAnswers(this.WithStory(changed, edit), edit);
    }

    private Character WithOrigin(Character hero, HeroEdit edit)
    {
        if (isOriginFixed && new object?[] { edit.Species, edit.Class, edit.Background, edit.Scores, edit.SpeciesBonuses }.Any(v => v is not null))
        {
            this.refused.Add("This hero was played already: species, class, background and scores stay as they are at a level-up.");
            edit = edit with { Species = null, Class = null, Background = null };
        }

        if (this.Pick(edit.Species, this.pack.Species.Select(s => (s.Id, s.Name)), "species") is { } species && species != hero.SpeciesId)
        {
            hero = hero with { SpeciesId = species, FreeSpeciesBonuses = [] };
        }

        if (this.Pick(edit.Class, this.pack.Classes.Select(c => (c.Id, c.Name)), "class") is { } chosen && chosen != hero.ClassId)
        {
            hero = hero with { ClassId = chosen, SubclassId = null, SkillIds = [], ExpertiseIds = [], SpellIds = [], ChoiceIds = [] };
        }

        if (this.Pick(edit.Background, this.pack.Backgrounds.Select(b => (b.Id, b.Name)), "background") is { } background)
        {
            hero = hero with { BackgroundId = background };
        }

        return edit.Subclass is null ? hero : this.WithSubclass(hero, edit.Subclass);
    }

    private Character WithSubclass(Character hero, string wanted)
    {
        if (this.pack.FindClass(hero.ClassId) is not { } chosen || hero.Level < chosen.SubclassLevel)
        {
            this.refused.Add("The hero cannot choose a subclass at this level.");
            return hero;
        }

        if (isOriginFixed && hero.SubclassId is not null)
        {
            this.refused.Add("The subclass is already chosen and stays.");
            return hero;
        }

        return this.Pick(wanted, chosen.Subclasses.Select(s => (s.Id, s.Name)), "subclass") is { } id ? hero with { SubclassId = id } : hero;
    }

    private Character WithScores(Character hero, HeroEdit edit)
    {
        if (isOriginFixed)
        {
            return hero;
        }

        if (edit.Scores is { } scores)
        {
            var pool = hero.RolledScores.Count == 6 ? hero.RolledScores : FixedScores;
            if (Enum.GetValues<Ability>().Select(a => scores[a]).Order().SequenceEqual(pool.Order()))
            {
                hero = hero with { BaseAbilities = scores };
            }
            else
            {
                this.refused.Add($"The scores have to be {string.Join(", ", pool.OrderDescending())} in any order.");
            }
        }

        if (edit.SpeciesBonuses is { } bonuses)
        {
            var most = this.pack.FindSpecies(hero.SpeciesId)?.FreeBonusCount ?? 0;
            hero = hero with { FreeSpeciesBonuses = this.AtMost(most, [.. bonuses.Distinct()], "free species bonuses") };
        }

        return hero;
    }

    private Character WithSkills(Character hero, HeroEdit edit)
    {
        if (edit.Skills is { } skills)
        {
            var sheet = new CharacterSheet(hero, this.pack);
            var known = hero.SkillIds.Select(this.pack.FindSkill).OfType<Skill>();
            var picked = this.PickAll(skills, sheet.SkillOptions.Union(known).Select(s => (s.Id, s.Name)), "skill to choose");
            hero = hero with { SkillIds = this.AtMost(sheet.SkillChoices, picked, "skills", hero.SkillIds) };
        }

        if (edit.Expertise is { } expertise)
        {
            var sheet = new CharacterSheet(hero, this.pack);
            var picked = this.PickAll(expertise, sheet.Skills.Where(s => s.IsProficient).Select(s => (s.Id, s.Name)), "skill the hero is proficient in");
            hero = hero with { ExpertiseIds = this.AtMost(sheet.ExpertiseChoices, picked, "skills with expertise", hero.ExpertiseIds) };
        }

        return edit.Choices is null ? hero : this.WithChoices(hero, edit.Choices);
    }

    private Character WithChoices(Character hero, IReadOnlyList<string> wanted)
    {
        var lines = new CharacterSheet(hero, this.pack).Choices;
        var picked = this.PickAll(wanted, lines.SelectMany(l => l.Options).DistinctBy(o => o.Id).Select(o => (o.Id, o.Name)), "option of a feature");
        var ids = hero.ChoiceIds.ToList();
        foreach (var line in lines)
        {
            var chosen = picked.Where(id => line.Options.Any(o => o.Id == id)).ToList();
            if (chosen.Count > 0)
            {
                ids.RemoveAll(line.ChosenIds.Contains);
                ids.AddRange(this.AtMost(line.Count, chosen, $"options of {line.Name}"));
            }
        }

        return hero with { ChoiceIds = [.. ids.Distinct()] };
    }

    // An improvement can be spent on a feat, so the feats come first.
    private Character WithTalents(Character hero, HeroEdit edit)
    {
        var improvements = edit.Improvements ?? hero.Improvements;
        if (edit.Feats is { } feats)
        {
            var picked = this.PickAll(feats, this.pack.Feats.Select(f => (f.Id, f.Name)), "feat");
            var kept = hero.FeatIds.Where(picked.Contains).ToList();
            var free = hero with { FeatIds = kept, Improvements = edit.Improvements is null ? hero.Improvements : [] };
            hero = free with { FeatIds = this.AtMost(kept.Count + new CharacterSheet(free, this.pack).FeatsLeft, [.. kept.Union(picked)], "feats"), Improvements = improvements };
        }

        if (edit.Improvements is not null)
        {
            var most = Math.Max(0, new CharacterSheet(hero, this.pack).ImprovementPoints);
            hero = hero with { Improvements = this.AtMost(most, [.. improvements.GroupBy(a => a).SelectMany(g => g.Take(2))], "improvement points") };
        }

        return edit.Powers is null ? hero : hero with { PowerIds = this.PickAll(edit.Powers, this.pack.Powers.Select(p => (p.Id, p.Name)), "power") };
    }

    private Character WithSpells(Character hero, HeroEdit edit)
    {
        if (edit.Spells is null)
        {
            return hero;
        }

        var sheet = new CharacterSheet(hero, this.pack);
        var granted = sheet.GrantedSpells.Select(s => s.Id).ToList();
        var known = hero.SpellIds.Select(this.pack.FindSpell).OfType<Spell>().ToList();
        var picked = this.PickAll(edit.Spells, sheet.SpellOptions.Union(known).Union(sheet.GrantedSpells).Select(s => (s.Id, s.Name)), "spell this hero can learn")
            .Where(id => !granted.Contains(id) || hero.SpellIds.Contains(id))
            .ToLookup(id => this.pack.FindSpell(id)!.Level == 0);
        return hero with
        {
            SpellIds =
            [
                .. this.AtMost(sheet.CantripChoices ?? int.MaxValue, [.. picked[true]], "cantrips", hero.SpellIds),
                .. this.AtMost(sheet.SpellChoices ?? int.MaxValue, [.. picked[false]], "spells", hero.SpellIds),
            ],
        };
    }

    private Character WithBelongings(Character hero, HeroEdit edit)
    {
        var items = hero.Inventory.ToList();
        foreach (var draft in edit.Belongings ?? [])
        {
            var name = PlayerDesk.Limit(draft.Name, MaxName);
            var index = items.FindIndex(i => PlayerDesk.IsCalled(name, i.Id, this.pack.NameOf(i)));
            var item = index >= 0 ? items[index] : this.Found(name);
            item = item with { Quantity = Math.Clamp(draft.Quantity, 0, 999), IsEquipped = draft.IsEquipped ?? item.IsEquipped, Notes = draft.Notes is null ? item.Notes : PlayerDesk.Limit(draft.Notes, MaxText) };
            if (index >= 0)
            {
                items[index] = item;
            }
            else
            {
                items.Add(item);
            }
        }

        return hero with { Inventory = [.. items.Where(i => i.Quantity > 0 && i.Name.Length + (i.ItemId?.Length ?? 0) > 0)], Gold = Math.Max(0, edit.Gold ?? hero.Gold) };
    }

    private InventoryItem Found(string name)
    {
        if (this.pack.Items.FirstOrDefault(i => PlayerDesk.IsCalled(name, i.Id, i.Name)) is { } item)
        {
            return InventoryItem.Carried(item);
        }

        this.refused.Add($"\"{name}\" is not in the rule book, so it is written down without values.");
        return new InventoryItem { Name = name };
    }

    private Character WithStory(Character hero, HeroEdit edit)
    {
        var directory = new CampaignDirectory(desk.State);
        string Text(string? wanted, string known) => wanted is null ? known : directory.Link(PlayerDesk.Limit(wanted, MaxText));
        return hero with
        {
            Name = edit.Name is null ? hero.Name : PlayerDesk.Limit(edit.Name, MaxName),
            Appearance = Text(edit.Appearance, hero.Appearance),
            Backstory = Text(edit.Backstory, hero.Backstory),
            Personality = Text(edit.Personality, hero.Personality),
            Weaknesses = edit.Weaknesses is null ? hero.Weaknesses : [.. edit.Weaknesses.Select(w => Text(w, string.Empty)).Where(w => w.Length > 0).Take(MaxNames)],
            PortraitId = edit.Portrait is null ? hero.PortraitId : desk.Picture(edit.Portrait).Id,
        };
    }

    private Character WithAnswers(Character hero, HeroEdit edit)
    {
        var comments = hero.Comments.ToList();
        foreach (var draft in edit.Replies ?? [])
        {
            var index = comments.FindIndex(c => c.Id == draft.CommentId.Trim());
            if (index < 0)
            {
                this.refused.Add($"There is no comment \"{draft.CommentId}\". Use an id from read_my_hero.");
                continue;
            }

            comments[index] = comments[index] with { Reply = draft.Reply is null ? comments[index].Reply : PlayerDesk.Limit(draft.Reply, MaxText), IsResolved = draft.IsDone };
        }

        return hero with { Comments = comments };
    }

    // What the hero has already may stay, even when the Dungeon Master once allowed more.
    private List<T> AtMost<T>(int most, List<T> chosen, string what, IReadOnlyList<T>? known = null)
    {
        var limit = Math.Max(most, chosen.Count(c => known?.Contains(c) == true));
        if (chosen.Count <= limit)
        {
            return chosen;
        }

        this.refused.Add(string.Create(CultureInfo.InvariantCulture, $"{chosen.Count} {what} are too many; {limit} are allowed, so only the first ones are taken."));
        return [.. chosen.OrderByDescending(c => known?.Contains(c) == true).Take(limit)];
    }

    private List<string> PickAll(IReadOnlyList<string> wanted, IEnumerable<(string Id, string Name)> options, string what)
    {
        var known = options.ToList();
        return [.. wanted.Select(w => this.Pick(w, known, what)).OfType<string>().Distinct()];
    }

    private string? Pick(string? wanted, IEnumerable<(string Id, string Name)> options, string what)
    {
        if (string.IsNullOrWhiteSpace(wanted))
        {
            return null;
        }

        var known = options.ToList();
        var exact = known.FindAll(o => PlayerDesk.IsCalled(wanted, o.Id, o.Name));
        var close = exact.Count > 0 ? exact : known.FindAll(o => o.Name.Contains(wanted.Trim(), StringComparison.OrdinalIgnoreCase));
        if (close is [var only, ..] && (exact.Count > 0 || close.Count == 1))
        {
            return only.Id;
        }

        var names = (close.Count > 0 ? close : known).Select(o => o.Name).ToList();
        this.refused.Add($"\"{wanted}\" is no {what}. Possible: {(names.Count == 0 ? "nothing at the moment" : string.Join(", ", names.Take(MaxNames)))}{(names.Count > MaxNames ? ", … (use list_hero_options)" : string.Empty)}.");
        return null;
    }
}
