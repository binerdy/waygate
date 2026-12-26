using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Views;

// Used by players for their own character and by the Dungeon Master for any.
public sealed partial class HeroBuilder : UserControl
{
    private static readonly int[] Levels = [.. Enumerable.Range(1, 20)];
    private static readonly int[] StandardArray = [15, 14, 13, 12, 10, 8];

    private readonly GameContext game;
    private readonly HeroDraft draft;
    private readonly string? changeId;
    private readonly ContentControl sidebar = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };

    public HeroBuilder(GameContext game, Character hero, HeroChange? change = null)
    {
        this.game = game;
        this.changeId = change?.Id;
        this.draft = change is null ? HeroDraft.Of(game, hero) : HeroDraft.OfChange(game, change);
        var form = new Live(game, () => LiveKey.Of(this.draft.Sync(), this.IsSuggestion && game.Session.Status == ConnectionStatus.Online), this.Form);
        this.Content = Ui.Columns("*,290", 0, form, new Border { Child = Ui.Scroll(this.sidebar, 18), Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) });
    }

    private RulePack Pack => this.game.Pack;

    private Character Hero => this.draft.Value;

    private bool IsSuggestion => this.changeId is not null;

    private static TextBlock? Hint(string? text) => string.IsNullOrWhiteSpace(text) ? null : Ui.Soft(text, 12);

    private static IReadOnlyList<RuleFeature> WithBonuses(string bonuses, IReadOnlyList<RuleFeature> features) =>
        bonuses.Length > 0 ? [new RuleFeature { Id = "bonus", Name = Tr("Ability bonuses"), Text = bonuses }, .. features] : [.. features];

    private static FlowPanel AbilityPicks(IReadOnlyList<Ability> chosen, int limit, Action<IReadOnlyList<Ability>> set, bool allowsTwice = false) => Ui.Flow(6, Enum.GetValues<Ability>().Select(a =>
    {
        var count = chosen.Count(x => x == a);
        return Ui.Button(count > 1 ? $"{Tr(a)} ×{count}" : Tr(a), () =>
        {
            if (count > 0 && (!allowsTwice || count > 1 || chosen.Count >= limit))
            {
                set([.. chosen.Where(x => x != a)]);
            }
            else if (chosen.Count < limit)
            {
                set([.. chosen, a]);
            }
        }, ink: count > 0 ? "AccentBrush" : "TextBrush");
    }));

    private static string AboutClass(ClassDefinition choice) => choice.MainAbilities.Count == 0 ? choice.Text : $"{choice.Text}\n\n{Tr("Most important")}: {Names(choice)}";

    private static string Names(ClassDefinition choice) => string.Join(", ", choice.MainAbilities.Select(a => Tr(a)));

    private static IReadOnlyList<RuleFeature> Matters(ClassDefinition choice) => choice.MainAbilities.Count == 0 ? [] : [new RuleFeature { Id = "main", Name = Tr("Most important"), Text = Names(choice) }];

    private static AbilityScores FixedScores(ClassDefinition? choice)
    {
        Ability[] order = [.. choice?.MainAbilities ?? [], Ability.Constitution, Ability.Dexterity, Ability.Wisdom, Ability.Charisma, Ability.Strength, Ability.Intelligence];
        return order.Distinct().Zip(StandardArray).Aggregate(new AbilityScores(), (scores, pair) => scores.With(pair.First, pair.Second));
    }

    // With a single choice, the new one takes the place of the old one.
    private static IReadOnlyList<string> Toggled(IReadOnlyList<string> known, string id, ChoiceLine choice)
    {
        if (known.Contains(id))
        {
            return [.. known.Where(x => x != id)];
        }

        var kept = choice.Count == 1 ? known.Where(x => !choice.ChosenIds.Contains(x)) : known;
        return choice.Count > 1 && choice.ChosenIds.Count >= choice.Count ? known : [.. kept, id];
    }

    private static UIElement Cards<T>(IReadOnlyList<T> items, string? selected, Func<T, string> id, Func<T, string> name, Func<T, string> text, Action<string> choose)
        where T : class
    {
        if (items.Count > 24)
        {
            var current = items.FirstOrDefault(i => id(i) == selected);
            return Ui.Row(10, Ui.Button(current is null ? Tr("Choose…") : name(current), async () =>
            {
                if (await SearchDialog.ChooseAsync(Tr("Choose"), items, name, _ => string.Empty, text) is { } item)
                {
                    choose(id(item));
                }
            }, Glyph.Search));
        }

        return Ui.Flow(8, items.Select(item =>
        {
            var isSelected = id(item) == selected;
            var card = Ui.Button(name(item), () => choose(id(item)), isSelected ? Glyph.Check : null, isSelected ? "AccentBrush" : "TextBrush");
            card.BorderBrush = Ui.Brush(isSelected ? "AccentBrush" : "LineBrush");
            var about = text(item);
            return card.Tip(about.Length > 0 ? about[..Math.Min(400, about.Length)] : name(item));
        }));
    }

    private static Border Features(string text, IReadOnlyList<RuleFeature> features) => Ui.Card(Ui.Column(8, [
        text.Length > 0 ? Prose.Folded(text, 14) : null,
        .. features.Select(f => Ui.Column(1, Ui.Text(f.Name, 13, isBold: true), f.Text.Length > 0 ? Prose.Folded(f.Text, 13) : null)),
    ]), 14, "PanelRaisedBrush");

    private static Grid Extra(string name, string text, Action remove) => Ui.Columns("*,Auto", 8, Ui.Column(2, Ui.Text(name, isBold: true), Prose.Folded(text, 12)), Ui.IconButton(Glyph.Clear, Tr($"Remove {name}"), remove).Align(HorizontalAlignment.Right, VerticalAlignment.Top));

    private static Border Stat(string name, int value) => Ui.Card(Ui.Column(0, Ui.Soft(name, 11).Align(HorizontalAlignment.Center), Ui.Text($"{value}", 18, isBold: true).Align(HorizontalAlignment.Center)), 8, "PanelRaisedBrush").At(width: 116);

    private void Edit(Func<Character, Character> edit, bool rebuilds = false)
    {
        this.draft.Edit(edit, rebuilds);
        if (!rebuilds)
        {
            this.sidebar.Content = this.Summary();
        }
    }

    private ScrollViewer Form()
    {
        var sheet = new CharacterSheet(this.Hero, this.Pack);
        this.sidebar.Content = this.Summary();
        var column = this.Hero.IsSettled && !this.game.IsDungeonMaster && !this.IsSuggestion ? this.Rise(sheet) : this.Everything(sheet);
        column.MaxWidth = 820;
        return Ui.Scroll(column, 24);
    }

    // Only what a new level brings; the rest was decided before.
    private StackPanel Rise(CharacterSheet sheet)
    {
        var level = this.Hero.Level;
        var added = (sheet.Class?.Features ?? []).Concat(sheet.Subclass?.Features ?? []).Where(f => f.Level == level).ToList();
        return Ui.Column(16,
            Ui.Title(Tr($"{this.Hero.Name} is now level {level}")),
            this.Comments(),
            this.HitPoints(sheet) is { } points ? Ui.Section(Tr("Hit points"), points) : null,
            sheet.Class is { } chosen && sheet.Class.Subclasses.Count > 0 && level >= chosen.SubclassLevel && (sheet.Subclass is null || level == chosen.SubclassLevel) ? Ui.Section(chosen.SubclassTerm, this.Subclasses(sheet, chosen)) : null,
            added.Count > 0 ? Ui.Section(Tr("New for you"), Features(string.Empty, added)) : null,
            this.Choices(sheet),
            sheet.ImprovementPoints > 0 || this.Hero.FeatIds.Count > 0 ? Ui.Section(Tr("Abilities"), Ui.Column(10, this.Improvements(sheet))) : null,
            sheet.ImprovementPoints > 0 || this.Hero.FeatIds.Count > 0 ? this.Extras(sheet) : null,
            this.Hero.SkillIds.Count != sheet.SkillChoices ? this.Skills(sheet) : null,
            this.Expertise(sheet),
            this.Spells(sheet));
    }

    private StackPanel Everything(CharacterSheet sheet) => Ui.Column(16,
            this.Comments(),
            this.Person(sheet),
            this.Origin(sheet),
            this.Calling(sheet),
            this.Past(sheet),
            this.Scores(sheet),
            this.Choices(sheet),
            this.Skills(sheet),
            this.Expertise(sheet),
            this.Spells(sheet),
            this.Extras(sheet),
            Ui.Section(Tr("Equipment"), Ui.Column(8, Hint(sheet.Class?.EquipmentText), Hint(sheet.Background?.EquipmentText), this.Packages(sheet), new InventoryEditor(this.game, this.Hero.Inventory, i => this.Edit(c => c with { Inventory = i })), Ui.Number(this.Hero.Gold, n => this.Edit(c => c with { Gold = Math.Max(0, (int)(n ?? 0)) }), Tr("Gold")))),
            this.Story());

    private StackPanel? Packages(CharacterSheet sheet)
    {
        if (sheet.Class is not { Packages.Count: > 0 } chosen)
        {
            return null;
        }

        var buttons = chosen.Packages.Select(p =>
        {
            var items = p.ItemIds.GroupBy(id => id).Select(g => (Item: this.Pack.FindItem(g.Key), Count: g.Count())).Where(i => i.Item is not null).Select(i => InventoryItem.Carried(i.Item!, i.Count)).ToList();
            return Ui.Button(p.Name, () => this.Edit(c => c with { Inventory = [.. c.Inventory.Where(i => i.ItemId is null || items.TrueForAll(n => n.ItemId != i.ItemId)), .. items] }, true), Glyph.Add)
                .Tip(string.Join(", ", items.Select(i => i.Quantity > 1 ? $"{i.Quantity} × {i.Name}" : i.Name)));
        });
        return Ui.Column(6, Ui.Text(Tr("Take one of these to begin with, then change what you like:")), Ui.Flow(8, buttons));
    }

    private Border? Choices(CharacterSheet sheet)
    {
        var lines = sheet.Choices.Select(choice =>
        {
            var options = choice.Options.Select(option =>
            {
                var isOn = choice.ChosenIds.Contains(option.Id);
                var content = Ui.Columns("18,*", 8, isOn ? Ui.Icon(Glyph.Check, 14, "AccentBrush") : new Grid(), Ui.Column(1, Ui.Text(option.Name, 14, isBold: true), Ui.Soft(option.Text, 12)));
                return (UIElement)Ui.Pick(content, isOn, () => this.Edit(c => c with { ChoiceIds = Toggled(c.ChoiceIds, option.Id, choice) }, true), option.Name);
            });
            return (UIElement)Ui.Column(6, Ui.Text(Tr($"{choice.Name}: {choice.ChosenIds.Count} of {choice.Count}"), 15, isBold: true), Ui.Soft(choice.Text, 12), Ui.Column(2, options));
        }).ToList();
        return lines.Count == 0 ? null : Ui.Section(Tr("Your choices"), Ui.Column(16, lines));
    }

    private Border? Expertise(CharacterSheet sheet)
    {
        var limit = sheet.ExpertiseChoices;
        if (limit == 0)
        {
            return null;
        }

        var ticks = sheet.Skills.Where(s => s.IsProficient).Select(s =>
        {
            var isOn = this.Hero.ExpertiseIds.Contains(s.Id);
            var tick = Ui.Tick(Tr(s.Name), isOn, on => this.Edit(c => c with { ExpertiseIds = on ? [.. c.ExpertiseIds, s.Id] : [.. c.ExpertiseIds.Where(x => x != s.Id)] }, true));
            tick.IsEnabled = isOn || this.Hero.ExpertiseIds.Count < limit;
            return tick.At(width: 210);
        });
        return Ui.Section(Tr($"Expertise · {this.Hero.ExpertiseIds.Count} of {limit}"), Ui.Column(8, Ui.Soft(Tr("Skills you know so well that your proficiency counts double.")), Ui.Flow(4, ticks)));
    }

    private IEnumerable<UIElement?> Improvements(CharacterSheet sheet)
    {
        var points = sheet.ImprovementPoints;
        if (points > 0)
        {
            yield return Ui.Text(Tr($"You have {points} improvement points. An ability can take two:"));
            yield return AbilityPicks(this.Hero.Improvements, points, list => this.Edit(c => c with { Improvements = list }, true), true);
        }
    }

    private StackPanel Subclasses(CharacterSheet sheet, ClassDefinition chosen) => Ui.Column(10,
        Cards(chosen.Subclasses, this.Hero.SubclassId, x => x.Id, x => x.Name, x => x.Text, id => this.Edit(c => c with { SubclassId = id }, true)),
        sheet.Subclass is { } sub ? Features(sub.Text, [.. sub.Features.Where(f => f.Level <= this.Hero.Level)]) : null);

    private Border? Comments()
    {
        if (this.Hero.Comments.Count == 0)
        {
            return null;
        }

        var lines = this.Hero.Comments.OrderBy(c => c.IsResolved).Select(comment =>
        {
            void Change(Func<ReviewComment, ReviewComment> edit) => this.Edit(c => c with { Comments = [.. c.Comments.Select(o => o.Id == comment.Id ? edit(o) : o)] });
            return (UIElement)Ui.Card(Ui.Column(6,
                comment.Topic.Length > 0 ? Ui.Label(Tr(comment.Topic)) : null,
                Ui.Text(comment.Text),
                Ui.Columns("*,Auto", 8, Ui.Input(comment.Reply, t => Change(c => c with { Reply = t }), Tr("Your answer (optional)")), Ui.Tick(Tr("Done"), comment.IsResolved, on => Change(c => c with { IsResolved = on })))), 12, "PanelRaisedBrush");
        });
        var isOpen = !this.game.IsDungeonMaster && this.Hero.Comments.Any(c => !c.IsResolved);
        var section = Ui.Section(Tr("Your Dungeon Master says"), Ui.Column(8, lines), isOpen ? Ui.Button(Tr("Settle with AI"), () => this.AskAssistantAsync(Tr("Settle the comments of my Dungeon Master and suggest the changes.")), Glyph.Bot) : null);
        section.BorderBrush = Ui.Brush("AccentBrush");
        return section;
    }

    private Border Person(CharacterSheet sheet)
    {
        var name = Ui.Input(this.Hero.Name, t => this.Edit(c => c with { Name = t }), Tr("Name"), header: Tr("Name"));
        name.FontSize = 20;
        var tools = Ui.Row(6, Ui.Button(Tr("Upload a portrait"), () => this.PortraitAsync(() => PicturePicker.UploadAsync(this.game)), Glyph.Upload), Ui.Button(Tr("Paint with AI"), () => this.PortraitAsync(async () => await PicturePicker.PaintAsync(this.game, await this.WishAsync(sheet))), Glyph.Bot));
        return Ui.Card(Ui.Columns("170,*", 18, new PictureView(this.game, this.Hero.PortraitId).At(width: 170, height: 200), Ui.Column(12, name, Ui.Input(this.Hero.Appearance, t => this.Edit(c => c with { Appearance = t }), Tr("What the others see"), true, Tr("Appearance")), tools)));
    }

    private async Task PortraitAsync(Func<Task<string?>> pick)
    {
        if (await pick() is { } id)
        {
            this.Edit(c => c with { PortraitId = id }, true);
        }
    }

    private Task<string> WishAsync(CharacterSheet sheet) =>
        PicturePicker.WishAsync(this.game, Tr($"Portrait of {this.Hero.Name}, {sheet.Species?.Name} {sheet.Class?.Name}. {this.Hero.Appearance}"), a => a.DescribePictureAsync(this.Hero));

    private Border Origin(CharacterSheet sheet)
    {
        var term = this.Pack.Term("species", Tr("Species"));
        var bonuses = sheet.Species is { } s && s.AbilityBonuses.Count > 0 ? string.Join(", ", s.AbilityBonuses.Select(b => $"{Tr(b.Key)} {Ui.WithSign(b.Value)}")) : string.Empty;
        return Ui.Section(term, Ui.Column(12,
            Cards(this.Pack.Species, this.Hero.SpeciesId, x => x.Id, x => x.Name, x => x.Text, id => this.Edit(c => c with { SpeciesId = id, FreeSpeciesBonuses = [] }, true)),
            sheet.Species is { } chosen ? Features(chosen.Text, WithBonuses(bonuses, chosen.Features)) : null,
            sheet.Species is { FreeBonusCount: > 0 } free ? this.FreeBonuses(free) : null));
    }

    private StackPanel FreeBonuses(Species species) => Ui.Column(6,
        Ui.Text(Tr($"Choose {species.FreeBonusCount} abilities that get {Ui.WithSign(species.FreeBonusAmount)}:")),
        AbilityPicks(this.Hero.FreeSpeciesBonuses, species.FreeBonusCount, list => this.Edit(c => c with { FreeSpeciesBonuses = list }, true)));

    private Border Calling(CharacterSheet sheet)
    {
        var term = this.Pack.Term("class", Tr("Class"));
        var chosen = sheet.Class;
        var needsSubclass = chosen is { Subclasses.Count: > 0 } && this.Hero.Level >= chosen.SubclassLevel;
        return Ui.Section(Tr($"{term} · level {this.Hero.Level}"), Ui.Column(12,
            this.game.IsDungeonMaster ? Ui.Choice(Levels, this.Hero.Level, l => $"{l}", l => this.Edit(c => c with { Level = l }, true), Tr("Level")) : null,
            Cards(this.Pack.Classes, this.Hero.ClassId, x => x.Id, x => x.Name, AboutClass, id => this.Edit(c => c with { ClassId = id, SubclassId = null, SkillIds = [], ExpertiseIds = [], SpellIds = [], ChoiceIds = [] }, true)),
            chosen is null ? null : Features(chosen.Text, [new RuleFeature { Id = "basics", Name = Tr("Basics"), Text = Tr($"Hit die d{chosen.HitDie}. {chosen.ProficiencyText}") }, .. Matters(chosen), .. chosen.Features.Where(f => f.Level <= this.Hero.Level)]),
            needsSubclass ? Ui.Label(chosen!.SubclassTerm) : null,
            needsSubclass ? this.Subclasses(sheet, chosen!) : null,
            this.HitPoints(sheet)));
    }

    private StackPanel? HitPoints(CharacterSheet sheet)
    {
        var missing = this.Hero.Level - 1 - this.Hero.HitPointRolls.Count;
        var left = missing == 1 ? Tr("For your new level") : Tr($"{missing} rolls left");
        return missing <= 0 || sheet.Class is null || this.IsSuggestion
            ? null
            : Ui.Row(10,
                Ui.Primary(Tr($"Roll hit points (d{sheet.Class.HitDie})"), () => this.ThenAsync(new RollHitPoints(this.Hero.Id)), Glyph.Star),
                Ui.Button(Tr($"Take the average ({(sheet.Class.HitDie / 2) + 1})"), () => this.ThenAsync(new RollHitPoints(this.Hero.Id, true))),
                Ui.Soft(left));
    }

    private Border? Past(CharacterSheet sheet)
    {
        if (this.Pack.Backgrounds.Count == 0)
        {
            return null;
        }

        return Ui.Section(Tr("Background"), Ui.Column(12,
            Cards(this.Pack.Backgrounds, this.Hero.BackgroundId, x => x.Id, x => x.Name, x => x.Text, id => this.Edit(c => c with { BackgroundId = id }, true)),
            sheet.Background is { } chosen ? Features(chosen.Text, [new RuleFeature { Id = "skills", Name = Tr("Skills"), Text = string.Join(", ", chosen.Skills.Select(s => this.Pack.FindSkill(s)?.Name ?? s)) }, .. chosen.Features]) : null));
    }

    private Border Scores(CharacterSheet sheet)
    {
        var hero = this.Hero;
        var isRolled = hero.RolledScores.Count == 6;
        var pool = isRolled ? hero.RolledScores : StandardArray;
        var isAssigned = Enum.GetValues<Ability>().Select(a => hero.BaseAbilities[a]).Order().SequenceEqual(pool.Order());
        var tiles = Enum.GetValues<Ability>().Select(a => Ui.Card(Ui.Column(4,
            Ui.Label(Tr(a)[..3]).Align(HorizontalAlignment.Center),
            Ui.Display(Ui.WithSign(sheet.Abilities.Modifier(a)), 26, "AccentBrush").Align(HorizontalAlignment.Center),
            Ui.Soft($"{sheet.Abilities[a]}", 13).Align(HorizontalAlignment.Center),
            this.ScoreEditor(a, isAssigned, pool)), 10, "PanelRaisedBrush").At(width: 112));
        var start = isRolled
            ? Ui.Soft(Tr($"You rolled {string.Join(", ", hero.RolledScores)}. Choose where each one goes; the scores swap places."))
            : Ui.Soft(Tr("Roll four dice per ability and drop the lowest, or take the fixed scores 15, 14, 13, 12, 10, 8."));
        var buttons = Ui.Row(8,
            (isRolled && !this.game.IsDungeonMaster) || this.IsSuggestion ? null : Ui.Primary(Tr("Roll the dice"), () => this.ThenAsync(new RollAbilityScores(hero.Id)), Glyph.Star),
            isRolled || isAssigned ? null : Ui.Button(Tr("Take the fixed scores"), () => this.Edit(c => c with { BaseAbilities = FixedScores(sheet.Class) }, true)));
        return Ui.Section(Tr("Abilities"), Ui.Column(12, [sheet.Class is { MainAbilities.Count: > 0 } known ? Ui.Text(Tr($"Most important for a {known.Name}: {Names(known)}")) : null, start, buttons, Ui.Flow(8, tiles), .. this.Improvements(sheet)]));
    }

    private UIElement? ScoreEditor(Ability ability, bool isAssigned, IReadOnlyList<int> pool)
    {
        if (this.game.IsDungeonMaster)
        {
            return Ui.Number(this.Hero.BaseAbilities[ability], n => this.Edit(c => c with { BaseAbilities = c.BaseAbilities.With(ability, (int)(n ?? 10)) }), width: 68);
        }

        return isAssigned ? this.ScoreChoice(ability, pool) : null;
    }

    private ComboBox ScoreChoice(Ability ability, IReadOnlyList<int> pool)
    {
        var current = this.Hero.BaseAbilities[ability];
        var box = Ui.Choice(pool.Distinct().OrderDescending().ToList(), current, s => $"{s}", score =>
        {
            var other = Enum.GetValues<Ability>().First(a => a != ability && this.Hero.BaseAbilities[a] == score);
            this.Edit(c => c with { BaseAbilities = c.BaseAbilities.With(other, current).With(ability, score) }, true);
        });
        box.MinWidth = 76;
        return box.Align(HorizontalAlignment.Center);
    }

    private Border? Skills(CharacterSheet sheet)
    {
        if (sheet.Class is not { } chosen)
        {
            return null;
        }

        var limit = sheet.SkillChoices;
        var isFree = this.game.IsDungeonMaster || limit > chosen.SkillChoiceCount || chosen.SkillChoices.Count == 0;
        var ticks = this.Pack.Skills.Where(s => isFree || chosen.SkillChoices.Contains(s.Id)).Select(s =>
        {
            var isKnown = sheet.GrantedSkills.Contains(s.Id);
            var isOn = this.Hero.SkillIds.Contains(s.Id);
            var tick = Ui.Tick(isKnown ? Tr($"{Tr(s.Name)} (already known)") : Tr(s.Name), isOn || isKnown, on => this.Edit(c => c with { SkillIds = on ? [.. c.SkillIds, s.Id] : [.. c.SkillIds.Where(x => x != s.Id)] }, true));
            tick.IsEnabled = !isKnown && (isOn || this.Hero.SkillIds.Count < limit || this.game.IsDungeonMaster);
            return tick.At(width: 240);
        });
        var own = string.Join(", ", chosen.SkillChoices.Select(s => Tr(this.Pack.FindSkill(s)?.Name ?? s)));
        return Ui.Section(Tr($"Skills · {this.Hero.SkillIds.Count} of {limit}"), Ui.Column(8,
            limit > chosen.SkillChoiceCount && own.Length > 0 ? Ui.Soft(Tr($"{chosen.SkillChoiceCount} from your class ({own}), the others as you like.")) : null,
            Ui.Flow(4, ticks)));
    }

    private Border? Spells(CharacterSheet sheet)
    {
        if (sheet.Class?.SpellAbility is null || this.Pack.Spells.Count == 0)
        {
            return null;
        }

        var cantrips = sheet.CantripChoices ?? 0;
        var known = sheet.SpellChoices;
        var mine = this.Hero.SpellIds.Select(this.Pack.FindSpell).OfType<Spell>().OrderBy(s => s.Level).ThenBy(s => s.Name, StringComparer.CurrentCulture).ToList();
        var lines = mine.Select(s => (UIElement)Ui.Columns("70,*,Auto", 8, Ui.Soft(s.Level == 0 ? Tr("Cantrip") : Tr($"Level {s.Level}"), 12), Ui.Column(0, Ui.Text(s.Name), Prose.Folded(s.Text, 12)), Ui.IconButton(Glyph.Clear, Tr($"Forget {s.Name}"), () => this.Edit(c => c with { SpellIds = [.. c.SpellIds.Where(x => x != s.Id)] }, true))));
        bool Fits(Spell spell, IReadOnlyList<Spell> added)
        {
            var isCantrip = spell.Level == 0;
            return this.game.IsDungeonMaster || (isCantrip ? sheet.CantripChoices : known) is not { } most || mine.Concat(added).Count(s => s.Level == 0 == isCantrip) < most;
        }

        var limit = known is { } number ? Tr($"{mine.Count(s => s.Level > 0)} of {number} spells") : Tr($"{mine.Count(s => s.Level > 0)} spells");
        return Ui.Section(Tr($"Spells · {mine.Count(s => s.Level == 0)} of {cantrips} cantrips, {limit}"), Ui.Column(6, [.. lines, .. sheet.GrantedSpells.Select(s => Ui.Columns("70,*", 8, Ui.Soft(Tr("Always"), 12), Ui.Column(0, Ui.Text(s.Name), Prose.Folded(s.Text, 12))))]), Ui.Button(Tr("Learn spells"), async () =>
        {
            var offered = (this.game.IsDungeonMaster ? this.Pack.Spells : sheet.SpellOptions).Where(s => !this.Hero.SpellIds.Contains(s.Id)).OrderBy(s => s.Level).ThenBy(s => s.Name, StringComparer.CurrentCulture).ToList();
            var learned = await SearchDialog.ChooseManyAsync(Tr("Learn spells"), offered, s => s.Name, s => s.Level == 0 ? Tr("Cantrip") : Tr($"Level {s.Level}"), s => $"{s.CastingTime} · {s.Range} · {s.Duration}\n\n{s.Text}", Fits);
            if (learned.Count > 0)
            {
                this.Edit(c => c with { SpellIds = [.. c.SpellIds.Union(learned.Select(l => l.Id))] }, true);
            }
        }, Glyph.Add));
    }

    private Border? Extras(CharacterSheet sheet)
    {
        if (this.Pack.Feats.Count == 0 && this.Pack.Powers.Count == 0)
        {
            return null;
        }

        var feats = this.Pack.Feats.Where(f => this.Hero.FeatIds.Contains(f.Id)).Select(f => Extra(f.Name, f.Text, () => this.Edit(c => c with { FeatIds = [.. c.FeatIds.Where(x => x != f.Id)] }, true)));
        var powers = this.Pack.Powers.Where(p => this.Hero.PowerIds.Contains(p.Id)).Select(p => Extra(p.Name, p.Text, () => this.Edit(c => c with { PowerIds = [.. c.PowerIds.Where(x => x != p.Id)] }, true)));
        var term = this.Pack.Term("power", Tr("Power"));
        var mayChoose = this.game.IsDungeonMaster || sheet.FeatsLeft > 0;
        var hint = mayChoose || this.Pack.Feats.Count == 0 ? null : Ui.Soft(Tr($"At level {this.Hero.Level} there is no further feat to choose. Your Dungeon Master can give you one."), 12);
        return Ui.Section(this.Pack.Powers.Count > 0 ? Tr($"Feats and {term}") : Tr("Feats"), Ui.Column(8, [.. feats, hint, .. powers]),
            this.Pack.Feats.Count > 0 && mayChoose ? this.FeatButton() : null,
            this.Pack.Powers.Count > 0 ? this.PowerButton(term) : null);
    }

    private Button FeatButton() => Ui.Button(Tr("Feat"), async () =>
    {
        if (await SearchDialog.ChooseAsync(Tr("Choose a feat"), this.Pack.Feats, f => f.Name, f => f.Prerequisite, f => f.Text) is { } feat)
        {
            this.Edit(c => c with { FeatIds = [.. c.FeatIds.Where(x => x != feat.Id), feat.Id] }, true);
        }
    }, Glyph.Add);

    private Button PowerButton(string term) => Ui.Button(term, async () =>
    {
        if (await SearchDialog.ChooseAsync(Tr($"Choose: {term}"), this.Pack.Powers, p => p.Name, p => p.Category, p => p.Text) is { } power)
        {
            this.Edit(c => c with { PowerIds = [.. c.PowerIds.Where(x => x != power.Id), power.Id] }, true);
        }
    }, Glyph.Add);

    private Border Story()
    {
        var weaknesses = this.Hero.Weaknesses.Select((w, i) => (UIElement)Ui.Columns("*,Auto", 6,
            Ui.Input(w, t => this.Edit(c => c with { Weaknesses = [.. c.Weaknesses.Select((x, j) => i == j ? t : x)] }), Tr("Cannot resist a bet")),
            Ui.IconButton(Glyph.Clear, Tr("Remove"), () => this.Edit(c => c with { Weaknesses = [.. c.Weaknesses.Where((_, j) => i != j)] }, true))));
        return Ui.Section(Tr("Story"), Ui.Column(14,
            Ui.Column(6, Ui.Columns("*,Auto", 8, Ui.Label(Tr("Background story")), Ui.Button(Tr("Draft with AI"), async () =>
            {
                var ai = this.game.Services.Settings.Ai;
                if (!ai.IsChatReady)
                {
                    Toaster.Fail(Tr("Enter an endpoint and a model in the settings first."));
                    return;
                }

                await this.draft.FlushAsync();
                var text = await new CampaignAssistant(this.game.Session, ai).DraftBackstoryAsync(this.Hero);
                this.Edit(c => c with { Backstory = c.Backstory.Length > 0 ? $"{c.Backstory}\n\n{text}" : text }, true);
            }, Glyph.Bot)), new ReferenceBox(this.game, this.Hero.Backstory, t => this.Edit(c => c with { Backstory = t }), Tr("Where do you come from? What do you want?"), 160)),
            Ui.Input(this.Hero.Personality, t => this.Edit(c => c with { Personality = t }), Tr("How do you talk, laugh, argue?"), true, Tr("Personality")),
            Ui.Column(6, [Ui.Label(Tr("Weaknesses to play")), .. weaknesses, Ui.Button(Tr("Add a weakness"), () => this.Edit(c => c with { Weaknesses = [.. c.Weaknesses, string.Empty] }, true), Glyph.Add).Align(HorizontalAlignment.Left)])));
    }

    private StackPanel Summary() => this.IsSuggestion ? this.Suggestion() : this.Overview();

    private StackPanel Suggestion()
    {
        var hero = this.game.State.Get<Character>(this.Hero.Id) ?? this.Hero;
        var known = this.game.State.Get<HeroChange>(this.changeId);
        var differences = HeroComparison.Between(hero, known is null ? this.Hero : HeroMerge.Apply(hero, known.Base, this.Hero), this.Pack, true);
        var isOnline = this.game.Session.Status == ConnectionStatus.Online;
        var isSent = known is { IsWaiting: true };
        return Ui.Column(12,
            Ui.Heading(Tr("Your changes")),
            Ui.Soft(Tr("In the game your hero stays as it is until your Dungeon Master agrees.")),
            Ui.Line(),
            differences.Count == 0 ? Ui.Text(Tr("Nothing changed yet.")) : Ui.Column(4, differences.Select(d => Ui.Text($"• {Tr(d.Field)}"))),
            isSent && isOnline ? Ui.Chip(Tr("Waiting for your Dungeon Master")).Align(HorizontalAlignment.Left) : null,
            isOnline || differences.Count == 0 ? null : Ui.Text(Tr("Saved on this computer. Your Dungeon Master gets it as soon as you are both connected.")),
            isOnline && !isSent && differences.Count > 0 ? Ui.Primary(Tr("Send for review"), this.SuggestAsync, Glyph.Send) : null,
            known is null ? null : Ui.Link(Tr("Discard my changes"), () => _ = Ui.RunAsync(null, this.DiscardAsync)));
    }

    private async Task SuggestAsync()
    {
        await this.draft.FlushAsync();
        if (this.game.Session.State.Get<HeroChange>(this.changeId) is { } change && (await this.game.SendAsync(new SaveHeroChange(change with { Status = CharacterStatus.Submitted }))).IsAccepted)
        {
            Toaster.Say(Tr("Your Dungeon Master will have a look."));
        }
    }

    private async Task DiscardAsync()
    {
        if (await Ask.ConfirmAsync(Tr("Discard your changes?"), Tr("Your hero stays as it is in the game."), Tr("Discard")))
        {
            await this.ThenAsync(new DropHeroChange(this.Hero.Id));
        }
    }

    private StackPanel Overview()
    {
        var sheet = new CharacterSheet(this.Hero, this.Pack);
        var issues = CharacterAudit.Review(sheet);
        return Ui.Column(12, [
            Ui.Heading(this.Hero.Name.Length > 0 ? this.Hero.Name : Tr("Unnamed")),
            Ui.Soft($"{sheet.Species?.Name} {sheet.Class?.Name}".Trim()),
            Ui.Flow(8, Stat(Tr("AC"), sheet.ArmorClass), Stat(Tr("HP"), sheet.MaxHitPoints), Stat(Tr("Speed"), sheet.Speed), Stat(Tr("Init"), sheet.Initiative)),
            Ui.Line(),
            Ui.Label(issues.Count == 0 ? Tr("Complete") : Tr("Still open")),
            .. issues.Select(i => Ui.Columns("16,*", 6, Ui.Text("•", brush: "AccentBrush"), Ui.Soft(Read(i), 12))),
            this.game.IsDungeonMaster || issues.Count == 0 ? null : Ui.Button(Tr("Complete with AI"), () => this.AskAssistantAsync(Tr("What is still missing on my character? Suggest how to complete it.")), Glyph.Bot),
            this.game.IsDungeonMaster ? null : this.Submission(),
            this.game.IsDungeonMaster || this.Hero.Status != CharacterStatus.Draft ? null : Ui.Link(Tr("Choose another character"), () => _ = Ui.RunAsync(null, this.LeaveAsync)),
        ]);
    }

    private async Task LeaveAsync()
    {
        if (await Ask.ConfirmAsync(Tr("Choose another character?"), Tr("What you wrote stays with this one. Anybody without a character can then take it."), Tr("Leave it")))
        {
            await this.ThenAsync(new LeaveCharacter(this.Hero.Id));
        }
    }

    private StackPanel Submission() => this.Hero.Status == CharacterStatus.Submitted
        ? Ui.Column(6, Ui.Text(Tr("Saved on this computer. Your Dungeon Master gets it as soon as you are both connected.")))
        : Ui.Column(6, Ui.Primary(Tr("Send for review"), this.SubmitAsync, Glyph.Send), Ui.Soft(Tr("Changes are saved while you type. You may send it with open points; your Dungeon Master decides."), 12));

    private async Task SubmitAsync()
    {
        await this.draft.FlushAsync();
        if ((await this.game.SendAsync(new SubmitCharacter(this.Hero.Id))).IsAccepted)
        {
            Toaster.Say(Tr("Your Dungeon Master will have a look."));
        }
    }

    private async Task AskAssistantAsync(string question)
    {
        await this.draft.FlushAsync();
        if (this.game.Assistant.IsRunning || !this.game.Services.Settings.Ai.IsChatReady)
        {
            this.game.Assistant.Question = question;
            this.game.Open("assistant");
            return;
        }

        this.game.Open("assistant");
        await this.game.Assistant.AskAsync(this.game.OwnHeroes.Count > 1 ? $"{question} ({this.Hero.Name})" : question);
    }

    private async Task ThenAsync(Command command)
    {
        await this.draft.FlushAsync();
        await this.game.SendAsync(command);
    }
}
