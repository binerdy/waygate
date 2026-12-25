using Waygate.ApiTests.Support;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class HeroChangeTests
{
    private const string Id = "anna-change";

    private readonly TestTable table = new();

    private Character Anna => this.table.State.Get<Character>("anna")!;

    private HeroChange? Change => this.table.State.Get<HeroChange>(Id);

    [Fact]
    public void TheHeroStaysAsItIsUntilTheDungeonMasterAgrees()
    {
        this.Send(c => c with { Backstory = "Raised by wolves", SkillIds = ["stealth"] });

        Assert.Empty(this.Anna.Backstory);
        Assert.Equal(["Skills", "Background story"], HeroComparison.Between(this.Anna, this.Change!.ApplyTo(this.Anna), this.table.Engine.Pack).Select(d => d.Field));

        this.Approve();

        Assert.Equal("Raised by wolves", this.Anna.Backstory);
        Assert.Equal(["stealth"], this.Anna.SkillIds);
        Assert.Null(this.Change);
    }

    [Fact]
    public void WhatHappenedMeanwhileStays()
    {
        this.table.Dm(new SaveCharacter(this.Anna with { Gold = 50 }));
        var before = this.Started();
        this.table.Dm(new SaveCharacter(this.Anna with
        {
            Gold = 40,
            HitPoints = 3,
            Personality = "Grim",
            Inventory = [.. this.Anna.Inventory, new InventoryItem { Id = "ring", Name = "Ring" }],
            SpellIds = ["shield"],
        }));

        this.table.As(TestTable.AnnaMember, new SaveHeroChange(before with
        {
            Status = CharacterStatus.Submitted,
            Edited = before.Edited with { Gold = 70, Backstory = "New", SpellIds = ["burst"], Inventory = [new InventoryItem { Id = "rope", Name = "Rope" }] },
        }));
        this.Approve();

        Assert.Equal((60, 3, "Grim", "New"), (this.Anna.Gold, this.Anna.HitPoints, this.Anna.Personality, this.Anna.Backstory));
        Assert.Equal(["Ring", "Rope"], this.Anna.Inventory.Select(i => i.Name));
        Assert.Equal(["shield", "burst"], this.Anna.SpellIds);
    }

    [Fact]
    public void OnlyWhatAPlayerMayWriteIsTakenOver()
    {
        this.Send(c => c with
        {
            Name = "Annabel",
            Level = 20,
            HitPoints = 999,
            MaxHitPointsOverride = 999,
            MemberId = TestTable.BenMember,
            ExtraActions = [new ActionDefinition { Id = "x", Name = "Doom" }],
            Inventory = [.. c.Inventory.Select(i => i with { Powers = [new ActionDefinition { Id = "x", Name = "Doom" }] }), new InventoryItem { Id = "n", Name = "Wand", Powers = [new ActionDefinition { Id = "y", Name = "Doom" }] }],
        });
        this.Approve();

        Assert.Equal(("Annabel", 1, TestTable.AnnaMember), (this.Anna.Name, this.Anna.Level, this.Anna.MemberId));
        Assert.True(this.Anna.HitPoints < 100);
        Assert.Null(this.Anna.MaxHitPointsOverride);
        Assert.Empty(this.Anna.ExtraActions);
        Assert.All(this.Anna.Inventory, i => Assert.Empty(i.Powers));
    }

    [Fact]
    public void ACommentWaitsForThePlayerWhoAnswersAndSendsItAgain()
    {
        this.Send(c => c with { Backstory = "A king" });
        this.table.Dm(new ReviewHeroChange("anna", this.Change!.Version, false, [new ReviewComment { Id = "c", Text = "Too much" }]));
        Assert.Equal(CharacterStatus.ChangesRequested, this.Change.Status);
        Assert.NotNull(this.table.Engine.Execute(Actor.DungeonMaster, new ReviewHeroChange("anna", this.Change.Version, true, [])).Error);

        this.Send(c => c with { Backstory = "A squire", Comments = [.. c.Comments.Select(o => o with { Text = "forged", Reply = "Fine", IsResolved = true })] });

        var comment = Assert.Single(this.Change.Edited.Comments);
        Assert.Equal(("Too much", "Fine", true), (comment.Text, comment.Reply, comment.IsResolved));
        this.Approve();
        Assert.Equal("A squire", this.Anna.Backstory);
        Assert.Empty(this.Anna.Comments);
    }

    [Fact]
    public void NobodyApprovesWhatTheyHaveNotSeen()
    {
        this.Send(c => c with { Gold = 5 });
        var seen = this.Change!.Version;
        this.Send(c => c with { Gold = 5000 });

        Assert.Contains("another look", this.table.Engine.Execute(Actor.DungeonMaster, new ReviewHeroChange("anna", seen, true, [])).Error, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyThePlayerAndTheDungeonMasterSeeIt()
    {
        this.Send(c => c with { Backstory = "Secretly a dragon" });

        Assert.Contains("Secretly a dragon", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
        Assert.DoesNotContain("Secretly a dragon", this.table.SentTo(TestTable.BenMember), StringComparison.Ordinal);
        Assert.Contains("not your character", this.table.Refused(TestTable.BenMember, new SaveHeroChange(this.Change!)), StringComparison.Ordinal);
        this.table.Refused(TestTable.BenMember, new DropHeroChange("anna"));
        this.table.Refused(TestTable.AnnaMember, new ReviewHeroChange("anna", this.Change!.Version, true, []));
    }

    [Fact]
    public void HiddenNamesSurviveTheRoundTrip()
    {
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "order", Name = "The Order" }));
        this.table.Dm(new SaveCharacter(this.Anna with { Backstory = $"Hunted by {ReferenceText.Write("The Order", "order")}." }));
        this.Send(c => c with { Gold = 5 });
        Assert.DoesNotContain("The Order", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
        this.Send(c => c with { Backstory = $"{c.Backstory} Still." });
        this.Send(c => c with { Gold = 6 });
        this.Approve();

        Assert.Equal($"Hunted by {ReferenceText.Write("The Order", "order")}. Still.", this.Anna.Backstory);
        Assert.Equal(6, this.Anna.Gold);
    }

    [Fact]
    public void UnlockingFreesTheCharacterAndForgetsTheChange()
    {
        this.Send(c => c with { Gold = 5 });

        this.table.Dm(new ClaimCharacter("anna"));

        Assert.Null(this.Change);
        this.table.Refused(TestTable.AnnaMember, new SaveHeroChange(HeroChange.Of(this.Anna)));
        this.table.As(TestTable.BenMember, new ClaimCharacter("anna"));
        Assert.Equal(TestTable.BenMember, this.Anna.MemberId);
    }

    [Fact]
    public void AnEmptyChangeIsNotSentAndACharacterNotYetInPlayIsEditedDirectly()
    {
        Assert.Contains("Nothing is different", this.table.Refused(TestTable.AnnaMember, new SaveHeroChange(this.Started() with { Status = CharacterStatus.Submitted })), StringComparison.Ordinal);

        this.table.Dm(new SaveCharacter(this.Anna with { Status = CharacterStatus.Draft }));
        Assert.Contains("not in play", this.table.Refused(TestTable.AnnaMember, new SaveHeroChange(this.Started())), StringComparison.Ordinal);
    }

    [Fact]
    public void ItIsKeptAsAReadableFile()
    {
        using var files = new TempDirectory();
        this.Send(c => c with { Backstory = "Raised by wolves" });
        using (var store = CampaignStore.Open(files.Combine("c.waygate")))
        {
            store.Replace(this.table.State.Documents.Values);
        }

        Assert.Single(Directory.GetFiles(files.Combine("c.waygate"), "Anna.yaml", SearchOption.AllDirectories), f => Path.GetFileName(Path.GetDirectoryName(f)) == "changes");
        using var again = CampaignStore.Open(files.Combine("c.waygate"));
        var change = again.Load().Get<HeroChange>(Id)!;
        Assert.Equal(("Raised by wolves", CharacterStatus.Submitted, "anna"), (change.Edited.Backstory, change.Status, change.Edited.Id));
    }

    private HeroChange Started()
    {
        var view = this.table.ViewOf(TestTable.AnnaMember);
        return view.GetValueOrDefault(Id) as HeroChange ?? HeroChange.Of((Character)view["anna"]);
    }

    private void Send(Func<Character, Character> edit)
    {
        var change = this.Started();
        this.table.As(TestTable.AnnaMember, new SaveHeroChange(change with { Status = CharacterStatus.Submitted, Edited = edit(change.Edited) }));
    }

    private void Approve() => this.table.Dm(new ReviewHeroChange("anna", this.Change!.Version, true, []));
}
