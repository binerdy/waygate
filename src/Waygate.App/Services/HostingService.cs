using System.ComponentModel;
using System.Text.Json;
using Waygate.Core;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Services;

public sealed class HostingService(CampaignSession session, TunnelProgram program) : IAsyncDisposable
{
    private const string AddressesSetting = "own-addresses";
    private const string InternetSetting = "over-internet";

    private QuickTunnel? tunnel;

    public event EventHandler? Changed;

    public HubHost? Host { get; private set; }

    public string? Problem { get; private set; }

    public bool IsOverInternet { get; private set; } = session.Store.GetSetting(InternetSetting) == "yes";

    public bool IsTunnelOpen => this.tunnel is not null;

    // What is happening on the way to the internet right now, or why it did not work.
    public string? TunnelProgress { get; private set; }

    public string? TunnelProblem { get; private set; }

    public TunnelProgram Program => program;

    public IReadOnlyList<string> OwnAddresses { get; private set; } =
        session.Store.GetSetting(AddressesSetting) is { } json ? JsonSerializer.Deserialize<List<string>>(json) ?? [] : [];

    public Invitation? Invitation => this.Host is { } host ? this.InvitationTo(host) : null;

    private IEnumerable<string> TunnelAddresses => this.tunnel is { } open ? [open.Address.ToString()] : [];

    public async Task StartAsync()
    {
        try
        {
            this.Host ??= await HubHost.StartAsync(session, fogPainter: new FogPainter());
            this.Problem = null;
        }
        catch (IOException)
        {
            // The usual port is taken, for example by a second campaign on this machine.
            this.Host = await HubHost.StartAsync(session, 0, fogPainter: new FogPainter());
            this.Problem = "The usual port 5230 is in use, so another one was chosen. Port forwarding must point to it.";
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
        if (this.IsOverInternet)
        {
            await this.OpenTunnelAsync(false);
        }
    }

    public async Task StopAsync()
    {
        await this.CloseTunnelAsync();
        if (this.Host is { } host)
        {
            this.Host = null;
            await host.DisposeAsync();
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task RenewAsync()
    {
        await this.StopAsync();
        HubHost.RenewInvite(session.Store);
        await this.StartAsync();
    }

    // Remembered for the campaign, so the next session opens the same way.
    public async Task OpenToInternetAsync()
    {
        this.Remember(true);
        if (this.Host is null)
        {
            await this.StartAsync();
        }

        await this.OpenTunnelAsync(true);
    }

    public async Task OpenToNetworkAsync()
    {
        this.Remember(false);
        await this.CloseTunnelAsync();
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public void AddAddress(string address)
    {
        var text = address.Contains("://", StringComparison.Ordinal) ? address : $"{Uri.UriSchemeHttp}{Uri.SchemeDelimiter}{address}";
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new RuleException("Enter an address such as example.org:5230.");
        }

        this.Keep([.. this.OwnAddresses, uri.ToString()]);
    }

    public void RemoveAddress(string address) => this.Keep([.. this.OwnAddresses.Where(a => a != address)]);

    public async ValueTask DisposeAsync() => await this.StopAsync();

    private Invitation InvitationTo(HubHost host) => new(
        session.State.Info.Name,
        [.. host.LocalAddresses.Select(a => a.ToString()), .. this.TunnelAddresses, .. this.OwnAddresses],
        host.InviteSecret);

    private async Task OpenTunnelAsync(bool mayDownload)
    {
        if (this.tunnel is not null || this.TunnelProgress is not null || this.Host is not { } host)
        {
            return;
        }

        var isOutdated = false;
        this.TunnelProblem = null;
        try
        {
            if (program.Find() is null)
            {
                if (!mayDownload)
                {
                    throw new RuleException("cloudflared is missing. Choose \"Players anywhere\" again to download it.");
                }

                this.Report(Tr("Downloading cloudflared…"));
                await program.DownloadAsync(percent => this.Report(Tr($"Downloading cloudflared: {percent} %")));
            }

            this.Report(Tr("Opening the way in…"));
            var open = await QuickTunnel.StartAsync(host.Port, program.Find()!);
            isOutdated = this.Host != host || !this.IsOverInternet;
            if (isOutdated)
            {
                await open.DisposeAsync();
            }
            else
            {
                this.tunnel = open;
                open.Ended += this.OnTunnelEnded;
            }
        }
        catch (Exception exception) when (exception is RuleException or Win32Exception)
        {
            this.TunnelProblem = exception.Message;
        }
        finally
        {
            this.Report(null);
        }

        // The invitation was renewed in the meantime, so the new host needs its own way in.
        if (isOutdated && this.IsOverInternet)
        {
            await this.OpenTunnelAsync(mayDownload);
        }
    }

    private async Task CloseTunnelAsync()
    {
        this.TunnelProblem = null;
        if (this.tunnel is { } open)
        {
            this.tunnel = null;
            await open.DisposeAsync();
        }
    }

    private void OnTunnelEnded(object? sender, EventArgs e)
    {
        if (!ReferenceEquals(sender, this.tunnel))
        {
            return;
        }

        this.tunnel = null;
        this.TunnelProblem = "The way in over the internet broke down. Choose \"Players anywhere\" again and send the new invitation.";
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Report(string? progress)
    {
        this.TunnelProgress = progress;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Remember(bool isOverInternet)
    {
        this.IsOverInternet = isOverInternet;
        session.Store.SetSetting(InternetSetting, isOverInternet ? "yes" : "no");
    }

    private void Keep(List<string> addresses)
    {
        this.OwnAddresses = [.. addresses.Distinct()];
        session.Store.SetSetting(AddressesSetting, JsonSerializer.Serialize(this.OwnAddresses));
        this.Changed?.Invoke(this, EventArgs.Empty);
    }
}
