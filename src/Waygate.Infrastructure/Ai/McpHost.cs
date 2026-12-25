using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

// Listens on this machine only and never shares a port with the hub, so a tunnel cannot expose it.
public sealed class McpHost : IAsyncDisposable
{
    public const int DefaultPort = 5231;
    private const int MostPorts = 10;
    private const string Path = "/mcp";
    private const string TokenSetting = "mcp-token";
    private const string Scheme = "Bearer ";

    private readonly WebApplication application;

    private McpHost(WebApplication application, Uri address, string token)
    {
        this.application = application;
        this.Address = address;
        this.Token = token;
    }

    public Uri Address { get; }

    public string Token { get; }

    // Two campaigns on one computer cannot share a port, so the next free one is taken.
    public static async Task<McpHost> StartAsync(IGameSession session, SuggestionBox? suggestions = null, int port = DefaultPort, CancellationToken cancellationToken = default)
    {
        for (var next = port; next < port + MostPorts; next++)
        {
            try
            {
                return await ListenAsync(session, suggestions, next, cancellationToken);
            }
            catch (IOException exception) when (exception.InnerException is AddressInUseException)
            {
                // The next round tries another one.
            }
        }

        return await ListenAsync(session, suggestions, 0, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await this.application.StopAsync(timeout.Token);
        await this.application.DisposeAsync();
    }

    private static async Task<McpHost> ListenAsync(IGameSession session, SuggestionBox? suggestions, int port, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        var token = TokenFor(session);
        var tokenHash = Secrets.Hash(token);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.Limits.MaxRequestBodySize = 1024 * 1024;
            k.Listen(IPAddress.Loopback, port);
        });
        builder.Services
            .AddMcpServer(o =>
            {
                o.ServerInfo = new Implementation { Name = "waygate", Version = typeof(McpHost).Assembly.GetName().Version?.ToString(3) ?? "0" };
                o.ServerInstructions = AssistantPrompts.System(session);
            })
            .WithHttpTransport()
            .WithTools(new CampaignTools(session, suggestions).Functions.Select(f => McpServerTool.Create(f, new McpServerToolCreateOptions { ReadOnly = CampaignTools.IsReadOnly(f), Destructive = false, OpenWorld = false })));
        var application = builder.Build();
        application.Use((context, next) => GuardAsync(context, next, tokenHash));
        application.MapMcp(Path);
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
        return new McpHost(application, new Uri(new Uri(address, UriKind.Absolute), Path), token);
    }

    private static string TokenFor(IGameSession session)
    {
        var known = session switch
        {
            CampaignSession campaign => campaign.Store.GetSetting(TokenSetting),
            RemoteSession remote => remote.McpToken,
            _ => null,
        };
        if (known is { Length: > 0 })
        {
            return known;
        }

        var created = Secrets.New();
        if (session is CampaignSession own)
        {
            own.Store.SetSetting(TokenSetting, created);
        }
        else if (session is RemoteSession joined)
        {
            joined.McpToken = created;
        }

        return created;
    }

    // A web page can point its own domain at 127.0.0.1; Host and Origin still carry the name of that page.
    private static Task GuardAsync(HttpContext context, RequestDelegate next, string tokenHash)
    {
        var request = context.Request;
        var origins = request.Headers.Origin;
        if (!IsThisMachine(request.Host.Host) || !origins.All(o => IsOwn(o, request.Host)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        var authorization = request.Headers.Authorization.ToString();
        if (!authorization.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) || !Secrets.Matches(authorization[Scheme.Length..].Trim(), tokenHash))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers.WWWAuthenticate = "Bearer";
            return Task.CompletedTask;
        }

        return next(context);
    }

    private static bool IsOwn(string? origin, HostString host) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttp && address.Authority.Equals(host.Value, StringComparison.OrdinalIgnoreCase);

    private static bool IsThisMachine(string host) => host is "127.0.0.1" || host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
}
