using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Services;

// Lets the same form write to a hero directly or to the changes a player suggests.
public sealed class HeroDraft
{
    private readonly Func<Character> read;
    private readonly Action<Func<Character, Character>, bool> write;

    private HeroDraft(Func<Character> read, Action<Func<Character, Character>, bool> write, Func<Task> flush, Func<int> sync)
    {
        this.read = read;
        this.write = write;
        this.FlushAsync = flush;
        this.Sync = sync;
    }

    public Character Value => this.read();

    public Func<Task> FlushAsync { get; }

    public Func<int> Sync { get; }

    public static HeroDraft Of(GameContext game, Character hero)
    {
        var draft = new Draft<Character>(game, hero, c => new SaveCharacter(c));
        return new HeroDraft(() => draft.Value, draft.Edit, draft.FlushAsync, draft.Sync);
    }

    public static HeroDraft OfChange(GameContext game, HeroChange change)
    {
        var draft = new Draft<HeroChange>(game, change, c => new SaveHeroChange(c), c => new { c.Edited, c.Status });
        return new HeroDraft(
            () => draft.Value.Edited,
            (edit, rebuilds) => draft.Edit(c => c with { Edited = edit(c.Edited), Status = game.Session.Status == ConnectionStatus.Online ? CharacterStatus.Draft : CharacterStatus.Submitted }, rebuilds),
            draft.FlushAsync,
            draft.Sync);
    }

    public void Edit(Func<Character, Character> change, bool rebuilds) => this.write(change, rebuilds);
}
