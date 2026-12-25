using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Checks;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// The way to a roll: what is asked, how the hero goes about it, what helps, and the die.
internal sealed partial class ChallengeCard : UserControl
{
    private readonly GameContext game;
    private readonly Check check;
    private readonly Character hero;
    private readonly ChallengeDraft draft;

    public ChallengeCard(GameContext game, Check check, Character hero, ChallengeDraft draft)
    {
        this.game = game;
        this.check = check;
        this.hero = hero;
        this.draft = draft;
        this.IsTabStop = false;
        this.Render();
    }

    private CharacterSheet Sheet => this.game.SheetOf(this.hero);

    public static string NameOf(GameContext game, CheckKind kind, CheckWay way)
    {
        if (game.Pack.FindSkill(way.SkillId) is { } skill)
        {
            return Tr(skill.Name);
        }

        return kind == CheckKind.Save ? Tr($"{way.Ability} save") : Tr($"{way.Ability} check");
    }

    public static string Effect(ActionDefinition help) => help switch
    {
        { Change.Succeeds: true } => Tr("Counts as a success"),
        { Change.Mode: RollMode.Advantage } => Tr("Advantage"),
        { Change.Mode: RollMode.Disadvantage } => Tr("Disadvantage"),
        { Change.AtLeast: { } least } => Tr($"The die counts as {least} at least"),
        { Change.Bonus: { } bonus } => WithSign(bonus),
        { Change.Rerolls: true, Trigger.IsAutomatic: true } => Tr("Rolls a 1 again"),
        { Change.Rerolls: true } => Tr("Roll again"),
        { Trigger: null, Effect.Triggers: [{ Change.Bonus: { } later }, ..] } => Tr($"{WithSign(later)} once you need it"),
        { Trigger: null } => Tr("Prepares you for the roll"),
        _ => string.Empty,
    };

    public static string WithSign(string bonus) => bonus.StartsWith('-', StringComparison.Ordinal) ? bonus.Replace('-', '−') : $"+{bonus}";

    private static List<RollChange> Changes(IEnumerable<ActionDefinition> rules) => [.. rules.Select(r => r.Change).OfType<RollChange>()];

    private int? KnownTarget(CheckWay way) => this.check.ShowsTargetNumber ? way.TargetNumber : null;

    private double Rating(CheckWay way)
    {
        var bonus = CheckRules.BonusFor(this.Sheet, this.check.Kind, way);
        return CheckRules.Chance(this.KnownTarget(way) ?? 12, bonus, this.check.Mode, Changes(CheckRules.AlwaysOn(this.Sheet, this.check.Kind, way)));
    }

    private void Render()
    {
        var ways = this.check.WaysFor(this.hero.Id);
        if (this.draft.Way < 0 || this.draft.Way >= ways.Count)
        {
            this.draft.Way = ways.Index().MaxBy(w => this.Rating(w.Item)).Index;
        }

        if (this.draft.KnownWays > 0 && ways.Count > this.draft.KnownWays)
        {
            this.draft.Way = ways.Count - 1;
        }

        this.draft.KnownWays = ways.Count;
        var way = ways[this.draft.Way];
        var helps = CheckRules.Helps(this.Sheet, this.check.Kind, way);
        var alwaysOn = CheckRules.AlwaysOn(this.Sheet, this.check.Kind, way);
        this.draft.HelpIds.RemoveWhere(id => helps.All(h => h.Id != id));
        var help = this.HelpColumn(alwaysOn, helps);
        this.Content = new WayGraph([this.Situation(), this.WayColumnOf(ways), .. help is null ? Array.Empty<WayColumn>() : [help], this.DieColumn(way, alwaysOn, helps)]);
    }

    private WayColumn Situation()
    {
        var challenge = new WayNode(Read(this.check.Title))
        {
            State = WayState.Chosen,
            Detail = this.check.ShowsTargetNumber && this.check.TargetNumber is not null ? string.Empty : Tr("Your Dungeon Master is watching."),
            Badge = this.check is { ShowsTargetNumber: true, TargetNumber: { } target } ? $"{target}" : string.Empty,
        };
        return new WayColumn(Tr("The challenge"), [challenge]);
    }

    private WayColumn WayColumnOf(IReadOnlyList<CheckWay> ways)
    {
        var nodes = ways.Select(this.WayNodeOf).ToList();
        if (this.check.AllowsIdeas)
        {
            nodes.Add(this.IdeaNode());
        }

        return new WayColumn(Tr("How?"), nodes) { Share = 1.2 };
    }

