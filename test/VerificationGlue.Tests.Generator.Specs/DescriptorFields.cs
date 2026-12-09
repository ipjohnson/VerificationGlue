using System.Collections;
using System.Globalization;
using System.Reflection;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>Every field of a <c>TestDescriptor</c> as text.</summary>
internal static class DescriptorFields
{
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>Each property of <paramref name="descriptor"/>, public or not, by name.</summary>
    public static SortedDictionary<string, string> Of(object descriptor) =>
        new(Properties(descriptor, Instance).ToDictionary(property => property.Name, property => Value(descriptor, property, 0)), StringComparer.Ordinal);

    /// <summary>
    /// A value as text. A function that creates attributes is called, and any other delegate is written as
    /// present. A runtime type is written with each of its properties, and an attribute with its public ones.
    /// An exception is written as its type and message, because its stack names the generated code.
    /// </summary>
    public static string Text(object? value, int depth) => value switch
    {
        null => "null",
        string text => "\"" + text + "\"",
        Type type => "typeof(" + type.FullName + ")",
        Exception exception => exception.GetType().FullName + "(\"" + exception.Message + "\")",
        Func<IReadOnlyList<Attribute>> create => Text(create(), depth),
        Delegate => "delegate",
        Attribute attribute => attribute.GetType().FullName + Fields(attribute, BindingFlags.Public | BindingFlags.Instance, depth),
        IEnumerable items => "[" + string.Join(", ", items.Cast<object?>().Select(item => Text(item, depth))) + "]",
        _ when value.GetType().Namespace == "VerificationGlue.Tests" && !value.GetType().IsEnum && depth < 3 =>
            value.GetType().Name + Fields(value, Instance, depth),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
    };

    private static string Fields(object value, BindingFlags flags, int depth) =>
        "{ " + string.Join(", ", Properties(value, flags).Select(property => property.Name + " = " + Value(value, property, depth + 1))) + " }";

    private static IEnumerable<PropertyInfo> Properties(object value, BindingFlags flags) =>
        value.GetType().GetProperties(flags)
            .Where(property => property.GetIndexParameters().Length == 0 && property.Name != "TypeId")
            .OrderBy(property => property.Name, StringComparer.Ordinal);

    private static string Value(object owner, PropertyInfo property, int depth)
    {
        try
        {
            return Text(property.GetValue(owner), depth);
        }
        catch (Exception exception)
        {
            return "throws " + Text(exception is TargetInvocationException { InnerException: { } inner } ? inner : exception, depth);
        }
    }
}
