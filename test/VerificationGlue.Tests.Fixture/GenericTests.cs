using VerificationGlue.Tests;
using static VerificationGlue.VerifySyntax;

namespace Fixture;

/// <summary>
/// A generic test method that its rows close with two types. Each run logs "generic ran Swaps with {type}".
/// </summary>
public partial class GenericMethodTests
{
    [VerifyTest]
    [Row(2, 3)]
    [Row("a", "b")]
    public void Swaps<T>(T left, T right)
    {
        Log.Write($"generic ran Swaps with {typeof(T).Name}");
        Verify(!Equals(left, right));
    }
}

/// <summary>
/// A test of a generic class that a closed derived class runs. Each run logs "generic ran Holds_a_value with {type}".
/// </summary>
public abstract partial class GenericContract<T>
{
    protected abstract T Value { get; }

    [VerifyTest]
    public void Holds_a_value()
    {
        Log.Write($"generic ran Holds_a_value with {typeof(T).Name}");
        Verify(Value is not null);
    }
}

/// <summary>Runs the test of <see cref="GenericContract{T}"/> with <c>T</c> as <see cref="int"/>.</summary>
public partial class Int32GenericTests : GenericContract<int>
{
    protected override int Value => 4;
}
