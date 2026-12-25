using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Windows.ApplicationModel.DataTransfer;

namespace Waygate.App.Views;

public sealed partial class PlayersPage : UserControl
{
    private readonly GameContext game;
    private readonly HostingService hosting;

    public PlayersPage(GameContext game)
    {
        this.game = game;
        this.hosting = game.Hosting!;
        var reach = new Live(game, () => LiveKey.Of(this.hosting.Host, this.hosting.IsOverInternet, this.hosting.IsTunnelOpen, this.hosting.TunnelProgress, this.hosting.TunnelProblem), this.Reach);
        var invite = new Live(game, () => LiveKey.Of(this.hosting.Host, this.hosting.IsTunnelOpen, this.hosting.TunnelProgress is null, this.hosting.OwnAddresses, this.hosting.Problem, game.State.Info.Name), this.Invite);
        var members = new Live(game, () => LiveKey.Of(game.State.All<Member>(), game.Heroes.Select(h => (h.Id, h.Name, h.MemberId, h.PortraitId)), game.Session.OnlineMemberIds), this.Members);
        var column = Ui.Column(18, Ui.Title(Tr("Players")), reach, invite, members);
        column.MaxWidth = 860;
        this.Content = Ui.Scroll(column, 24);
    }

    private static Button Option(string title, string text, bool isSelected, Func<Task> choose)
    {
        var content = Ui.Columns("*,Auto", 10, Ui.Column(4, Ui.Text(title, 15, isBold: true), Ui.Soft(text)), Ui.Icon(Glyph.Check, 16, isSelected ? "AccentBrush" : "PanelBrush"));
        var button = Ui.Pick(content, isSelected, () => _ = Ui.RunAsync(null, choose), title);
        button.VerticalAlignment = VerticalAlignment.Stretch;
        button.Padding = new Thickness(14, 12, 14, 12);
        button.BorderThickness = new Thickness(1);
        button.BorderBrush = Ui.Brush(isSelected ? "AccentBrush" : "LineBrush");
        return button;
    }

    private Border Reach()
    {
        var isWide = this.hosting.IsOverInternet;
        var options = Ui.Columns("*,*", 10,
            Option(Tr("Players in my network"), Tr("Everyone is in the same home or Wi-Fi, or shares a VPN."), !isWide, this.hosting.OpenToNetworkAsync),
            Option(Tr("Players anywhere"), Tr("Over the internet, without changing your router. The connection runs through Cloudflare."), isWide, this.OpenToInternetAsync));
        return Ui.Section(Tr("Who can join?"), Ui.Column(12, options, this.ReachStatus()));
    }

    private UIElement? ReachStatus()
    {
        if (!this.hosting.IsOverInternet)
        {
            return null;
        }

        if (this.hosting.TunnelProgress is { } progress)
        {
            return Ui.Row(10, new ProgressRing { Width = 18, Height = 18, IsActive = true }, Ui.Text(progress));
        }

        if (this.hosting.TunnelProblem is { } problem)
        {
            return Ui.Text(Read(problem), 13, "DangerBrush");
        }

        return this.hosting.IsTunnelOpen
            ? Ui.Text(Tr("Open to the internet. The address changes every time you open the campaign, so send your players the new invitation before each session."), 13, "SuccessBrush")
            : null;
    }

    private async Task OpenToInternetAsync()
    {
        var program = this.hosting.Program;
        if (program.Find() is null)
        {
            if (!program.CanDownload)
            {
                await Ask.ShowAsync(Tr("One more step"), Ui.Text(Tr("Waygate needs the free program cloudflared for this and cannot fetch it for this kind of computer. Install it and try again. You can also forward the port in your router and add your address below.")).At(maxWidth: 460), null, Tr("Close"));
                return;
            }

            var text = Tr($"Waygate uses cloudflared, a free program by Cloudflare, to let players in. It is downloaded once ({program.Megabytes} MB from github.com/cloudflare) and checked before it runs. Everything you and your players send then passes through Cloudflare, and Cloudflare's terms of use apply.");
            if (!await Ask.ShowAsync(Tr("Open your campaign to the internet?"), Ui.Text(text).At(maxWidth: 460), Tr("Download and open")))
            {
                return;
            }
        }

        await this.hosting.OpenToInternetAsync();
    }

