using System.Reflection;
using System.Text;
using Hardening.Specs.Mocks;

namespace DataEngine;

/// <summary>A <see cref="Random"/> whose every number comes from an engine, so the hardening builder draws through it.</summary>
public sealed class ChoiceRandom(IChoices choices) : Random
{
    public override int Next() => (int)choices.Draw(int.MaxValue - 1);

    public override int Next(int maxValue) => maxValue <= 1 ? 0 : (int)choices.Draw((ulong)(maxValue - 1));

    public override int Next(int minValue, int maxValue) => maxValue - minValue <= 1 ? minValue : minValue + (int)choices.Draw((ulong)((long)maxValue - minValue - 1));

    public override double NextDouble() => choices.Draw((1UL << 53) - 1) * (1.0 / (1UL << 53));

    protected override double Sample() => NextDouble();
}

/// <summary>Builds a mock sequence of test/Hardening.Specs from any source of numbers, and runs it against a seeded defect.</summary>
public static class Harness
{
    public const int MaxOps = 24;

    private static readonly Type BuilderType = typeof(SequenceGenerator).GetNestedType("Builder", BindingFlags.NonPublic)!;
    private static readonly MethodInfo NextOp = BuilderType.GetMethod("Next")!;

    /// <summary>
    /// Before each op the source draws a number from 0 to 11, and 0 ends the sequence. So a reducer that lowers
    /// numbers toward 0 also ends the sequence sooner, and the length is drawn like any other value. On our source,
    /// that draw and the op's draws are one span, so the reducer can delete an op whole.
    /// </summary>
    public static Sequence Build(IChoices choices, string name = "Case")
    {
        var builder = Activator.CreateInstance(BuilderType, new ChoiceRandom(choices))!;
        var ops = new List<Op>();
        Op? Next() => choices.Draw(11) == 0 ? null : (Op)NextOp.Invoke(builder, null)!;
        while (ops.Count < MaxOps && (choices is ChoiceSource source ? source.Span(Next) : Next()) is { } op)
        {
            ops.Add(op);
        }

        return new Sequence(name, ops);
    }

    public static SequenceResult Run(Sequence sequence, ModelFault fault) =>
        MockCampaign.RunAsync(sequence, fault).GetAwaiter().GetResult();

    /// <summary>The kind of failure the hardening spec shrinks: the mocks and the faulty model observe different things.</summary>
    public static bool Fails(SequenceResult result) => result.MismatchKind == "observation";

    public static ulong Hash(string text, ulong hash = 14695981039346656037UL)
    {
        foreach (var b in Encoding.UTF8.GetBytes(text))
        {
            hash = (hash ^ b) * 1099511628211UL;
        }

        return hash;
    }

    public static ulong Hash(IEnumerable<ulong> values, ulong hash = 14695981039346656037UL)
    {
        foreach (var value in values)
        {
            for (var shift = 0; shift < 64; shift += 8)
            {
                hash = (hash ^ ((value >> shift) & 0xFF)) * 1099511628211UL;
            }
        }

        return hash;
    }
}
