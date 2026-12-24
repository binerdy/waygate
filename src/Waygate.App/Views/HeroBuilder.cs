using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Views;

// Used by players for their own character and by the Dungeon Master for any.
public sealed partial class HeroBuilder : UserControl
{
    private static readonly int[] Levels = [.. Enumerable.Range(1, 20)];
    private static readonly int[] StandardArray = [15, 14, 13, 12, 10, 8];

    private readonly GameContext game;
    private readonly Draft<Character> draft;
    private readonly ContentControl sidebar = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };

    public HeroBuilder(GameContext game, Character hero)
    {
        this.game = game;
        this.draft = new Draft<Character>(game, hero, c => new SaveCharacter(c));
        var form = new Live(game, () => LiveKey.Of(this.draft.Sync()), this.Form);
        this.Content = Ui.Columns("*,290", 0, form, new Border { Child = Ui.Scroll(this.sidebar, 18), Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) });
    }

    private RulePack Pack => this.game.Pack;

    private Character Hero => this.draft.Value;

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

    private static Border Stat(string name, int value) => Ui.Card(Ui.Column(0, Ui.Soft(name, 11).Align(HorizontalAlignment.Center), Ui.Text($"{value}", 18, isBold: true).Align(HorizontalAlignment.Center)), 8, "PanelRaisedBrush").At(width: 58);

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
        var column = Ui.Column(16,
            this.Comments(),
            this.Person(sheet),
            this.Origin(sheet),
            this.Calling(sheet),
            this.Past(sheet),
            this.Scores(sheet),
            this.Skills(sheet),
            this.Spells(sheet),
            this.Extras(),
            Ui.Section(Tr("Equipment"), Ui.Column(8, Hint(sheet.Class?.EquipmentText), Hint(sheet.Background?.EquipmentText), new InventoryEditor(this.game, this.Hero.Inventory, i => this.Edit(c => c with { Inventory = i })), Ui.Number(this.Hero.Gold, n => this.Edit(c => c with { Gold = Math.Max(0, (int)(n ?? 0)) }), Tr("Gold")))),
            this.Story());
        column.MaxWidth = 820;
        return Ui.Scroll(column, 24);
    }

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
        var section = Ui.Section(Tr("Your Dungeon Master says"), Ui.Column(8, lines));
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

    private async Task<string> WishAsync(CharacterSheet sheet)
    {
        var ai = this.game.Services.Settings.Ai;
        return ai is { IsChatReady: true, IsPictureReady: true }
            ? await new CampaignAssistant(this.game.Session, ai).DescribePictureAsync(this.Hero)
            : Tr($"Portrait of {this.Hero.Name}, {sheet.Species?.Name} {sheet.Class?.Name}. {this.Hero.Appearance}");
    }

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
            Cards(this.Pack.Classes, this.Hero.ClassId, x => x.Id, x => x.Name, x => x.Text, id => this.Edit(c => c with { ClassId = id, SubclassId = null, SkillIds = [], SpellIds = [] }, true)),
            chosen is null ? null : Features(chosen.Text, [new RuleFeature { Id = "basics", Name = Tr("Basics"), Text = Tr($"Hit die d{chosen.HitDie}. {chosen.ProficiencyText}") }, .. chosen.Features.Where(f => f.Level <= this.Hero.Level)]),
            needsSubclass ? Ui.Label(chosen!.SubclassTerm) : null,
            needsSubclass ? Cards(chosen!.Subclasses, this.Hero.SubclassId, x => x.Id, x => x.Name, x => x.Text, id => this.Edit(c => c with { SubclassId = id }, true)) : null,
            sheet.Subclass is { } sub ? Features(sub.Text, [.. sub.Features.Where(f => f.Level <= this.Hero.Level)]) : null,
            this.HitPoints(sheet)));
    }

    private StackPanel? HitPoints(CharacterSheet sheet)
    {
        var missing = this.Hero.Level - 1 - this.Hero.HitPointRolls.Count;
        var left = missing == 1 ? Tr("For your new level") : Tr($"{missing} rolls left");
        return missing <= 0 || sheet.Class is null
            ? null
            : Ui.Row(10, Ui.Primary(Tr($"Roll hit points (d{sheet.Class.HitDie})"), () => this.ThenAsync(new RollHitPoints(this.Hero.Id)), Glyph.Star), Ui.Soft(left));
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
            isRolled && !this.game.IsDungeonMaster ? null : Ui.Primary(Tr("Roll the dice"), () => this.ThenAsync(new RollAbilityScores(hero.Id)), Glyph.Star),
            isRolled || isAssigned ? null : Ui.Button(Tr("Take the fixed scores"), () => this.Edit(c => c with { BaseAbilities = new AbilityScores(15, 14, 13, 12, 10, 8) }, true)));
        var points = sheet.ImprovementPoints;
        return Ui.Section(Tr("Abilities"), Ui.Column(12, start, buttons, Ui.Flow(8, tiles),
            points > 0 ? Ui.Text(Tr($"You have {points} improvement points. An ability can take two:")) : null,
            points > 0 ? AbilityPicks(hero.Improvements, points, list => this.Edit(c => c with { Improvements = list }, true), true) : null));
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

        var offered = this.Pack.Skills.Where(s => chosen.SkillChoices.Count == 0 || chosen.SkillChoices.Contains(s.Id) || this.game.IsDungeonMaster).ToList();
        var ticks = offered.Select(s =>
        {
            var isKnown = sheet.Background?.Skills.Contains(s.Id) == true;
            var isOn = this.Hero.SkillIds.Contains(s.Id);
            var tick = Ui.Tick(isKnown ? Tr($"{s.Name} (background)") : s.Name, isOn || isKnown, on => this.Edit(c => c with { SkillIds = on ? [.. c.SkillIds, s.Id] : [.. c.SkillIds.Where(x => x != s.Id)] }, true));
            tick.IsEnabled = !isKnown && (isOn || this.Hero.SkillIds.Count < chosen.SkillChoiceCount || this.game.IsDungeonMaster);
            return tick.At(width: 210);
        });
        return Ui.Section(Tr($"Skills · {this.Hero.SkillIds.Count} of {chosen.SkillChoiceCount}"), Ui.Flow(4, ticks));
    }

    private Border? Spells(CharacterSheet sheet)
    {
        if (sheet.Class is not { SpellAbility: not null } chosen || this.Pack.Spells.Count == 0)
        {
            return null;
        }

        var level = this.Hero.Level;
        var cantrips = chosen.CantripsKnown.Count >= level ? chosen.CantripsKnown[level - 1] : 0;
        var known = chosen.SpellsKnown.Count >= level ? chosen.SpellsKnown[level - 1] : (int?)null;
        var highest = sheet.Slots.Select(s => s.Level).DefaultIfEmpty(0).Max();
        var mine = this.Hero.SpellIds.Select(this.Pack.FindSpell).OfType<Spell>().OrderBy(s => s.Level).ThenBy(s => s.Name, StringComparer.CurrentCulture).ToList();
        var lines = mine.Select(s => (UIElement)Ui.Columns("70,*,Auto", 8, Ui.Soft(s.Level == 0 ? Tr("Cantrip") : Tr($"Level {s.Level}"), 12), Ui.Text(s.Name).Tip(s.Text), Ui.IconButton(Glyph.Clear, Tr($"Forget {s.Name}"), () => this.Edit(c => c with { SpellIds = [.. c.SpellIds.Where(x => x != s.Id)] }, true))));
        var limit = known is { } number ? Tr($"{mine.Count(s => s.Level > 0)} of {number} spells") : Tr($"{mine.Count(s => s.Level > 0)} spells");
        return Ui.Section(Tr($"Spells · {mine.Count(s => s.Level == 0)} of {cantrips} cantrips, {limit}"), Ui.Column(6, lines), Ui.Button(Tr("Learn a spell"), async () =>
        {
            var offered = this.Pack.Spells.Where(s => !this.Hero.SpellIds.Contains(s.Id) && (this.game.IsDungeonMaster || (s.Level <= highest && (s.Classes.Count == 0 || s.Classes.Contains(chosen.Id) || s.Classes.Contains(chosen.Name))))).OrderBy(s => s.Level).ThenBy(s => s.Name, StringComparer.CurrentCulture).ToList();
            if (await SearchDialog.ChooseAsync(Tr("Learn a spell"), offered, s => s.Name, s => s.Level == 0 ? Tr("Cantrip") : Tr($"Level {s.Level}"), s => $"{s.CastingTime} · {s.Range} · {s.Duration}\n\n{s.Text}") is { } spell)
            {
                this.Edit(c => c with { SpellIds = [.. c.SpellIds, spell.Id] }, true);
            }
        }, Glyph.Add));
    }

    private Border? Extras()
    {
        if (this.Pack.Feats.Count == 0 && this.Pack.Powers.Count == 0)
        {
            return null;
        }

        var feats = this.Pack.Feats.Where(f => this.Hero.FeatIds.Contains(f.Id)).Select(f => Extra(f.Name, f.Text, () => this.Edit(c => c with { FeatIds = [.. c.FeatIds.Where(x => x != f.Id)] }, true)));
        var powers = this.Pack.Powers.Where(p => this.Hero.PowerIds.Contains(p.Id)).Select(p => Extra(p.Name, p.Text, () => this.Edit(c => c with { PowerIds = [.. c.PowerIds.Where(x => x != p.Id)] }, true)));
        var term = this.Pack.Term("power", Tr("Power"));
        return Ui.Section(this.Pack.Powers.Count > 0 ? Tr($"Feats and {term}") : Tr("Feats"), Ui.Column(8, [.. feats, .. powers]),
            this.Pack.Feats.Count > 0 ? this.FeatButton() : null,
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

    private StackPanel Summary()
    {
        var sheet = new CharacterSheet(this.Hero, this.Pack);
        var issues = CharacterAudit.Review(sheet);
        return Ui.Column(12, [
            Ui.Heading(this.Hero.Name.Length > 0 ? this.Hero.Name : Tr("Unnamed")),
            Ui.Soft($"{sheet.Species?.Name} {sheet.Class?.Name}".Trim()),
            Ui.Flow(8, Stat(Tr("AC"), sheet.ArmorClass), Stat(Tr("HP"), sheet.MaxHitPoints), Stat(Tr("Speed"), sheet.Speed), Stat(Tr("Init"), sheet.Initiative)),
            Ui.Line(),
            Ui.Label(issues.Count == 0 ? Tr("Complete") : Tr("Still open")),
            .. issues.Select(i => Ui.Columns("16,*", 6, Ui.Text("•", brush: "AccentBrush"), Ui.Soft(i, 12))),
            this.game.IsDungeonMaster ? null : this.Submission(),
        ]);
    }

    private StackPanel Submission() => Ui.Column(6, Ui.Primary(Tr("Save and send for review"), async () =>
    {
        await this.draft.FlushAsync();
        if ((await this.game.SendAsync(new SubmitCharacter(this.Hero.Id))).IsAccepted)
        {
            Toaster.Say(Tr("Your Dungeon Master will have a look."));
        }
    }, Glyph.Send), Ui.Soft(Tr("Changes are saved while you type. You may send it with open points; your Dungeon Master decides."), 12));

    private async Task ThenAsync(Command command)
    {
        await this.draft.FlushAsync();
        await this.game.SendAsync(command);
    }
}
