using Waygate.App.Services;
using Waygate.App.Theming;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Rules;
using Waygate.Infrastructure.Hosting;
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
        this.Loaded += async (_, _) =>
        {
            if (services.Settings.Name.Length == 0)
            {
                await Ui.RunAsync(null, this.ShowProfileAsync);
            }
        };
    }

    private static TextBlock Legal()
    {
        var line = Ui.Soft(Tr("Waygate is free and open source. Rules text of the base pack: System Reference Documents 5.1 and 5.2.1, Wizards of the Coast LLC, CC BY 4.0."), 12);
        line.MaxWidth = 300;
        line.HorizontalAlignment = HorizontalAlignment.Left;
        return line;
    }

    private static Border Choice(string glyph, string title, string text, Button action)
    {
        action.HorizontalAlignment = HorizontalAlignment.Left;
        return Ui.Card(Ui.Rows("Auto,Auto,*,Auto", 12, Ui.Icon(glyph, 30, "AccentBrush").Align(HorizontalAlignment.Left), Ui.Heading(title), Ui.Soft(text, 14).Align(HorizontalAlignment.Left, VerticalAlignment.Top), action), 24);
    }

    private static StackPanel About(RulePack pack) => Ui.Column(10, Ui.Soft(pack.Description), Ui.Card(Ui.Scroll(PackCredits.Build(pack)).At(height: 130), 12, "PanelRaisedBrush"));

    private void Render()
    {
        var header = Ui.Column(4, Ui.Display("Waygate", 54, "AccentBrush"), Ui.Soft(Tr("Your campaign, wherever everyone is."), 16));
        var start = Ui.Columns("*,*", 18,
            Choice(Glyph.Library, Tr("Lead a campaign"), Tr("Create a world on this computer and be its Dungeon Master. Your players join with an invitation."), Ui.Primary(Tr("New campaign"), this.CreateAsync, Glyph.Add)),
            Choice(Glyph.People, Tr("Join a campaign"), Tr("Your Dungeon Master sent you an invitation? Paste it here and pick your character."), Ui.Primary(Tr("Join with an invitation"), this.JoinAsync, Glyph.Link)));
        var column = Ui.Column(28, header, start, this.Campaigns(), Legal());
        column.MaxWidth = 980;
        column.Margin = new Thickness(32, 56, 32, 40);
        var version = Ui.Soft(Tr($"Version {AppVersion.Current}"), 12).Align(HorizontalAlignment.Right, VerticalAlignment.Bottom).Margin(0, 0, 16, 10);
        this.Content = Ui.Layers(Ui.Scroll(column), this.Corner(), version);
    }

    private StackPanel Campaigns()
    {
        var files = this.services.Campaigns.List();
        return Ui.Column(10, [Ui.Columns("*,Auto", 8, Ui.Heading(Tr("Your campaigns")), Ui.Link(Tr("Import a campaign file"), async () => await this.ImportAsync())), files.Count == 0 ? Ui.Soft(Tr("Nothing here yet.")) : null, .. files.Select(this.Line)]);
    }

    private Border Line(CampaignFile file)
    {
        var pack = this.services.Packs.FirstOrDefault(p => p.Id == file.PackId)?.Name ?? file.PackId;
        var role = file.IsOwn ? Tr("Dungeon Master") : Tr("Player");
        string[] about = [role, pack, .. file.IsOwn && file.Playthroughs.Count > 1 ? [] : new[] { file.ChangedAt.ToLocalTime().ToString("g", Words.Culture) }];
        var hasMany = file.IsOwn && file.Playthroughs.Count > 1;
        var row = Ui.Columns("*,Auto,Auto,Auto", 10,
            Ui.Column(2, Ui.Text(file.Name.Length > 0 ? file.Name : Tr("Unnamed campaign"), 16, isBold: true), Ui.Soft(string.Join(" · ", about.Where(t => t.Length > 0)))),
            file.IsOwn && file.Problem is null ? Ui.Button(Tr("New playthrough"), () => this.StartPlaythroughAsync(file), Glyph.Add) : null,
            hasMany || file.Problem is not null ? null : Ui.Primary(Tr("Open"), () => this.OpenAsync(file), Glyph.Play),
            Ui.IconButton(Glyph.Delete, Tr("Remove from this computer"), () => this.RemoveAsync(file)));
        var problem = file.Problem is null ? null : Ui.Text(Tr($"This file cannot be read: {Read(file.Problem)}"), 13, "DangerBrush");
        return Ui.Card(Ui.Column(8, [row, problem, .. hasMany && file.Problem is null ? file.Playthroughs.Select(p => this.Line(file, p)) : []]), 14);
    }

    private Border Line(CampaignFile file, PlaythroughFile playthrough) => Ui.Card(
        Ui.Columns("*,Auto,Auto,Auto", 6,
            Ui.Column(1, Ui.Text(playthrough.Name, isBold: true), Ui.Soft(string.Join(" · ", new[] { string.Join(", ", playthrough.Characters), playthrough.PlayedAt.ToLocalTime().ToString("g", Words.Culture) }.Where(t => t.Length > 0)), 12)),
            Ui.IconButton(Glyph.Edit, Tr($"Rename {playthrough.Name}"), async () =>
            {
                if (await Ask.TextAsync(Tr("Name of the playthrough"), text: playthrough.Name) is { } name)
                {
                    CampaignLibrary.RenamePlaythrough(file.Path, playthrough.Name, name);
                    this.Render();
                }
            }),
            Ui.IconButton(Glyph.Delete, Tr($"Remove {playthrough.Name}"), async () =>
            {
                if (await Ask.ConfirmAsync(Tr("Remove this playthrough?"), Tr($"The heroes, notes and log of \"{playthrough.Name}\" disappear. A copy of the whole campaign goes to the backup folder first."), Tr("Remove")))
                {
                    this.services.Campaigns.RemovePlaythrough(file.Path, playthrough.Name);
                    this.Render();
                }
            }),
            Ui.Primary(Tr("Open"), () => this.OpenAsync(file, playthrough.Name), Glyph.Play)),
        10,
        "PanelRaisedBrush");

    private async Task StartPlaythroughAsync(CampaignFile file)
    {
        if (await Ask.TextAsync(Tr("New playthrough"), Tr("Name of the group, for example Monday"), yes: Tr("Start")) is { } name)
        {
            await this.OpenAsync(file, CampaignLibrary.NewPlaythrough(file.Path, name));
        }
    }

    private StackPanel Corner()
    {
        var name = this.services.Settings.Name;
        var profile = Ui.Ghost(Ui.Row(8, Ui.Icon(Glyph.Person, 18), name.Length > 0 ? Ui.Text(name, wraps: false).At(maxWidth: 200) : null), this.ShowProfileAsync, Tr("Your profile")).Tip(Tr("Your profile"));
        var settings = Ui.Ghost(Ui.Icon(Glyph.Settings, 18), () => SettingsView.ShowAsync(this.services), Tr("Settings")).Tip(Tr("Settings"));
        return Ui.Row(4, profile, settings).Align(HorizontalAlignment.Right, VerticalAlignment.Top).Margin(0, 14, 16);
    }

    private async Task ShowProfileAsync()
    {
        await ProfileView.ShowAsync(this.services);
        this.Render();
    }

    private async Task CreateAsync()
    {
        if (this.services.Packs.Count == 0)
        {
            Toaster.Fail(Tr("No rule pack is installed."));
            return;
        }

        var name = string.Empty;
        var summary = string.Empty;
        var pack = this.services.Packs.FirstOrDefault(p => p.Id == "base") ?? this.services.Packs[0];
        var theme = pack.Theme;
        var about = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false, Content = About(pack) };
        var themes = Ui.Choice(ThemePalette.All, ThemePalette.Find(theme), p => Tr(p.Name), p => theme = p.Id, Tr("Look for everyone in this campaign"));
        var packs = Ui.Choice(this.services.Packs, pack, p => p.Name, p =>
        {
            pack = p;
            about.Content = About(p);
            themes.SelectedIndex = ThemePalette.All.Index().First(t => t.Item.Id == ThemePalette.Find(p.Theme).Id).Index;
        }, Tr("Rules"));
        var form = Ui.Column(14, Ui.Input(name, t => name = t, Tr("The Lantern Road"), header: Tr("Name")), Ui.Input(summary, t => summary = t, Tr("What is this story about? (optional)"), true), packs, about, themes, Ui.Soft(Tr("You can make your own look later in the campaign's settings."), 12)).At(width: 500);
        if (!await Ask.ShowAsync(Tr("New campaign"), form, Tr("Create")))
        {
            return;
        }

        var info = new CampaignInfo { Name = name.Trim().Length > 0 ? name.Trim() : Tr("New campaign"), Summary = summary.Trim(), PackId = pack.Id, Theme = theme };
        await this.open(await this.services.Campaigns.CreateAsync(info, pack));
    }

    private async Task JoinAsync()
    {
        if (await Ask.TextAsync(Tr("Join a campaign"), Tr("waygate:…"), yes: Tr("Join"), isMultiline: true, isValid: t => Invitation.TryParse(t, out _), problem: Tr("There is no whole invitation in this text. Copy the message once more, down to its last letter.")) is { } text)
        {
            await this.open(this.services.Campaigns.Join(text, this.services.Identity));
        }
    }

    private async Task OpenAsync(CampaignFile file, string? playthrough = null)
    {
        if (file.IsOwn)
        {
            await this.open(this.services.Campaigns.Open(file.Path, this.services.Packs, playthrough));
        }
        else
        {
            await this.open(this.services.Campaigns.Rejoin(file.Path, this.services.Identity));
        }
    }

    private async Task RemoveAsync(CampaignFile file)
    {
        var text = file.IsOwn ? Tr($"\"{file.Name}\" disappears from this list. The file moves to the backup folder and can be imported again.") : Tr($"The copy of \"{file.Name}\" on this computer is removed. You need the invitation to join again.");
        if (await Ask.ConfirmAsync(Tr("Remove this campaign?"), text, Tr("Remove")))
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
