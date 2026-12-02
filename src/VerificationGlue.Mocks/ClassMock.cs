using System;
using System.ComponentModel;
using System.Text;

namespace VerificationGlue.Mocks;

/// <summary>Helpers for the <c>Construct</c> method of a generated class mock. Generated code calls them.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class ClassMock
{
    [ThreadStatic]
    private static MockOptions? t_options;

    /// <summary>
    /// Holds <paramref name="options"/> for the adapter of the class mock this thread constructs next.
    /// The adapter is a field initializer, which runs before the base constructor, so the options apply
    /// to the virtual calls that constructor makes.
    /// </summary>
    public static void BeginConstruction(MockOptions options) => t_options = options;

    /// <summary>Drops options that no adapter took, such as when a constructor argument conversion failed.</summary>
    public static void EndConstruction() => t_options = null;

    /// <summary>Takes the options <see cref="BeginConstruction"/> held, so a mock the base constructor creates does not get them.</summary>
    internal static MockOptions TakeOptions()
    {
        var options = t_options ?? MockOptions.None;
        t_options = null;
        return options;
    }

    /// <summary>True when <paramref name="value"/> can be passed for a parameter of type <typeparamref name="T"/>: it is a <typeparamref name="T"/>, or it is null and <typeparamref name="T"/> takes null.</summary>
    public static bool Fits<T>(object? value) => value is T || (value is null && default(T) is null);

    /// <summary>The value of a constructor argument that <see cref="Fits{T}"/> accepted.</summary>
    public static T Argument<T>(object? value) => value is T typed ? typed : default!;

    /// <summary>The exception for constructor arguments that no constructor, or more than one, takes.</summary>
    /// <param name="typeName">The mocked class.</param>
    /// <param name="arguments">The arguments passed to <c>Mock.Of&lt;T&gt;()</c>.</param>
    /// <param name="matches">The number of constructors that take the arguments.</param>
    /// <param name="constructors">The signature of each constructor the mock can call.</param>
    public static ArgumentException Mismatch(string typeName, object?[] arguments, int matches, string[] constructors)
    {
        var message = new StringBuilder();
        message.Append(matches == 0 ? "No constructor of " : "More than one constructor of ")
            .Append(typeName).Append(" takes the arguments (");
        for (var i = 0; i < arguments.Length; i++)
        {
            message.Append(i == 0 ? "" : ", ").Append(arguments[i]?.GetType().ToString() ?? "null");
        }

        message.Append(").");
        if (matches > 1)
        {
            message.Append(" A cast does not pick one, because Mock.Of<T>() receives each argument as object. Pass values that only one constructor takes.");
        }

        message.Append(" Each argument must be an instance of its parameter's type, or null for a parameter that takes null.");
        message.Append(" The constructors are:");
        foreach (var constructor in constructors)
        {
            message.Append("\n  ").Append(constructor);
        }

        return new ArgumentException(message.ToString(), "constructorArguments");
    }
}
