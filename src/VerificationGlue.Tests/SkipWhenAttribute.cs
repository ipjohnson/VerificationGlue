using System;
using System.ComponentModel;
using System.Threading.Tasks;

namespace VerificationGlue.Tests;

/// <summary>
/// Skips the test, or every test of the class, when the condition <typeparamref name="T"/> says so. The
/// generator finds the member of <typeparamref name="T"/> named <c>Skip</c> or <c>SkipAsync</c>, and
/// optionally <c>Description</c> or <c>DescriptionAsync</c>, and calls it without reflection. Each may be
/// a method or a property, static or instance. A type that does not fit is build error VGT0013.
/// <c>[SkipWhen&lt;Not&lt;T&gt;&gt;]</c> and <see cref="RunWhenAttribute{T}"/> skip when <typeparamref name="T"/> answers false.
/// </summary>
/// <typeparam name="T">The condition type.</typeparam>
/// <param name="reason">
/// Why the test is skipped. Without it the result shows the condition's <c>Description</c>, or a sentence
/// that names <typeparamref name="T"/>.
/// </param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class SkipWhenAttribute<T>(string? reason = null) : Attribute
{
    /// <summary>Why the test is skipped, or null to use the condition's description.</summary>
    public string? Reason { get; } = reason;
}

/// <summary>
/// Runs the test, or every test of the class, only when the condition <typeparamref name="T"/> answers true, and
/// skips it otherwise. It is <c>[SkipWhen&lt;Not&lt;T&gt;&gt;]</c>, so <typeparamref name="T"/> takes the shapes that
/// <see cref="SkipWhenAttribute{T}"/> accepts. A test with several <c>[RunWhen]</c> and <c>[SkipWhen]</c> attributes
/// runs only when each <c>[RunWhen]</c> holds and no <c>[SkipWhen]</c> does.
/// </summary>
/// <typeparam name="T">The condition type.</typeparam>
/// <param name="reason">
/// Why the test is skipped when <typeparamref name="T"/> answers false. Without it the result shows a sentence such
/// as <c>Runs only when OnLinux is true.</c>
/// </param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RunWhenAttribute<T>(string? reason = null) : SkipWhenAttribute<Not<T>>(reason);

/// <summary>Always skips the test, or every test of the class, with <see cref="Reason"/>. The runner creates no scope for it.</summary>
/// <param name="reason">Why the test is skipped. The test result shows it.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SkipAttribute(string reason) : Attribute
{
    /// <summary>Why the test is skipped.</summary>
    public string Reason { get; } = reason;
}

/// <summary>
/// The negation of the condition <typeparamref name="T"/> in <c>[SkipWhen&lt;Not&lt;T&gt;&gt;]</c>, which
/// skips when <typeparamref name="T"/> answers false. It has no members, because the generator calls
/// <typeparamref name="T"/> and negates the answer. <see cref="RunWhenAttribute{T}"/> is the short form. In a
/// test body, call <see cref="Skip.Unless{T}"/>.
/// </summary>
/// <typeparam name="T">The condition to negate.</typeparam>
public sealed class Not<T>;

/// <summary>
/// A skip condition that works in <c>[SkipWhen&lt;T&gt;]</c> and in <see cref="Skip.When{T}"/>.
/// <see cref="Skip"/> answers true and <see cref="Description"/> names the test unless the type
/// implements them.
/// </summary>
public interface ISkipCondition
{
    /// <summary>True when the test is skipped.</summary>
    /// <param name="context">The running test.</param>
    bool Skip(TestContext context) => true;

    /// <summary>Why the test is skipped, when <see cref="Skip"/> answers true.</summary>
    /// <param name="context">The running test.</param>
    string Description(TestContext context) => $"{context.DisplayName} is skipped because {GetType().Name} is true.";
}

/// <summary>
/// An asynchronous skip condition that works in <c>[SkipWhen&lt;T&gt;]</c> and in <see cref="Skip.WhenAsync{T}"/>.
/// <see cref="SkipAsync"/> answers true and <see cref="Description"/> names the test unless the type
/// implements them.
/// </summary>
public interface IAsyncSkipCondition
{
    /// <summary>True when the test is skipped.</summary>
    /// <param name="context">The running test.</param>
    ValueTask<bool> SkipAsync(TestContext context) => new(true);

    /// <summary>Why the test is skipped, when <see cref="SkipAsync"/> answers true.</summary>
    /// <param name="context">The running test.</param>
    string Description(TestContext context) => $"{context.DisplayName} is skipped because {GetType().Name} is true.";
}

/// <summary>When the runner asks a skip condition, from what the condition takes.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public enum SkipConditionLevel
{
    /// <summary>The condition takes nothing, so the runner asks it before it creates any scope.</summary>
    None,

    /// <summary>
    /// The condition takes <see cref="TestContext"/>, <see cref="System.Threading.CancellationToken"/> or
    /// <see cref="ITestOutput"/>, so the runner asks it once the test's scope exists, before it builds the
    /// test's container and creates the test class.
    /// </summary>
    Context,

    /// <summary>
    /// The condition takes a service from the test's container, so the runner asks it once the container is
    /// built, before it creates the test class and runs middleware.
    /// </summary>
    Services,
}

/// <summary>
/// One <c>[Skip]</c> or <c>[SkipWhen&lt;T&gt;]</c> of a test, as the generated registration writes it.
/// The runner asks the conditions of a test in order, at their <see cref="Level"/>, and stops at the first
/// that gives a reason.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class TestSkipCondition
{
    private readonly Func<TestContext?, ValueTask<string?>> _ask;

    /// <summary>Creates a condition. Generated code calls this.</summary>
    /// <param name="level">When the runner asks it.</param>
    /// <param name="ask">
    /// Answers the reason when the test is skipped, or null. The context is null at
    /// <see cref="SkipConditionLevel.None"/>.
    /// </param>
    public TestSkipCondition(SkipConditionLevel level, Func<TestContext?, ValueTask<string?>> ask)
    {
        ArgumentNullException.ThrowIfNull(ask);
        Level = level;
        _ask = ask;
    }

    /// <summary>Creates the condition of a <c>[Skip(reason)]</c>, which always skips. Generated code calls this.</summary>
    /// <param name="reason">Why the test is skipped.</param>
    public TestSkipCondition(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        Level = SkipConditionLevel.None;
        _ask = _ => new(reason);
    }

    /// <summary>When the runner asks the condition.</summary>
    public SkipConditionLevel Level { get; }

    /// <summary>The reason when the test is skipped, or null.</summary>
    internal ValueTask<string?> AskAsync(TestContext? context) => _ask(context);
}
