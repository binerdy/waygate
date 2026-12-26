using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;
using Waygate.App.Controls.Boards;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Services;

// One open campaign as the screens see it, always on the UI thread.
public sealed class GameContext : IAsyncDisposable
{
    private const int FaceSide = 96;

    private readonly DispatcherQueue dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly Dictionary<string, Task<byte[]?>> pictures = [];
    private readonly Dictionary<string, Task<ImageSource?>> images = [];
    private readonly Dictionary<string, Task<ImageSource?>> faces = [];
    private readonly Dictionary<string, (Character Character, CharacterSheet Sheet)> sheets = [];
    private bool isRefreshQueued;
    private int holds;

    public GameContext(AppServices services, IGameSession session)
    {
        this.Services = services;
        this.Session = session;
        this.State = session.State;
        this.Assistant = new AssistantTalk(this);
        session.Changed += this.OnSessionChanged;
        session.Signalled += this.OnSignalled;
        if (session is CampaignSession own)
        {
            this.Bundles = new BundleDesk(this, own);
            this.Hosting = new HostingService(own, services.Tunnel);
            this.Hosting.Changed += this.OnSessionChanged;
        }

        if (session is RemoteSession remote)
        {
            remote.Refused += this.OnRefused;
            this.Marks = new ReadMarks(this, remote);
            this.Suggestions = new SuggestionBox();
            this.Suggestions.Changed += this.OnSessionChanged;
        }
    }

    public event EventHandler? Changed;

    public event EventHandler<SignalsEventArgs>? Signalled;

    public event EventHandler<OpenedEventArgs>? Opened;

    public AppServices Services { get; }

    public IGameSession Session { get; }

    public HashSet<Func<Task>> Unsaved { get; } = [];

    public HostingService? Hosting { get; }

    public AssistantTalk Assistant { get; }

    public BundleDesk? Bundles { get; }

    // Only for players; the Dungeon Master knows everything anyway.
    public ReadMarks? Marks { get; }

    // Only for players; what is suggested to the Dungeon Master is part of the campaign.
    public SuggestionBox? Suggestions { get; }

    // Follows the session, but waits for a die to land before showing what it caused.
    public CampaignState State { get; private set; }

    public RulePack Pack => this.Session.Pack;

    public bool IsDungeonMaster => this.Session.IsDungeonMaster;

    public string? ChosenHeroId { get; private set; }

    public IReadOnlyList<Character> OwnHeroes => [.. this.State.All<Character>().Where(c => c.IsActive && c.MemberId == this.Session.MemberId && !this.IsDungeonMaster).OrderBy(c => c.Name, StringComparer.CurrentCulture)];

    // The player goes on without the Dungeon Master, who then decides about everything that was changed.
    public bool IsAlone => !this.IsDungeonMaster && this.Session.Status != ConnectionStatus.Online;

    public Character? Hero
    {
        get
        {
            var own = this.OwnHeroes;
            return own.FirstOrDefault(h => h.Id == this.ChosenHeroId) ?? (own.Count > 0 ? own[0] : null);
        }
    }

    public IReadOnlyList<Character> Heroes => [.. this.State.All<Character>().Where(c => c.IsActive).OrderBy(c => c.Name, StringComparer.CurrentCulture)];

    public void ChooseHero(string id)
    {
        this.ChosenHeroId = id;
        this.Refresh();
    }

    public CharacterSheet SheetOf(Character character)
    {
        if (this.sheets.TryGetValue(character.Id, out var known) && ReferenceEquals(known.Character, character) && ReferenceEquals(known.Sheet.Pack, this.Pack))
        {
            return known.Sheet;
        }

        var sheet = new CharacterSheet(character, this.Pack);
        this.sheets[character.Id] = (character, sheet);
        return sheet;
    }

    public string NameOf(string? id) => id switch
    {
        null => string.Empty,
        _ when this.State.Get<CatalogEntry>(id) is { } entry => Words.NameOf(entry),
        _ when this.State.Get<Character>(id) is { } character => character.Name,
        _ when this.State.Get<Note>(id) is { } note => note.Title.Length > 0 ? note.Title : Tr("Untitled"),
        _ when this.State.Get<GameMap>(id) is { } map => map.Name,
        _ when this.State.Get<Battle>(id) is { } battle => battle.Name,
        _ => Tr("Unknown"),
    };

