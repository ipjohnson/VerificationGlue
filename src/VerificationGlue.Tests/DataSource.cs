using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VerificationGlue.Data;

namespace VerificationGlue.Tests;

/// <summary>
/// Takes the rows of a <c>[VerifyTest]</c> method from a static member of the test class, or of
/// <see cref="MemberType"/> when it is set. The member is a method, a property or a field that returns
/// <c>IEnumerable&lt;T&gt;</c> or <c>IAsyncEnumerable&lt;T&gt;</c>, where <c>T</c> is a tuple of the values
/// of the method's first parameters, or the value of the first parameter. A method receives the
/// attribute's arguments. The generator writes a typed call to the member, so the member must be one
/// that the generated code can call. The rows are read at discovery, and each row is its own test. A
/// missing member, one with the wrong shape, or arguments that the member does not take fail the build
/// with VGT0005.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class RowSourceAttribute : Attribute
{
    /// <summary>Takes the rows from <paramref name="memberName"/>, called with <paramref name="arguments"/>.</summary>
    /// <param name="memberName">The member, written as <c>nameof(Member)</c>.</param>
    /// <param name="arguments">The arguments of the member, which must then be a method.</param>
    public RowSourceAttribute(string memberName, params object?[]? arguments)
    {
        MemberName = memberName;
        Arguments = arguments ?? [null];
    }

    /// <summary>The static member that returns the rows.</summary>
    public string MemberName { get; }

    /// <summary>The arguments that the generated call passes to the member. Empty for a property or a field.</summary>
    public IReadOnlyList<object?> Arguments { get; }

    /// <summary>
    /// The type that declares <see cref="MemberName"/>, so several test classes can share one set of rows.
    /// Null for the test class.
    /// </summary>
    public Type? MemberType { get; set; }

    /// <summary>
    /// Declares that the member returns the same rows in the same order in every process. A row whose
    /// values are not all primitives, strings or enums then takes its test ID from its position.
    /// Without it, such a row fails discovery, and the build warns with VGT0026 when the row's type shows
    /// it. When the member cannot promise this, use an attribute that implements <see cref="ITestDataSource"/>
    /// and sets <see cref="TestRow.Key"/>.
    /// </summary>
    public bool DeterministicReplay { get; set; }
}

/// <summary>
/// Supplies the rows of the <c>[VerifyTest]</c> methods it is placed on. An attribute that implements it
/// is read at discovery, and each row it returns is its own test.
/// </summary>
public interface ITestDataSource
{
    /// <summary>The rows of the test that <paramref name="context"/> describes.</summary>
    /// <param name="context">The test method.</param>
    IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context);

    /// <summary>
    /// True when the source returns the same rows in the same order in every process: at discovery,
    /// when the tests run, and in a retry. A row without a <see cref="TestRow.Key"/> whose values are not
    /// all primitives, strings or enums then takes its test ID from its position. Without it, such a row
    /// fails discovery.
    /// </summary>
    bool DeterministicReplay => false;
}

/// <summary>
/// One row from an <see cref="ITestDataSource"/>. A row whose values are all primitives, strings or enums
/// takes its test ID from its values. Set <see cref="Key"/> for any other row. <see cref="DisplayName"/>,
/// <see cref="Skip"/> and <see cref="Traits"/> apply to this row and no other, and never change its ID.
/// </summary>
public sealed class TestRow
{
    /// <summary>Creates a row.</summary>
    /// <param name="values">The values of the method's first parameters, in order.</param>
    public TestRow(params object?[]? values) => Values = values ?? [null];

    /// <summary>The values of the method's first parameters, in order.</summary>
    public IReadOnlyList<object?> Values { get; }

    /// <summary>
    /// A key that names this row and no other row of the test, and stays the same when the source adds,
    /// removes or reorders rows. When it is set, the test ID comes from it rather than from the values.
    /// </summary>
    public string? Key { get; init; }

    /// <summary>
    /// The name a test explorer shows for this row, in place of the name that the test's
    /// <see cref="ITestNameFormatter"/> writes. Null for that name.
    /// </summary>
    public string? DisplayName { get; init; }

    /// <summary>
    /// Why this row is skipped, or null when it runs. A skipped row is reported as skipped with this
    /// reason before the runner creates any scope for it. The other rows of the test run.
    /// </summary>
    public string? Skip { get; init; }

