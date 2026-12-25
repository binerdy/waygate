using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.Infrastructure.Ai;

// The hero at the table right now: the battle they fight in and the rolls that wait for them.
internal sealed class PlayerTurn
{
    public PlayerTurn(PlayerDesk desk, Character hero)
    {
        this.Hero = hero;
        this.Sheet = new CharacterSheet(hero, desk.Session.Pack);
        this.Battle = desk.State.All<Battle>().FirstOrDefault(b => b.Status is BattleStatus.Initiative or BattleStatus.Running && b.Combatants.Any(c => c.CharacterId == hero.Id));
        this.Self = this.Battle?.Combatants.FirstOrDefault(c => c.CharacterId == hero.Id);
        this.Map = desk.State.Get<GameMap>(this.Battle?.MapId);
        this.Checks = [.. desk.State.All<Check>().Where(c => c.IsOpen && c.CharacterIds.Contains(hero.Id)).OrderBy(c => c.At)];
        this.Pending = this.Battle?.Pending.FirstOrDefault(p => p.ReactorId == this.Self?.Id);
    }

    public Character Hero { get; }

    public CharacterSheet Sheet { get; }

    public Battle? Battle { get; }

    public Combatant? Self { get; }

    public GameMap? Map { get; }

    public IReadOnlyList<Check> Checks { get; }

    public PendingReaction? Pending { get; }

    public IReadOnlyList<ActionOption> Options => this is { Battle: { } battle, Self: { } self } ? ActionMenu.For(battle, this.Map, self, this.Sheet) : [];

    public IReadOnlyList<ActionDefinition> Adventuring => [.. this.Sheet.Actions.Where(ActionMenu.IsForAdventures)];

    // Slots of the lowest level that is left, as the screens choose it.
    public int LevelFor(ActionDefinition action, int wanted) => action is { IsSpell: true, SpellLevel: > 0 }
        ? Math.Max(wanted, this.Sheet.Slots.Where(s => s.Level >= action.SpellLevel && s.Left > 0).Select(s => s.Level).DefaultIfEmpty(action.SpellLevel).Min())
        : action.SpellLevel;
}