    public void Open(string id) => this.Opened?.Invoke(this, new OpenedEventArgs(id));

    public async Task<CommandOutcome> SendAsync(Command command)
    {
        var outcome = await this.Session.SendAsync(command);
        if (outcome.Error is { } error)
        {
            Toaster.Fail(error);
        }

        this.Refresh();
        return outcome;
    }

    public async Task<byte[]?> PictureBytesAsync(string id)
    {
        if (!this.pictures.TryGetValue(id, out var loading) || loading.IsFaulted || (loading.IsCompletedSuccessfully && await loading is null))
        {
            // Fog that was there before is never shown again.
            foreach (var old in this.pictures.Keys.Where(k => Fog.AreSameMap(k, id)).ToList())
            {
                this.pictures.Remove(old);
            }

            loading = this.LoadAsync(id);
            this.pictures[id] = loading;
        }

        return await loading;
    }

    public Task<ImageSource?> ImageAsync(string id) => RememberAsync(this.images, id, async () => await this.PictureBytesAsync(id) is { } bytes ? await DecodeAsync(bytes) : null);

    public Task<ImageSource?> FaceAsync(string id) => RememberAsync(this.faces, id, async () => await this.PictureBytesAsync(id) is { } bytes && await Task.Run(() => PictureShelf.Face(bytes, FaceSide)) is { } face ? await DecodeAsync(face) : null);

    public bool IsOpen(Character hero) => hero.Status is CharacterStatus.Draft or CharacterStatus.ChangesRequested || (this.Session as RemoteSession)?.IsHandedInLater(hero.Id) == true;

    public async Task<string> AddPictureAsync(byte[] content, string name)
    {
        var id = await this.Session.AddPictureAsync(content, name, []);
        this.Refresh();
        return id;
    }

    // While held, screens keep showing the state before the throw.
    public void Hold() => Interlocked.Increment(ref this.holds);

    public void Release()
    {
        Interlocked.Decrement(ref this.holds);
        this.Refresh();
    }

    public void Refresh()
    {
        if (Volatile.Read(ref this.holds) == 0)
        {
            this.State = this.Session.State;
        }

        this.Suggestions?.Tidy(this.Session.State);
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public async ValueTask DisposeAsync()
    {
        await this.Assistant.DisposeAsync();
        foreach (var save in this.Unsaved.ToList())
        {
            await save();
        }

        this.Session.Changed -= this.OnSessionChanged;
        this.Session.Signalled -= this.OnSignalled;
        if (this.Session is RemoteSession remote)
        {
            remote.Refused -= this.OnRefused;
        }

        if (this.Hosting is not null)
        {
            await this.Hosting.DisposeAsync();
        }

        await this.Session.DisposeAsync();
    }

    internal static async Task<ImageSource?> DecodeAsync(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var image = new BitmapImage();
        await image.SetSourceAsync(stream.AsRandomAccessStream());
        return image;
    }

    private static async Task<ImageSource?> RememberAsync(Dictionary<string, Task<ImageSource?>> known, string id, Func<Task<ImageSource?>> load)
    {
        if (!known.TryGetValue(id, out var loading) || loading.IsFaulted || (loading.IsCompletedSuccessfully && await loading is null))
        {
            loading = load();
            known[id] = loading;
        }

        return await loading;
    }

    private async Task<byte[]?> LoadAsync(string id) => (await this.Session.GetPictureAsync(id))?.Bytes;

    private void OnRefused(object? sender, RefusedEventArgs e) => this.dispatcher.TryEnqueue(() => Toaster.Fail(e.Message));

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (Interlocked.Exchange(ref this.isRefreshQueued, true))
        {
            return;
        }

        // A short pause lets the matching throw arrive first and merges bursts of changes.
        this.dispatcher.TryEnqueue(async () =>
        {
            await Task.Delay(40);
            this.isRefreshQueued = false;
            this.Refresh();
        });
    }

    // Holds right away, before the state that already contains the result can reach a screen.
    private void OnSignalled(object? sender, SignalsEventArgs e)
    {
        this.Hold();
        this.dispatcher.TryEnqueue(() =>
        {
            if (this.Signalled is null)
            {
                this.Release();
            }
            else
            {
                this.Signalled.Invoke(this, e);
            }
        });
    }
}