    /// <summary>
    /// Traits of this row. They add to the <c>[Trait]</c> attributes of the class and the method for this
    /// row only, so a trait filter can select one row.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> Traits { get; init; } = [];
}

/// <summary>The test method whose rows an <see cref="ITestDataSource"/> returns.</summary>
public sealed class TestDataContext
{
    private readonly TestDescriptor _test;

    internal TestDataContext(TestDescriptor test, CancellationToken cancellationToken)
    {
        _test = test;
        CancellationToken = cancellationToken;
    }

    /// <summary>The ID of the test method, which each row's test ID starts with.</summary>
    public string Uid => _test.Uid;

    /// <summary>The type that declares the test method.</summary>
    public Type TestClass => _test.TestClass;

    /// <summary>The test method's name.</summary>
    public string MethodName => _test.MethodName;

    /// <summary>The parameters of the test method.</summary>
    public IReadOnlyList<TestParameter> Parameters => _test.Parameters;

    /// <summary>Cancelled when the test session is cancelled.</summary>
    public CancellationToken CancellationToken { get; }
}

/// <summary>A data source that lists no rows, throws, or gives rows that cannot each have one stable test ID.</summary>
internal sealed class TestDataSourceException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Expands the tests that have data sources into one test per row, at discovery and in each process
/// that runs tests, so a test ID selects the same row in a fresh process.
/// </summary>
internal static class RowExpansion
{
    /// <summary>
    /// <paramref name="tests"/> with each test that has data sources replaced by its rows, or by one test
    /// under the method's ID that fails with the reason when a source fails.
    /// </summary>
    public static async Task<TestDescriptor[]> ExpandAsync(IReadOnlyList<TestDescriptor> tests, CancellationToken cancellationToken)
    {
        var expanded = new List<TestDescriptor>(tests.Count);
        foreach (var test in tests)
        {
            if (test.CreateDataSources is null)
            {
                expanded.Add(test);
                continue;
            }

            try
            {
                expanded.AddRange(await RowsAsync(test, cancellationToken));
            }
            catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
            {
                var reason = failure as TestDataSourceException
                    ?? new TestDataSourceException("The data sources of " + test.Uid + " could not be created: " + failure.Message, failure);
                expanded.Add(test.WithSourceFailure(reason));
            }
        }

        return expanded.ToArray();
    }

    private static async Task<List<TestDescriptor>> RowsAsync(TestDescriptor test, CancellationToken cancellationToken)
    {
        var sources = test.CreateDataSources!(test);
        if (sources.Count == 0)
        {
            throw new TestDataSourceException($"{test.Uid} has no data source that the runner can create. Look for warning VGT0006 on its attributes.");
        }

        var context = new TestDataContext(test, cancellationToken);
        var rows = new List<TestDescriptor>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var firsts = new Dictionary<string, TestRow>(StringComparer.Ordinal);
        for (var position = 0; position < sources.Count; position++)
        {
            var source = sources[position];
            var name = Name(source);
            var index = 0;
            try
            {
                await foreach (var row in source.GetRowsAsync(context).WithCancellation(cancellationToken))
                {
                    if (row is null)
                    {
                        throw new TestDataSourceException($"The data source {name} of {test.Uid} gave null for row {index}.");
                    }

                    Check(test, name, index, row);
                    string identity;
                    if (row.Key is { } key)
                    {
                        identity = "#key(" + Quote(key) + ")";
                        if (!keys.Add(identity))
                        {
                            throw new TestDataSourceException(
                                $"The data source {name} of {test.Uid} gives the key {Quote(key)} to more than one row. Each TestRow.Key must be unique, so that a test ID always selects the same row.");
                        }
                    }
                    else if (ValueIdentity(row.Values) is { } values)
                    {
                        if (firsts.TryGetValue(values, out var first) && !SameMetadata(first, row))
                        {
                            throw new TestDataSourceException(
                                $"Row {index} of the data source {name} of {test.Uid} has the values of an earlier row but a different DisplayName, Skip or Traits. " +
                                "Identical rows are told apart by their order, so their test IDs would not always select the same row. Give each row a TestRow.Key, or keep one of them.");
                        }

                        firsts.TryAdd(values, row);
                        var occurrence = occurrences.TryGetValue(values, out var count) ? count + 1 : 1;
                        occurrences[values] = occurrence;
                        identity = values + (occurrence > 1 ? "#" + occurrence.ToString(CultureInfo.InvariantCulture) : "");
                    }
                    else if (source.DeterministicReplay)
                    {
                        identity = "#index(" + (sources.Count > 1 ? position.ToString(CultureInfo.InvariantCulture) + "," : "") + index.ToString(CultureInfo.InvariantCulture) + ")";
                    }
                    else
                    {
                        var problem = $"Row {index} of the data source {name} of {test.Uid} has a value that is not a primitive, a string or an enum, ";
                        throw new TestDataSourceException(problem + (source is IRowSourceName
                            ? "so the row has no test ID. " +
                              "Set DeterministicReplay = true on the [RowSource] when the member returns the same rows in the same order in every process. " +
                              "Otherwise replace it with an ITestDataSource attribute that sets TestRow.Key on each row."
                            : "and the row has no TestRow.Key. " +
                              "Give each row a key, or declare that the source returns the same rows in the same order in every process (DeterministicReplay), so that a test ID always selects the same row."));
                    }

                    rows.Add(test.WithRow(test.Uid + identity, row.Values.ToArray(), row.DisplayName, row.Skip, [.. row.Traits ?? []]));
                    index++;
                }
            }
            catch (Exception failure) when (failure is not TestDataSourceException && !cancellationToken.IsCancellationRequested)
            {
                throw new TestDataSourceException($"The data source {name} of {test.Uid} threw while it listed its rows: {failure.Message}", failure);
            }

            if (index == 0)
            {
                throw new TestDataSourceException($"The data source {name} of {test.Uid} gave no rows. A source must give at least one row, so that the test cannot pass without running.");
            }
        }

        return rows;
    }

