using System.Text.Json.Nodes;

namespace Waygate.Infrastructure.Storage.Disk;

// Lines are kept by JSON path, so a wrong value can be reported where it stands.
internal sealed record YamlText(JsonNode? Root, IReadOnlyDictionary<string, int> Lines)
{
    public int? LineOf(string? path)
    {
        for (var at = path; at is { Length: > 0 }; at = at.LastIndexOfAny(['.', '[']) is > 0 and var end ? at[..end] : null)
        {
            if (this.Lines.TryGetValue(at, out var line))
            {
                return line;
            }
        }

        return null;
    }
}
