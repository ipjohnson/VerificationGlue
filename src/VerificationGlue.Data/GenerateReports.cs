using System;
using System.Collections.Generic;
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

}

/// <summary>Receives each generated value of a flow, from <see cref="GenerateReports.Listener"/>.</summary>
public interface IGenerateListener
{
    /// <summary>Called once for each value, before its plan makes it. It must not draw from <see cref="GeneratedValue.Source"/>.</summary>
    void Generated(GeneratedValue value);
}

/// <summary>
/// One value of a <see cref="Generate"/> call or a <c>[Generate]</c> parameter: what made it, the seed of its stream
/// and the source it draws from. <see cref="Replay"/> makes the value again from <see cref="GenerateSource.Choices"/> of
/// <see cref="Source"/>, through the same plan, with the same <see cref="Reference"/>, culture, profile and overrides.
/// </summary>
public sealed class GeneratedValue
{
    private readonly GenerateContext _context;
    private readonly Func<GenerateContext, object?>? _make;

    internal GeneratedValue(string call, Type type, string? parameter, string file, int line, long seed, GenerateContext context, Func<GenerateContext, object?>? make, object? instance)
    {
        _context = context;
        _make = make;
        Instance = instance;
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

    /// <summary>
    /// The instance that <see cref="Generate.Populate{T}"/> filled, which the caller made, or null for a value that a
    /// plan made. <see cref="Replay"/> cannot make such a value again.
    /// </summary>
    public object? Instance { get; }

    /// <summary>
    /// Makes the value again as it was generated, by reading the choice sequence of <see cref="Source"/> through the
    /// same plan. The values that a test changed afterwards are not changed. Call it after the value is made, on any
    /// flow. It draws nothing from the scope and reports nothing to a listener.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value is an <see cref="Instance"/> that <see cref="Generate.Populate{T}"/> filled.</exception>
    public ReplayedValue Replay()
    {
        if (_make is null)
        {
            throw new InvalidOperationException($"{Call} filled a value that the caller made, so a replay cannot make it again. {nameof(Instance)} holds the value.");
        }

        var context = _context.ForReplay();
        var open = Generate.Open;
        var listener = GenerateReports.Listener;

        // A generated plan reads the culture of the scope open in the flow.
        if (_context.Scope is { } scope)
        {
            Generate.Restore(scope);
        }

        GenerateReports.Listener = null;
        try
        {
            var value = _make(context);
            return new ReplayedValue(value, [.. _context.Overrides?.Paths ?? []], context.Log!.Members!, context.Source.Overran, context.Overrides?.Broken);
        }
        finally
        {
            GenerateReports.Listener = listener;
            Generate.Restore(open);
        }
    }
}

/// <summary>A value that <see cref="GeneratedValue.Replay"/> made again, and how its plan made it.</summary>
public sealed class ReplayedValue
{
    internal ReplayedValue(object? value, IReadOnlyList<string> overridden, IReadOnlyList<ReplayedMember> members, bool overran, GenerateRule? broken)
    {
        Value = value;
        Overridden = overridden;
        Members = members;
        Overran = overran;
        Broken = broken;
    }

    /// <summary>The value as it was generated.</summary>
    public object? Value { get; }

    /// <summary>The path of each override of the <see cref="Generate"/> call, such as <c>Customer.Email</c>, in the order the call set them.</summary>
    public IReadOnlyList<string> Overridden { get; }

    /// <summary>Each member that a rule of its plan filled, in the order the plan filled them. A member that an override set is not listed.</summary>
    public IReadOnlyList<ReplayedMember> Members { get; }

    /// <summary>True when the replay drew past the end of the choice sequence, so the value differs from the one generated.</summary>
    public bool Overran { get; }

    /// <summary>
    /// The rule that the value breaks, with its path, for a <see cref="Validity.Invalid"/> value, a value whose
    /// overrides call <c>Invalid()</c> or <c>Breaks(rule)</c>, or a case of <see cref="Generate.EachInvalid{T}"/>. Null
    /// for a valid value.
    /// </summary>
    public GenerateRule? Broken { get; }
}

/// <summary>One member of a <see cref="ReplayedValue"/> and the rule that filled it.</summary>
public sealed class ReplayedMember
{
    internal ReplayedMember(string path, string pattern, string? reason)
    {
        Path = path;
        Pattern = pattern;
        Reason = reason;
    }

    /// <summary>The path of the member from the value, such as <c>Customer.Email</c>. It is empty for the value itself.</summary>
    public string Path { get; }

    /// <summary>The rule that filled the member, as <see cref="GenerateMember.Pattern"/> names it.</summary>
    public string Pattern { get; }

    /// <summary>Why that rule filled it, as <see cref="GenerateMember.Reason"/> gives it, or null.</summary>
    public string? Reason { get; }
}
