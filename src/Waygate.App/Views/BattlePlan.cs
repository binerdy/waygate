using Waygate.App.Services;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed class BattlePlan(GameContext game, string battleId, Action<string> explain)
{
    private string? knownTurn;

    public GameContext Game { get; } = game;

    public string BattleId { get; } = battleId;

    public int Version { get; private set; }

    public ActionDefinition? Action { get; private set; }

    public HashSet<string> Targets { get; } = [];

    public int SpellLevel { get; set; }

    public bool IgnoresRules { get; private set; }

    public HashSet<string> Picked { get; } = [];

    public Battle? Battle => this.Game.State.Get<Battle>(this.BattleId);

    public GameMap Map => this.Game.State.Get<GameMap>(this.Battle?.MapId) ?? EmptyField;

    public Combatant? Actor => this.Battle is { Status: BattleStatus.Running } battle && battle.Find(battle.CurrentId) is { } current && this.Controls(current) ? current : null;

    private static GameMap EmptyField { get; } = new() { Id = "field" };

    public bool Controls(Combatant combatant) => this.Game.IsDungeonMaster || this.IsOwn(combatant);

    public bool IsOwn(Combatant combatant) => combatant.CharacterId is { } id && this.Game.OwnHeroes.Any(h => h.Id == id);

    public Character? HeroOf(Combatant combatant) => combatant.CharacterId is { } id ? this.Game.State.Get<Character>(id) : null;

    public void Rebuild()
    {
        this.Version++;
        this.Game.Refresh();
    }

    public void Explain(string text) => explain(text);

    public void Choose(ActionDefinition? next)
    {
        this.Set(this.Action?.Id == next?.Id ? null : next);
        this.Rebuild();
    }

    public void IgnoreRules(bool isOn)
    {
        this.IgnoresRules = isOn;
        this.Rebuild();
    }

    public void Pick(string id, bool isAdding)
    {
        if (!isAdding)
        {
            this.Picked.Clear();
        }

        if (!this.Picked.Remove(id))
        {
            this.Picked.Add(id);
        }

        this.Rebuild();
    }

    public void PickAll(IEnumerable<string> ids)
    {
        this.Picked.Clear();
        this.Picked.UnionWith(ids);
        this.Rebuild();
    }

    public bool Follow(Battle battle)
    {
        this.Picked.RemoveWhere(id => battle.Find(id) is null);
        if (this.knownTurn != battle.CurrentId)
        {
            this.knownTurn = battle.CurrentId;
            this.Picked.Clear();
            this.IgnoresRules = false;
            this.Set(null);
            return true;
        }

        if (this.Action is { } chosen && this.Actor?.Actions.Concat(BasicActions.Standard).Any(a => a.Id == chosen.Id) != true)
        {
            this.Set(null);
            return true;
        }

        return false;
    }

    public IReadOnlyList<string> PossibleTargets(Battle battle)
    {
        if (this.Action is not { Area: null } chosen || this.Actor is not { } actor)
        {
            return [];
        }

        return this.IgnoresRules ? [.. battle.Combatants.Select(c => c.Id)] : ActionMenu.For(battle, this.Map, actor).FirstOrDefault(o => o.Action.Id == chosen.Id)?.TargetIds ?? [];
    }

    public string ReasonFor(Battle battle, Combatant combatant, ActionOption option)
    {
        if (this.IgnoresRules)
        {
            return string.Empty;
        }

        if (battle.Pending.Count > 0 && battle.CurrentId == combatant.Id)
        {
            return Tr("a reaction comes first");
        }

        if (!option.IsAvailable)
        {
            return Read(option.Reason);
        }

        if (option.Action is { IsSpell: true, SpellLevel: > 0 } && this.HeroOf(combatant) is not null && this.SlotLevels(combatant, option.Action).Count == 0)
        {
            return Tr("no spell slot left");
        }

        return option.Action.ResourceId is { } id && this.HeroOf(combatant) is { } hero && this.Game.SheetOf(hero).Resources.FirstOrDefault(r => r.Id == id) is { } resource && resource.Left < option.Action.ResourceCost ? Tr("used up until you rest") : string.Empty;
    }

    public IReadOnlyList<int> SlotLevels(Combatant combatant, ActionDefinition action) =>
        this.HeroOf(combatant) is { } hero && action is { IsSpell: true, SpellLevel: > 0 } ? [.. this.Game.SheetOf(hero).Slots.Where(s => s.Level >= action.SpellLevel && s.Left > 0).Select(s => s.Level)] : [];

    public async Task UseAsync(ActionDefinition action, IReadOnlyList<string> targets, Cell? cell)
    {
        if (this.Actor is not { } actor)
        {
            return;
        }

        var level = this.Action?.Id == action.Id ? this.SpellLevel : this.LevelFor(actor, action);
        var outcome = await this.Game.SendAsync(new UseAction(this.BattleId, actor.Id, action.Id, targets) { AreaCell = cell, SpellLevel = level, IgnoresRules = this.IgnoresRules });
        if (outcome.IsAccepted)
        {
            this.Set(null);
            this.Rebuild();
        }
    }

    private int LevelFor(Combatant actor, ActionDefinition action) => this.SlotLevels(actor, action).DefaultIfEmpty(action.SpellLevel).Min();

    private void Set(ActionDefinition? next)
    {
        this.Action = next;
        this.Targets.Clear();
        this.SpellLevel = next is not null && this.Actor is { } actor ? this.LevelFor(actor, next) : 0;
    }
}
