using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace VerificationGlue.Mocks;

/// <summary>
/// Turns the unused setup check on or off for an assembly, a class or a test. The attribute nearest the
/// test wins: the test's, then its class's, then its assembly's. Without one the check is on.
/// </summary>
/// <param name="allow">True lets a setup go unused. False turns the check back on below a wider attribute that turned it off.</param>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class AllowUnusedSetupsAttribute(bool allow = true) : Attribute
{
    /// <summary>True when a setup may go unused.</summary>
    public bool Allow { get; } = allow;
}

/// <summary>
/// The check a test framework hook runs when a test ends. It fails when a setup on one of the test's
/// mocks, or on a recursive mock one of them returned, matched no call made after the setup.
/// </summary>
public static class UnusedSetups
{
    private const int ListedSetupLimit = 20;

    /// <summary>
    /// Checks the mocks among <paramref name="arguments"/>, unless the nearest
    /// <see cref="AllowUnusedSetupsAttribute"/> of <paramref name="testMethod"/>, its class or its
    /// assembly allows unused setups.
    /// </summary>
    /// <param name="testMethod">The test method.</param>
    /// <param name="arguments">The test's arguments. Values that are not generated mocks are ignored.</param>
    /// <exception cref="UnusedSetupException">A setup matched no call.</exception>
    public static void Check(MethodInfo testMethod, IEnumerable<object?>? arguments)
    {
        if (testMethod is null)
        {
            throw new ArgumentNullException(nameof(testMethod));
        }

        if (!Allowed(testMethod))
        {
            CheckMocks(arguments);
        }
    }

    /// <summary>
    /// Checks the mocks among <paramref name="arguments"/>, unless the last
    /// <see cref="AllowUnusedSetupsAttribute"/> in <paramref name="attributes"/> allows unused setups.
    /// </summary>
    /// <param name="attributes">The attributes of the test's assembly, class and method, in that order.</param>
    /// <param name="arguments">The test's arguments. Values that are not generated mocks are ignored.</param>
    /// <exception cref="UnusedSetupException">A setup matched no call.</exception>
    public static void Check(IEnumerable<Attribute> attributes, IEnumerable<object?>? arguments)
    {
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }

        var allow = false;
        foreach (var attribute in attributes)
        {
            if (attribute is AllowUnusedSetupsAttribute candidate)
            {
                allow = candidate.Allow;
            }
        }

        if (!allow)
        {
            CheckMocks(arguments);
        }
    }

    private static bool Allowed(MethodInfo testMethod)
    {
        if (testMethod.GetCustomAttribute<AllowUnusedSetupsAttribute>(inherit: true) is { } onMethod)
        {
            return onMethod.Allow;
        }

        var testClass = testMethod.ReflectedType ?? testMethod.DeclaringType;
        for (var type = testClass; type is not null; type = type.DeclaringType)
        {
            if (type.GetCustomAttribute<AllowUnusedSetupsAttribute>(inherit: true) is { } onClass)
            {
                return onClass.Allow;
            }
        }

        return testClass?.Assembly.GetCustomAttribute<AllowUnusedSetupsAttribute>() is { } onAssembly && onAssembly.Allow;
    }

    private static void CheckMocks(IEnumerable<object?>? arguments)
    {
        if (arguments is null)
        {
            return;
        }

        var seen = new HashSet<MockAdapter>(ReferenceEqualityComparer.Instance);
        var adapters = new List<MockAdapter>();
        foreach (var argument in arguments)
        {
            if (MockAdapter.Find(argument) is { } adapter && seen.Add(adapter))
            {
                adapters.Add(adapter);
            }
        }

        // The list grows with the recursive mocks of each adapter it reaches.
        var unused = new List<(MockAdapter Adapter, SetupRecord Setup)>();
        var children = new List<MockAdapter>();
        for (var i = 0; i < adapters.Count; i++)
        {
            children.Clear();
            foreach (var setup in adapters[i].UnusedSetups(children))
            {
                unused.Add((adapters[i], setup));
            }

            foreach (var child in children)
            {
                if (seen.Add(child))
                {
                    adapters.Add(child);
                }
            }
        }

        if (unused.Count == 0)
        {
            return;
        }

        var message = new StringBuilder()
            .Append(unused.Count == 1 ? "1 setup on the test's mocks matched no call:" : unused.Count + " setups on the test's mocks matched no call:");
        for (var i = 0; i < unused.Count && i < ListedSetupLimit; i++)
        {
            var (adapter, setup) = unused[i];
            message.Append("\n  ").Append(adapter.MockName).Append('.').Append(setup.Spec).Append(" at ").Append(setup.Location);
        }

        if (unused.Count > ListedSetupLimit)
        {
            message.Append("\n  and ").Append(unused.Count - ListedSetupLimit).Append(" more");
        }

        message.Append("\nRemove the setup, call AllowUnused() on it, or add [AllowUnusedSetups] to the test, its class or its assembly.");
        throw new UnusedSetupException(message.ToString());
    }
}