    private Border Invite()
    {
        if (this.hosting.Invitation is not { } invitation)
        {
            return Ui.Section(Tr("Players cannot connect"), Ui.Column(10, Ui.Soft(Tr("You are playing on your own right now.")), Ui.Primary(Tr("Let players connect"), this.hosting.StartAsync, Glyph.Play).Align(HorizontalAlignment.Left)));
        }

        var text = Ui.Input(invitation.ToString(), _ => { }, isMultiline: true);
        text.IsReadOnly = true;
        text.MaxHeight = 90;
        var addresses = Ui.Column(4, invitation.Addresses.Select(this.Address));
        var typed = string.Empty;
        var own = Ui.Columns("*,Auto", 8, Ui.Input(typed, t => typed = t, Tr("Own address, for example my-name.example:5230")), Ui.Button(Tr("Add"), () => this.hosting.AddAddress(typed)));
        var copy = Ui.Primary(Tr("Copy the invitation"), () =>
        {
            var package = new DataPackage();
            package.SetText(invitation.ToString());
            Clipboard.SetContent(package);
            Toaster.Say(Tr("Copied. Send it to your players."));
            return Task.CompletedTask;
        }, Glyph.Copy).Enabled(this.hosting.TunnelProgress is null);
        return Ui.Section(Tr("Invitation"), Ui.Column(14,
            Ui.Soft(Tr("Send this text to your players, for example on Discord. They choose \"Join with an invitation\" and paste it. You confirm every new player once.")),
            text,
            Ui.Flow(8, copy, Ui.Button(Tr("Make a new one"), this.RenewAsync, Glyph.Refresh), Ui.Button(Tr("Stop letting players connect"), this.hosting.StopAsync, Glyph.Lock)),
            this.hosting.Problem is { } problem ? Ui.Text(Read(problem), 13, "DangerBrush") : null,
            Ui.Line(),
            Ui.Label(Tr("Players reach you at")),
            addresses,
            own));
    }

    private Grid Address(string address)
    {
        var isOwn = this.hosting.OwnAddresses.Contains(address);
        var reach = address.StartsWith("https", StringComparison.Ordinal) ? Tr("from anywhere") : Tr("in your network");
        var kind = isOwn ? "yours" : reach;
        return Ui.Columns("Auto,*,Auto", 10, Ui.Text(address), Ui.Soft(kind), isOwn ? Ui.IconButton(Glyph.Clear, Tr("Remove"), () => this.hosting.RemoveAddress(address)) : null);
    }

    private async Task RenewAsync()
    {
        if (await Ask.ConfirmAsync(Tr("Make a new invitation?"), Tr("The old one stops working for new players. Everyone is disconnected for a moment."), Tr("Make a new one")))
        {
            await this.hosting.RenewAsync();
        }
    }

    private Border Members()
    {
        var members = this.game.State.All<Member>().OrderBy(m => m.IsApproved).ThenBy(m => m.Name, StringComparer.CurrentCulture).ToList();
        return Ui.Section(Tr("Players in this campaign"), members.Count == 0 ? Ui.Soft(Tr("Nobody has joined yet.")) : Ui.Column(10, members.Select(this.Line)));
    }

    private Border Line(Member member)
    {
        var heroes = this.game.Heroes.Where(h => h.MemberId == member.Id).ToList();
        var free = this.game.Heroes.Where(h => h.MemberId is null).ToList();
        var isOnline = this.game.Session.OnlineMemberIds.Contains(member.Id);
        var seats = Ui.Flow(6, [.. heroes.Select(this.Taken), free.Count > 0 && member.IsApproved ? Ui.Choice(free, null, h => h.Name, h => _ = this.game.SendAsync(new ClaimCharacter(h.Id, member.Id)), placeholder: Tr("Give a character…")) : null]);
        var action = member.IsApproved
            ? Ui.Danger(Tr("Lock out"), () => this.game.SendAsync(new ApproveMember(member.Id, false)))
            : Ui.Primary(Tr("Let in"), () => this.game.SendAsync(new ApproveMember(member.Id, true)), Glyph.Check);
        var presence = isOnline ? "online" : "offline";
        return Ui.Card(Ui.Columns("Auto,180,*,Auto", 12, Avatar.Build(this.game, Avatar.PictureOf(this.game, member), member.Name, 40), Ui.Column(2, Ui.Text(member.Name, 15, isBold: true), Ui.Soft(member.IsApproved ? presence : Tr("wants to join"))), seats, action), 12, "PanelRaisedBrush");
    }

    private StackPanel Taken(Character hero) => Ui.Row(4, Ui.Link(hero.Name, () => this.game.Open(hero.Id)), Ui.Button(Tr("Unlock"), () => UnlockHero.AskAsync(this.game, hero), Glyph.Unlock).Tip(Tr($"Frees {hero.Name}, so that somebody else can choose it.")));
}
