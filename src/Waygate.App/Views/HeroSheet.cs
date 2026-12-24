using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class HeroSheet : UserControl
{
    private readonly GameContext game;
    private readonly string id;

    public HeroSheet(GameContext game, string id)
    {
        this.game = game;
        this.id = id;
        this.Content = new Live(game, () => LiveKey.Of(this.Hero is null, this.Hero?.Name, this.Hero?.PortraitId, this.Hero?.Level, this.Hero?.Status, this.Hero?.ClassId), this.Render);
    }

    private Character? Hero => this.game.State.Get<Character>(this.id);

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

    private Live Part(Func<Character, CharacterSheet, UIElement?> render) => new(this.game, () => LiveKey.Of(this.Hero), () => this.Hero is { } hero ? render(hero, this.game.SheetOf(hero)) : null);

    private UIElement Render()
    {
        if (this.Hero is not { } hero)
        {
            return Ui.Soft(Tr("This character is gone."));
        }

        var sheet = this.game.SheetOf(hero);
        var head = Ui.Columns("120,*", 18,
            new PictureView(this.game, hero.PortraitId).At(width: 120, height: 140),
            Ui.Column(8, Ui.Title(hero.Name), Ui.Soft(Tr($"Level {hero.Level} {sheet.Species?.Name} {sheet.Class?.Name}") + (sheet.Subclass is { } sub ? $" · {sub.Name}" : string.Empty), 15), hero.Status == CharacterStatus.Submitted ? Ui.Chip(Tr("In review")).Align(HorizontalAlignment.Left) : null, this.Part(this.Health)));
        var left = Ui.Column(16, this.Part(this.Numbers), this.Part(this.Skills));
        var right = Ui.Column(16, this.Part(this.Magic), this.Part(this.Actions), this.Part(this.Conditions), this.Inventory(hero), this.Part(Features), this.Part(this.Story));
        var column = Ui.Column(18, Ui.Card(head), Ui.Columns("300,*", 16, left, right));
        column.MaxWidth = 1040;
        return Ui.Scroll(column, 24);
    }

    private Task<CommandOutcome> Track(TrackCharacter track) => this.game.SendAsync(track);

    private Task<CommandOutcome> RollAsync(string name, int bonus) => this.game.SendAsync(new RollDice($"1d20{(bonus == 0 ? string.Empty : Ui.WithSign(bonus))}", name, this.id));

    private StackPanel Health(Character hero, CharacterSheet sheet)
    {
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
        return Ui.Card(Ui.Column(12,
            Ui.Flow(8, Ui.Chip(Tr($"AC {sheet.ArmorClass}")), Ui.Chip(Tr($"Initiative {Ui.WithSign(sheet.Initiative)}")), Ui.Chip(Tr($"Speed {sheet.Speed}")), Ui.Chip(Tr($"Proficiency {Ui.WithSign(sheet.Proficiency)}")), Ui.Chip(Tr($"Passive perception {sheet.PassivePerception}"))),
            Ui.Flow(0, tiles)), 12);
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
            Ui.Column(0, Ui.Text(a.Name, 14, isBold: true), Ui.Soft(ActionListEditor.Summarize(a), 12)).Tip(a.Text.Length > 0 ? a.Text : a.Name),
            Ui.Row(2,
                a.AttackBonus is { } bonus ? Ui.Button(Tr("Attack"), () => this.RollAsync(a.Name, bonus)) : null,
                a.Damage.Count > 0 ? Ui.Button(Tr("Damage"), () => this.game.SendAsync(new RollDice(string.Join('+', a.Damage.Select(d => d.Dice)), $"{a.Name} damage", hero.Id))) : null)).Margin(0, 3, 0, 3))));
    }

    private Border Conditions(Character hero, CharacterSheet sheet) => Ui.Section(Tr("Conditions"), Ui.Flow(6, sheet.Pack.Conditions.Select(c =>
    {
        var isOn = hero.Conditions.Contains(c.Id);
        return Ui.Button(Tr(c.Name), () => this.Track(new TrackCharacter(hero.Id) { Conditions = isOn ? [.. hero.Conditions.Where(x => x != c.Id)] : [.. hero.Conditions, c.Id] }), ink: isOn ? "DangerBrush" : "TextSoftBrush").Tip(c.Text);
    })));

    private Border Inventory(Character hero)
    {
        var draft = new Draft<Character>(this.game, hero, c => new SaveCharacter(c));
        return Ui.Section(Tr("Belongings"), new Live(this.game, () => LiveKey.Of(draft.Sync()), () => Ui.Column(10,
            new InventoryEditor(this.game, draft.Value.Inventory, items => draft.Edit(c => c with { Inventory = items })),
            Ui.Number(draft.Value.Gold, n => draft.Edit(c => c with { Gold = Math.Max(0, (int)(n ?? 0)) }), Tr("Gold")))));
    }

    private Border Story(Character hero, CharacterSheet sheet) => Ui.Section(Tr("Story"), Ui.Column(12, [
        hero.Appearance.Length > 0 ? Ui.Text(hero.Appearance) : null,
        Ui.Rich(hero.Backstory, this.game.Open),
        hero.Personality.Length > 0 ? Ui.Text(hero.Personality) : null,
        hero.Weaknesses.Count > 0 ? Ui.Label(Tr("Weaknesses")) : null,
        .. hero.Weaknesses.Select(w => Ui.Text(string.Create(Words.Culture, $"• {w}"))),
    ]));
}
