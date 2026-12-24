using System.Text.Json;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class HiddenCombatantTests
{
    private readonly TestTable table = new();

    [Fact]
    public void AnAttackOnAHiddenCombatantDoesNotNameIt()
    {
        var battle = this.WithAssassin(new Cell(1, 2));
        var outcome = this.table.Dm(new UseAction(battle.Id, "hero-anna", "weapon-s", ["assassin"]));

        Assert.DoesNotContain("Assassin", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
        Assert.DoesNotContain("assassin", JsonSerializer.Serialize(this.table.SignalsFor(TestTable.AnnaMember, outcome), WaygateJson.Options), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(this.table.State.All<LogEntry>(), l => l.Text.Contains("Lurking Assassin", StringComparison.Ordinal));
    }

    [Fact]
    public void MovingDoesNotRevealWhoStandsThere()
    {
        var battle = this.WithAssassin(new Cell(1, 3));
        this.table.Dm(new MoveCombatant(battle.Id, "goblin", new Cell(11, 11), true));

        this.table.As(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 3)));
    }

    [Fact]
    public void AWaitingHiddenAttackerIsNotMentionedInRefusals()
    {
        var battle = this.WithAssassin(new Cell(0, 1));
        this.table.Dm(new MoveCombatant(battle.Id, "goblin", new Cell(11, 11), true));
        this.table.As(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(4, 1)));

        var again = this.table.Engine.Execute(Actor.Player(TestTable.AnnaMember), new MoveCombatant(battle.Id, "hero-anna", new Cell(5, 1))).Error;

        Assert.DoesNotContain("Assassin", again ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyAreaLooksTheSameWhetherOrNotSomebodyHides()
    {
        var other = new TestTable();

        Assert.Equal(ThrowsSeen(other, other.StartBattle()), ThrowsSeen(this.table, this.WithAssassin(new Cell(6, 11))));

        static int ThrowsSeen(TestTable table, Battle battle)
        {
            table.Dm(new ChangeCombatant(battle.Id, "hero-ben") { TakesTurnNow = true });
            var outcome = table.As(TestTable.BenMember, new UseAction(battle.Id, "hero-ben", "spell-burst", []) { AreaCell = new Cell(6, 11), SpellLevel = 1 });
            return table.SignalsFor(TestTable.BenMember, outcome).Count(s => s.Kind == SignalKind.Throw);
        }
    }

    [Fact]
    public void ABattleShownToSomeStaysWithThem()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ShowScene(SceneKind.Battle, battle.Id, string.Empty, ["anna"]));
        this.table.Dice.Then(15, 1);
        var outcome = this.table.As(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "weapon-s", ["goblin"]));

        Assert.DoesNotContain(battle.Id, this.table.ViewOf(TestTable.BenMember).Keys);
        Assert.DoesNotContain("attacks", this.table.SentTo(TestTable.BenMember), StringComparison.Ordinal);
        Assert.Empty(this.table.SignalsFor(TestTable.BenMember, outcome));
        Assert.Contains("attacks", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
        Assert.NotEmpty(this.table.SignalsFor(TestTable.AnnaMember, outcome));
    }

    private Battle WithAssassin(Cell cell)
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new PutDocument(battle with { Combatants = [.. battle.Combatants, battle.Find("goblin")! with { Id = "assassin", Name = "Lurking Assassin", IsHidden = true, HitPoints = 50, MaxHitPoints = 50, Cell = cell, Initiative = 1 }] }));
        return this.table.Battle(battle.Id);
    }
}
