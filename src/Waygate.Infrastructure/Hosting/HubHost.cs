using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Waygate.Core;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.Infrastructure.Hosting;

public sealed class HubHost : IAsyncDisposable
{
    public const int DefaultPort = 5230;
    public const string TokenHeader = "X-Waygate-Token";

    private readonly WebApplication application;

    private HubHost(WebApplication application, int port, string inviteSecret)
    {
        this.application = application;
        this.Port = port;
        this.InviteSecret = inviteSecret;
    }

    public int Port { get; }

    public string InviteSecret { get; }

    public IReadOnlyList<Uri> LocalAddresses => [.. LocalNetworkAddresses().Select(a => new UriBuilder(Uri.UriSchemeHttp, a.ToString(), this.Port).Uri)];

    public static async Task<HubHost> StartAsync(CampaignSession session, int port = DefaultPort, bool isLocalOnly = false, IFogPainter? fogPainter = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        var campaignId = Setting(session.Store, "campaign-id");
        var inviteSecret = Setting(session.Store, "invite-secret");
        var pack = JsonSerializer.SerializeToUtf8Bytes(session.Pack, WaygateJson.Options);
        var packVersion = Convert.ToHexStringLower(SHA256.HashData(pack))[..16];

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.Limits.MaxRequestBodySize = PictureFormat.MaxBytes + 1024;
            k.Listen(isLocalOnly ? IPAddress.Loopback : IPAddress.Any, port);
        });
        builder.Services.AddSingleton(session);
        builder.Services.AddSingleton(new HubOptionsSnapshot(campaignId, inviteSecret, packVersion));
        builder.Services.AddSingleton(new FogPictures(session.Store, fogPainter));
        builder.Services.AddSingleton<TableService>();
        builder.Services
            .AddSignalR(o =>
            {
                o.MaximumReceiveMessageSize = 2 * 1024 * 1024;
                o.MaximumParallelInvocationsPerClient = 2;
            })
            .AddJsonProtocol(o => WaygateJson.Configure(o.PayloadSerializerOptions));
        var application = builder.Build();
        application.MapHub<TableHub>(TableHub.Path);
        application.MapGet("/pack", (HttpContext http, TableService table) => Member(http, table) is null ? Results.Unauthorized() : Results.Bytes(pack, "application/json"));
        application.MapGet("/pictures/{id}", GetPicture);
        application.MapPost("/pictures", AddPictureAsync);
        try
        {
            await application.StartAsync(cancellationToken);
        }
        catch
        {
            await application.DisposeAsync();
            throw;
        }

        var address = application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new HubHost(application, new Uri(address.Replace("0.0.0.0", "127.0.0.1", StringComparison.Ordinal), UriKind.Absolute).Port, inviteSecret);
    }

    public static void RenewInvite(CampaignStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.SetSetting("invite-secret", Secrets.New());
    }

    public async ValueTask DisposeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await this.application.StopAsync(timeout.Token);
        await this.application.DisposeAsync();
    }

    private static string Setting(CampaignStore store, string name)
    {
        if (store.GetSetting(name) is { } known)
        {
            return known;
        }

        var created = Secrets.New();
        store.SetSetting(name, created);
        return created;
    }

    private static Core.Campaigns.Member? Member(HttpContext http, TableService table) => table.MemberFor(http.Request.Headers[TokenHeader].ToString());

    private static IResult GetPicture(string id, HttpContext http, TableService table, FogPictures fog)
    {
        if (Member(http, table) is not { } member)
        {
            return Results.Unauthorized();
        }

        // Same answer for hidden and unknown pictures, so nobody can probe for what exists.
        var picture = PictureFor(new PlayerView(table.Session.State, member.Id), id, table.Session.Store, fog);
        return picture is null ? Results.NotFound() : Results.Bytes(picture.Bytes, picture.MediaType);
    }

    private static PictureContent? PictureFor(PlayerView view, string id, CampaignStore store, FogPictures fog)
    {
        if (view.FoggedMap(id) is { } map)
        {
            return fog.Get(map);
        }

        return view.CanSeePicture(id) ? store.GetPicture(id) : null;
    }

    private static async Task<IResult> AddPictureAsync(HttpContext http, TableService table)
    {
        if (Member(http, table) is not { } member)
        {
            return Results.Unauthorized();
        }

        using var content = new MemoryStream();
        await http.Request.Body.CopyToAsync(content, http.RequestAborted);
        try
        {
            return Results.Text(await table.Session.AddPictureAsync(content.ToArray(), $"From {member.Name}", ["player"], member.Id, http.RequestAborted));
        }
        catch (RuleException exception)
        {
            return Results.BadRequest(exception.Message);
        }
    }

    private static IEnumerable<IPAddress> LocalNetworkAddresses() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Count)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Select(a => a.Address)
        .Where(a => a.AddressFamily == AddressFamily.InterNetwork);
}