    /// <summary>Fails when the row has more values than the method has parameters, or a value that its parameter cannot take.</summary>
    private static void Check(TestDescriptor test, string name, int index, TestRow row)
    {
        var parameters = test.Parameters;
        if (row.Values.Count == 0 || row.Values.Count > parameters.Count)
        {
            throw new TestDataSourceException(
                $"Row {index} of the data source {name} of {test.Uid} has {row.Values.Count} values, but the method has {parameters.Count} parameter{(parameters.Count == 1 ? "" : "s")}.");
        }

        for (var i = 0; i < row.Values.Count; i++)
        {
            var value = row.Values[i];
            var type = parameters[i].Type;
            var accepts = value switch
            {
                null => !type.IsValueType || Nullable.GetUnderlyingType(type) is not null,
                IDeferredRowValue deferred => (Nullable.GetUnderlyingType(type) ?? type).IsAssignableFrom(deferred.ValueType),
                _ => (Nullable.GetUnderlyingType(type) ?? type).IsInstanceOfType(value),
            };
            if (!accepts)
            {
                throw new TestDataSourceException(
                    $"Row {index} of the data source {name} of {test.Uid} gives {DefaultNameFormatter.FormatValue(value)} ({value?.GetType().FullName ?? "null"}) for the parameter '{parameters[i].Name}' of type {parameters[i].TypeName}.");
            }
        }

        foreach (var trait in row.Traits ?? [])
        {
            if (string.IsNullOrEmpty(trait.Key) || trait.Value is null)
            {
                throw new TestDataSourceException(
                    $"Row {index} of the data source {name} of {test.Uid} has a trait with {(string.IsNullOrEmpty(trait.Key) ? "no name" : "a null value")}. Each trait of a TestRow needs a name and a value.");
            }
        }
    }

    private static bool SameMetadata(TestRow first, TestRow second) =>
        first.DisplayName == second.DisplayName &&
        first.Skip == second.Skip &&
        (first.Traits ?? []).SequenceEqual(second.Traits ?? []);

    private static string Name(ITestDataSource source) => source is IRowSourceName named ? named.Name : source.GetType().Name;

