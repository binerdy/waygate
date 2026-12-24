using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;

namespace Waygate.Core.Table;

// A modified client can send anything JSON can express; the hub stores none of it unless the types would allow it.
internal static class PlayerInput
{
    private const int MaxText = 50_000;
    private const int MaxTotalText = 200_000;
    private const int MaxItems = 1_000;

    private static readonly ConcurrentDictionary<Type, IReadOnlyList<(PropertyInfo Property, bool MayBeNull)>> Shapes = new();

    public static void Require(Command command)
    {
        var textLeft = MaxTotalText;
        Check(command, false, ref textLeft);
    }

    public static string RequireId(string id) =>
        id.Length is > 0 and <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? id : throw Damaged();

    private static RuleException Damaged() => new("This could not be read. Please try again.");

    private static void Check(object? value, bool mayBeNull, ref int textLeft)
    {
        switch (value)
        {
            case null when mayBeNull:
                break;
            case null:
                throw Damaged();
            case string text:
                textLeft -= text.Length;
                if (text.Length > MaxText || textLeft < 0)
                {
                    throw new RuleException("This text is too long.");
                }

                break;
            case Enum choice when !Enum.IsDefined(choice.GetType(), choice):
                throw Damaged();
            case IDictionary pairs:
                CheckAll(pairs.Keys, ref textLeft);
                CheckAll(pairs.Values, ref textLeft);
                break;
            case IEnumerable items:
                CheckAll(items, ref textLeft);
                break;
            default:
                foreach (var (property, isOptional) in Shapes.GetOrAdd(value.GetType(), ShapeOf))
                {
                    Check(property.GetValue(value), isOptional, ref textLeft);
                }

                break;
        }
    }

    private static void CheckAll(IEnumerable items, ref int textLeft)
    {
        var count = 0;
        foreach (var item in items)
        {
            if (++count > MaxItems)
            {
                throw new RuleException("This list is too long.");
            }

            Check(item, false, ref textLeft);
        }
    }

    private static List<(PropertyInfo Property, bool MayBeNull)> ShapeOf(Type type)
    {
        if (type.IsEnum || type.Assembly != typeof(Command).Assembly)
        {
            return [];
        }

        var nullability = new NullabilityInfoContext();
        return [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite).Select(p => (p, nullability.Create(p).WriteState == NullabilityState.Nullable))];
    }
}
