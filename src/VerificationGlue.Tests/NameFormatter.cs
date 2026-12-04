using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VerificationGlue.Tests;

/// <summary>
/// Writes the display name of a test. <c>[NameFormatter&lt;T&gt;]</c> names the formatter. The display
/// name is only what a test explorer shows. The test ID does not depend on it.
/// </summary>
public interface ITestNameFormatter
{
    /// <summary>The display name of the test that <paramref name="context"/> describes.</summary>
    /// <param name="context">The test method and its row values.</param>
    static abstract string Format(in TestNameContext context);
}

/// <summary>
/// What a name formatter knows about a test: its method, its parameters and its row values, and the constructor's
/// parameters and the class row values when its class has class rows.
/// </summary>
public readonly struct TestNameContext
{
    private readonly IReadOnlyList<string>? _methodTypeArguments;

    /// <summary>Creates a context for a test whose class has no class rows.</summary>
    /// <param name="typeName">The full name of the test class, with <c>+</c> between nested types.</param>
    /// <param name="methodName">The test method's name.</param>
    /// <param name="parameters">The parameters of the test method.</param>
    /// <param name="arguments">The row values, or an empty list when the test has no rows.</param>
    public TestNameContext(string typeName, string methodName, IReadOnlyList<TestParameter> parameters, IReadOnlyList<object?> arguments)
        : this(typeName, methodName, parameters, arguments, [], [], null)
    {
    }

    /// <summary>Creates a context.</summary>
    /// <param name="typeName">The full name of the test class, with <c>+</c> between nested types.</param>
    /// <param name="methodName">The test method's name.</param>
    /// <param name="parameters">The parameters of the test method.</param>
    /// <param name="arguments">The row values, or an empty list when the test has no rows.</param>
    /// <param name="constructorParameters">The parameters of the constructor that the runner calls.</param>
    /// <param name="classArguments">The class row values, or an empty list when the class has no class rows.</param>
    /// <param name="classDisplayName">The class row's <c>DisplayName</c>, or null.</param>
    public TestNameContext(
        string typeName,
        string methodName,
        IReadOnlyList<TestParameter> parameters,
        IReadOnlyList<object?> arguments,
        IReadOnlyList<TestParameter> constructorParameters,
        IReadOnlyList<object?> classArguments,
        string? classDisplayName)
        : this(typeName, methodName, parameters, arguments, constructorParameters, classArguments, classDisplayName, [])
    {
    }

    /// <summary>Creates a context for a test that may be a closed form of a generic method.</summary>
    /// <param name="typeName">The full name of the test class, with <c>+</c> between nested types.</param>
    /// <param name="methodName">The test method's name.</param>
    /// <param name="parameters">The parameters of the test method.</param>
    /// <param name="arguments">The row values, or an empty list when the test has no rows.</param>
    /// <param name="constructorParameters">The parameters of the constructor that the runner calls.</param>
    /// <param name="classArguments">The class row values, or an empty list when the class has no class rows.</param>
    /// <param name="classDisplayName">The class row's <c>DisplayName</c>, or null.</param>
    /// <param name="methodTypeArguments">The type arguments of a generic method, such as <c>Int32</c>, or an empty list.</param>
    public TestNameContext(
        string typeName,
        string methodName,
        IReadOnlyList<TestParameter> parameters,
        IReadOnlyList<object?> arguments,
        IReadOnlyList<TestParameter> constructorParameters,
        IReadOnlyList<object?> classArguments,
        string? classDisplayName,
        IReadOnlyList<string> methodTypeArguments)
    {
        TypeName = typeName;
        MethodName = methodName;
        Parameters = parameters;
        Arguments = arguments;
        ConstructorParameters = constructorParameters;
        ClassArguments = classArguments;
        ClassDisplayName = classDisplayName;
        _methodTypeArguments = methodTypeArguments;
    }

    /// <summary>The full name of the test class, with <c>+</c> between nested types.</summary>
    public string TypeName { get; }

    /// <summary>The test method's name.</summary>
    public string MethodName { get; }

    /// <summary>
    /// The type arguments of a generic test method, each written without its namespace in C# form, such as
    /// <c>Int32</c> or <c>List&lt;Int32&gt;</c>. Empty for a method that is not generic. Each set of type arguments
    /// has its own test ID, so a formatter that leaves these out can give two tests the same display name.
    /// </summary>
    public IReadOnlyList<string> MethodTypeArguments => _methodTypeArguments ?? [];

    /// <summary>The parameters of the test method.</summary>
    public IReadOnlyList<TestParameter> Parameters { get; }

    /// <summary>
    /// The row values, which go to the first parameters in order. Empty when the test has no rows.
    /// </summary>
    public IReadOnlyList<object?> Arguments { get; }

    /// <summary>The parameters of the constructor that the runner calls. Empty for a static test.</summary>
    public IReadOnlyList<TestParameter> ConstructorParameters { get; }

    /// <summary>
    /// The class row values, which go to the first constructor parameters in order. Empty when the class has no
    /// class rows. Two class rows have different test IDs, so a formatter that leaves these out gives their tests
    /// the same display name and nothing else.
    /// </summary>
    public IReadOnlyList<object?> ClassArguments { get; }

    /// <summary>The class row's <c>DisplayName</c>, or null when it has none.</summary>
    public string? ClassDisplayName { get; }
}