    /// <summary>
    /// <c>#row(Type:value,...)</c>, in the form a literal <c>[Row]</c> ID takes, when every value is null, a
    /// primitive, a decimal, a string or an enum. Null otherwise.
    /// </summary>
    private static string? ValueIdentity(IReadOnlyList<object?> values)
    {
        var text = new StringBuilder("#row(");
        for (var i = 0; i < values.Count; i++)
        {
            if (i > 0)
            {
                text.Append(',');
            }

            var value = values[i];
            if (value is null)
            {
                text.Append("null");
                continue;
            }

            var type = value.GetType();
            string? canonical = value switch
            {
                string item => Quote(item),
                char item => Quote(item.ToString()).Replace('"', '\''),
                bool item => item ? "true" : "false",
                float item => item.ToString("R", CultureInfo.InvariantCulture),
                double item => item.ToString("R", CultureInfo.InvariantCulture),
                Enum item => Convert.ToString(Convert.ChangeType(item, Enum.GetUnderlyingType(type), CultureInfo.InvariantCulture), CultureInfo.InvariantCulture),
                decimal or sbyte or byte or short or ushort or int or uint or long or ulong or nint or nuint => Convert.ToString(value, CultureInfo.InvariantCulture),
                _ => null,
            };
            if (canonical is null)
            {
                return null;
            }

            text.Append((type.FullName ?? type.Name).Replace('+', '.')).Append(':').Append(canonical);
        }

        return text.Append(')').ToString();
    }

    private static string Quote(string value)
    {
        var text = new StringBuilder("\"");
        foreach (var character in value)
        {
            switch (character)
            {
                case '"':
                    text.Append("\\\"");
                    break;
                case '\\':
                    text.Append("\\\\");
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case '\r':
                    text.Append("\\r");
                    break;
                case '\t':
                    text.Append("\\t");
                    break;
                default:
                    if (char.IsControl(character))
                    {
                        text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        text.Append(character);
                    }

                    break;
            }
        }

        return text.Append('"').ToString();
    }
}

/// <summary>
/// A data source that generated code creates, with a name for messages, such as <c>[RowSource("Prices")]</c>. An
/// attribute that a project writes never implements it. Of these sources, only a <c>[RowSource]</c> gives a row without a key.
/// </summary>
internal interface IRowSourceName
{
    string Name { get; }
}

/// <summary>
/// The rows of a <c>[RowSource]</c> member, each converted to the method's parameter types by generated code. A row
/// that is one case of <c>Generate.EachInvalid</c> or <c>Generate.Pairwise</c> takes the case's key, such as
/// <c>Customer.Email:EmailAddress</c> or <c>Quantity:Minimum Note:Null</c>.
/// </summary>
internal sealed class MemberRowSource<T>(string name, Func<IAsyncEnumerable<T>> rows, Func<T, object?[]> values, bool deterministicReplay)
    : ITestDataSource, IRowSourceName
{
    public string Name { get; } = name;

    public bool DeterministicReplay { get; } = deterministicReplay;

    public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
    {
        await foreach (var row in rows().WithCancellation(context.CancellationToken))
        {
            var converted = values(row);
            var key = converted switch
            {
                [IInvalidCase invalid] => invalid.Key,
                [IPairwiseCase pair] => pair.Key,
                _ => null,
            };
            yield return new TestRow(converted) { Key = key };
        }
    }
}

/// <summary>
/// A row value that the runner reads when the test runs rather than at discovery, such as the value of an
/// <c>InvalidCase&lt;T&gt;</c> for a parameter of type <c>T</c>, which a scope of the attempt makes.
/// </summary>
internal interface IDeferredRowValue
{
    /// <summary>The type of the value that <see cref="Read"/> gives.</summary>
    Type ValueType { get; }

    /// <summary>The value, read in the scope of the running attempt.</summary>
    object? Read();
}

/// <summary>The value of an <see cref="InvalidCase{T}"/> for a parameter of type <typeparamref name="T"/>. A display name shows its key.</summary>
internal sealed class InvalidCaseValue<T>(InvalidCase<T> invalid) : IDeferredRowValue
{
    public Type ValueType => typeof(T);

    public object? Read() => invalid.Value;

    public override string ToString() => invalid.Key;
}

