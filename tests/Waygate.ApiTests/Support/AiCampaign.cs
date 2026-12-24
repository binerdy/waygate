using Microsoft.Extensions.AI;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests.Support;

public sealed class AiCampaign : IAsyncDisposable
{
    public const string Key = "secret-key-4711";

    private readonly TempDirectory files = new();

    private AiCampaign() => this.Session = this.Open();

    public CampaignSession Session { get; private set; }

    public ScriptedAiService Service { get; } = new();

    public AiSettings Settings { get; } = new() { Endpoint = "http://ai.test/v1", ApiKey = Key, ChatModel = "chat", PictureModel = "picture" };

    public static async Task<AiCampaign> CreateAsync()
    {
        var campaign = new AiCampaign();
        await FillAsync(campaign.Session);
        await campaign.Session.SendAsync(new PutDocument(TestTable.Hero("anna", TestTable.AnnaMember, "fighter") with { Weaknesses = ["afraid of the dark"], Conditions = ["poisoned"], Inventory = [new InventoryItem { ItemId = "sword", Name = "Sword", IsEquipped = true }] }));
        await campaign.Session.SendAsync(new PutDocument(TestTable.Hero("ben", TestTable.BenMember, "mage") with { SlotsUsed = [1] }));
        return campaign;
    }

    public static async Task FillAsync(IGameSession session)
    {
        await session.SendAsync(new PutDocument(new CampaignInfo { Name = "The Salt Coast" }));
        await session.SendAsync(new PutDocument(new CatalogEntry { Id = "harbor", Kind = EntryKind.Location, Name = "Greyharbor", Snippets = [new Snippet { Id = "smell", Title = "First look", Text = "Smells of tar." }] }));
        await session.SendAsync(new PutDocument(new CatalogEntry
        {
            Id = "crew",
            Kind = EntryKind.Faction,
            Name = "Red Tide",
            Snippets = [new Snippet { Id = "hunt", Text = "They hunt @[Mordecai](spy)." }],
        }));
        await session.SendAsync(new PutDocument(new CatalogEntry
        {
            Id = "spy",
            Name = "Mordecai",
            Alias = "The hooded stranger",
            ParentId = "harbor",
            Tags = ["smuggler"],
            Snippets = [new Snippet { Id = "clue", Title = "A note", Text = "The crow rises at @[Greyharbor](harbor)." }, new Snippet { Id = "truth", Title = "Truth", Text = "He is a double agent." }],
            Relations = [new Relation { Id = "link", TargetId = "crew", Label = "betrays" }],
        }));
        await session.SendAsync(new PutDocument(new Battle { Id = "ambush", Name = "Dock ambush", Notes = "Reinforcements in round 3", Combatants = [CombatantFactory.From(session.Pack.Creatures[0]) with { IsHidden = true }] }));
        await session.SendAsync(new TellStory("The ship lands.", []));
    }

    public static async Task<string> UseAsync(CampaignTools tools, string name, object? arguments = null)
    {
        var values = arguments?.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(arguments)) ?? [];
        return Assert.IsType<string>(await tools.Functions.Single(f => f.Name == name).InvokeAsync(new AIFunctionArguments(values, StringComparer.Ordinal)));
    }

    public CampaignAssistant Assistant(AiSettings? settings = null) => new(this.Session, settings ?? this.Settings, this.Service.Client());

    public async Task ReopenAsync()
    {
        await this.Session.DisposeAsync();
        this.Session = this.Open();
    }

    public async ValueTask DisposeAsync()
    {
        await this.Session.DisposeAsync();
        this.Service.Dispose();
        this.files.Dispose();
    }

    private CampaignSession Open() => new(CampaignStore.Open(this.files.Combine("campaign.waygate")), TestPack.Create(), TimeProvider.System);
}
