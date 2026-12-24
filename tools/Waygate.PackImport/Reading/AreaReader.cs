using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Reading;

internal static partial class AreaReader
{
    public static (ActionArea Area, bool IsAroundSelf)? Read(string text)
    {
        var sized = Sized().Match(text);
        var within = Within().Match(text);
        if (sized.Success && !(within.Success && within.Index < sized.Index && within.Value.EndsWith("of you", StringComparison.OrdinalIgnoreCase)))
        {
            var feet = Markup.Names.Number(sized.Groups["feet"].Value) ?? 5;
            var shape = Shape(sized.Groups["shape"].Value);
            var size = shape == AreaShape.Sphere && sized.Groups["shape"].Value.Contains("diameter", StringComparison.OrdinalIgnoreCase) ? feet / 2 : feet;
            return (new ActionArea(shape, size), shape is AreaShape.Cone or AreaShape.Line || AroundSelf().IsMatch(text));
        }

        var line = Line().Match(text);
        if (line.Success)
        {
            return (new ActionArea(AreaShape.Line, Markup.Names.Number(line.Groups["feet"].Value) ?? 30), true);
        }

        return within.Success ? (new ActionArea(AreaShape.Sphere, Markup.Names.Number(within.Groups["feet"].Value) ?? 5), true) : null;
    }

    private static AreaShape Shape(string word) => word.Lowered() switch
    {
        "cone" => AreaShape.Cone,
        "cube" or "square" => AreaShape.Cube,
        var text when text.Contains("line", StringComparison.Ordinal) || text.StartsWith("long", StringComparison.Ordinal) => AreaShape.Line,
        _ => AreaShape.Sphere,
    };

    [GeneratedRegex(@"\b(?<feet>\d+)[\s-]*(?:(?:foot|feet|ft\.?)[\s-]+|(?=radius))(?:in )?(?<shape>cone|cube|square|line|long line|long,? [\w\s,-]{0,30}?line|radius|diameter|sphere)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Sized();

    [GeneratedRegex(@"\bline\b[^.]{0,60}?\b(?<feet>\d+)[\s-]*(?:feet|foot|ft\.?)[\s-]*(?:long|in length)|\b(?<feet>\d+)[\s-]*(?:feet|foot|ft\.?)[\s-]*(?:long)[^.]{0,60}?\bline\b", RegexOptions.IgnoreCase)]
    private static partial Regex Line();

    [GeneratedRegex(@"\b(?:each|every|all|any)\b(?: \w+){0,4}? (?:creatures?|enem(?:y|ies)|targets?|humanoids?)(?: of (?:your|its|the \w+'s) choice)?(?: (?:that is|that are|who is|in|that isn't a \w+))?[^.]{0,30}? within (?<feet>\d+) (?:feet|ft)(?: of you\b)?", RegexOptions.IgnoreCase)]
    private static partial Regex Within();

    [GeneratedRegex(@"cente?red on (?:you|yourself|the caster|it|itself|the (?!point|target|chosen)\w+)|radius (?:around|of) (?:you|the caster|it\b|itself)|around (?:you|itself)\b|within \d+ feet of (?:you|it)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AroundSelf();
}
