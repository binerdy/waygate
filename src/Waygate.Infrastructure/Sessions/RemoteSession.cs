using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Storage;

namespace Waygate.Infrastructure.Sessions;

public sealed class RemoteSession : IGameSession
{
    private const string OutboxSetting = "outbox";
    private const string PackSetting = "pack";
    private const string ReadMarksSetting = "read-marks";
    private const string McpTokenSetting = "mcp-token";
    private const string PackVersionSetting = "pack-version";

    private readonly CampaignStore cache;
    private readonly PlayerIdentity identity;
    private readonly Invitation invitation;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly SemaphoreSlim updating = new(1, 1);
    private readonly SemaphoreSlim delivering = new(1, 1);
    private readonly CancellationTokenSource stopping = new();

    // A big picture takes minutes on a slow line.
    private readonly HttpClient uploads = new() { Timeout = TimeSpan.FromMinutes(5) };
    private readonly PictureOutbox pictures;
    private readonly Lock gate = new();

    // What the hub says about documents that still show the player's own unsent version.
    private readonly Dictionary<string, Document?> confirmed = [];
    private HubConnection? connection;
    private Uri? address;
    private Task? keepingAlive;

    public RemoteSession(CampaignStore cache, PlayerIdentity identity, Invitation invitation)
    {
        ArgumentNullException.ThrowIfNull(cache);
        this.cache = cache;
        this.pictures = new PictureOutbox(cache);
        this.identity = identity;
        this.invitation = invitation;
        this.State = cache.Load();
        this.Pack = cache.GetSetting(PackSetting) is { } json ? JsonSerializer.Deserialize<RulePack>(json, WaygateJson.Options)! : new RulePack { Id = "none", Name = "None" };
    }

    public event EventHandler? Changed;

    public event EventHandler<SignalsEventArgs>? Signalled;

    // An edit made offline that the hub did not accept; the hub's version is shown again.
    public event EventHandler<RefusedEventArgs>? Refused;

    public CampaignState State { get; private set; }

    public RulePack Pack { get; private set; }

    public string? MemberId => this.identity.MemberId;

    public bool IsDungeonMaster => false;

    public IReadOnlyCollection<string> OnlineMemberIds { get; private set; } = [];

    public ConnectionStatus Status { get; private set; } = ConnectionStatus.Offline;

    public string Version { get; init; } = AppVersion.Current;

    public string? HostVersion { get; private set; }

    public string? LastError { get; private set; }

    public string CampaignName => this.State.Info.Name.Length > 0 ? this.State.Info.Name : this.invitation.CampaignName;

    public string? ReadMarks
    {
        get => this.cache.GetSetting(ReadMarksSetting);
        set => this.cache.SetSetting(ReadMarksSetting, value ?? string.Empty);
    }

    public string? McpToken
    {
        get => this.cache.GetSetting(McpTokenSetting);
        set => this.cache.SetSetting(McpTokenSetting, value ?? string.Empty);
    }