/// <summary>The base of <see cref="NameFormatterAttribute{T}"/>.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public abstract class NameFormatterAttribute : Attribute
{
    private protected NameFormatterAttribute()
    {
    }
}

/// <summary>
/// Writes the display names of these tests with <typeparamref name="T"/>. The generator uses the
/// narrowest one: the method's, then the class's, then the assembly's.
/// </summary>
/// <typeparam name="T">The formatter.</typeparam>
public class NameFormatterAttribute<T> : NameFormatterAttribute
    where T : ITestNameFormatter
{
}

/// <summary>
/// The display name when no <c>[NameFormatter&lt;T&gt;]</c> applies: the method name, followed by each row
/// value with its parameter name, such as <c>Totals(qty: 2, price: 10)</c>. A generic method's type arguments
/// follow its name, such as <c>Swap&lt;Int32&gt;(left: 1, right: 2)</c>. A class row follows in square
/// brackets, such as <c>Totals(qty: 2, price: 10) [database: "SqlServer"]</c>.
/// </summary>
public sealed class DefaultNameFormatter : ITestNameFormatter
{
    /// <inheritdoc/>
    public static string Format(in TestNameContext context)
    {
        var text = new StringBuilder(context.MethodName);
        if (context.MethodTypeArguments.Count > 0)
        {
            text.Append('<').Append(string.Join(", ", context.MethodTypeArguments)).Append('>');
        }

        if (context.Arguments.Count > 0)
        {
            text.Append('(');
            AppendValues(text, context.Parameters, context.Arguments);
            text.Append(')');
        }

        return text.Append(FormatClassRow(context)).ToString();
    }

    /// <summary>
    /// The class row as the default name writes it after the method part: a space and, in square brackets, the class
    /// row's <c>DisplayName</c> or each value with its constructor parameter name. Empty when the class has no class rows.
    /// </summary>
    /// <param name="context">The test.</param>
    public static string FormatClassRow(in TestNameContext context)
    {
        if (context.ClassDisplayName is { } name)
        {
            return " [" + name + "]";
        }

        if (context.ClassArguments is not { Count: > 0 } arguments)
        {
            return "";
        }

        var text = new StringBuilder(" [");
        AppendValues(text, context.ConstructorParameters, arguments);
        return text.Append(']').ToString();
    }

    private static void AppendValues(StringBuilder text, IReadOnlyList<TestParameter> parameters, IReadOnlyList<object?> arguments)
    {
        for (var i = 0; i < arguments.Count; i++)
        {
            if (i > 0)
            {
                text.Append(", ");
            }

            if (i < parameters.Count)
            {
                text.Append(parameters[i].Name).Append(": ");
            }

            text.Append(FormatValue(arguments[i]));
        }
    }

    /// <summary>
    /// A row value as the default name writes it: strings and characters in quotes, enums with their
    /// type name, numbers in the invariant culture, and arrays in brackets.
    /// </summary>
    /// <param name="value">The value.</param>
    public static string FormatValue(object? value) => value switch
    {
        null => "null",
        string text => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"",
        char character => "'" + (character is '\'' or '\\' ? "\\" : "") + character + "'",
        bool flag => flag ? "true" : "false",
        Enum member => member.GetType().Name + "." + member,
        Type type => "typeof(" + type.Name + ")",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable items => "[" + string.Join(", ", Items(items)) + "]",
        _ => value.ToString() ?? "",
    };

    private static IEnumerable<string> Items(IEnumerable items)
    {
        foreach (var item in items)
        {
            yield return FormatValue(item);
        }
    }
}
