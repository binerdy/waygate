using System.Text.Json;

namespace Waygate.PackImport.Wizard;

internal sealed record CompendiumEntry(string Title, FrontMatter Meta, string Body, JsonElement Data);
