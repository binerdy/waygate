using Waygate.Core;
using Waygate.Core.Bundles;
using Waygate.Core.Catalog;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Bundles;
using Waygate.Infrastructure.Storage;
using Waygate.Infrastructure.Storage.Disk;

namespace Waygate.Infrastructure.Sessions;

public sealed class CampaignSession : IGameSession
{
    private const int BackupEvery = 200;

    private readonly CampaignEngine engine;
    private readonly TimeProvider timeProvider;
    private readonly string backupFolder;
    private readonly SemaphoreSlim turn = new(1, 1);
    private int changesSinceBackup;

    public CampaignSession(CampaignStore store, RulePack pack, TimeProvider timeProvider, IDiceSource? dice = null, string? backupFolder = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        this.Store = store;
        this.timeProvider = timeProvider;
        this.engine = new CampaignEngine(store.Load(), pack, dice ?? new CryptoDiceSource(), timeProvider);
        this.backupFolder = backupFolder ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(store.Path))!, "backups");
        if (this.engine.State.Revision > 0)
        {
            store.BackUp(this.backupFolder, timeProvider.GetUtcNow());
        }

        store.Touched += this.OnTouched;
    }

    public event EventHandler? Changed;

    public event EventHandler<SignalsEventArgs>? Signalled;

    // Raised inside the command queue, so the hub sees every revision exactly once and in order.
    public event EventHandler<RevisionEventArgs>? Committed;

    public CampaignState State => this.engine.State;

    public RulePack Pack => this.engine.Pack;

    public string? MemberId => null;

    public bool IsDungeonMaster => true;

    public IReadOnlyCollection<string> OnlineMemberIds => [.. this.OnlineVersions.Keys];

    public IReadOnlyDictionary<string, string> OnlineVersions { get; private set; } = new Dictionary<string, string>();

    public ConnectionStatus Status => ConnectionStatus.Online;

    public CampaignStore Store { get; }

    public Task<CommandOutcome> SendAsync(Command command, CancellationToken cancellationToken = default) => this.ExecuteAsync(Actor.DungeonMaster, command, cancellationToken);

    public async Task<CommandOutcome> ExecuteAsync(Actor actor, Command command, CancellationToken cancellationToken = default)
    {
        CommandOutcome outcome;
        ArgumentNullException.ThrowIfNull(actor);
        await this.turn.WaitAsync(cancellationToken);
        try
        {
            outcome = this.engine.Execute(actor, command, command is UndoLast ? this.Store.LastUndoable() : null, this.Store.Append);
            if (outcome.Revision is not null)
            {
                this.BackUpWhenDue();
            }

            if (outcome.IsAccepted)
            {
                this.Committed?.Invoke(this, new RevisionEventArgs(outcome));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return CommandOutcome.Rejected($"This could not be saved: {exception.Message}");
        }
        finally
        {
            this.turn.Release();
        }

        if (outcome.Signals.Count > 0)
        {
            this.Signalled?.Invoke(this, new SignalsEventArgs([.. outcome.Signals.Select(s => s.WithTexts(ReferenceText.ToPlainText))]));
        }

        if (outcome.Revision is not null)
        {
            this.Changed?.Invoke(this, EventArgs.Empty);
        }

        return outcome;
    }

    public Task<PictureContent?> GetPictureAsync(string pictureId, CancellationToken cancellationToken = default) => Task.Run(() => this.Store.GetPicture(pictureId), cancellationToken);

    public Task<string> AddPictureAsync(byte[] content, string name, IReadOnlyList<string> tags, CancellationToken cancellationToken = default) =>
        this.AddPictureAsync(content, name, tags, null, cancellationToken);

    public async Task<string> AddPictureAsync(byte[] content, string name, IReadOnlyList<string> tags, string? memberId, CancellationToken cancellationToken = default)
    {
        var picture = PictureFormat.Describe(content, name) with { Tags = tags, MemberId = memberId };
        this.Store.PutPicture(picture.Id, picture.MediaType, content);
        var known = this.State.Get<Picture>(picture.Id);
        if (known is null || (memberId is not null && !known.IsFrom(memberId)))
        {
            var added = known is null ? picture : known with { OtherMemberIds = [.. known.OtherMemberIds, memberId!] };
            var outcome = await this.ExecuteAsync(Actor.DungeonMaster, new PutDocument(added, "Add a picture"), cancellationToken);
            if (outcome.Error is { } error)
            {
                throw new RuleException(error);
            }
        }

        return picture.Id;
    }

    public async Task<CommandOutcome> AddFromBundleAsync(Bundle bundle, IReadOnlySet<string> chosenIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        var taken = BundleChoice.Take(this.State, bundle.Documents, chosenIds);
        await Task.Run(
            () =>
            {
                foreach (var picture in taken.OfType<Picture>())
                {
                    // The id is the fingerprint of the content, so a wrong one would show another picture.
                    var content = bundle.PictureBytes(picture.Id) ?? throw new RuleException("A picture of this bundle is missing.");
                    if (PictureFormat.Describe(content, picture.Name).Id != picture.Id)
                    {
                        throw new RuleException("A picture of this bundle is damaged.");
                    }

                    this.Store.PutPicture(picture.Id, picture.MediaType, content);
                }
            },
            cancellationToken);
        return await this.SendAsync(new AddFromBundle(taken, bundle.Name), cancellationToken);
    }

    // Takes over what the Dungeon Master changed in the campaign's files with another program.
    public async Task ReadDiskAsync()
    {
        DiskChanges changes;
        var issues = this.Store.Issues;
        try
        {
            changes = this.Store.ReadChanges();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another program still holds the file; its next change brings us back here.
            return;
        }

        if (!changes.IsEmpty)
        {
            await this.SendAsync(new EditOnDisk(changes.Changed, changes.Removed));
        }
        else if (!issues.SequenceEqual(this.Store.Issues))
        {
            this.Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetOnline(IReadOnlyDictionary<string, string> versions)
    {
        this.OnlineVersions = versions;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public async ValueTask DisposeAsync()
    {
        this.Store.Touched -= this.OnTouched;
        await this.turn.WaitAsync();
        this.Store.Dispose();
        this.turn.Dispose();
    }

    private async void OnTouched(object? sender, EventArgs e)
    {
        try
        {
            await this.ReadDiskAsync();
        }
        catch (ObjectDisposedException)
        {
            // The campaign was closed in the meantime.
        }
    }

    private void BackUpWhenDue()
    {
        this.changesSinceBackup++;
        if (this.changesSinceBackup >= BackupEvery)
        {
            try
            {
                this.Store.BackUp(this.backupFolder, this.timeProvider.GetUtcNow());
                this.changesSinceBackup = 0;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The change itself is saved; the next one tries the backup again.
            }
        }
    }
}
