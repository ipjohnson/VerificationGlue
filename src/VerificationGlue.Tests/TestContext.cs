using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;

namespace VerificationGlue.Tests;

/// <summary>The running test. A <see cref="TestContext"/> test parameter receives it.</summary>
public sealed class TestContext
{
    private static readonly AsyncLocal<TestContext?> s_current = new();

    private readonly TestDescriptor _test;
    private readonly Dictionary<TestParameter, object> _mocks = [];
    private readonly Dictionary<TestParameter, object> _fakes = [];
    private readonly Dictionary<TestParameter, object?> _values = [];
    private readonly TestOutput _output;
    private readonly string _resultsDirectory;
    private volatile bool _running = true;
    private string? _snapshotName;

    internal TestContext(TestDescriptor test, TestScope scope, TestOutput output, string resultsDirectory, CancellationToken cancellationToken)
    {
        _test = test;
        Scope = scope;
        _output = output;
        _resultsDirectory = resultsDirectory;
        CancellationToken = cancellationToken;
    }

    /// <summary>
    /// The test that runs on this thread or async flow, or null. It is set from the start of the test's
    /// scope until the test ends, so the test's container, its services and its middleware see it. It is
    /// null once <see cref="IsRunning"/> is false, even on a flow the test started.
    /// </summary>
    public static TestContext? Current => s_current.Value is { IsRunning: true } current ? current : null;

    /// <summary>The stable test ID.</summary>
    public string Uid => _test.Uid;

    /// <summary>The name a test explorer shows.</summary>
    public string DisplayName => _test.DisplayName;

    /// <summary>The type that declares the test method.</summary>
    public Type TestClass => _test.TestClass;

    /// <summary>
    /// The test method, or null. The generated registration supplies it only where a container needs a
    /// <see cref="MethodInfo"/>.
    /// </summary>
    public MethodInfo? Method => _test.Method;

    /// <summary>True from the start of the test until it ends, after its scope and container are disposed.</summary>
    public bool IsRunning => _running;

    /// <summary>
    /// True when the test failed: its setup, its body, a fluent check or a check at its end failed. A skipped
    /// test has not failed. The runner sets it before <see cref="ITestScopeListener.OnDisposingAsync"/> of the
    /// test's scope, so a listener there can keep a file with <see cref="AddFile"/> only for a failed test.
    /// Before that it is false.
    /// </summary>
    public bool Failed { get; internal set; }

    /// <summary>
    /// Cancelled when the run is cancelled, or when the test runs past its <see cref="TimeLimit"/>. A
    /// <see cref="System.Threading.CancellationToken"/> test parameter receives it.
    /// </summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>The test's time limit from the narrowest <see cref="TimeLimitAttribute"/>, or null when none applies.</summary>
    public TimeSpan? TimeLimit { get; internal init; }

    /// <summary>
    /// The number of this attempt, from 1. Each attempt that <see cref="RetryAttribute"/> or
    /// <see cref="RepeatAttribute"/> starts gets a new <see cref="TestContext"/>.
    /// </summary>
    public int Attempt { get; internal init; } = 1;

    /// <summary>The most attempts the test can have: 1 without <see cref="RetryAttribute"/> or <see cref="RepeatAttribute"/>.</summary>
    public int MaxAttempts { get; internal init; } = 1;

    /// <summary>
    /// The attributes of the assembly, the class and the method, in that order, except attributes
    /// from <c>System</c> namespaces. They are created inside the test, so a constructor that throws
    /// fails only this test.
    /// </summary>
    public IReadOnlyList<Attribute> Attributes => Scope.Attributes;

    /// <summary>The test's scope.</summary>
    public TestScope Scope { get; }

    /// <summary>The test's output. An <see cref="ITestOutput"/> test parameter receives it.</summary>
    public ITestOutput Output => Scope.Output;

    /// <summary>
    /// The test's container, or null when none applies or the test takes nothing from it: its method and
    /// constructor take no service and no <c>[Mock]</c>, and the method names no container or module.
    /// </summary>
    public ITestContainer? Container { get; internal set; }

    /// <summary>The services of the test's container, or null.</summary>
    public IServiceProvider? Services => Container?.Services;

    /// <summary>The constructor parameters of the test class, in order.</summary>
    public IReadOnlyList<TestParameter> ConstructorParameters => _test.ConstructorParameters;

    /// <summary>The parameters of the test method, in order.</summary>
    public IReadOnlyList<TestParameter> Parameters => _test.Parameters;

    /// <summary>
    /// The values of <c>--test-parameter key=value</c>, by key, or an empty dictionary when the run sets none.
    /// It is <see cref="TestRun.Parameters"/>, which code outside a test reads.
    /// </summary>
    public IReadOnlyDictionary<string, string> RunParameters => TestRun.Parameters;

