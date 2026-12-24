using System.Text.Json;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class PlayerInputTests
{
    private readonly TestTable table = new();

    [Theory]
    [InlineData("\"inventory\":null")]
    [InlineData("\"inventory\":[null]")]
    [InlineData("\"spellIds\":null")]
    [InlineData("\"weaknesses\":null")]
    [InlineData("\"status\":99")]
    public void AMalformedSheetIsRefused(string field)
    {
        var command = JsonSerializer.Deserialize<Command>("""{"$type":"save-character","character":{"id":"anna","name":"Anna","speciesId":"human","classId":"fighter",FIELD}}""".Replace("FIELD", field, StringComparison.Ordinal), WaygateJson.Options)!;

        this.table.Refused(TestTable.AnnaMember, command);
    }

    [Fact]
    public void LongTextsAreLimited()
    {
        var anna = this.Anna();

        this.table.Refused(TestTable.AnnaMember, new SaveCharacter(anna with { Appearance = new string('x', 50_001) }));
        this.table.As(TestTable.AnnaMember, new SaveCharacter(anna with { Appearance = new string('x', 50_000) }));
        this.table.Dm(new PutDocument(anna with { Appearance = new string('x', 1_000_000) }));
    }

    [Fact]
    public void PlayersCannotCreateResources()
    {
        this.table.As(TestTable.AnnaMember, new TrackCharacter("anna") { ResourcesUsed = new Dictionary<string, int> { ["surge"] = -50 } });

        var surge = new CharacterSheet(this.Anna(), this.table.Engine.Pack).Resources[0];

        Assert.InRange(surge.Left, 0, surge.Maximum);
    }

    [Fact]
    public void ADraftCannotCarryHitPointsIntoTheApproval()
    {
        this.table.Dm(new GrantLevel(["anna"]));
        this.table.As(TestTable.AnnaMember, new SaveCharacter(this.Anna() with { TemporaryHitPoints = 100_000, HitPoints = 100_000, ResourcesUsed = new Dictionary<string, int> { ["surge"] = -99 } }));
        this.table.As(TestTable.AnnaMember, new SubmitCharacter("anna"));
        this.table.Dm(new ReviewCharacter("anna", true, []));

        var anna = this.Anna();

        Assert.Equal(0, anna.TemporaryHitPoints);
        Assert.InRange(anna.HitPoints, 1, 100);
        Assert.DoesNotContain(anna.ResourcesUsed, r => r.Value < 0);
    }

    [Fact]
    public void ADeactivatedHeroCannotAct()
    {
        this.table.Dm(new PutDocument(this.Anna() with { IsActive = false }));

        this.table.Refused(TestTable.AnnaMember, new RollDice("1d20", CharacterId: "anna"));
    }

    [Fact]
    public void OnlyAKnownPictureBecomesThePortrait()
    {
        this.table.Dm(new PutDocument(new Picture { Id = "villain", Name = "Villain", MediaType = "image/png" }));
        this.table.Dm(new PutDocument(new Picture { Id = "mine", Name = "Me", MediaType = "image/png", MemberId = TestTable.AnnaMember }));

        this.table.Refused(TestTable.AnnaMember, new SaveCharacter(this.Anna() with { PortraitId = "villain" }));
        this.table.As(TestTable.AnnaMember, new SaveCharacter(this.Anna() with { PortraitId = "mine" }));

        this.table.Dm(new ShowScene(SceneKind.Picture, "villain", string.Empty, ["anna"]));
        this.table.Dm(new ShowScene(SceneKind.Nothing, string.Empty, string.Empty, []));
        this.table.As(TestTable.AnnaMember, new SaveCharacter(this.Anna() with { PortraitId = "villain" }));
        this.table.Refused(TestTable.BenMember, new SaveCharacter(this.table.State.Get<Character>("ben")! with { PortraitId = "mine-not" }));
    }

    [Fact]
    public void AnAreaSpellNeedsAPlaceOnTheMap()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, "hero-ben") { TakesTurnNow = true });
        this.table.Dm(new MoveCombatant(battle.Id, "goblin", new Cell(1, 11), true));
        var burst = new UseAction(battle.Id, "hero-ben", "spell-burst", ["hero-anna", "goblin"]) { SpellLevel = 1 };

        this.table.Refused(TestTable.BenMember, burst);
        this.table.Dm(burst);
    }

    [Fact]
    public void ASlotLevelIsLimitedToRealSlots()
    {
        var battle = this.table.StartBattle();
        var bolt = new ActionDefinition { Id = "bolt", Name = "Bolt", Automation = Automation.Full, IsSpell = true, IsAttack = true, AttackBonus = 20, Damage = [new DamagePart("1d10", "fire")], HigherLevelDice = "1d10" };
        this.table.Dm(new PutDocument(battle with { Combatants = [.. battle.Combatants.Select(c => Prepared(c, bolt))] }));

        this.table.As(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "bolt", ["goblin"]) { SpellLevel = 500 });

        Assert.InRange(9999 - this.table.Battle(battle.Id).Find("goblin")!.HitPoints, 1, 20);

        static Combatant Prepared(Combatant combatant, ActionDefinition bolt) => combatant.Id switch
        {
            "hero-anna" => combatant with { Actions = [bolt] },
            "goblin" => combatant with { HitPoints = 9999, MaxHitPoints = 9999 },
            _ => combatant,
        };
    }

    [Fact]
    public void PlayersDoNotAttackTheDead()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { HitPointChange = -50 });

        this.table.Refused(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "weapon-s", ["goblin"]));
        this.table.Dm(new UseAction(battle.Id, "hero-anna", "weapon-s", ["goblin"]));
    }

    private Character Anna() => this.table.State.Get<Character>("anna")!;
}
