using System.Text.Json;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.App.Services;

// Edits are kept as functions and replayed on the newest version, so typing never undoes what somebody else changed meanwhile.
public sealed class Draft<T>
    where T : Document
{
    private readonly GameContext game;
    private readonly string id;
    private readonly Func<T, Command> toCommand;
    private readonly Func<T, object> shown;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly List<Func<T, T>> edits = [];
    private T known;
    private bool isSaving;

    public Draft(GameContext game, T document, Func<T, Command> toCommand, Func<T, object>? shown = null)
    {
        this.game = game;
        this.id = document.Id;
        this.toCommand = toCommand;
        this.shown = shown ?? (d => d);
        this.known = document;
        this.Value = document;
        this.timer.Tick += async (_, _) => await this.FlushAsync();
    }

    public T Value { get; private set; }

    // Changes only when the editor has to be rebuilt, never because of its own typing.
    public int Version { get; private set; }

    public void Edit(Func<T, T> edit, bool rebuilds = false)
    {
        this.edits.Add(edit);
        this.Value = edit(this.Value);
        this.game.Unsaved.Add(this.FlushAsync);
        this.timer.Stop();
        this.timer.Start();
        if (rebuilds)
        {
            this.Version++;
            this.game.Refresh();
        }
    }

    public async Task FlushAsync()
    {
        this.timer.Stop();
        if (this.edits.Count == 0 || this.isSaving)
        {
            return;
        }

        this.isSaving = true;
        var sent = this.edits.ToList();
        try
        {
            var latest = this.game.Session.State.Get<T>(this.id) ?? this.known;
            await this.game.SendAsync(this.toCommand(sent.Aggregate(latest, (value, edit) => edit(value))));
        }
        finally
        {
            this.edits.RemoveRange(0, sent.Count);
            this.isSaving = false;
            if (this.edits.Count > 0)
            {
                this.timer.Start();
            }
            else
            {
                this.game.Unsaved.Remove(this.FlushAsync);
            }
        }
    }

    public int Sync()
    {
        var current = this.game.Session.State.Get<T>(this.id);
        if (current is null || ReferenceEquals(current, this.known) || this.isSaving || this.edits.Count > 0)
        {
            return this.Version;
        }

        this.known = current;
        if (this.Written(current) != this.Written(this.Value))
        {
            this.Version++;
        }

        this.Value = current;
        return this.Version;
    }

    private string Written(T document) => JsonSerializer.Serialize(this.shown(document), WaygateJson.Options);
}
