using System.Runtime.InteropServices;

namespace Waygate.Infrastructure.Hosting;

// One exact file with its fingerprint, so nothing else can ever be started in its place.
public sealed record TunnelRelease(Uri Address, string Sha256, long Size)
{
    private const string Folder = "https://github.com/cloudflare/cloudflared/releases/download/2026.12.2/";

    public static TunnelRelease? ForThisComputer { get; } = Find();

    private static TunnelRelease? Find()
    {
        var isArm = RuntimeInformation.OSArchitecture == Architecture.Arm64;
        if (OperatingSystem.IsWindows())
        {
            return Of("cloudflared-windows-amd64.exe", "6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264", 56006800);
        }

        if (OperatingSystem.IsMacOS() && isArm)
        {
            return Of("cloudflared-darwin-arm64.tgz", "9a01239dc2fbdb1af4b7ea7230db612069ae2e6a2ca4466ee70e18b04b7156e3", 20120113);
        }

        return OperatingSystem.IsLinux() && !isArm
            ? Of("cloudflared-linux-amd64", "758796d8fdea3c095a6899865e50a7a80b99d12d63a6e0e881ac14dcb1da51c2", 40733367)
            : null;
    }

    private static TunnelRelease Of(string file, string sha256, long size) => new(new Uri(Folder + file, UriKind.Absolute), sha256, size);
}
