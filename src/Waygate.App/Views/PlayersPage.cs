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
        var invite = new Live(game, () => LiveKey.Of(this.hosting.Host, this.hosting.IsTunnelOpen, this.hosting.OwnAddresses, this.hosting.Problem, game.State.Info.Name), this.Invite);
        var members = new Live(game, () => LiveKey.Of(game.State.All<Member>(), game.Heroes.Select(h => (h.Id, h.Name, h.MemberId)), game.Session.OnlineMemberIds), this.Members);
        var column = Ui.Column(18, Ui.Title("Players"), invite, members);
        column.MaxWidth = 860;
        this.Content = Ui.Scroll(column, 24);
    }

    private Border Invite()
    {
        if (this.hosting.Invitation is not { } invitation)
        {
            return Ui.Section("The table is closed", Ui.Column(10, Ui.Soft("Nobody can join right now."), Ui.Primary("Open the table", this.hosting.StartAsync, Glyph.Play)));
        }

        var text = Ui.Input(invitation.ToString(), _ => { }, isMultiline: true);
        text.IsReadOnly = true;
        text.MaxHeight = 90;
        var addresses = Ui.Column(4, invitation.Addresses.Select(this.Address));
        var typed = string.Empty;
        var own = Ui.Columns("*,Auto", 8, Ui.Input(typed, t => typed = t, "Own address, for example my-name.example:5230"), Ui.Button("Add", () => this.hosting.AddAddress(typed)));
        return Ui.Section("Invitation", Ui.Column(14,
            Ui.Soft("Send this text to your players, for example on Discord. They paste it on the start page. You confirm every new player once."),
            text,
            Ui.Row(8, Ui.Primary("Copy the invitation", () =>
            {
                var package = new DataPackage();
                package.SetText(invitation.ToString());
                Clipboard.SetContent(package);
                Toaster.Say("Copied. Send it to your players.");
                return Task.CompletedTask;
            }, Glyph.Copy), Ui.Button("Make a new one", this.RenewAsync, Glyph.Refresh), Ui.Button("Close the table", this.hosting.StopAsync, Glyph.Lock)),
            this.hosting.Problem is { } problem ? Ui.Text(problem, 13, "DangerBrush") : null,
            Ui.Line(),
            Ui.Label("The table answers at"),
            addresses,
            own,
            this.Tunnel()));
    }

    private Grid Address(string address)
    {
        var isOwn = this.hosting.OwnAddresses.Contains(address);
        var reach = address.StartsWith("https", StringComparison.Ordinal) ? "tunnel, works everywhere" : "same network";
        var kind = isOwn ? "yours" : reach;
        return Ui.Columns("Auto,*,Auto", 10, Ui.Text(address), Ui.Soft(kind), isOwn ? Ui.IconButton(Glyph.Clear, "Remove", () => this.hosting.RemoveAddress(address)) : null);
    }

    private StackPanel Tunnel()
    {
        if (this.hosting.IsTunnelOpen)
        {
            return Ui.Column(6, Ui.Soft("The tunnel is open. Its address changes every time, so send a fresh invitation."), Ui.Button("Close the tunnel", this.hosting.CloseTunnelAsync).Align(HorizontalAlignment.Left));
        }

        return HostingService.CanOpenTunnel
            ? Ui.Column(6, Ui.Soft("Players outside your home need a way in. A Cloudflare tunnel makes one without changing your router; the traffic then runs through Cloudflare."), Ui.Button("Open a tunnel", this.hosting.OpenTunnelAsync, Glyph.Link).Align(HorizontalAlignment.Left))
            : Ui.Column(6, Ui.Soft("Players outside your home need a way in. Either install the free program cloudflared (Waygate then offers a tunnel here), forward the port in your router and add your address above, or use a shared VPN such as Tailscale."));
    }

    private async Task RenewAsync()
    {
        if (await Ask.ConfirmAsync("Make a new invitation?", "The old one stops working for new players. Everyone is disconnected for a moment.", "Make a new one"))
        {
            await this.hosting.RenewAsync();
        }
    }

    private Border Members()
    {
        var members = this.game.State.All<Member>().OrderBy(m => m.IsApproved).ThenBy(m => m.Name, StringComparer.CurrentCulture).ToList();
        return Ui.Section("At the table", members.Count == 0 ? Ui.Soft("Nobody has joined yet.") : Ui.Column(10, members.Select(this.Line)));
    }

    private Border Line(Member member)
    {
        var heroes = this.game.Heroes.Where(h => h.MemberId == member.Id).ToList();
        var free = this.game.Heroes.Where(h => h.MemberId is null).ToList();
        var isOnline = this.game.Session.OnlineMemberIds.Contains(member.Id);
        var seats = Ui.Flow(6, [.. heroes.Select(this.Taken), free.Count > 0 && member.IsApproved ? Ui.Choice(free, null, h => h.Name, h => _ = this.game.SendAsync(new ClaimCharacter(h.Id, member.Id)), placeholder: "Give a character…") : null]);
        var action = member.IsApproved
            ? Ui.Danger("Lock out", () => this.game.SendAsync(new ApproveMember(member.Id, false)))
            : Ui.Primary("Let in", () => this.game.SendAsync(new ApproveMember(member.Id, true)), Glyph.Check);
        var presence = isOnline ? "online" : "offline";
        return Ui.Card(Ui.Columns("180,*,Auto", 12, Ui.Column(2, Ui.Text(member.Name, 15, isBold: true), Ui.Soft(member.IsApproved ? presence : "wants to join")), seats, action), 12, "PanelRaisedBrush");
    }

    private StackPanel Taken(Character hero) => Ui.Row(0, Ui.Link(hero.Name, () => this.game.Open(hero.Id)), Ui.IconButton(Glyph.Clear, $"Take {hero.Name} back", () => this.game.SendAsync(new ClaimCharacter(hero.Id))));
}
