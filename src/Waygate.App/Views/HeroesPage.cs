using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class HeroesPage : UserControl
{
    private readonly GameContext game;
    private readonly Selection selection;
    private string tab = "sheet";

    public HeroesPage(GameContext game, Selection selection)
    {
        this.game = game;
        this.selection = selection;
        if (this.Hero?.Status == CharacterStatus.Submitted)
        {
            this.tab = "review";
        }

        this.Content = new Live(game, () => LiveKey.Of(this.Hero?.Id, this.tab), () => this.Hero is null ? this.Overview() : this.Detail());
    }

    private Character? Hero => this.game.State.Get<Character>(this.selection.HeroId);

    private static string StatusText(CharacterStatus status) => status switch
    {
        CharacterStatus.Draft => "Not finished",
        CharacterStatus.Submitted => "Waiting for your review",
        CharacterStatus.ChangesRequested => "With the player",
        _ => "Ready",
    };

    private static StackPanel Vitals(Character hero, CharacterSheet sheet, string slots)
    {
        var colour = hero.HitPoints * 4 <= sheet.MaxHitPoints ? "DangerBrush" : "SuccessBrush";
        return Ui.Column(3,
            Ui.Text($"{hero.HitPoints} / {sheet.MaxHitPoints} HP · AC {sheet.ArmorClass}", 13),
            Ui.Meter(hero.HitPoints / (double)Math.Max(1, sheet.MaxHitPoints), colour),
            slots.Length > 0 ? Ui.Soft(slots, 11) : null);
    }

    private static StackPanel Progress(Character hero)
    {
        var isWaiting = hero.Status == CharacterStatus.Submitted;
        var chip = Ui.Chip(StatusText(hero.Status), isWaiting ? "AccentBrush" : "AccentSoftBrush", isWaiting ? "OnAccentBrush" : "TextBrush");
        return Ui.Column(3, chip.Align(HorizontalAlignment.Left));
    }

    private void Select(string? id, string next = "sheet")
    {
        this.selection.HeroId = id;
        this.tab = next;
        this.game.Refresh();
    }

    private ScrollViewer Overview()
    {
        var all = this.game.Heroes.Select(h => h.Id);
        var tools = Ui.Row(8,
            Ui.Primary("New character", this.AddAsync, Glyph.Add),
            Ui.Button("Short rest", () => this.game.SendAsync(new TakeRest(RestKind.ShortRest, [.. all]))),
            Ui.Button("Long rest", () => this.game.SendAsync(new TakeRest(RestKind.LongRest, [.. all]))),
            Ui.Button("Level up", async () =>
            {
                if (await Ask.ConfirmAsync("Level up everyone?", "All characters gain a level. Their players make the choices and send them back to you for review.", "Level up"))
                {
                    await this.game.SendAsync(new GrantLevel([.. all]));
                }
            }, Glyph.Star));
        var rows = new Live(this.game, () => LiveKey.Of(this.game.State.All<Character>(), this.game.State.All<Member>().Select(m => m.Name)), this.Rows);
        return Ui.Scroll(Ui.Column(18, Ui.Columns("*,Auto", 12, Ui.Title("Heroes"), tools), rows), 24);
    }

    private UIElement Rows()
    {
        var heroes = this.game.State.All<Character>().OrderByDescending(c => c.IsActive).ThenBy(c => c.Name, StringComparer.CurrentCulture).ToList();
        return heroes.Count == 0
            ? Ui.Empty(Glyph.Person, "Nobody yet", "Add an empty character for each player. A name is enough; the player fills in the rest and sends it to you for review.")
            : Ui.Column(10, heroes.Select(this.Row));
    }

    private Border Row(Character hero)
    {
        var sheet = this.game.SheetOf(hero);
        var player = this.game.State.Get<Member>(hero.MemberId)?.Name ?? "no player yet";
        var isReady = hero.Status == CharacterStatus.Approved;
        var slots = string.Join("  ", sheet.Slots.Select(s => $"L{s.Level} {s.Left}/{s.Maximum}"));
        var worn = string.Join(", ", hero.Inventory.Where(i => i.IsEquipped).Select(i => i.Name));
        var health = isReady ? Vitals(hero, sheet, slots) : Progress(hero);
        var info = Ui.Column(3, hero.Conditions.Count > 0 ? Ui.Text(string.Join(", ", hero.Conditions.Select(c => sheet.Pack.Conditions.FirstOrDefault(r => r.Id == c)?.Name ?? c)), 13, "DangerBrush") : null, Ui.Soft(worn.Length > 0 ? worn : $"{hero.Inventory.Count} things", 12));
        var menu = Ui.IconButton(Glyph.More, "More", () => { });
        menu.Flyout = this.Menu(hero);
        var row = Ui.Columns("56,190,210,*,Auto,Auto", 14,
            new PictureView(this.game, hero.PortraitId).At(width: 56, height: 56),
            Ui.Column(2, Ui.Text(hero.Name, 16, isBold: true), Ui.Soft($"Level {hero.Level} {sheet.Class?.Name} · {player}", 12)),
            health,
            info,
            hero.Status == CharacterStatus.Submitted ? Ui.Primary("Review", () => this.ReviewAsync(hero.Id)) : Ui.Button("Open", () => this.Select(hero.Id, hero.Status == CharacterStatus.Draft ? "edit" : "sheet")),
            menu);
        var card = Ui.Card(row, 12);
        card.Opacity = hero.IsActive ? 1 : 0.5;
        return card;
    }

    private Task ReviewAsync(string id)
    {
        this.Select(id, "review");
        return Task.CompletedTask;
    }

    private MenuFlyout Menu(Character hero)
    {
        var menu = new MenuFlyout();
        void Add(string text, Func<Task> action)
        {
            var item = new MenuFlyoutItem { Text = text };
            item.Click += async (_, _) => await Ui.RunAsync(null, action);
            menu.Items.Add(item);
        }

        Add(hero.IsActive ? "Deactivate" : "Activate", () => this.game.SendAsync(new SaveCharacter(hero with { IsActive = !hero.IsActive })));
        Add("Level up", () => this.game.SendAsync(new GrantLevel([hero.Id])));
        Add("Give back to the player", () => this.game.SendAsync(new SaveCharacter(hero with { Status = CharacterStatus.ChangesRequested })));
        Add("Short rest", () => this.game.SendAsync(new TakeRest(RestKind.ShortRest, [hero.Id])));
        Add("Long rest", () => this.game.SendAsync(new TakeRest(RestKind.LongRest, [hero.Id])));
        Add("Remove", async () =>
        {
            if (await Ask.ConfirmAsync($"Remove {hero.Name}?", "The character leaves the campaign. You can undo this.", "Remove"))
            {
                await this.game.SendAsync(new RemoveDocument(hero.Id));
            }
        });
        return menu;
    }

    private async Task AddAsync()
    {
        if (await Ask.TextAsync("New character", "Name (the player can change it)", yes: "Add") is { } name)
        {
            await this.game.SendAsync(new PutDocument(new Character { Name = name }, $"Add {name}"));
        }
    }

    private Grid Detail()
    {
        var hero = this.Hero!;
        var tabs = new[] { ("sheet", "Sheet"), ("edit", "Edit everything"), ("review", "Review") }.Select(t => Ui.Pick(Ui.Text(t.Item2, isBold: t.Item1 == this.tab), t.Item1 == this.tab, () => this.Select(hero.Id, t.Item1), t.Item2));
        var bar = new Border { Child = Ui.Row(8, [Ui.IconButton(Glyph.Back, "All heroes", () => this.Select(null)), Ui.Heading(hero.Name), .. tabs]), Padding = new Thickness(18, 10, 18, 6) };
        UIElement body = this.tab switch
        {
            "edit" => new HeroBuilder(this.game, hero),
            "review" => new ReviewPanel(this.game, hero.Id),
            _ => new HeroSheet(this.game, hero.Id),
        };
        return Ui.Rows("Auto,*", 0, bar, body);
    }
}
