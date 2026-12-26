using Waygate.App.Sounds;
using Waygate.Core;
using Waygate.Core.Rules;
using Waygate.Infrastructure.Bundles;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Packs;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.App.Services;

public sealed class AppServices
{
    private readonly ProtectedSettings<AppSettings> store;

    private AppServices(ProtectedSettings<AppSettings> store, AppSettings settings, IReadOnlyList<RulePack> packs)
    {
        this.store = store;
        this.Settings = settings;
        this.Packs = packs;
        this.Campaigns = new CampaignLibrary(DataDirectory) { NameFirstPlaythrough = () => Tr("Playthrough 1") };
        this.Sounds.IsOn = settings.HasSound;
        this.LocalAi = new LocalAiDesk(this);
    }

    // A second instance with its own data makes it possible to try both roles on one machine.
    public static string DataDirectory { get; } = Environment.GetEnvironmentVariable("WAYGATE_DATA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "waygate");

    public AppSettings Settings { get; private set; }

    public IReadOnlyList<RulePack> Packs { get; }

    public CampaignLibrary Campaigns { get; }

    public SoundBoard Sounds { get; } = new(Path.Combine(DataDirectory, "sounds"));

    public Updates Updates { get; } = new();

    public TunnelProgram Tunnel { get; } = new(Path.Combine(DataDirectory, "tools"), TunnelRelease.ForThisComputer, new HttpClient());

    public LocalAiDesk LocalAi { get; }

    public BundleShelf Bundles { get; } = new(Path.Combine(DataDirectory, "bundles"), new HttpClient());

    public PlayerIdentity Identity => new(this.Settings.MemberId, this.Settings.PrivateKey, this.Settings.Name, this.Settings.DiceSkinId, this.Settings.Secret);

    public static async Task<AppServices> CreateAsync()
    {
        var store = new ProtectedSettings<AppSettings>(Path.Combine(DataDirectory, "settings.bin"));
        var settings = await store.LoadAsync();
        var packs = await new RulePackLibrary(RulePackLibrary.DefaultRoots(DataDirectory)).LoadAllAsync();
        var services = new AppServices(store, settings, packs);
        if (settings.PrivateKey.Length == 0)
        {
            await services.ChangeAsync(s => s with { MemberId = s.MemberId.Length > 0 ? s.MemberId : Ids.New(), PrivateKey = PlayerKey.New() });
        }

        return services;
    }

    public async Task ChangeAsync(Func<AppSettings, AppSettings> change)
    {
        this.Settings = change(this.Settings);
        this.Sounds.IsOn = this.Settings.HasSound;
        await this.store.SaveAsync(this.Settings);
    }
}
