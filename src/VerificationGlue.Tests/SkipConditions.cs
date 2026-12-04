using System;
using System.Runtime.CompilerServices;

namespace VerificationGlue.Tests;

// Each shipped condition has static or instance members that take nothing, so the runner asks
// [SkipWhen<T>] before it creates any scope. The explicit ISkipCondition members serve Skip.When<T>().

/// <summary>True on Windows. <c>[SkipWhen&lt;OnWindows&gt;]</c> skips there, and <c>[SkipWhen&lt;Not&lt;OnWindows&gt;&gt;]</c> everywhere else.</summary>
public sealed class OnWindows : ISkipCondition
{
    /// <summary>True on Windows.</summary>
    public static bool Skip => OperatingSystem.IsWindows();

    /// <summary>The reason when <see cref="Skip"/> is true.</summary>
    public static string Description => "Skipped on Windows.";

    bool ISkipCondition.Skip(TestContext context) => Skip;

    string ISkipCondition.Description(TestContext context) => Description;
}

/// <summary>True on Linux. <c>[SkipWhen&lt;OnLinux&gt;]</c> skips there, and <c>[SkipWhen&lt;Not&lt;OnLinux&gt;&gt;]</c> everywhere else.</summary>
public sealed class OnLinux : ISkipCondition
{
    /// <summary>True on Linux.</summary>
    public static bool Skip => OperatingSystem.IsLinux();

    /// <summary>The reason when <see cref="Skip"/> is true.</summary>
    public static string Description => "Skipped on Linux.";

    bool ISkipCondition.Skip(TestContext context) => Skip;

    string ISkipCondition.Description(TestContext context) => Description;
}

/// <summary>True on macOS. <c>[SkipWhen&lt;OnMacOS&gt;]</c> skips there, and <c>[SkipWhen&lt;Not&lt;OnMacOS&gt;&gt;]</c> everywhere else.</summary>
public sealed class OnMacOS : ISkipCondition
{
    /// <summary>True on macOS.</summary>
    public static bool Skip => OperatingSystem.IsMacOS();

    /// <summary>The reason when <see cref="Skip"/> is true.</summary>
    public static string Description => "Skipped on macOS.";

    bool ISkipCondition.Skip(TestContext context) => Skip;

    string ISkipCondition.Description(TestContext context) => Description;
}

/// <summary>
/// True in a Native AOT binary, where <see cref="RuntimeFeature.IsDynamicCodeSupported"/> is false.
/// <c>[SkipWhen&lt;NativeAot&gt;]</c> skips a test that needs the JIT.
/// </summary>
public sealed class NativeAot : ISkipCondition
{
    /// <summary>True when the process cannot compile code at run time.</summary>
    public static bool Skip => !RuntimeFeature.IsDynamicCodeSupported;

    /// <summary>The reason when <see cref="Skip"/> is true.</summary>
    public static string Description => "Skipped under Native AOT.";

    bool ISkipCondition.Skip(TestContext context) => Skip;

    string ISkipCondition.Description(TestContext context) => Description;
}

/// <summary>
/// True when the environment variable <paramref name="variable"/> is set and not empty, or, when
/// <paramref name="value"/> is given, when it equals <paramref name="value"/>. Derive a condition from it
/// in one line, such as <c>public sealed class HasDockerHost() : EnvironmentVariableCondition("DOCKER_HOST");</c>,
/// and skip when the variable is missing with <c>[SkipWhen&lt;Not&lt;HasDockerHost&gt;&gt;]</c>.
/// </summary>
/// <param name="variable">The environment variable's name.</param>
/// <param name="value">The value the variable must have, compared with ordinal case, or null for any value that is not empty.</param>
public abstract class EnvironmentVariableCondition(string variable, string? value = null) : ISkipCondition
{
    /// <summary>The environment variable's name.</summary>
    public string Variable { get; } = variable ?? throw new ArgumentNullException(nameof(variable));

    /// <summary>The value the variable must have, or null for any value that is not empty.</summary>
    public string? Value { get; } = value;

    /// <summary>True when the variable is set and not empty, or equals <see cref="Value"/> when it is given.</summary>
    public bool Skip =>
        Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } actual &&
        (Value is null || string.Equals(actual, Value, StringComparison.Ordinal));

    /// <summary>The reason when <see cref="Skip"/> is true.</summary>
    public string Description => Value is null ? $"Skipped because {Variable} is set." : $"Skipped because {Variable} is '{Value}'.";

    bool ISkipCondition.Skip(TestContext context) => Skip;

    string ISkipCondition.Description(TestContext context) => Description;
}

/// <summary>
/// True when the run parameter <paramref name="name"/> from <c>--test-parameter</c> is set and not empty, or,
/// when <paramref name="value"/> is given, when it equals <paramref name="value"/>. Derive a condition from it
/// in one line, such as <c>public sealed class InEurope() : RunParameterCondition("region", "eu");</c>, and
/// skip unless the run targets Europe with <c>[SkipWhen&lt;Not&lt;InEurope&gt;&gt;]</c>. It reads
/// <see cref="TestRun.Parameters"/> and never an environment variable.
/// </summary>
/// <param name="name">The run parameter's key, compared with ordinal case.</param>
/// <param name="value">The value the parameter must have, compared with ordinal case, or null for any value that is not empty.</param>
public abstract class RunParameterCondition(string name, string? value = null) : ISkipCondition
{
    /// <summary>The run parameter's key.</summary>
    public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));

    /// <summary>The value the parameter must have, or null for any value that is not empty.</summary>
    public string? Value { get; } = value;

    /// <summary>True when the parameter is set and not empty, or equals <see cref="Value"/> when it is given.</summary>
    public bool Skip =>
        TestRun.Parameters.TryGetValue(Name, out var actual) && actual.Length > 0 &&
        (Value is null || string.Equals(actual, Value, StringComparison.Ordinal));

    /// <summary>The reason when <see cref="Skip"/> is true.</summary>
    public string Description => Value is null ? $"Skipped because the run parameter {Name} is set." : $"Skipped because the run parameter {Name} is '{Value}'.";

    bool ISkipCondition.Skip(TestContext context) => Skip;

    string ISkipCondition.Description(TestContext context) => Description;
}