    private WayNode WayNodeOf(CheckWay way, int index)
    {
        var bonus = CheckRules.BonusFor(this.Sheet, this.check.Kind, way);
        var isTrained = this.Sheet.Skills.Any(s => s.Id == way.SkillId && s.IsProficient);
        string[] about = [way.Text, way.SkillId is null ? string.Empty : Tr(way.Ability), isTrained ? Tr("trained") : string.Empty];
        return new WayNode(NameOf(this.game, this.check.Kind, way))
        {
            State = index == this.draft.Way ? WayState.Chosen : WayState.Open,
            Detail = string.Join(" · ", about.Where(t => t.Length > 0)),
            Badge = Ui.WithSign(bonus),
            Tapped = () => this.Change(() => this.draft.Way = index),
        };
    }

    private WayNode IdeaNode()
    {
        var waiting = this.check.Ideas.LastOrDefault(i => i.CharacterId == this.hero.Id);
        return new WayNode(Tr("My own idea"))
        {
            Detail = waiting switch
            {
                { IsAccepted: null } => Tr("Your Dungeon Master is thinking about it…"),
                { IsAccepted: false } => Tr("Not this time. Try something else?"),
                _ => Tr("Tell your Dungeon Master what you try"),
            },
            Tapped = this.SuggestAsync,
        };
    }

    private WayColumn? HelpColumn(IReadOnlyList<ActionDefinition> alwaysOn, IReadOnlyList<ActionDefinition> helps)
    {
        List<WayNode> nodes =
        [
            .. alwaysOn.Select(a => new WayNode(Read(a.Name)) { State = WayState.AlwaysOn, Source = SourceNames.Of(a), Detail = Effect(a), Tip = a.Text }),
            .. helps.Select(h => new WayNode(Read(h.Name))
            {
                State = this.draft.HelpIds.Contains(h.Id) ? WayState.Chosen : WayState.Open,
                Source = SourceNames.Of(h),
                Detail = string.Join(" · ", new[] { Effect(h), Read(h.Trigger is null ? string.Empty : h.Text) }.Where(t => t.Length > 0)),
                Tip = h.Text,
                Tapped = () => this.Change(() => this.Toggle(h.Id)),
            }),
        ];
        return nodes.Count == 0 ? null : new WayColumn(Tr("What helps?"), nodes) { Share = 1.2 };
    }

    private WayColumn DieColumn(CheckWay way, IReadOnlyList<ActionDefinition> alwaysOn, IReadOnlyList<ActionDefinition> helps)
    {
        var changes = Changes(alwaysOn.Concat(helps.Where(h => this.draft.HelpIds.Contains(h.Id) && h.Trigger is not null)));
        var bonus = CheckRules.BonusFor(this.Sheet, this.check.Kind, way);
        var mode = CheckRules.ModeOf(changes.Select(c => c.Mode).Append(this.check.Mode));
        var formula = string.Concat([$"1d20 {Ui.WithSign(bonus)}", .. changes.Select(c => c.Bonus).OfType<string>().Select(b => $" {WithSign(b)}")]);
        var prepared = Changes(helps.Where(h => this.draft.HelpIds.Contains(h.Id) && h.Trigger is null).SelectMany(h => h.Effect?.Triggers ?? []));
        double? chance = this.KnownTarget(way) is { } target ? CheckRules.Chance(target, bonus, this.check.Mode, [.. changes, .. prepared]) : null;
        return DieEnd.Of(this.game, formula, mode, chance, this.game.State.Info.AllowsPhysicalDice, this.draft, this.RollAsync);
    }

    private Task RollAsync(int? natural) => this.game.SendAsync(new RollCheck(this.check.Id, this.hero.Id, natural) { Way = this.draft.Way, HelpIds = [.. this.draft.HelpIds] });

    private void Toggle(string id)
    {
        if (!this.draft.HelpIds.Remove(id))
        {
            this.draft.HelpIds.Add(id);
        }
    }

    private Task Change(Action change)
    {
        change();
        this.Render();
        return Task.CompletedTask;
    }

    private async Task SuggestAsync()
    {
        if (await Ask.TextAsync(Tr("My own idea"), Tr("I swing across on the chandelier…"), yes: Tr("Ask"), isMultiline: true) is { } text)
        {
            await this.game.SendAsync(new SuggestWay(this.check.Id, this.hero.Id, text));
        }
    }
}
