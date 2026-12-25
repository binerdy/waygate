using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class BattleDesk : UserControl
{
    private readonly BattlePlan plan;
    private readonly GameContext game;
    private int amount = 5;

    public BattleDesk(BattlePlan plan)
    {
        this.plan = plan;
        this.game = plan.Game;
        this.Content = new Live(this.game, () => LiveKey.Of(plan.Battle, plan.Version), this.Render);
    }

    private static Button Small(string text, Func<Task> action, string ink = "TextBrush")
    {
        var button = Ui.Button(text, action, ink: ink);
        button.Content = Ui.Text(text, 12, ink, wraps: false);
        button.Padding = new Thickness(9, 3, 9, 4);
        return button;
    }

    private static Border Dot(Combatant combatant) => new() { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(Theming.ThemeService.ToColor(combatant.Color)), VerticalAlignment = VerticalAlignment.Center };

    private static StackPanel HealthOf(Combatant one)
    {
        var isLow = one.HitPoints * 4 <= one.MaxHitPoints;
        return Ui.Column(5, Ui.Text(Tr($"{one.HitPoints} of {one.MaxHitPoints} hit points · AC {one.ArmorClass}"), 13), Ui.Meter(one.HitPoints / (double)Math.Max(1, one.MaxHitPoints), isLow ? "DangerBrush" : "SuccessBrush"));
    }

    private StackPanel Render()
    {
        if (this.plan.Battle is not { } battle)
        {
            return Ui.Column(0);
        }

        var picked = battle.Combatants.Where(c => this.plan.Picked.Contains(c.Id)).ToList();
        var shown = picked.Count == 0 && battle.Find(battle.CurrentId) is { } current ? [current] : picked;
        var bench = battle.Combatants.Where(c => c.Cell is null).ToList();
        return Ui.Column(14,
            this.Tools(),
            battle.Status == BattleStatus.Running && BattleView.IsWon(battle) ? this.Victory(battle) : null,
            shown.Count == 0 ? Ui.Soft(Tr("Click a token to change it.")) : this.Hands(battle, shown),
            this.Fold("everyone", Tr("Everyone"), true, () => this.Everyone(battle)),
            shown is [var only] ? this.Fold("facts", Tr($"About {only.Name}"), true, () => CombatantFacts.Build(this.game, only)) : null,
            battle.Notes.Length > 0 ? this.Fold("notes", Tr("Your notes for this battle"), false, () => Ui.Rich(battle.Notes, this.game.Open, 13)) : null,
            bench.Count > 0 ? Ui.Label(Tr("Not on the map")) : null,
            bench.Count > 0 ? Ui.Column(4, bench.Select(c => Ui.Button(Tr($"Place {c.Name}"), () => this.game.SendAsync(new MoveCombatant(battle.Id, c.Id, new Cell(0, 0), true))))) : null,
            Ui.Flow(8,
                Ui.Button(Tr("Bring somebody in"), () => this.ReinforceAsync(battle), Glyph.Add),
                Ui.Button(Tr("End battle"), async () =>
                {
                    if (await Ask.ConfirmAsync(Tr("End the battle?"), Tr("The table is cleared. Hit points and conditions stay as they are."), Tr("End it")))
                    {
                        await this.game.SendAsync(new EndBattle(battle.Id));
                    }
                })));
    }

    private Grid Tools()
    {
        static Button Tool(string glyph, string text, Func<Task> action)
        {
            var label = Ui.Soft(text, 11);
            label.TextAlignment = TextAlignment.Center;
            var button = Ui.Ghost(Ui.Column(4, Ui.Icon(glyph, 17, "AccentBrush"), label), action, text);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.VerticalAlignment = VerticalAlignment.Stretch;
            button.VerticalContentAlignment = VerticalAlignment.Center;
            button.Background = Ui.Brush("PanelRaisedBrush");
            return button;
        }

        return Ui.Columns("*,*,*", 6,
            Tool(Glyph.Check, Tr("Call a check"), async () =>
            {
                var form = new CheckForm(this.game).At(width: 400);
                var dialog = Ask.Dialog(Tr("Call a check"), Ui.Scroll(form), null, Tr("Cancel"));
                form.Sent += (_, _) => dialog.Hide();
                await dialog.ShowAsync();
            }),
            Tool(Glyph.Library, Tr("Tell something"), async () =>
            {
                var form = new StoryForm(this.game).At(width: 440);
                var dialog = Ask.Dialog(Tr("Tell something"), form, null, Tr("Cancel"));
                form.Sent += (_, _) => dialog.Hide();
                await dialog.ShowAsync();
            }),
            Tool(Glyph.Picture, Tr("Show a picture"), async () =>
            {
                if (await PicturePicker.ChooseAsync(this.game) is { } id)
                {
                    await ShowDialog.OpenAsync(this.game, SceneKind.Picture, id, string.Empty);
                }
            }));
    }

    private Border Victory(Battle battle)
    {
        var card = Ui.Card(Ui.Column(10, Ui.Heading(Tr("The field is yours")), Ui.Soft(Tr("No enemy in sight is left standing.")), Ui.Primary(Tr("End battle"), () => this.game.SendAsync(new EndBattle(battle.Id)), Glyph.Check)), 12, "AccentSoftBrush");
        card.BorderBrush = Ui.Brush("AccentBrush");
        return card;
    }

    private StackPanel Fold(string id, string title, bool isOpenFirst, Func<UIElement> content)
    {
        var isOpen = this.game.Services.Settings.Folds.TryGetValue(id, out var wanted) ? wanted : isOpenFirst;
        var head = Ui.Ghost(Ui.Columns("Auto,*", 8, Ui.Icon(isOpen ? Glyph.ChevronDown : Glyph.ChevronRight, 11, "TextSoftBrush"), Ui.Text(title, 13, isBold: true, wraps: false)), async () =>
        {
            await this.game.Services.ChangeAsync(s => s with { Folds = new Dictionary<string, bool>(s.Folds) { [id] = !isOpen } });
            this.plan.Rebuild();
        }, title);
        head.HorizontalAlignment = HorizontalAlignment.Stretch;
        head.Padding = new Thickness(0, 4, 0, 4);
        return Ui.Column(4, head, isOpen ? content() : null);
    }

    private StackPanel Everyone(Battle battle)
    {
        var foes = battle.Combatants.Where(c => c is { Side: Side.Foes, IsDead: false, IsDown: false }).Select(c => c.Id).ToList();
        var rows = battle.Combatants.OrderByDescending(c => c.Initiative ?? -100).Select(c =>
        {
            var isPicked = this.plan.Picked.Contains(c.Id);
            var tick = Ui.Tick(string.Empty, isPicked, _ => this.plan.Pick(c.Id, true)).Tip(Tr("Change several at once"));
            tick.MinHeight = 28;
            var name = Ui.Columns("Auto,*,Auto", 8, Dot(c), Ui.Text(c.Name, 13, c.IsDead || c.IsDown ? "TextSoftBrush" : "TextBrush", c.Id == battle.CurrentId, false), Ui.Soft(c.IsDead ? Tr("dead") : $"{c.HitPoints}/{c.MaxHitPoints}", 12, false));
            var row = Ui.Pick(name, isPicked, () => this.plan.Pick(c.Id, false), c.Name);
            row.Padding = new Thickness(8, 3, 8, 4);
            return (UIElement)Ui.Columns("28,*", 0, tick, row);
        });
        return Ui.Column(4,
            Ui.Column(0, rows),
            Ui.Row(12, foes.Count > 1 ? Ui.Link(Tr("Choose all enemies"), () => this.plan.PickAll(foes)) : null, this.plan.Picked.Count > 0 ? Ui.Link(Tr("Choose nobody"), () => this.plan.PickAll([])) : null));
    }

    private async Task ReinforceAsync(Battle battle)
    {
        if (await CreaturePicker.ChooseAsync(this.game) is { } creature && this.game.Session.State.Get<Battle>(battle.Id) is { } now)
        {
            var count = now.Combatants.Count(c => c.CreatureId == creature.Id);
            var added = CombatantFactory.From(creature, count > 0 ? $"{creature.Name} {count + 1}" : creature.Name);
            await this.game.SendAsync(new PutDocument(now with { Combatants = [.. now.Combatants, added] }, $"{added.Name} joins the battle"));
            await this.game.SendAsync(new RollInitiative(battle.Id, added.Id));
        }
    }

    private async Task ChangeAsync(Battle battle, IReadOnlyList<Combatant> all, Func<ChangeCombatant, Combatant, ChangeCombatant> edit)
    {
        foreach (var one in all)
        {
            await this.game.SendAsync(edit(new ChangeCombatant(battle.Id, one.Id), one));
        }
    }

    private Border Hands(Battle battle, List<Combatant> all)
    {
        var alive = all.Where(c => !c.IsDead).ToList();
        var one = all.Count == 1 ? all[0] : null;
        var isActing = one is not null && one.Id == battle.CurrentId;
        var isHidden = all.All(c => c.IsHidden);
        var eye = Ui.IconButton(isHidden ? Glyph.EyeOff : Glyph.Eye, isHidden ? Tr("Hidden. Click to reveal") : Tr("Visible. Click to hide"), () => this.ChangeAsync(battle, all, (x, _) => x with { IsHidden = !isHidden }));
        var title = one is null ? Ui.Heading(Tr($"{all.Count} at once")) : Ui.Heading(one.Name);
        var card = Ui.Card(Ui.Column(9,
            Ui.Columns("Auto,*,Auto", 8, one is null ? null : Dot(one), title, eye),
            this.Whose(battle, one, isActing),
            one is null ? Ui.Soft(string.Join(", ", all.Select(c => c.Name)), 12) : HealthOf(one),
            Ui.Row(6,
                this.AmountBox(),
                Ui.Button(Tr("Damage"), () => this.ChangeAsync(battle, alive, (x, _) => x with { HitPointChange = -this.amount }), ink: "DangerBrush"),
                Ui.Button(Tr("Heal"), () => this.ChangeAsync(battle, alive, (x, _) => x with { HitPointChange = this.amount }), ink: "SuccessBrush")),
            this.Fold("conditions", Tr("Conditions"), true, () => this.Conditions(battle, all)),
            one is null ? null : this.More(battle, one)), 12, "PanelRaisedBrush");
        card.BorderBrush = Ui.Brush(isActing ? "AccentBrush" : "LineBrush");
        return card;
    }

    private TextBox AmountBox()
    {
        var box = Ui.Number(this.amount, n => this.amount = Math.Max(0, (int)(n ?? 0)), width: 54);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, Tr("How much?"));
        return box;
    }

    private UIElement? Whose(Battle battle, Combatant? one, bool isActing)
    {
        if (battle.Find(battle.CurrentId) is not { } current || one is null)
        {
            return null;
        }

        return isActing ? Ui.Text(Tr("Acting now"), 12, "AccentBrush", true) : Ui.Flow(4, Ui.Soft(Tr("Not acting."), 12), Ui.Link(Tr($"Back to {current.Name}"), () => this.plan.PickAll([])));
    }

    private FlowPanel Conditions(Battle battle, IReadOnlyList<Combatant> all) => Ui.Flow(4, this.game.Pack.Conditions.Select(c =>
    {
        var isOn = all.All(o => o.Has(c.Id));
        var button = Small(Tr(c.Name), () => this.ChangeAsync(battle, [.. all.Where(o => o.Has(c.Id) == isOn)], (x, o) => x with { Conditions = isOn ? [.. o.Conditions.Where(k => k != c.Id)] : [.. o.Conditions, c.Id] }), isOn ? "DangerBrush" : "TextSoftBrush");
        button.BorderBrush = Ui.Brush(isOn ? "DangerBrush" : "LineBrush");
        return button.Tip(c.Text);
    }));

    private FlowPanel More(Battle battle, Combatant one)
    {
        Task Change(Func<ChangeCombatant, ChangeCombatant> edit) => this.game.SendAsync(edit(new ChangeCombatant(battle.Id, one.Id)));
        return Ui.Flow(4,
            Small(Tr("Takes its turn now"), () => Change(x => x with { TakesTurnNow = true })),
            Small(Tr("Refresh the turn"), () => Change(x => x with { RestoresTurn = true })),
            Small(one.IsDead ? Tr("Bring back") : Tr("Dies"), () => Change(x => x with { IsDead = !one.IsDead, HitPoints = one.IsDead ? 1 : 0 })),
            Small(Tr("Numbers…"), async () =>
            {
                var (hitPoints, maximum, armor, initiative) = (one.HitPoints, one.MaxHitPoints, one.ArmorClass, one.Initiative);
                var form = Ui.Flow(10, Ui.Number(hitPoints, n => hitPoints = (int)(n ?? 0), Tr("Hit points")), Ui.Number(maximum, n => maximum = Math.Max(1, (int)(n ?? 1)), Tr("Maximum")), Ui.Number(armor, n => armor = (int)(n ?? 10), Tr("Armor class")), Ui.Number(initiative, n => initiative = (int?)n, Tr("Initiative"))).At(width: 400);
                if (await Ask.ShowAsync(one.Name, form, Tr("Save")))
                {
                    await Change(x => x with { HitPoints = hitPoints, MaxHitPoints = maximum, ArmorClass = armor, Initiative = initiative });
                }
            }),
            Small(Tr("Leaves the battle"), () => Change(x => x with { LeavesBattle = true })));
    }
}