/// <summary>The setup a <c>Returns</c>, <c>Throws</c> or <c>Do</c> made. It can be let go unused.</summary>
public sealed class ConfiguredCall
{
    private readonly SetupRecord _setup;

    internal ConfiguredCall(SetupRecord setup)
    {
        _setup = setup;
    }

    /// <summary>Lets this setup match no call without failing the test.</summary>
    public void AllowUnused() => _setup.Allowed = true;
}

/// <summary>One setup of a mock, kept so the end of a test can tell whether a call matched it.</summary>
internal sealed class SetupRecord(CallSpec spec, long sequence, SetupLocation location)
{
    public CallSpec Spec { get; } = spec;

    /// <summary>The call sequence when the setup was made. Only a call with a later sequence uses it.</summary>
    public long Sequence { get; } = sequence;

    public SetupLocation Location { get; } = location;

    public volatile bool Allowed;

    /// <summary>True once a call matched the setup. The adapter sets it while it holds its lock.</summary>
    public bool Used { get; set; }
}

/// <summary>The file and line of the statement that made a setup.</summary>
internal readonly struct SetupLocation(string? file, int line)
{
    private const string GeneratedNamespace = "VerificationGlue.Mocks.Generated";

    public string? File { get; } = file;

    public int Line { get; } = line;

    public override string ToString() =>
        File is null ? "an unknown location, because the test assembly has no symbols" : File + ":" + Line;

    /// <summary>The location of the first caller outside this library and the generated mock code.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static SetupLocation Capture()
    {
        var trace = new StackTrace(1, false);
        for (var i = 0; i < trace.FrameCount; i++)
        {
            switch (IsMockFrame(trace.GetFrame(i)))
            {
                case true:
                    continue;
                case null:
                    return default;
            }

            var frame = new StackFrame(i + 1, true);
            return frame.GetFileName() is { } fileName ? new SetupLocation(fileName, frame.GetFileLineNumber()) : default;
        }

        return default;
    }

    /// <summary>True for a frame of this library or of generated mock code, and null when the frame's method is unknown.</summary>
#if NET9_0_OR_GREATER
    private static bool? IsMockFrame(StackFrame? frame)
    {
        if (frame is null || DiagnosticMethodInfo.Create(frame) is not { } method)
        {
            return null;
        }

        return method.DeclaringAssemblyName.StartsWith(typeof(MockAdapter).Assembly.GetName().Name + ",", StringComparison.Ordinal)
            || method.DeclaringTypeName.StartsWith(GeneratedNamespace + ".", StringComparison.Ordinal);
    }
#else
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "A frame whose method was trimmed gives no location.")]
    private static bool? IsMockFrame(StackFrame? frame)
    {
        if (frame?.GetMethod()?.DeclaringType is not { } type)
        {
            return null;
        }

        return type.Assembly == typeof(MockAdapter).Assembly || type.Namespace == GeneratedNamespace;
    }
#endif
}
