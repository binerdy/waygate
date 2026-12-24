using System.Text.Json.Nodes;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;

namespace Waygate.Infrastructure.Storage.Disk;

// Lets people write a name wherever a file expects an id.
internal sealed class NameIndex
{
    private static readonly HashSet<string> References = ["parentId", "targetId", "mapId", "pictureId", "pictureIds", "entryId", "portraitId", "characterId", "characterIds", "memberId"];

    private readonly HashSet<string> ids = [];
    private readonly Dictionary<string, string?> names = [with(StringComparer.CurrentCultureIgnoreCase)];

    public void Add(string id, string? name)
    {
        if (this.ids.Add(id) && name is { Length: > 0 })
        {
            this.names[name] = this.names.ContainsKey(name) ? null : id;
        }
    }

    public void Add(Document document) => this.Add(document.Id, DocumentPlace.NameOf(document));

    public string IdOf(string text) => this.ids.Contains(text) ? text : this.names.GetValueOrDefault(text) ?? text;

    public bool Resolve(JsonNode? node)
    {
        var isChanged = false;
        switch (node)
        {
            case JsonObject map:
                foreach (var (key, value) in map.ToList())
                {
                    if (References.Contains(key) && value is JsonArray list)
                    {
                        foreach (var index in Enumerable.Range(0, list.Count).Where(i => Text(list[i]) is not null))
                        {
                            isChanged |= Set(this.IdOf(Text(list[index])!), Text(list[index])!, id => list[index] = id);
                        }
                    }
                    else if (Text(value) is { } text)
                    {
                        isChanged |= Set(References.Contains(key) ? this.IdOf(text) : this.Link(text), text, id => map[key] = id);
                    }
                    else
                    {
                        isChanged |= this.Resolve(value);
                    }
                }

                break;
            case JsonArray items:
                foreach (var item in items)
                {
                    isChanged |= this.Resolve(item);
                }

                break;
        }

        return isChanged;
    }

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static bool Set(string wanted, string known, Action<string> set)
    {
        if (wanted == known)
        {
            return false;
        }

        set(wanted);
        return true;
    }

    private string Link(string text)
    {
        if (!text.Contains("@[", StringComparison.Ordinal))
        {
            return text;
        }

        var isComplete = true;
        var linked = ReferenceText.FromEditable(text, name =>
        {
            var id = this.names.GetValueOrDefault(name);
            isComplete &= id is not null;
            return id;
        });
        return isComplete ? linked : text;
    }
}
