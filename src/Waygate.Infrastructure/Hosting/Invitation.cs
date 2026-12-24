using System.Text;
using System.Text.Json;

namespace Waygate.Infrastructure.Hosting;

// Travels as one line of text, so it can be pasted into any chat.
public sealed record Invitation(string CampaignName, IReadOnlyList<string> Addresses, string Secret)
{
    private const string Prefix = "waygate:";

    public static bool TryParse(string? text, out Invitation invitation)
    {
        invitation = new Invitation(string.Empty, [], string.Empty);
        var trimmed = text?.Trim() ?? string.Empty;
        if (!trimmed.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var encoded = trimmed[Prefix.Length..].Replace('-', '+').Replace('_', '/');
            var json = Convert.FromBase64String(encoded.PadRight((encoded.Length + 3) / 4 * 4, '='));
            var parsed = JsonSerializer.Deserialize<Invitation>(json);
            if (parsed is not { Secret.Length: > 0, Addresses.Count: > 0 } || !parsed.Addresses.All(IsWebAddress))
            {
                return false;
            }

            invitation = parsed;
            return true;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return false;
        }
    }

    public override string ToString() =>
        Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool IsWebAddress(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
