using System.Text.Json.Nodes;

namespace Waygate.Infrastructure.Storage.Disk;

internal sealed record ParsedFile(string Path, FileStamp Stamp, Type Type, YamlText Text)
{
    public JsonObject Fields => (JsonObject)this.Text.Root!;

    // Something was filled in that the file does not contain yet.
    public bool IsCompleted { get; set; }
}
