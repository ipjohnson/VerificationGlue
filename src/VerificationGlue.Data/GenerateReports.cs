using System;
using System.Threading;

namespace VerificationGlue.Data;

/// <summary>
/// Where each generated value is reported. A test framework sets <see cref="Listener"/> for the flow of a test, and
/// each <see cref="Generate"/> call and <c>[Generate]</c> parameter of that flow reports its stream to it before it
/// makes its value. VerificationGlue.Tests sets one for each attempt of a test.
/// </summary>
public static class GenerateReports
{
    private static readonly AsyncLocal<IGenerateListener?> s_listener = new();

    /// <summary>The listener of the current async flow, or null.</summary>
    public static IGenerateListener? Listener
    {
        get => s_listener.Value;
        set => s_listener.Value = value;
    }

    internal static void Report(GeneratedValue value) => s_listener.Value?.Generated(value);
}

/// <summary>Receives each generated value of a flow, from <see cref="GenerateReports.Listener"/>.</summary>
public interface IGenerateListener
{
    /// <summary>Called once for each value, before its plan makes it. It must not draw from <see cref="GeneratedValue.Source"/>.</summary>
    void Generated(GeneratedValue value);
}

/// <summary>
/// One value of a <see cref="Generate"/> call or a <c>[Generate]</c> parameter: what made it, the seed of its stream
/// and the source it draws from. Replaying <see cref="GenerateSource.Choices"/> of <see cref="Source"/> through the plan
/// of <see cref="Type"/>, with the same <see cref="Reference"/>, culture and profile, makes the value again.
/// </summary>
public sealed class GeneratedValue
{
    internal GeneratedValue(string call, Type type, string? parameter, string file, int line, long seed, GenerateContext context)
    {
        Call = call;
        Type = type;
        Parameter = parameter;
        File = file;
        Line = line;
        Seed = seed;
        Source = context.Source;
        Reference = context.Reference;
        Culture = context.Culture;
        Profile = context.Profile;
    }

    /// <summary>What made the value, such as <c>Generate.A&lt;Order&gt;()</c> or <c>[Generate] order</c>.</summary>
    public string Call { get; }

    /// <summary>The type of the value.</summary>
    public Type Type { get; }

    /// <summary>The name of the <c>[Generate]</c> parameter, or null for a <see cref="Generate"/> call.</summary>
    public string? Parameter { get; }

    /// <summary>The file of the call, or empty for a parameter or when the compiler gave none.</summary>
    public string File { get; }

    /// <summary>The line of the call, or 0.</summary>
    public int Line { get; }

    /// <summary>The seed of the value's stream.</summary>
    public long Seed { get; }

    /// <summary>The source of the value's draws. Its <see cref="GenerateSource.Choices"/> grow while the plan makes the value.</summary>
    public GenerateSource Source { get; }

    /// <summary>The date that the value's dates are relative to, as <see cref="GenerateContext.Reference"/> gives it.</summary>
    public DateTime Reference { get; }

    /// <summary>The language of the value's data.</summary>
    public string Culture { get; }

    /// <summary>The profile of the value.</summary>
    public string Profile { get; }
}
