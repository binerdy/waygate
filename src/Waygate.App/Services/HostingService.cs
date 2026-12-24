using System.Text.Json;
using Waygate.Core;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Services;

public sealed class HostingService(CampaignSession session) : IAsyncDisposable
{
    private const string AddressesSetting = "own-addresses";

    private QuickTunnel? tunnel;

    public event EventHandler? Changed;

    public static bool CanOpenTunnel => QuickTunnel.FindProgram() is not null;

    public HubHost? Host { get; private set; }

    public string? Problem { get; private set; }

    public bool IsTunnelOpen => this.tunnel is not null;

    public IReadOnlyList<string> OwnAddresses { get; private set; } =
        session.Store.GetSetting(AddressesSetting) is { } json ? JsonSerializer.Deserialize<List<string>>(json) ?? [] : [];

    public Invitation? Invitation => this.Host is { } host ? this.InvitationTo(host) : null;

    private IEnumerable<string> TunnelAddresses => this.tunnel is { } open ? [open.Address.ToString()] : [];

    public async Task StartAsync()
    {
        try
        {
            this.Host ??= await HubHost.StartAsync(session);
            this.Problem = null;
        }
        catch (IOException)
        {
            // The usual port is taken, for example by a second campaign on this machine.
            this.Host = await HubHost.StartAsync(session, 0);
            this.Problem = "The usual port 5230 is in use, so another one was chosen. Port forwarding must point to it.";
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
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

    public async Task OpenTunnelAsync()
    {
        if (this.Host is null)
        {
            await this.StartAsync();
        }

        this.tunnel ??= await QuickTunnel.StartAsync(this.Host!.Port);
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task CloseTunnelAsync()
    {
        if (this.tunnel is { } open)
        {
            this.tunnel = null;
            await open.DisposeAsync();
            this.Changed?.Invoke(this, EventArgs.Empty);
        }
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

    private void Keep(List<string> addresses)
    {
        this.OwnAddresses = [.. addresses.Distinct()];
        session.Store.SetSetting(AddressesSetting, JsonSerializer.Serialize(this.OwnAddresses));
        this.Changed?.Invoke(this, EventArgs.Empty);
    }
}
