using System.Reflection;
using Waygate.Core.Rules;
using Waygate.Infrastructure.Packs;

namespace Waygate.ApiTests.Support;

internal static class Repository
{
    public static string Root { get; } = typeof(Repository).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == nameof(Repository)).Value!;

    public static RulePack BasePack { get; } = RulePackFolder.LoadAsync(Path.Combine(Root, "packs", "base")).GetAwaiter().GetResult();
}
