using Waygate.Core.Catalog;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

public sealed class CampaignEngine(CampaignState state, RulePack pack, IDiceSource dice, TimeProvider timeProvider)
{
    public CampaignState State { get; private set; } = state;

    public RulePack Pack { get; set; } = pack;

    // Not thread-safe: whoever owns the engine serializes the commands.
    public CommandOutcome Execute(Actor actor, Command command, Revision? undoTarget = null, Action<Revision>? store = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(command);
        var context = new CommandContext(this.State, actor, this.Pack, dice, timeProvider);
        try
        {
            if (!actor.IsDungeonMaster)
            {
                PlayerInput.Require(command);
            }

            this.Dispatch(context, command, undoTarget);
        }
        catch (RuleException exception)
        {
            return CommandOutcome.Rejected(actor is { IsDungeonMaster: false, MemberId: { } reader } ? new PlayerView(this.State, reader).PlainText(exception.Message) : ReferenceText.ToPlainText(exception.Message));
        }

        var changes = context.Changes;
        if (changes.Count == 0)
        {
            return new CommandOutcome(null, context.Signals, null, context.CreatedId);
        }

        var revision = new Revision(this.State.Revision + 1, context.Now, actor.MemberId, context.Label.Length > 0 ? context.Label : command.GetType().Name, changes, undoTarget?.Number, context.IsUndoable);
        store?.Invoke(revision);
        this.State = Apply(this.State, revision);
        return new CommandOutcome(revision, context.Signals, null, context.CreatedId);
    }

    private static CampaignState Apply(CampaignState state, Revision revision)
    {
        var documents = state.Documents.ToBuilder();
        foreach (var change in revision.Changes)
        {
            if (change.After is null)
            {
                documents.Remove(change.DocumentId);
            }
            else
            {
                documents[change.DocumentId] = change.After;
            }
        }

        return new CampaignState(documents.ToImmutable(), revision.Number);
    }

    private static void Undo(CommandContext context, Revision? target)
    {
        context.RequireDungeonMaster();
        if (target is null)
        {
            throw new RuleException("There is nothing to undo.");
        }

        foreach (var change in target.Changes)
        {
            if (change.Before is null)
            {
                context.Remove(change.DocumentId);
            }
            else
            {
                context.Put(change.Before);
            }
        }

        context.Label = $"Undo: {target.Label}";
    }

    private void Dispatch(CommandContext context, Command command, Revision? undoTarget)
    {
        if (command is UndoLast)
        {
            Undo(context, undoTarget);
            return;
        }

        if (TableCommands.TryHandle(context, command) || CheckCommands.TryHandle(context, command) || CharacterCommands.TryHandle(context, command) || HeroChangeCommands.TryHandle(context, command) || AdventureCommands.TryHandle(context, command))
        {
            BattleCommands.MirrorChanges(context);
        }
        else if (!BattleCommands.TryHandle(context, command))
        {
            throw new RuleException($"Unknown command {command.GetType().Name} at revision {this.State.Revision}.");
        }
    }
}
