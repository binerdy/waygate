using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.App.Views;

public sealed partial class HomeView : UserControl
{
    private readonly AppServices services;
    private readonly Func<IGameSession, Task> open;

    public HomeView(AppServices services, Func<IGameSession, Task> open)
    {
        this.services = services;
        this.open = open;
        this.Render();
    }

    private static TextBlock Legal()
    {
        var line = Ui.Soft("Waygate is free and open source. Rules text of the base pack: System Reference Document 5.1, Wizards of the Coast LLC, CC BY 4.0.", 12);
        line.MaxWidth = 300;
        line.HorizontalAlignment = HorizontalAlignment.Left;
        return line;
    }

    private static Border Choice(string glyph, string title, string text, Button action)
    {
        action.HorizontalAlignment = HorizontalAlignment.Left;
        return Ui.Card(Ui.Rows("Auto,Auto,*,Auto", 12, Ui.Icon(glyph, 30, "AccentBrush").Align(HorizontalAlignment.Left), Ui.Heading(title), Ui.Soft(text, 14).Align(HorizontalAlignment.Left, VerticalAlignment.Top), action), 24);
    }

    private static Border Swatch(ThemePalette palette) => new()
    {
        Width = 18,
        Height = 18,
        CornerRadius = new CornerRadius(9),
        Background = new SolidColorBrush(ThemeService.ToColor(palette.Panel)),
        BorderBrush = new SolidColorBrush(ThemeService.ToColor(palette.Accent)),
        BorderThickness = new Thickness(4),
    };

    private static async Task ShowUpdateAsync(ContentControl place, Updates updates)
    {
        if (await updates.FindAsync() is not { } update)
        {
            return;
        }

        place.Content = Ui.Card(Ui.Columns("*,Auto", 12, Ui.Text($"Waygate {update.TargetFullRelease.Version} is ready."), Ui.Primary("Update and restart", () => updates.InstallAsync(update), Glyph.Refresh)), 14);
        place.Visibility = Visibility.Visible;
    }

