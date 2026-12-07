using System.Collections;
using System.Globalization;
using System.Reflection;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>Every field of a <c>TestDescriptor</c> as text, and the fields that differ between two registrations.</summary>
internal static class DescriptorFields
{
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>Each property of <paramref name="descriptor"/>, public or not, by name.</summary>
    public static SortedDictionary<string, string> Of(object descriptor) =>
        new(Properties(descriptor, Instance).ToDictionary(property => property.Name, property => Value(descriptor, property, 0)), StringComparer.Ordinal);

    /// <summary>
    /// One line for each test that only one registration has, and one for each field of a test that differs
    /// between them. Each line names the test's ID and the field.
    /// </summary>
    public static List<string> Differences(string expectedName, IReadOnlyList<object> expected, string actualName, IReadOnlyList<object> actual)
    {
        var expectedTests = Tests(expected);
        var actualTests = Tests(actual);
        var differences = new List<string>();
        differences.AddRange(expectedTests.Keys.Except(actualTests.Keys).Select(uid => $"{uid}: only the {expectedName} shape registers it"));
        differences.AddRange(actualTests.Keys.Except(expectedTests.Keys).Select(uid => $"{uid}: only the {actualName} shape registers it"));

        foreach (var (uid, fields) in expectedTests.Where(test => actualTests.ContainsKey(test.Key)))
        {
            var other = actualTests[uid];
            foreach (var field in fields.Keys.Union(other.Keys).Order(StringComparer.Ordinal))
            {
                var value = fields.GetValueOrDefault(field, "missing");
                var otherValue = other.GetValueOrDefault(field, "missing");
                if (value != otherValue)
                {
                    differences.Add($"{uid}: {field} is {value} in the {expectedName} shape and {otherValue} in the {actualName} shape");
                }
            }
        }

        if (differences.Count == 0 && !expectedTests.Keys.SequenceEqual(actualTests.Keys))
        {
            differences.Add($"The {expectedName} and {actualName} shapes register the same tests in a different order");
        }

        return differences;
    }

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

    private static Dictionary<string, SortedDictionary<string, string>> Tests(IReadOnlyList<object> descriptors)
    {
        var tests = new Dictionary<string, SortedDictionary<string, string>>();
        foreach (var descriptor in descriptors)
        {
            var fields = Of(descriptor);
            var uid = (string)descriptor.GetType().GetProperty("Uid")!.GetValue(descriptor)!;
            Assert.True(tests.TryAdd(uid, fields), $"{uid} is registered twice.");
        }

        return tests;
    }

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