    // Returns false when no address of the invitation answers; the session keeps trying in the background.
    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        var isConnected = await this.TryConnectAsync(cancellationToken);
        this.keepingAlive ??= Task.Run(this.KeepAliveAsync, CancellationToken.None);
        return isConnected;
    }

    public async Task<CommandOutcome> SendAsync(Command command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (this.connection is { State: HubConnectionState.Connected } live && this.Status == ConnectionStatus.Online)
        {
            try
            {
                var response = await live.InvokeAsync<SubmitResponse>("Submit", command, cancellationToken);
                return new CommandOutcome(null, [], response.Error, response.CreatedId);
            }
            catch (HubException)
            {
                return CommandOutcome.Rejected("The Dungeon Master's Waygate could not process this.");
            }
            catch (Exception exception) when (IsConnectionProblem(exception) && !cancellationToken.IsCancellationRequested)
            {
                return this.KeepForLater(command);
            }
        }

        var outcome = this.KeepForLater(command);

        if (outcome.IsAccepted)
        {
            await this.DeliverIfOnlineAsync();
        }

        return outcome;
    }

    // Handed in without the hub, so the Dungeon Master has not seen it and the player may go on writing.
    public bool IsHandedInLater(string characterId)
    {
        lock (this.gate)
        {
            return this.Outbox().OfType<SubmitCharacter>().Any(s => s.CharacterId == characterId);
        }
    }

    public async Task<PictureContent?> GetPictureAsync(string pictureId, CancellationToken cancellationToken = default)
    {
        if (this.cache.GetPicture(pictureId) is { } known)
        {
            return known;
        }

        using var request = await this.RequestAsync(HttpMethod.Get, $"pictures/{pictureId}", cancellationToken);
        if (request is null)
        {
            return null;
        }

        try
        {
            using var response = await this.http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var content = new PictureContent(response.Content.Headers.ContentType?.MediaType ?? "image/png", await response.Content.ReadAsByteArrayAsync(cancellationToken));
            if (!Fog.IsPicture(pictureId))
            {
                this.cache.PutPicture(pictureId, content.MediaType, content.Bytes);
            }

            return content;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    public async Task<string> AddPictureAsync(byte[] content, string name, IReadOnlyList<string> tags, CancellationToken cancellationToken = default)
    {
        var picture = PictureFormat.Describe(content, name);
        if (this.connection is { State: HubConnectionState.Connected } live && this.Status == ConnectionStatus.Online)
        {
            try
            {
                return await this.UploadAsync(live, content, cancellationToken) is { } error ? throw new RuleException(error) : picture.Id;
            }
            catch (Exception exception) when (IsConnectionProblem(exception) && !cancellationToken.IsCancellationRequested)
            {
                // It is kept below for the next connection.
            }
        }

        this.pictures.Add(picture, content);
        await this.DeliverIfOnlineAsync();
        return picture.Id;
    }

    public async ValueTask DisposeAsync()
    {
        await this.stopping.CancelAsync();
        if (this.keepingAlive is not null)
        {
            await this.keepingAlive.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        if (this.connection is not null)
        {
            await this.connection.DisposeAsync();
        }

        await this.updating.WaitAsync(CancellationToken.None);
        this.cache.Dispose();
        this.http.Dispose();
        this.uploads.Dispose();
        this.updating.Dispose();
        this.delivering.Dispose();
        this.stopping.Dispose();
    }

    private static bool IsConnectionProblem(Exception exception) =>
        exception is IOException or InvalidOperationException or HttpRequestException or WebSocketException or OperationCanceledException;

    private static async Task GiveUpAsync(Dictionary<Task, (Uri Address, HubConnection Connection)> slower)
    {
        foreach (var (start, attempt) in slower)
        {
            await start.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await attempt.Connection.DisposeAsync();
        }
    }

    private CommandOutcome KeepForLater(Command given)
    {
        string? shownId;
        lock (this.gate)
        {
            OfflineEdit edit;
            try
            {
                edit = OfflineEdits.Of(this.State, this.Pack, this.identity.MemberId, given);
            }
            catch (RuleException exception)
            {
                return CommandOutcome.Rejected(exception.Message);
            }

            shownId = edit.Document?.Id;
            if (edit.Document is null && OfflineEdits.IsUnsent(this.State.Documents.GetValueOrDefault(edit.Id)))
            {
                this.Discard(edit.Id);
            }
            else
            {
                this.Remember(OfflineEdits.Queue(this.Outbox(), edit.Command, this.identity.MemberId));
                this.confirmed.TryAdd(edit.Id, this.State.Documents.GetValueOrDefault(edit.Id));
                this.Show(edit.Id, edit.Document);
            }
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
        return new CommandOutcome(null, [], null, shownId);
    }

    private void Forget(string id)
    {
        lock (this.gate)
        {
            this.Discard(id);
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Discard(string id)
    {
        this.Remember(this.Outbox().Where(c => this.TargetOf(c) != id));
        this.confirmed.Remove(id);
        this.Show(id, null);
    }

    private bool IsGone(string id)
    {
        lock (this.gate)
        {
            return this.confirmed.TryGetValue(id, out var known) && known is null;
        }
    }

    private void Show(string id, Document? document)
    {
        this.cache.Merge(document is null ? [] : [document], document is null ? [id] : []);
        this.State = this.State with { Documents = document is null ? this.State.Documents.Remove(id) : this.State.Documents.SetItem(id, document) };
    }

    private string? TargetOf(Command command) => OfflineEdits.TargetOf(command, this.identity.MemberId);

    private void Remember(IEnumerable<Command> commands) => this.cache.SetSetting(OutboxSetting, JsonSerializer.Serialize(commands.ToList(), WaygateJson.Options));

    private List<Command> Outbox() => this.cache.GetSetting(OutboxSetting) is { Length: > 0 } json ? JsonSerializer.Deserialize<List<Command>>(json, WaygateJson.Options)! : [];

    private async Task<HttpRequestMessage?> RequestAsync(HttpMethod method, string path, CancellationToken cancellationToken)
    {
        if (this.address is null || this.connection is not { State: HubConnectionState.Connected } live || await live.InvokeAsync<string?>("PictureToken", cancellationToken) is not { } token)
        {
            return null;
        }

        var request = new HttpRequestMessage(method, new Uri(this.address, path));
        request.Headers.Add(HubHost.TokenHeader, token);
        return request;
    }

    private async Task KeepAliveAsync()
    {
        var delay = TimeSpan.FromSeconds(1);
        while (!this.stopping.IsCancellationRequested)
        {
            await Task.Delay(delay, this.stopping.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (this.stopping.IsCancellationRequested || this.connection is { State: not HubConnectionState.Disconnected })
            {
                delay = TimeSpan.FromSeconds(1);
                continue;
            }

            await this.TryConnectAsync(this.stopping.Token);
            delay = TimeSpan.FromSeconds(Math.Min(15, delay.TotalSeconds * 2));
        }
    }

    // All addresses are tried at once: at home the local one wins, elsewhere it would only cost time.
    private async Task<bool> TryConnectAsync(CancellationToken cancellationToken)
    {
        this.SetStatus(ConnectionStatus.Connecting);
        using var racing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        racing.CancelAfter(TimeSpan.FromSeconds(12));
        var attempts = this.invitation.Addresses.Distinct().Select(a => new Uri(a, UriKind.Absolute)).Select(a => (Address: a, Connection: this.Build(a))).ToList();
        var starting = attempts.ToDictionary(a => a.Connection.StartAsync(racing.Token));
        while (starting.Count > 0)
        {
            var first = await Task.WhenAny(starting.Keys);
            starting.Remove(first, out var attempt);
            try
            {
                await first;
                await this.UseAsync(attempt.Connection, attempt.Address);
                await racing.CancelAsync();
                await GiveUpAsync(starting);
                return this.Status is ConnectionStatus.Online or ConnectionStatus.WaitingForApproval;
            }
            catch (Exception exception) when (IsConnectionProblem(exception) || exception is HubException or JsonException)
            {
                this.LastError = "The campaign cannot be reached. Has your Dungeon Master opened it? If you play over the internet, ask for the newest invitation.";
                await attempt.Connection.DisposeAsync();
            }
        }

        this.SetStatus(ConnectionStatus.Offline);
        return false;
    }

    private HubConnection Build(Uri target)
    {
        var built = new HubConnectionBuilder()
            .WithUrl(new Uri(target, TableHub.Path))
            .AddJsonProtocol(o => WaygateJson.Configure(o.PayloadSerializerOptions))
            .Build();
        built.On<TableUpdate>(nameof(ITableClient.Update), this.ReceiveAsync);
        built.On<IReadOnlyList<string>>(nameof(ITableClient.Presence), online =>
        {
            this.OnlineMemberIds = [.. online];
            this.Changed?.Invoke(this, EventArgs.Empty);
        });
        built.On<bool>(nameof(ITableClient.Approval), isApproved => this.ApprovalChangedAsync(built, isApproved));
        built.Closed += _ =>
        {
            if (!ReferenceEquals(built, this.connection))
            {
                return Task.CompletedTask;
            }

            this.OnlineMemberIds = [];
            this.SetStatus(ConnectionStatus.Offline);
            return Task.CompletedTask;
        };
        return built;
    }

    private async Task UseAsync(HubConnection live, Uri target)
    {
        var previous = this.connection;
        this.connection = live;
        this.address = target;
        if (previous is not null)
        {
            await previous.DisposeAsync();
        }

        await this.JoinAsync(live);
    }

    private async Task JoinAsync(HubConnection live)
    {
        if (await this.ChallengeAsync(live) is not { } challenge)
        {
            this.LastError = "Your Dungeon Master has an older Waygate than you. They have to restart it, so that it updates.";
            this.SetStatus(ConnectionStatus.Offline);
            return;
        }

        var response = await live.InvokeAsync<JoinResponse>("Join", this.Answer(challenge), this.stopping.Token);
        this.LastError = response.Error;
        if (!response.IsAccepted)
        {
            this.SetStatus(ConnectionStatus.Offline);
            return;
        }

        this.HostVersion = AppVersion.Clean(response.AppVersion);
        if (!response.IsApproved)
        {
            this.SetStatus(ConnectionStatus.WaitingForApproval);
            return;
        }

        await this.EnterAsync(live, response.PackVersion);
    }

    private async Task<string?> ChallengeAsync(HubConnection live)
    {
        try
        {
            return await live.InvokeAsync<string>("Challenge", this.stopping.Token);
        }
        catch (HubException) when (live.State == HubConnectionState.Connected)
        {
            return null;
        }
    }

    private JoinRequest Answer(string challenge)
    {
        var publicKey = PlayerKey.PublicPart(this.identity.PrivateKey);
        var statement = JoinProof.Statement(challenge, this.invitation.Secret, this.identity.MemberId, publicKey);
        var oldProof = this.identity.OldSecret.Length > 0 ? JoinProof.ForOldSecret(statement, Secrets.Hash(this.identity.OldSecret)) : null;
        return new JoinRequest(this.invitation.Secret, this.identity.MemberId, publicKey, PlayerKey.Sign(this.identity.PrivateKey, statement), this.identity.Name, this.identity.DiceSkinId, this.Version, oldProof);
    }

    private async Task ApprovalChangedAsync(HubConnection live, bool isApproved)
    {
        if (!isApproved)
        {
            this.SetStatus(ConnectionStatus.WaitingForApproval);
            return;
        }

        await this.JoinAsync(live);
    }

    private async Task EnterAsync(HubConnection live, string packVersion)
    {
        if (this.cache.GetSetting(PackVersionSetting) != packVersion && await this.RequestAsync(HttpMethod.Get, "pack", this.stopping.Token) is { } request)
        {
            using (request)
            {
                using var response = await this.http.SendAsync(request, this.stopping.Token);
                response.EnsureSuccessStatusCode();
                this.Pack = await response.Content.ReadFromJsonAsync<RulePack>(WaygateJson.Options, this.stopping.Token) ?? this.Pack;
                this.cache.SetSetting(PackSetting, JsonSerializer.Serialize(this.Pack, WaygateJson.Options));
                this.cache.SetSetting(PackVersionSetting, packVersion);
            }
        }

        await this.DeliverAsync(live);
        this.SetStatus(ConnectionStatus.Online);
        await this.DeliverAsync(live);
    }

    // The connection may have come back just before something was put aside.
    private async Task DeliverIfOnlineAsync()
    {
        if (this.connection is not { State: HubConnectionState.Connected } live || this.Status != ConnectionStatus.Online)
        {
            return;
        }

        try
        {
            await this.DeliverAsync(live);
        }
        catch (Exception exception) when (IsConnectionProblem(exception))
        {
            // It stays in the outbox for the next connection.
        }
    }

    // An edit leaves the outbox only once the hub has answered, so a lost connection never costs one.
    private async Task DeliverAsync(HubConnection live)
    {
        await this.delivering.WaitAsync(this.stopping.Token);
        try
        {
            while (this.pictures.Next is { } pictureId)
            {
                await this.DeliverPictureAsync(live, pictureId);
            }

            while (this.Outbox() is [var command, ..])
            {
                var id = this.TargetOf(command)!;
                if (OfflineEdits.IsWithoutEffect(command) || (OfflineEdits.IsRemoval(command) && this.IsGone(id)))
                {
                    this.Forget(id);
                    continue;
                }

                var error = await this.SubmitAsync(live, command);
                this.Settle(command, error is not null);
                if (error is not null)
                {
                    this.LastError = $"An edit you made offline was not accepted: {error}";
                    this.Refused?.Invoke(this, new RefusedEventArgs(command, this.LastError));
                }

                this.Changed?.Invoke(this, EventArgs.Empty);
            }
        }
        finally
        {
            this.delivering.Release();
        }
    }

    private async Task DeliverPictureAsync(HubConnection live, string pictureId)
    {
        var error = this.cache.GetPicture(pictureId) is { } picture ? await this.UploadAsync(live, picture.Bytes, this.stopping.Token) : null;
        this.pictures.Remove(pictureId);
        if (error is not null)
        {
            this.LastError = $"A picture you added offline was not accepted: {error}";
            this.Refused?.Invoke(this, new RefusedEventArgs(null, this.LastError));
        }
    }

    // Returns why the hub does not want the picture; a lost connection is an exception.
    private async Task<string?> UploadAsync(HubConnection live, byte[] content, CancellationToken cancellationToken)
    {
        using var lost = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.stopping.Token);
        Task OnClosed(Exception? exception) => lost.CancelAsync();
        live.Closed += OnClosed;
        try
        {
            using var request = await this.RequestAsync(HttpMethod.Post, "pictures", lost.Token) ?? throw new IOException("The hub is gone.");
            request.Content = new ByteArrayContent(content);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            using var response = await this.uploads.SendAsync(request, lost.Token);
            if (response.IsSuccessStatusCode)
            {
                return null;
            }

            var answer = await response.Content.ReadAsStringAsync(lost.Token);
            return answer.Length > 0 ? answer.Trim('"') : "The picture was not accepted.";
        }
        finally
        {
            live.Closed -= OnClosed;
        }
    }

    private async Task<string?> SubmitAsync(HubConnection live, Command command)
    {
        try
        {
            return (await live.InvokeAsync<SubmitResponse>("Submit", command, this.stopping.Token)).Error;
        }
        catch (HubException) when (live.State == HubConnectionState.Connected)
        {
            return "The Dungeon Master's Waygate could not process it.";
        }
    }

    private void Settle(Command command, bool isRefused)
    {
        lock (this.gate)
        {
            var id = this.TargetOf(command)!;

            // Without the refused text the character would be handed in unfinished.
            var left = this.Outbox().Where(c => c.CommandId != command.CommandId && !(isRefused && c is SubmitCharacter && this.TargetOf(c) == id)).ToList();
            this.Remember(left);
            if (left.Exists(c => this.TargetOf(c) == id) || !this.confirmed.Remove(id, out var known) || (known is null && !isRefused))
            {
                return;
            }

            this.Show(id, known);
        }
    }

    private async Task ReceiveAsync(TableUpdate update)
    {
        await this.updating.WaitAsync(CancellationToken.None);
        try
        {
            if (this.stopping.IsCancellationRequested)
            {
                return;
            }

            lock (this.gate)
            {
                this.Take(update);
            }
        }
        finally
        {
            this.updating.Release();
        }

        if (update.Signals.Count > 0)
        {
            this.Signalled?.Invoke(this, new SignalsEventArgs(update.Signals));
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Take(TableUpdate update)
    {
        var pending = this.Outbox().Where(c => OfflineEdits.IsRemoval(c) || this.State.Documents.ContainsKey(this.TargetOf(c)!)).Select(c => this.TargetOf(c)!).Distinct().ToDictionary(id => id, this.State.Documents.GetValueOrDefault);
        if (update.IsComplete)
        {
            this.confirmed.Clear();
            foreach (var id in pending.Keys)
            {
                this.confirmed[id] = update.Changed.FirstOrDefault(d => d.Id == id);
            }

            var documents = update.Changed.Where(d => !pending.ContainsKey(d.Id)).Concat(pending.Values.OfType<Document>()).ToList();
            this.State = CampaignState.From(documents, update.Revision);
            this.cache.Replace(documents);
            return;
        }

        foreach (var document in update.Changed.Where(d => pending.ContainsKey(d.Id)))
        {
            this.confirmed[document.Id] = document;
        }

        foreach (var id in update.Removed.Where(pending.ContainsKey))
        {
            this.confirmed[id] = null;
        }

        var changed = update.Changed.Where(d => !pending.ContainsKey(d.Id)).ToList();
        var removed = update.Removed.Where(id => !pending.ContainsKey(id)).ToList();
        this.State = new CampaignState(this.State.Documents.SetItems(changed.Select(d => KeyValuePair.Create(d.Id, d))).RemoveRange(removed), update.Revision);
        this.cache.Merge(changed, removed);
    }

    private void SetStatus(ConnectionStatus status)
    {
        if (this.Status != status)
        {
            this.Status = status;
            this.Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
