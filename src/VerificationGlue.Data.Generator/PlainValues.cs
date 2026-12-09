using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace VerificationGlue.Data.Generator;

/// <summary>
/// The types a plan fills with a plain draw over the type's range, until the patterns of step 4 of the delivery in
/// docs/design/generated-data.md pick values by name. Each is a method of the generated <c>Values</c> class.
/// </summary>
internal static class PlainValues
{
    private const string Source = "context.Source";

    /// <summary>The body of each method, keyed by its name, which is the type's name in <c>System</c>.</summary>
    private static readonly Dictionary<string, (string Type, string Body)> Methods = new()
    {
        ["Boolean"] = ("bool", $"{Source}.Bool()"),
        ["Byte"] = ("byte", $"(byte){Source}.Int(byte.MinValue, byte.MaxValue)"),
        ["SByte"] = ("sbyte", $"(sbyte){Source}.Int(sbyte.MinValue, sbyte.MaxValue)"),
        ["Int16"] = ("short", $"(short){Source}.Int(short.MinValue, short.MaxValue)"),
        ["UInt16"] = ("ushort", $"(ushort){Source}.Int(ushort.MinValue, ushort.MaxValue)"),
        ["Int32"] = ("int", $"{Source}.Int(int.MinValue, int.MaxValue)"),
        ["UInt32"] = ("uint", $"(uint){Source}.Long(uint.MinValue, uint.MaxValue)"),
        ["Int64"] = ("long", $"{Source}.Long(long.MinValue, long.MaxValue)"),
        ["UInt64"] = ("ulong", $"unchecked((ulong){Source}.Long(long.MinValue, long.MaxValue))"),
        ["Single"] = ("float", $"(float){Source}.Double(float.MinValue, float.MaxValue)"),
        ["Double"] = ("double", $"{Source}.Double(double.MinValue, double.MaxValue)"),
        ["Decimal"] = ("decimal", $"{Source}.Decimal(-(decimal.MaxValue / 100m), decimal.MaxValue / 100m, 2)"),
        ["Char"] = ("char", $"(char){Source}.Int(' ', '~')"),
        ["String"] = ("string", $"{Source}.String(1, 20, CharSet.LettersAndDigits)"),
        ["DateTime"] = ("global::System.DateTime", $"{Source}.DateTime(global::System.DateTime.MinValue, global::System.DateTime.MaxValue)"),
        ["DateTimeOffset"] = ("global::System.DateTimeOffset", $"new global::System.DateTimeOffset({Source}.Long(global::System.DateTime.MinValue.Ticks, global::System.DateTime.MaxValue.Ticks), global::System.TimeSpan.Zero)"),
        ["TimeSpan"] = ("global::System.TimeSpan", $"new global::System.TimeSpan({Source}.Long(global::System.TimeSpan.MinValue.Ticks, global::System.TimeSpan.MaxValue.Ticks))"),
        ["DateOnly"] = ("global::System.DateOnly", $"global::System.DateOnly.FromDayNumber({Source}.Int(global::System.DateOnly.MinValue.DayNumber, global::System.DateOnly.MaxValue.DayNumber))"),
        ["TimeOnly"] = ("global::System.TimeOnly", $"new global::System.TimeOnly({Source}.Long(global::System.TimeOnly.MinValue.Ticks, global::System.TimeOnly.MaxValue.Ticks))"),
        ["Guid"] = ("global::System.Guid", $"{Source}.Guid()"),
    };

    /// <summary>The name of the <c>Values</c> method that draws <paramref name="type"/>, or null when no plain draw fills it.</summary>
    public static string? MethodOf(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol { ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }, Arity: 0, ContainingType: null } named)
        {
            return null;
        }

        return Methods.ContainsKey(named.Name) ? named.Name : null;
    }

    /// <summary>The <c>Values</c> method of <paramref name="name"/>.</summary>
    public static string Declaration(string name)
    {
        var (type, body) = Methods[name];
        return $"public static {type} {name}(GenerateContext context) => {body};";
    }
}
