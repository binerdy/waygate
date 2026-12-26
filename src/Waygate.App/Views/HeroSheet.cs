using Waygate.App.Printing;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class HeroSheet : UserControl
{
    private readonly GameContext game;
    private readonly string id;
    private readonly Action? suggest;
    private readonly ContentControl modes = new() { IsTabStop = false };
    private RollMode mode;
    private (Character Hero, HeroChange Change, Character Shown)? suggested;

    public HeroSheet(GameContext game, string id, Action? suggest = null)
    {
        this.game = game;
        this.id = id;
        this.suggest = suggest;
        this.ShowModes();
        this.Content = new Live(game, () => LiveKey.Of(this.Hero is null, this.Hero?.Name, this.Hero?.PortraitId, this.Hero?.Level, this.Hero?.Status, this.Hero?.ClassId, game.IsAlone), this.Render);
    }

    // Without a connection the sheet shows what the player suggests; at the table only what the Dungeon Master agreed to.
    private Character? Hero
    {
        get
        {
            var hero = this.game.State.Get<Character>(this.id);
            if (hero is null || !this.game.IsAlone || this.game.State.Get<HeroChange>(HeroChange.IdOf(this.id)) is not { } change)
            {
                return hero;
            }

            if (this.suggested is not { } known || known.Hero != hero || known.Change != change)
            {
                this.suggested = (hero, change, change.ApplyTo(hero));
            }

            return this.suggested?.Shown;
        }
    }

    private static Dictionary<string, int> With(Character hero, ResourceLine resource, int used) => new(hero.ResourcesUsed) { [resource.Id] = Math.Clamp(used, 0, resource.Maximum) };

    private static Grid Dots(string name, int maximum, int used, Func<int, Task> set) => Ui.Columns("150,*", 10, Ui.Text(name, 13), Ui.Row(2, Enumerable.Range(0, maximum).Select(i =>
    {
        var isFree = i < maximum - used;
        var dot = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(2), BorderBrush = Ui.Brush("AccentBrush"), Background = isFree ? Ui.Brush("AccentBrush") : null };
        var button = Ui.Ghost(dot, () => set(isFree ? used + 1 : used - 1), isFree ? Tr($"Use {name}") : Tr($"Get {name} back"));
        button.Padding = new Thickness(3);
        return button;
    })));

    private static Border Features(Character hero, CharacterSheet sheet) => Ui.Section(Tr("Features"), Ui.Column(10, sheet.Features.Select(f => Ui.Column(1, Ui.Text(f.Name, 14, isBold: true), f.Text.Length > 0 ? Prose.Folded(f.Text, 14) : null))));

    private static StackPanel Describe(ActionDefinition action)
    {
        var summary = ActionListEditor.Summarize(action);
        return Ui.Column(0,
            Ui.Text(action.Name, 14, isBold: true),
            summary.Length > 0 ? Ui.Soft(summary, 12) : null,
            action.Text.Length > 0 ? Prose.Folded(action.Text, 12) : null);
    }

    private Live Part(Func<Character, CharacterSheet, UIElement?> render) => new(this.game, () => LiveKey.Of(this.Hero), () => this.Hero is { } hero ? render(hero, this.game.SheetOf(hero)) : null);

    private UIElement Render()
    {
        if (this.Hero is not { } hero)
        {
            return Ui.Soft(Tr("This character is gone."));
        }

        var sheet = this.game.SheetOf(hero);
        var head = Ui.Columns("120,*,Auto", 18,
            new PictureView(this.game, hero.PortraitId).At(width: 120, height: 140),
            Ui.Column(8, Ui.Title(hero.Name), Ui.Soft(Tr($"Level {hero.Level} {sheet.Species?.Name} {sheet.Class?.Name}").Trim() + (sheet.Subclass is { } sub ? $" · {sub.Name}" : string.Empty), 15), hero.Status == CharacterStatus.Submitted ? Ui.Chip(Tr("In review")).Align(HorizontalAlignment.Left) : null, this.Part(this.Health)),
            Ui.Button(Tr("Save as PDF"), () => HeroExport.SaveAsync(this.game, [this.Hero ?? hero]), Glyph.Print).Tip(Tr("To print and play at one table.")).Align(HorizontalAlignment.Right, VerticalAlignment.Top));
        var left = Ui.Column(16, this.Part(this.Numbers), this.Part(this.Skills));
        var right = Ui.Column(16, this.Part(this.Magic), this.Part(this.Actions), this.Part(this.Conditions), this.Inventory(hero), this.Gifts(hero), this.Part(Features), this.Part(this.Story));
        var column = Ui.Column(18, Ui.Card(head), this.game.IsAlone && HeroChange.IsFor(hero) ? this.Alone() : null, Ui.Columns("300,*", 16, left, right));
        column.MaxWidth = 1040;
        return Ui.Scroll(column, 24);
    }

    private Border Alone() => Ui.Card(Ui.Columns("*,Auto", 12,
        Ui.Text(Tr("You are not connected. You can still change your hero; your Dungeon Master looks at it once you are both connected.")),
        this.suggest is { } open ? Ui.Button(Tr("Change something"), open, Glyph.Edit) : null), 14);

    private Task<CommandOutcome> Track(TrackCharacter track) => this.game.SendAsync(track);

    private async Task RollAsync(string name, int bonus)
    {
        await this.game.SendAsync(new RollDice($"1d20{(bonus == 0 ? string.Empty : Ui.WithSign(bonus))}", name, this.id, Mode: this.mode));
        this.mode = RollMode.Normal;
        this.ShowModes();
    }

    private void ShowModes() => this.modes.Content = Ui.Row(4, new[] { RollMode.Advantage, RollMode.Disadvantage }.Select(m => Ui.Button(Tr(m), () =>
    {
        this.mode = this.mode == m ? RollMode.Normal : m;
        this.ShowModes();
    }, this.mode == m ? Glyph.Check : null, this.mode == m ? "AccentBrush" : "TextSoftBrush").Tip(Tr("For your next roll on this sheet."))));

    private StackPanel Health(Character hero, CharacterSheet sheet)
    {
        if (hero is { Status: CharacterStatus.Submitted, IsSettled: false })
        {
            return Ui.Column(4, Ui.Display($"{sheet.MaxHitPoints}", 30), Ui.Soft(Tr("hit points, as soon as your Dungeon Master approves")));
        }

        var amount = 1;
        var box = Ui.Number(1, n => amount = Math.Max(0, (int)(n ?? 0)), width: 60);
        Task Change(int by)
        {
            var absorbed = by < 0 ? Math.Min(hero.TemporaryHitPoints, -by) : 0;
            return this.Track(new TrackCharacter(hero.Id) { HitPoints = Math.Clamp(hero.HitPoints + by + absorbed, 0, sheet.MaxHitPoints), TemporaryHitPoints = hero.TemporaryHitPoints - absorbed });
        }

        var extra = hero.TemporaryHitPoints > 0 ? Tr($" + {hero.TemporaryHitPoints} temporary") : string.Empty;
        return Ui.Column(8,
            Ui.Row(10, Ui.Display($"{hero.HitPoints}", 30, hero.HitPoints * 4 <= sheet.MaxHitPoints ? "DangerBrush" : "TextBrush"), Ui.Soft(Tr($"of {sheet.MaxHitPoints} hit points{extra}"))),
            Ui.Meter(hero.HitPoints / (double)Math.Max(1, sheet.MaxHitPoints), hero.HitPoints * 4 <= sheet.MaxHitPoints ? "DangerBrush" : "SuccessBrush", 10),
            Ui.Row(6, box, Ui.Button(Tr("Damage"), () => Change(-amount)), Ui.Button(Tr("Heal"), () => Change(amount)), Ui.Button(Tr("Temporary"), () => this.Track(new TrackCharacter(hero.Id) { TemporaryHitPoints = amount })),
                sheet.Class is not null && hero.HitDiceUsed < hero.Level ? this.HitDie(hero, sheet) : null));
    }

    private Button HitDie(Character hero, CharacterSheet sheet) => Ui.Button(Tr($"Hit die d{sheet.Class?.HitDie} ({hero.Level - hero.HitDiceUsed})"), async () =>
    {
        var bonus = sheet.Abilities.Modifier(Ability.Constitution);
        var outcome = await this.game.SendAsync(new RollDice($"1d{sheet.Class?.HitDie ?? 8}{(bonus == 0 ? string.Empty : Ui.WithSign(bonus))}", "Hit die", hero.Id));
        if (outcome.IsAccepted)
        {
            await this.Track(new TrackCharacter(hero.Id) { HitDiceUsed = hero.HitDiceUsed + 1 });
        }
    }).Tip(Tr("Rolls one hit die during a short rest. Enter the result with Heal."));

    private Border Numbers(Character hero, CharacterSheet sheet)
    {
        var tiles = Enum.GetValues<Ability>().Select(a =>
        {
            var content = Ui.Column(0, Ui.Label(Tr(a)[..3]).Align(HorizontalAlignment.Center), Ui.Display(Ui.WithSign(sheet.Abilities.Modifier(a)), 24, "AccentBrush").Align(HorizontalAlignment.Center), Ui.Soft($"{sheet.Abilities[a]}", 11).Align(HorizontalAlignment.Center), Ui.Soft(Tr($"save {Ui.WithSign(sheet.SaveBonus(a))}"), 11).Align(HorizontalAlignment.Center));
            return Ui.Ghost(Ui.Card(content, 8, "PanelRaisedBrush").At(width: 74), () => this.RollAsync($"{a} check", sheet.Abilities.Modifier(a)), Tr($"Roll {a}"));
        });
        UIElement?[] facts =
        [
            Ui.Chip(Tr($"AC {sheet.ArmorClass}")).Tip(Tr("Armor class: an attack has to reach this number to hit you.")),
            Ui.Chip(Tr($"Initiative {Ui.WithSign(sheet.Initiative)}")).Tip(Tr("Added to the roll that decides who acts first in a battle.")),
            Ui.Chip(Tr($"Speed {sheet.Speed}")).Tip(Tr("How many feet you can move in one turn.")),
            Ui.Chip(Tr($"Proficiency {Ui.WithSign(sheet.Proficiency)}")).Tip(Tr("Added to everything your hero has learned.")),
            Ui.Chip(Tr($"Passive perception {sheet.PassivePerception}")).Tip(Tr("What you notice without looking for it.")),
            sheet.Resistances.Count > 0 ? Ui.Chip(Tr($"Resists {string.Join(", ", sheet.Resistances.Select(Tr))}")).Tip(Tr("You take only half of this damage.")) : null,
            .. hero.Effects.Select(e => Ui.Chip(e.Name, "AccentBrush", "OnAccentBrush")),
        ];
        return Ui.Card(Ui.Column(12,
            Ui.Flow(8, facts),
            Ui.Flow(0, tiles),
            this.modes), 12);
    }

    private Border Skills(Character hero, CharacterSheet sheet) => Ui.Section(Tr("Skills"), Ui.Column(0, sheet.Skills.OrderBy(s => s.Name, StringComparer.CurrentCulture).Select(s => Ui.Ghost(
        Ui.Columns("14,*,Auto", 8, Ui.Text(s switch { { IsExpert: true } => "◆", { IsProficient: true } => "●", _ => "○" }, 11, "AccentBrush"), Ui.Text(Tr(s.Name), 13, isBold: s.IsProficient), Ui.Text(Ui.WithSign(s.Bonus), 13, isBold: true)),
        () => this.RollAsync(s.Name, s.Bonus), Tr($"Roll {Tr(s.Name)}")).Align(HorizontalAlignment.Stretch))));

    private Border? Magic(Character hero, CharacterSheet sheet)
    {
        if (sheet.Slots.Count == 0 && sheet.Resources.Count == 0)
        {
            return null;
        }

        var slots = sheet.Slots.Select(s => Dots(Tr($"Level {s.Level}"), s.Maximum, s.Used, used =>
        {
            var row = Enumerable.Range(0, Math.Max(hero.SlotsUsed.Count, s.Level)).Select(i => i < hero.SlotsUsed.Count ? hero.SlotsUsed[i] : 0).ToList();
            row[s.Level - 1] = used;
            return this.Track(new TrackCharacter(hero.Id) { SlotsUsed = row });
        }));
        var resources = sheet.Resources.Select(r => r.Maximum > 12
            ? Ui.Columns("150,Auto,*", 10, Ui.Text(r.Name, 13), Ui.Number(r.Left, n => _ = this.Track(new TrackCharacter(hero.Id) { ResourcesUsed = With(hero, r, r.Maximum - (int)(n ?? 0)) }), width: 66), Ui.Soft(Tr($"of {r.Maximum}")))
            : Dots(r.Name, r.Maximum, r.Used, used => this.Track(new TrackCharacter(hero.Id) { ResourcesUsed = With(hero, r, used) })));
        var casting = sheet.Class?.SpellAbility is null ? null : Ui.Soft(Tr($"Spell attack {Ui.WithSign(sheet.SpellAttack)} · save difficulty {sheet.SpellSaveDc}"), 12);
        return Ui.Section(Tr("Slots and resources"), Ui.Column(8, [casting, .. slots, .. resources]));
    }

    private Border? Actions(Character hero, CharacterSheet sheet)
    {
        if (sheet.Actions.Count == 0)
        {
            return null;
        }

        return Ui.Section(Tr("What you can do"), Ui.Column(2, sheet.Actions.Select(a => Ui.Columns("*,Auto", 8,
            Describe(a),
            Ui.Row(2,
                ActionMenu.IsForAdventures(a) ? this.UseButton(sheet, a) : null,
                a.AttackBonus is { } bonus ? Ui.Button(Tr("Attack"), () => this.RollAsync(a.Name, bonus)) : null,
                a.Damage.Count > 0 ? Ui.Button(Tr("Damage"), () => this.game.SendAsync(new RollDice(string.Join('+', a.Damage.Select(d => d.Dice)), $"{a.Name} damage", hero.Id))) : null)).Margin(0, 3, 0, 3))));
    }

    private Button UseButton(CharacterSheet sheet, ActionDefinition action)
    {
        var text = action.IsSpell ? Tr("Cast") : Tr("Use");
        return Ui.Button(text, () => UseDialog.UseAsync(this.game, sheet, action)).Enabled(ActionMenu.Exhausted(sheet, action) is null);
    }

    private Border Conditions(Character hero, CharacterSheet sheet) => Ui.Section(Tr("Conditions"), Ui.Flow(6, sheet.Pack.Conditions.Select(c =>
    {
        var isOn = hero.Conditions.Contains(c.Id);
        return Ui.Button(Tr(c.Name), () => this.Track(new TrackCharacter(hero.Id) { Conditions = isOn ? [.. hero.Conditions.Where(x => x != c.Id)] : [.. hero.Conditions, c.Id] }), ink: isOn ? "DangerBrush" : "TextSoftBrush").Tip(c.Text);
    })));

    private Border Inventory(Character hero)
    {
        var isSuggested = this.game.IsAlone && HeroChange.IsFor(hero);
        var draft = isSuggested ? HeroDraft.OfChange(this.game, this.game.State.Get<HeroChange>(HeroChange.IdOf(this.id)) ?? HeroChange.Of(hero)) : HeroDraft.Of(this.game, hero);

        async Task GiveAsync(InventoryItem item)
        {
            if (await GiveDialog.AskAsync(this.game, item, draft.Value) is { } gift)
            {
                await draft.FlushAsync();
                await this.game.SendAsync(gift);
            }
        }

        return Ui.Section(Tr("Belongings"), new Live(this.game, () => LiveKey.Of(draft.Sync()), () => Ui.Column(10,
            new InventoryEditor(this.game, draft.Value.Inventory, items => draft.Edit(c => c with { Inventory = items }, false), this.game.IsAlone ? null : GiveAsync),
            Ui.Number(draft.Value.Gold, n => draft.Edit(c => c with { Gold = Math.Max(0, (int)(n ?? 0)) }, false), Tr("Gold")))));
    }

    private Border? Gifts(Character hero)
    {
        if (!this.game.IsDungeonMaster)
        {
            return null;
        }

        var draft = new Draft<Character>(this.game, hero, c => new SaveCharacter(c));
        return Ui.Section(Tr("Special gifts"), new Live(this.game, () => LiveKey.Of(draft.Sync()), () => Ui.Column(
            10,
            Ui.Soft(Tr("A blessing, a curse, a trick of their own: decide when it comes into play and what it does.")),
            new ActionListEditor(this.game, draft.Value.ExtraActions, actions => draft.Edit(c => c with { ExtraActions = actions }), true))));
    }

    private Border Story(Character hero, CharacterSheet sheet) => Ui.Section(Tr("Story"), Ui.Column(12, [
        hero.Appearance.Length > 0 ? Ui.Text(hero.Appearance) : null,
        Ui.Rich(hero.Backstory, this.game.Open),
        hero.Personality.Length > 0 ? Ui.Text(hero.Personality) : null,
        hero.Weaknesses.Count > 0 ? Ui.Label(Tr("Weaknesses")) : null,
        .. hero.Weaknesses.Select(w => Ui.Text(string.Create(Words.Culture, $"• {w}"))),
    ]));
}
