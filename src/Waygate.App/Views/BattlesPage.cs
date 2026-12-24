using System.Globalization;
using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class BattlesPage : UserControl
{
    private readonly GameContext game;
    private readonly Selection selection;
    private readonly Action<string> show;

    public BattlesPage(GameContext game, Selection selection, Action<string> show)
    {
        this.game = game;
        this.selection = selection;
        this.show = show;
        var list = new Live(game, () => LiveKey.Of(this.Battle?.Id, this.Battles().Select(b => (b.Id, b.Name, b.Status))), this.List);
        var editor = new Live(game, () => LiveKey.Of(this.Battle?.Id, this.Battle?.Status), this.Editor);
        this.Content = Ui.Columns("230,*", 0, new Border { Child = Ui.Scroll(list), Padding = new Thickness(14), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 1, 0) }, editor);
    }

    private Battle? Battle => this.game.State.Get<Battle>(this.selection.BattleId);

    private IReadOnlyList<int> Levels => [.. this.game.Heroes.Where(h => h.Status == CharacterStatus.Approved).Select(h => h.Level).DefaultIfEmpty(1)];

    private static StackPanel Compare(Adjustment change) => Ui.Column(1,
        Ui.Text(change.Before.Name, isBold: true),
        Ui.Soft($"Hit points {change.Before.MaxHitPoints} → {change.After.MaxHitPoints} · AC {change.Before.ArmorClass} → {change.After.ArmorClass} · CR {CreaturePicker.Challenge(change.Before.Challenge)} → {CreaturePicker.Challenge(change.After.Challenge)}", 12),
        Ui.Soft(string.Join("; ", change.After.Actions.Where(a => a.Damage.Count > 0).Take(2).Select(a => $"{a.Name} {ActionListEditor.Summarize(a)}")), 12));

    private static Border Fighter(Draft<Battle> draft, Combatant fighter)
    {
        void Change(Func<Combatant, Combatant> edit, bool rebuilds = false) => draft.Edit(b => b with { Combatants = [.. b.Combatants.Select(c => c.Id == fighter.Id ? edit(c) : c)] }, rebuilds);
        var allegiance = fighter.Side switch
        {
            Side.Foes => null,
            Side.Heroes => Ui.Chip("Ally"),
            _ => Ui.Chip("Neutral"),
        };
        return Ui.Card(Ui.Column(6,
            Ui.Columns("*,Auto,Auto,Auto", 2,
                Ui.Input(fighter.Name, t => Change(c => c with { Name = t }), "Name"),
                Ui.IconButton(fighter.IsHidden ? Glyph.EyeOff : Glyph.Eye, fighter.IsHidden ? "Hidden from the players" : "Visible to the players", () => Change(c => c with { IsHidden = !c.IsHidden }, true)),
                Ui.IconButton(Glyph.Edit, $"Edit {fighter.Name}", async () =>
                {
                    if (await CombatantDialog.EditAsync(fighter) is { } edited)
                    {
                        Change(c => edited with { Cell = c.Cell }, true);
                    }
                }),
                Ui.IconButton(Glyph.Clear, $"Remove {fighter.Name}", () => draft.Edit(b => b with { Combatants = [.. b.Combatants.Where(c => c.Id != fighter.Id)] }, true))),
            Ui.Row(8, Ui.Soft($"{fighter.MaxHitPoints} HP · AC {fighter.ArmorClass} · CR {CreaturePicker.Challenge(fighter.Challenge)}", 12), allegiance)), 8, "PanelRaisedBrush");
    }

    private List<Battle> Battles() => [.. this.game.State.All<Battle>().OrderBy(b => b.Status == BattleStatus.Finished).ThenBy(b => b.Name, StringComparer.CurrentCulture)];

    private void Select(string id)
    {
        this.selection.BattleId = id;
        this.game.Refresh();
    }

    private StackPanel List() => Ui.Column(8, [
        Ui.Primary("Quick battle", this.SuggestAsync, Glyph.Star),
        Ui.Button("Empty battle", () => this.AddAsync(new Battle { Name = "New battle" }), Glyph.Add),
        .. this.Battles().Select(b =>
        {
            var state = b.Status switch { BattleStatus.Prepared => "prepared", BattleStatus.Finished => "over", _ => "running" };
            return Ui.Pick(Ui.Column(0, Ui.Text(b.Name, wraps: false), Ui.Soft(state, 11)), b.Id == this.Battle?.Id, () => this.Select(b.Id), b.Name);
        }),
    ]);

    private async Task AddAsync(Battle battle)
    {
        await this.game.SendAsync(new PutDocument(battle, $"Prepare {battle.Name}"));
        this.Select(battle.Id);
    }

    private Task GoToTableAsync()
    {
        this.show("table");
        return Task.CompletedTask;
    }

    private async Task SuggestAsync()
    {
        var difficulty = Difficulty.Moderate;
        string[] groups = ["Anything", .. this.game.Pack.Creatures.Select(c => c.Category.Length > 0 ? c.Category : c.Type).Where(c => c.Length > 0).Distinct().Order(StringComparer.CurrentCulture)];
        var group = groups[0];
        var maps = this.game.State.All<GameMap>().OrderBy(m => m.Name, StringComparer.CurrentCulture).ToList();
        GameMap? map = null;
        var form = Ui.Column(14,
            Ui.Soft($"{(this.Levels.Count == 1 ? "One hero" : $"{this.Levels.Count} heroes")}, highest level {this.Levels.Max()}."),
            Ui.Choice(Enum.GetValues<Difficulty>(), difficulty, d => d.ToString(), d => difficulty = d, "Difficulty"),
            Ui.Choice(groups, group, g => g, g => group = g, "Opponents"),
            maps.Count > 0 ? Ui.Choice(maps, null, m => m.Name, m => map = m, "Map", "Empty field") : null).At(width: 360);
        if (!await Ask.ShowAsync("Quick battle", form, "Create"))
        {
            return;
        }

        var pool = this.game.Pack.Creatures.Where(c => group == groups[0] || c.Category == group || c.Type == group).ToList();
        var chosen = EncounterScaler.Suggest(pool, this.Levels, difficulty, new CryptoDiceSource());
        if (chosen.Count == 0)
        {
            // Nothing fits as it is, so the closest creature is scaled to the party.
            var nearest = pool.Where(c => c.Actions.Any(a => a.Damage.Count > 0)).MinBy(c => Math.Abs(c.Challenge - this.Levels.Max()));
            if (nearest is null)
            {
                Toaster.Fail("The rules contain no creature of this kind that can fight.");
                return;
            }

            var lonely = new Battle { MapId = map?.Id, Combatants = [CombatantFactory.From(nearest)] };
            await this.AddAsync(EncounterBuilder.Arrange(lonely with { Name = $"{nearest.Name}, adjusted", Combatants = [.. EncounterScaler.Adjust(lonely, this.Levels, difficulty).Select(a => a.After)] }, map));
            return;
        }

        var name = string.Join(" and ", chosen.Select(c => c.Name).Distinct().Take(2));
        await this.AddAsync(EncounterBuilder.Arrange(new Battle { Name = name, MapId = map?.Id, Combatants = EncounterBuilder.Number(chosen.Select(c => CombatantFactory.From(c))) }, map));
    }

    private UIElement Editor()
    {
        if (this.Battle is not { } first)
        {
            return Ui.Empty(Glyph.Swords, "Battles", "Prepare a battle in advance or let Waygate suggest one that fits your party.");
        }

        if (first.Status != BattleStatus.Prepared)
        {
            return Ui.Empty(Glyph.Swords, first.Name, first.Status == BattleStatus.Finished ? "This battle is over." : "This battle is running at the table.",
                Ui.Row(8, first.Status == BattleStatus.Finished ? Ui.Button("Remove", () => this.game.SendAsync(new RemoveDocument(first.Id)), Glyph.Delete) : Ui.Primary("Go to the table", this.GoToTableAsync)));
        }

        var draft = new Draft<Battle>(this.game, first, b => new PutDocument(b, $"Edit {b.Name}"));
        var board = new BoardCanvas { PictureLoader = this.game.PictureBytesAsync, CanDragTokens = true };
        void Show()
        {
            board.Map = this.game.State.Get<GameMap>(draft.Value.MapId) ?? new GameMap();
            board.Tokens = [.. draft.Value.Combatants.Where(c => c.Cell is not null).Select(c => BattleView.TokenFor(draft.Value, c, true))];
        }

        board.TokenDropped += (_, e) =>
        {
            draft.Edit(b => b with { Combatants = [.. b.Combatants.Select(c => c.Id == e.TokenId ? c with { Cell = e.Cell } : c)] });
            Show();
        };
        var side = new Live(this.game, () => LiveKey.Of(draft.Sync(), this.game.Heroes.Select(h => h.Level)), () =>
        {
            Show();
            return this.Panel(draft);
        });
        this.Loaded += (_, _) => board.FitToView();
        return Ui.Columns("*,370", 0, board, new Border { Child = Ui.Scroll(side, 16), Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) });
    }

    private StackPanel Panel(Draft<Battle> draft)
    {
        var battle = draft.Value;
        var maps = this.game.State.All<GameMap>().OrderBy(m => m.Name, StringComparer.CurrentCulture).ToList();
        GameMap?[] choices = [null, .. maps];
        return Ui.Column(14,
            Ui.Input(battle.Name, t => draft.Edit(b => b with { Name = t }), header: "Name"),
            Ui.Choice(choices, maps.Find(m => m.Id == battle.MapId), m => m?.Name ?? "Empty field", m => draft.Edit(b => EncounterBuilder.Arrange(b with { MapId = m?.Id, Combatants = [.. b.Combatants.Select(c => c with { Cell = null })] }, m), true), "Map"),
            Ui.Row(8, Ui.Primary("Start the battle", async () =>
            {
                await draft.FlushAsync();
                if ((await this.game.SendAsync(new StartBattle(battle.Id))).IsAccepted)
                {
                    this.show("table");
                }
            }, Glyph.Play), Ui.IconButton(Glyph.Delete, "Remove", async () =>
            {
                if (await Ask.ConfirmAsync($"Remove {battle.Name}?", "You can undo this.", "Remove"))
                {
                    await this.game.SendAsync(new RemoveDocument(battle.Id));
                }
            })),
            Ui.Soft("Starting makes a copy, so you can play a prepared battle again. Your approved characters join by themselves.", 12),
            this.Balance(draft),
            Ui.Label("Who fights?"),
            Ui.Column(8, battle.Combatants.Select(c => Fighter(draft, c))),
            Ui.Flow(8, Ui.Button("Add a creature", () => this.AddCreatureAsync(draft), Glyph.Add), Ui.Button("Add someone from your story", () => this.AddPersonAsync(draft), Glyph.Person)),
            Ui.Tick("Keep the enemies' rolls to yourself", battle.HidesFoeRolls, on => draft.Edit(b => b with { HidesFoeRolls = on })),
            new ReferenceBox(this.game, battle.Notes, t => draft.Edit(b => b with { Notes = t }), "Notes only you see: tactics, surprises, what happens if they flee"));
    }

    private Border Balance(Draft<Battle> draft)
    {
        var levels = this.Levels;
        var total = draft.Value.Combatants.Where(c => c.Side == Side.Foes).Sum(c => c.Experience > 0 ? c.Experience : ChallengeTable.ExperienceFor(c.Challenge));
        var low = ChallengeTable.Budget(levels, Difficulty.Low);
        var moderate = ChallengeTable.Budget(levels, Difficulty.Moderate);
        var high = ChallengeTable.Budget(levels, Difficulty.High);
        var verdict = total switch
        {
            0 => "No enemies yet",
            _ when total <= low / 2 => "Very easy",
            _ when total <= low => "Easy",
            _ when total <= moderate => "Moderate",
            _ when total <= high => "Hard",
            _ => "Deadly",
        };
        var meter = total switch
        {
            _ when total > high => "DangerBrush",
            _ when total > moderate => "AccentBrush",
            _ => "SuccessBrush",
        };
        return Ui.Card(Ui.Column(8,
            Ui.Columns("*,Auto", 8, Ui.Text(verdict, 16, total > high ? "DangerBrush" : "TextBrush", true), Ui.Soft($"{total} of {high} XP")),
            Ui.Meter(total / (double)Math.Max(1, high), meter),
            Ui.Button("Adjust to the party's level", () => this.AdjustAsync(draft), Glyph.Refresh)), 12, "PanelRaisedBrush");
    }

    private async Task AdjustAsync(Draft<Battle> draft)
    {
        var difficulty = Difficulty.Moderate;
        IReadOnlyList<Adjustment> changes = [];
        var preview = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };
        void Fill()
        {
            changes = EncounterScaler.Adjust(draft.Value, this.Levels, difficulty);
            preview.Content = Ui.Scroll(Ui.Column(10, changes.Count == 0 ? [Ui.Soft("There are no enemies to adjust.")] : changes.Select(Compare))).At(height: 320);
        }

        Fill();
        var form = Ui.Column(12, Ui.Choice(Enum.GetValues<Difficulty>(), difficulty, d => d.ToString(), d =>
        {
            difficulty = d;
            Fill();
        }, "How hard should it be?"), preview).At(width: 460);
        if (await Ask.ShowAsync("Adjust to the party's level", form, "Use these values"))
        {
            draft.Edit(b => b with { Combatants = [.. b.Combatants.Select(c => changes.FirstOrDefault(a => a.Before.Id == c.Id) is { } change ? change.After with { Cell = c.Cell, Name = c.Name, IsHidden = c.IsHidden } : c)] }, true);
        }
    }

    private async Task AddCreatureAsync(Draft<Battle> draft)
    {
        if (await CreaturePicker.ChooseAsync(this.game) is not { } creature)
        {
            return;
        }

        var text = await Ask.TextAsync($"How many: {creature.Name}?", text: "1", yes: "Add");
        if (text is not null)
        {
            var count = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? Math.Clamp(number, 1, 30) : 1;
            this.Join(draft, Enumerable.Range(0, count).Select(_ => CombatantFactory.From(creature)));
        }
    }

    private async Task AddPersonAsync(Draft<Battle> draft)
    {
        var people = this.game.State.All<CatalogEntry>().Where(e => e.Kind is EntryKind.Person or EntryKind.Creature).OrderBy(e => e.Name, StringComparer.CurrentCulture).ToList();
        if (await SearchDialog.ChooseAsync("Who joins the battle?", people, e => e.Name, e => e.Stats is null ? "no stats" : $"CR {CreaturePicker.Challenge(e.Stats.Challenge)}", e => string.Join("\n", e.Snippets.Select(s => ReferenceText.ToPlainText(s.Text)))) is not { } person)
        {
            return;
        }

        if ((person.Stats ?? await CreaturePicker.ChooseAsync(this.game)) is { } stats)
        {
            this.Join(draft, [CombatantFactory.From(stats, person.Name, entry: person)]);
        }
    }

    private void Join(Draft<Battle> draft, IEnumerable<Combatant> added) => draft.Edit(b =>
    {
        var fresh = added.ToList();
        var known = b.Combatants.Select(c => c.Name).ToHashSet();
        var start = b.Combatants.Count(c => fresh.Count > 0 && c.CreatureId == fresh[0].CreatureId);
        var named = fresh.Select((c, i) => fresh.Count > 1 || known.Contains(c.Name) ? c with { Name = string.Create(CultureInfo.CurrentCulture, $"{c.Name} {start + i + 1}") } : c);
        return EncounterBuilder.Arrange(b with { Combatants = [.. b.Combatants, .. named] }, this.game.State.Get<GameMap>(b.MapId));
    }, true);
}