    private void Render()
    {
        var name = Ui.Input(this.services.Settings.Name, t => _ = this.services.ChangeAsync(s => s with { Name = t.Trim() }), "Your name", header: "How the others see you").At(width: 280);
        var header = Ui.Columns("*,Auto", 24,
            Ui.Column(4, Ui.Display("Waygate", 54, "AccentBrush"), Ui.Soft("Your table, wherever everyone is.", 16)),
            Ui.Column(10, name, Ui.Link("Settings", async () => await SettingsView.ShowAsync(this.services))).Align(HorizontalAlignment.Right, VerticalAlignment.Top));
        var start = Ui.Columns("*,*", 18,
            Choice(Glyph.Library, "Lead a campaign", "Create a world on this computer and be its Dungeon Master. Your players join with an invitation.", Ui.Primary("New campaign", this.CreateAsync, Glyph.Add)),
            Choice(Glyph.People, "Join a table", "Your Dungeon Master sent you an invitation? Paste it here and pick your character.", Ui.Primary("Join with an invitation", this.JoinAsync, Glyph.Link)));
        var news = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false, Visibility = Visibility.Collapsed };
        news.Loaded += async (_, _) => await ShowUpdateAsync(news, this.services.Updates);
        var column = Ui.Column(28, header, news, start, this.Campaigns(), this.Footer());
        column.MaxWidth = 980;
        column.Margin = new Thickness(32, 56, 32, 40);
        this.Content = Ui.Scroll(column);
    }

    private StackPanel Campaigns()
    {
        var files = this.services.Campaigns.List();
        return Ui.Column(10, [Ui.Columns("*,Auto", 8, Ui.Heading("Your tables"), Ui.Link("Import a campaign file", async () => await this.ImportAsync())), files.Count == 0 ? Ui.Soft("Nothing here yet.") : null, .. files.Select(this.Line)]);
    }

    private Border Line(CampaignFile file)
    {
        var pack = this.services.Packs.FirstOrDefault(p => p.Id == file.PackId)?.Name ?? file.PackId;
        var role = file.IsOwn ? "Dungeon Master" : "Player";
        var row = Ui.Columns("*,Auto,Auto", 10,
            Ui.Column(2, Ui.Text(file.Name.Length > 0 ? file.Name : "Unnamed campaign", 16, isBold: true), Ui.Soft($"{role} · {pack} · {file.ChangedAt.LocalDateTime:g}")),
            Ui.Primary("Open", () => this.OpenAsync(file), Glyph.Play),
            Ui.IconButton(Glyph.Delete, "Remove from this computer", () => this.RemoveAsync(file)));
        return Ui.Card(row, 14);
    }

    private StackPanel Footer()
    {
        var themes = Ui.Row(6, ThemePalette.All.Select(p => Ui.Pick(Ui.Row(8, Swatch(p), Ui.Text(p.Name)), p.Id == ThemeService.Current.Id, async () =>
        {
            await this.services.ChangeAsync(s => s with { ThemeId = p.Id });
            ThemeService.Apply(p.Id);
        }, p.Name)));
        return Ui.Column(12, Ui.Heading("Look"), themes, Legal());
    }

    private async Task CreateAsync()
    {
        if (this.services.Packs.Count == 0)
        {
            Toaster.Fail("No rule pack is installed.");
            return;
        }

        var name = string.Empty;
        var summary = string.Empty;
        var pack = this.services.Packs.FirstOrDefault(p => p.Id == "base") ?? this.services.Packs[0];
        var theme = pack.Theme;
        var about = Ui.Soft(pack.Description);
        var themes = Ui.Choice(ThemePalette.All, ThemePalette.Find(theme), p => p.Name, p => theme = p.Id, "Look of the table");
        var packs = Ui.Choice(this.services.Packs, pack, p => p.Name, p =>
        {
            pack = p;
            about.Text = p.Description;
            themes.SelectedIndex = ThemePalette.All.Index().First(t => t.Item.Id == ThemePalette.Find(p.Theme).Id).Index;
        }, "Rules");
        var form = Ui.Column(14, Ui.Input(name, t => name = t, "The Lantern Road", header: "Name"), Ui.Input(summary, t => summary = t, "What is this story about? (optional)", true), packs, about, themes).At(width: 460);
        if (!await Ask.ShowAsync("New campaign", form, "Create"))
        {
            return;
        }

        var info = new CampaignInfo { Name = name.Trim().Length > 0 ? name.Trim() : "New campaign", Summary = summary.Trim(), PackId = pack.Id, Theme = theme };
        await this.open(await this.services.Campaigns.CreateAsync(info, pack));
    }

    private async Task JoinAsync()
    {
        if (!await this.RequireNameAsync())
        {
            return;
        }

        if (await Ask.TextAsync("Join a table", "waygate:…", yes: "Join", isMultiline: true) is { } text)
        {
            await this.open(this.services.Campaigns.Join(text, this.services.Identity));
        }
    }

    private async Task OpenAsync(CampaignFile file)
    {
        if (file.IsOwn)
        {
            await this.open(this.services.Campaigns.Open(file.Path, this.services.Packs));
        }
        else if (await this.RequireNameAsync())
        {
            await this.open(this.services.Campaigns.Rejoin(file.Path, this.services.Identity));
        }
    }

    private async Task<bool> RequireNameAsync()
    {
        if (this.services.Settings.Name.Length > 0)
        {
            return true;
        }

        if (await Ask.TextAsync("Who are you?", "Your name") is not { } name)
        {
            return false;
        }

        await this.services.ChangeAsync(s => s with { Name = name });
        return true;
    }

    private async Task RemoveAsync(CampaignFile file)
    {
        var text = file.IsOwn ? $"\"{file.Name}\" disappears from this list. The file moves to the backup folder and can be imported again." : $"The copy of \"{file.Name}\" on this computer is removed. You need the invitation to join again.";
        if (await Ask.ConfirmAsync("Remove this table?", text, "Remove"))
        {
            this.services.Campaigns.Remove(file.Path);
            this.Render();
        }
    }

    private Task ImportAsync() => Ui.RunAsync(null, async () =>
    {
        if (await Files.PickAsync([CampaignStore.Extension]) is { } path)
        {
            this.services.Campaigns.Import(path);
            this.Render();
        }
    });
}