/// <summary>
/// The rows of <c>[InvalidData]</c>: one for each case of <c>Generate.EachInvalid&lt;T&gt;</c>, keyed by the case's
/// key, in breadth-first order. The first <c>maxRows</c> run, and each row past them is skipped.
/// </summary>
internal sealed class InvalidRowSource<T>(string name, Func<IReadOnlyList<InvalidCase<T>>> cases, int maxRows, bool asValue)
    : ITestDataSource, IRowSourceName
{
    public string Name { get; } = name;

    public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
    {
        var ordered = BreadthFirst(cases());
        for (var i = 0; i < ordered.Count; i++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var invalid = ordered[i];
            yield return new TestRow(asValue ? new InvalidCaseValue<T>(invalid) : invalid)
            {
                Key = invalid.Key,
                Skip = i < maxRows ? null : Skipped(i, ordered.Count),
            };
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// <paramref name="cases"/> with the first case of each path in the order of the paths' first cases, then the
    /// second case of each path, and so on. The order depends only on the plan, so every process keeps the same rows.
    /// </summary>
    internal static List<InvalidCase<T>> BreadthFirst(IReadOnlyList<InvalidCase<T>> cases)
    {
        var paths = new List<List<InvalidCase<T>>>();
        var byPath = new Dictionary<string, List<InvalidCase<T>>>(StringComparer.Ordinal);
        foreach (var invalid in cases)
        {
            if (!byPath.TryGetValue(invalid.Path, out var path))
            {
                path = [];
                byPath.Add(invalid.Path, path);
                paths.Add(path);
            }

            path.Add(invalid);
        }

        var ordered = new List<InvalidCase<T>>(cases.Count);
        for (var round = 0; ordered.Count < cases.Count; round++)
        {
            foreach (var path in paths)
            {
                if (round < path.Count)
                {
                    ordered.Add(path[round]);
                }
            }
        }

        return ordered;
    }

    private string Skipped(int index, int count) => string.Create(
        CultureInfo.InvariantCulture,
        $"{Name} runs the first {maxRows} of the {count} rules, breadth first by path, because MaxRows is {maxRows}. This rule is number {index + 1}. Raise MaxRows to run it.");
}

/// <summary>The data sources that generated registrations create.</summary>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public static class TestDataSources
{
    /// <summary>The rows of a <c>[RowSource]</c> member that returns <c>IEnumerable&lt;T&gt;</c>.</summary>
    /// <param name="name">The attribute as messages show it, such as <c>[RowSource("Orders")]</c>.</param>
    /// <param name="rows">Reads the member.</param>
    /// <param name="values">Converts a row to the values of the method's first parameters.</param>
    /// <param name="deterministicReplay">The <c>DeterministicReplay</c> of the attribute.</param>
    public static ITestDataSource Member<T>(string name, Func<IEnumerable<T>> rows, Func<T, object?[]> values, bool deterministicReplay) =>
        new MemberRowSource<T>(name, () => ToAsync(rows()), values, deterministicReplay);

    /// <summary>The rows of a <c>[RowSource]</c> member that returns <c>IAsyncEnumerable&lt;T&gt;</c>.</summary>
    /// <param name="name">The attribute as messages show it, such as <c>[RowSource("Orders")]</c>.</param>
    /// <param name="rows">Reads the member.</param>
    /// <param name="values">Converts a row to the values of the method's first parameters.</param>
    /// <param name="deterministicReplay">The <c>DeterministicReplay</c> of the attribute.</param>
    public static ITestDataSource AsyncMember<T>(string name, Func<IAsyncEnumerable<T>> rows, Func<T, object?[]> values, bool deterministicReplay) =>
        new MemberRowSource<T>(name, rows, values, deterministicReplay);

    /// <summary>The rows of <c>[InvalidData]</c>, one for each case of <c>Generate.EachInvalid&lt;T&gt;</c>.</summary>
    /// <param name="name">The attribute as messages show it, such as <c>[InvalidData(MaxRows = 20)]</c>.</param>
    /// <param name="cases">Lists the cases.</param>
    /// <param name="maxRows">The most rows that run. Each row past them is skipped.</param>
    /// <param name="asValue">True when the first parameter is <typeparamref name="T"/>, which then gets the case's value when the test runs.</param>
    public static ITestDataSource Invalid<T>(string name, Func<IReadOnlyList<InvalidCase<T>>> cases, int maxRows, bool asValue) =>
        new InvalidRowSource<T>(name, cases, maxRows, asValue);

    /// <summary>
    /// <paramref name="members"/>, then the attributes of <paramref name="test"/>'s method that implement
    /// <see cref="ITestDataSource"/>, in source order.
    /// </summary>
    /// <param name="test">The test method.</param>
    /// <param name="members">The <c>[RowSource]</c> members.</param>
    public static IReadOnlyList<ITestDataSource> With(TestDescriptor test, params ITestDataSource[] members) =>
        [.. members, .. test.CreateMethodAttributes().OfType<ITestDataSource>()];

    private static async IAsyncEnumerable<T> ToAsync<T>(IEnumerable<T> rows, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return row;
        }

        await Task.CompletedTask;
    }
}
