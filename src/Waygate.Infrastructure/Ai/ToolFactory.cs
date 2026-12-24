using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.AI;
using Waygate.Core;

namespace Waygate.Infrastructure.Ai;

internal static class ToolFactory
{
    private static readonly JsonSerializerOptions Json = new(WaygateJson.Options) { TypeInfoResolver = new DefaultJsonTypeInfoResolver(), RespectNullableAnnotations = true };

    public static AIFunction Create(Delegate method, string name, string description) => AIFunctionFactory.Create(method, new AIFunctionFactoryOptions
    {
        Name = name,
        Description = description,
        SerializerOptions = Json,

        // Otherwise text arrives as a quoted JSON string with escaped line breaks.
        MarshalResult = (result, _, _) => ValueTask.FromResult(result),
        ExcludeResultSchema = true,
    });
}
