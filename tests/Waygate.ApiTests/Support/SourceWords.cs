using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Waygate.ApiTests.Support;

// Reads the source to find every wording people get to see.
internal static class SourceWords
{
    private static readonly string[] Speakers = ["RuleException", "UnreadableFileException", "Log", "Say", "Throw", "AddIf", "Rejected", "Refused", "SubmitResponse", "Failed"];

    private static readonly string[] SpeakingFiles = ["ActionMenu.cs", "BasicActions.cs", "VersionNotice.cs", "AiErrors.cs", "WaygateYaml.cs"];

    private static readonly string[] SpeakingProperties = ["Question", "LastError", "Problem", "TunnelProblem"];

    public static IReadOnlyCollection<string> OfTheApp() =>
    [
        .. Trees("src/Waygate.App")
            .SelectMany(t => t.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            .Where(i => i.Expression.ToString() is "Tr" or "Words.Tr" && i.ArgumentList.Arguments.Count == 1)
            .SelectMany(i => Literals(i.ArgumentList.Arguments[0].Expression))
            .Select(l => Text(l, "{0}"))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    // Every hole is filled with a number, so the sentences look like finished ones.
    public static IReadOnlyCollection<string> OfTheTable() =>
    [
        .. Trees("src/Waygate.Core").Concat(Trees("src/Waygate.Infrastructure")).Concat(Trees("src/Waygate.App"))
            .SelectMany(Spoken)
            .Select(l => Text(l, "7"))
            .Where(t => t.Any(char.IsLetter))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    private static IEnumerable<ExpressionSyntax> Spoken(SyntaxTree tree)
    {
        var nodes = tree.GetRoot().DescendantNodes();
        if (SpeakingFiles.Contains(Path.GetFileName(tree.FilePath)))
        {
            return nodes.Where(n => IsText(n) && !n.Ancestors().Any(a => a is InterpolationSyntax or ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "Contains" } } })).Cast<ExpressionSyntax>().Where(e => Text(e, "7").Contains(' ', StringComparison.Ordinal));
        }

        var said = nodes.Where(n => Speakers.Contains(n switch
        {
            ObjectCreationExpressionSyntax made => made.Type.ToString(),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } => member.Name.Identifier.Text,
            InvocationExpressionSyntax { Expression: IdentifierNameSyntax name } => name.Identifier.Text,
            _ => string.Empty,
        })).SelectMany(n => n.ChildNodes().OfType<ArgumentListSyntax>()).SelectMany(a => a.Arguments).Select(a => a.Expression);
        var set = nodes.OfType<AssignmentExpressionSyntax>().Where(a => SpeakingProperties.Contains(a.Left.ToString().Split('.')[^1])).Select(a => a.Right);
        return said.Concat(set).SelectMany(Literals);
    }

    private static IEnumerable<SyntaxTree> Trees(string folder) =>
        Directory.EnumerateFiles(Path.Combine(Root(), folder), "*.cs", SearchOption.AllDirectories).Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), path: f));

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "Waygate.slnx")))
        {
            folder = folder.Parent;
        }

        return folder.FullName;
    }

    private static bool IsText(SyntaxNode node) => node is InterpolatedStringExpressionSyntax || node.IsKind(SyntaxKind.StringLiteralExpression);

    private static IEnumerable<ExpressionSyntax> Literals(ExpressionSyntax expression) => expression switch
    {
        _ when IsText(expression) => [expression],
        ConditionalExpressionSyntax choice => Literals(choice.WhenTrue).Concat(Literals(choice.WhenFalse)),
        BinaryExpressionSyntax joined => Literals(joined.Left).Concat(Literals(joined.Right)),
        SwitchExpressionSyntax cases => cases.Arms.SelectMany(a => Literals(a.Expression)),
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "Create" } } made => Literals(made.ArgumentList.Arguments[^1].Expression),
        _ => [],
    };

    private static string Text(ExpressionSyntax expression, string hole)
    {
        if (expression is not InterpolatedStringExpressionSyntax interpolated)
        {
            return ((LiteralExpressionSyntax)expression).Token.ValueText;
        }

        var text = new StringBuilder();
        var index = 0;
        foreach (var part in interpolated.Contents)
        {
            text.Append(part switch
            {
                InterpolatedStringTextSyntax words => words.TextToken.ValueText,
                InterpolationSyntax { Expression: InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "Number" } } } => " (7)",
                _ => hole.Replace("0", $"{index++}", StringComparison.Ordinal),
            });
        }

        return text.ToString();
    }
}
