using System.Text.Json;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class FogTests
{
    private readonly TestTable table = new();

    [Fact]
    public void WhatLiesInTheFogIsNotSent()
    {
        this.table.StartBattle(new MapMarker { Id = "trap", Label = "Trapdoor", Cell = new Cell(9, 9) }, new MapMarker { Id = "door", Label = "Door", Cell = new Cell(0, 0) });
        this.Uncover(m => m with { PictureId = "original", Walls = [new Cell(0, 2), new Cell(9, 8)], DifficultTerrain = [new Cell(8, 9)] }, new Cell(0, 0), new Cell(1, 1), new Cell(0, 2));

        var map = Assert.IsType<GameMap>(this.table.ViewOf(TestTable.AnnaMember)["map"]);
        var sent = this.table.SentTo(TestTable.AnnaMember);

        Assert.Equal(["door"], map.Markers.Select(m => m.Id));
        Assert.Equal([new Cell(0, 2)], map.Walls);
        Assert.Empty(map.DifficultTerrain);
        Assert.DoesNotContain("goblin", sent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("original", sent, StringComparison.Ordinal);
        Assert.Contains("hero-ben", sent, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryStateOfTheFogIsAnotherPicture()
    {
        this.table.StartBattle();
        this.Uncover(m => m with { PictureId = "original" }, new Cell(0, 0));
        var before = this.PictureOfAnna();
        this.Uncover(m => m, new Cell(0, 0), new Cell(1, 0));
        var after = this.PictureOfAnna();
        var view = new PlayerView(this.table.State, TestTable.AnnaMember);

        Assert.NotEqual(before, after);
        Assert.True(Fog.AreSameMap(before, after));
        Assert.True(view.CanSeePicture(after));
        Assert.False(view.CanSeePicture(before));
        Assert.False(view.CanSeePicture("original"));
    }

    [Fact]
    public void SomebodyInTheFogActsUnseen()
    {
        var battle = this.table.StartBattle();
        this.Uncover(m => m, new Cell(1, 1));
        this.table.Dm(new EndTurn(battle.Id));
        this.table.Dice.Then(15, 3);
        var outcome = this.table.Dm(new UseAction(battle.Id, "goblin", this.table.Battle(battle.Id).Find("goblin")!.Actions[0].Id, ["hero-anna"]));

        Assert.DoesNotContain("goblin", JsonSerializer.Serialize(this.table.SignalsFor(TestTable.AnnaMember, outcome), WaygateJson.Options), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("goblin", this.table.SentTo(TestTable.AnnaMember), StringComparison.OrdinalIgnoreCase);
        Assert.False(this.table.Battle(battle.Id).Find("goblin")!.IsHidden);
    }

    [Fact]
    public void AStepIntoTheFogEndsAtItsEdge()
    {
        var battle = this.table.StartBattle();
        this.Uncover(m => m, new Cell(2, 1), new Cell(3, 1));
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { TakesTurnNow = true });
        this.table.Dm(new MoveCombatant(battle.Id, "hero-anna", new Cell(11, 11), true));
        var outcome = this.table.Dm(new MoveCombatant(battle.Id, "goblin", new Cell(5, 1)));

        Assert.Equal([new Cell(2, 1), new Cell(3, 1)], Assert.Single(this.table.SignalsFor(TestTable.AnnaMember, outcome)).Path);
    }

    [Fact]
    public void HidingSomebodyInTheFogLasts()
    {
        var battle = this.table.StartBattle();
        this.Uncover(m => m, new Cell(1, 1));

        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { IsHidden = true });
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { HitPointChange = -1 });
        Assert.True(this.table.Battle(battle.Id).Find("goblin")!.IsHidden);

        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { IsHidden = false });
        Assert.False(this.table.Battle(battle.Id).Find("goblin")!.IsHidden);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AShownMapKeepsItsFogInTheLog(bool hadFogWhenShown)
    {
        this.table.StartBattle();
        this.Uncover(m => m with { PictureId = "original" }, new Cell(0, 0));
        this.table.Dm(new PutDocument(this.table.State.Get<GameMap>("map")! with { HasFog = hadFogWhenShown }));
        this.table.Dm(new ShowScene(SceneKind.Map, "map", "The cellar", []));
        this.table.Dm(new PutDocument(this.table.State.Get<GameMap>("map")! with { HasFog = true }));
        this.table.Dm(new ShowScene(SceneKind.Nothing, null, string.Empty, []));

        Assert.False(new PlayerView(this.table.State, TestTable.AnnaMember).CanSeePicture("original"));
    }

    private string PictureOfAnna() => ((GameMap)this.table.ViewOf(TestTable.AnnaMember)["map"]).PictureId!;

    private void Uncover(Func<GameMap, GameMap> edit, params Cell[] cells) =>
        this.table.Dm(new PutDocument(edit(this.table.State.Get<GameMap>("map")!) with { HasFog = true, Uncovered = cells }));
}