    /// <summary>
    /// Copies the file under the results directory, to <c>files/&lt;test ID&gt;/</c>, and attaches the copy to the
    /// test's result. The TRX report lists it as a result file. The copy is made now, so the test's cleanup
    /// may delete the original.
    /// </summary>
    /// <param name="path">The file to attach.</param>
    /// <param name="description">What the file holds, for a report that shows it.</param>
    /// <exception cref="InvalidOperationException">The test has ended.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    public void AddFile(string path, string? description = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (!_running)
        {
            throw new InvalidOperationException($"AddFile cannot attach {path} to {DisplayName}, because the test has ended.");
        }

        _output.Add(new TestFile(TestFiles.Copy(_resultsDirectory, Uid, path), description));
    }

    internal TestDescriptor Test => _test;

    /// <summary>The start of the file names of this test's snapshots.</summary>
    internal string SnapshotName => _snapshotName ??= SnapshotNames.For(_test);

    /// <summary>The values the test tracked with <c>Track</c> and captured with <c>CaptureValue</c>.</summary>
    internal Tracker Tracker { get; } = new();

    /// <summary>The tracked values and the class state, read when the test body failed, or null.</summary>
    internal TestState? State { get; set; }

    /// <summary>True when the test body ran and passed, so a later failure finds no <see cref="State"/>.</summary>
    internal bool BodyPassed { get; set; }

    /// <summary>Makes this test <see cref="Current"/> on the calling flow.</summary>
    internal void Enter() => s_current.Value = this;

    /// <summary>Clears <see cref="Current"/> on the calling flow, for work that belongs to no single test.</summary>
    internal static void Leave() => s_current.Value = null;

    /// <summary>Ends the test: <see cref="IsRunning"/> becomes false and the calling flow has no <see cref="Current"/>.</summary>
    internal void End()
    {
        _running = false;
        s_current.Value = null;
    }

    /// <summary>Keeps the value the runner supplied for <paramref name="parameter"/>, which a failure record shows.</summary>
    internal void SetValue(TestParameter parameter, object? value)
    {
        lock (_values)
        {
            _values[parameter] = value;
        }
    }

    /// <summary>The value the runner supplied for <paramref name="parameter"/>, or false when it supplied none.</summary>
    internal bool TryGetValue(TestParameter parameter, out object? value)
    {
        lock (_values)
        {
            return _values.TryGetValue(parameter, out value);
        }
    }

    /// <summary>The mock or the fake of <paramref name="parameter"/>, or null.</summary>
    internal object? OverrideOf(TestParameter parameter) => TryGetOverride(parameter, out var instance) ? instance : null;

    internal void SetMock(TestParameter parameter, object mock) => _mocks[parameter] = mock;

    /// <summary>The mocks of the <c>[Mock]</c> parameters. Parameters that share a mock give it once for each.</summary>
    internal IEnumerable<object> Mocks => _mocks.Values;

    internal void SetFake(TestParameter parameter, object fake) => _fakes[parameter] = fake;

    /// <summary>The instances the runner created for <c>[Fake&lt;TService&gt;]</c> parameters, each once, in the order it created them.</summary>
    internal List<object> Fakes { get; } = [];

    /// <summary>The mock or fake the runner created for <paramref name="parameter"/>.</summary>
    internal bool TryGetOverride(TestParameter parameter, out object? instance)
    {
        var found = _mocks.TryGetValue(parameter, out var value) || _fakes.TryGetValue(parameter, out value);
        instance = value;
        return found;
    }

    /// <summary>The value made for each <c>[Generate]</c> parameter, so a parameter made before the body keeps its value.</summary>
    internal Dictionary<TestParameter, object?> GeneratedParameters { get; } = [];

    /// <summary>
    /// The seed of this attempt's generated values: the narrowest <see cref="SeedAttribute"/>, or the hash of
    /// <see cref="TestRun.Seed"/> and the test's ID. Each attempt of a test gets the same seed.
    /// </summary>
    internal long GenerateSeed { get; set; }

    /// <summary>True when a <see cref="SeedAttribute"/> fixed <see cref="GenerateSeed"/>, so <c>--vg-seed</c> does not change it.</summary>
    internal bool GenerateSeedFixed { get; set; }

    /// <summary>The language of the data of this attempt's scope, such as <c>en</c>.</summary>
    internal string GenerateCulture { get; set; } = "en";

    /// <summary>Each value that a <c>Generate</c> call or a <c>[Generate]</c> parameter of this attempt made, in order.</summary>
    internal GeneratedValues Generated { get; } = new();

    /// <summary>The instances the runner constructed for parameters, in the order it constructed them.</summary>
    internal List<object> Constructed { get; } = [];

    /// <summary>The instance the runner constructed for <paramref name="type"/> in this test, or null.</summary>
    internal object? FindConstructed(Type type)
    {
        foreach (var instance in Constructed)
        {
            if (instance.GetType() == type)
            {
                return instance;
            }
        }

        return null;
    }
}
