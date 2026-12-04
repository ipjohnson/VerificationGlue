using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace VerificationGlue.Tests;

/// <summary>The value of <c>--partition</c>: run the <see cref="Index"/>th of <see cref="Count"/> fixed parts of the tests.</summary>
internal readonly record struct TestPartition(int Index, int Count)
{
    /// <summary>The value of <c>--partition</c>, or null when it is not set. <see cref="PartitionOption"/> has validated it.</summary>
    public static TestPartition? Read(ICommandLineOptions options) =>
        options.TryGetOptionArgumentList(PartitionOption.OptionName, out var arguments) && TryParse(arguments[0], out var partition) ? partition : null;

    /// <summary>Reads <c>index/count</c>, two decimal integers of ASCII digits with <c>1 &lt;= index &lt;= count</c>.</summary>
    public static bool TryParse(string text, out TestPartition partition)
    {
        partition = default;
        var slash = text.IndexOf('/');
        if (slash < 0
            || !int.TryParse(text.AsSpan(0, slash), NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || !int.TryParse(text.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            || index < 1
            || index > count)
        {
            return false;
        }

        partition = new TestPartition(index, count);
        return true;
    }

    public override string ToString() => Index.ToString(CultureInfo.InvariantCulture) + "/" + Count.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Registers <c>--partition</c>, which selects one of a fixed number of parts of the tests, and rejects a
/// value that does not parse before any test runs. The syntax is that of MTP's <c>ITestPartitioningCapability</c>.
/// </summary>
internal sealed class PartitionOption : ICommandLineOptionsProvider
{
    public const string OptionName = "partition";

    public string Uid => "VerificationGlue.Tests.Partition";

    public string Version => "1.0.0";

    public string DisplayName => "VerificationGlue.Tests partition";

    public string Description => "Runs one of a fixed number of parts of the tests.";

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions() =>
    [
        new(
            OptionName,
            "Runs one of a fixed number of parts of the tests, such as '2/4' for the second of four. The runs '1/4' to '4/4' together run each test once. " +
            "Classes that share a [Resource] key, a schedule group with a MaxParallel limit or a [RunAfter] group stay in one part.",
            ArgumentArity.ExactlyOne,
            isHidden: false),
    ];

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments) =>
        TestPartition.TryParse(arguments[0], out _)
            ? ValidationResult.ValidTask
            : ValidationResult.InvalidTask(
                $"The --{OptionName} value '{arguments[0]}' is not valid: it must be <index>/<count>, two whole numbers with 1 <= index <= count, such as 2/4.");

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions) => ValidationResult.ValidTask;
}

/// <summary>
/// A set of test classes that must run in one process, because a <c>[Resource]</c> key, a schedule group
/// with a limit or a <c>[RunAfter]</c> group links them. <c>--partition</c> assigns whole units.
/// </summary>
internal sealed class PartitionUnit
{
    private const string Version = "verificationglue.partition.v1";

    private readonly byte[] _hash;

    private PartitionUnit(string assemblyName, string[] classes, int testCount)
    {
        AssemblyName = assemblyName;
        Classes = classes;
        TestCount = testCount;
        _hash = Hash([Version, assemblyName, .. classes]);
    }

    /// <summary>The simple name of the assembly of the unit's first class.</summary>
    public string AssemblyName { get; }

    /// <summary>The <see cref="TestDescriptor.FullTypeName"/> of each class of the unit, in ordinal order.</summary>
    public IReadOnlyList<string> Classes { get; }

    /// <summary>The registered tests of the unit's classes. A method with a runtime data source counts once.</summary>
    public int TestCount { get; }

    /// <summary>The one-based partition of the unit among <paramref name="count"/> partitions.</summary>
    public int Partition(int count) => (int)(BinaryPrimitives.ReadUInt64BigEndian(_hash) % (ulong)count) + 1;

    /// <summary>
    /// The units of <paramref name="tests"/>, the registered tests before rows are expanded. Two classes are
    /// in one unit when a test of each holds the same <c>[Resource]</c> key, when a test of each is in the
    /// same group other than <c>default</c> and a test of that group declares a <c>MaxParallel</c> above 0,
    /// or when a test of one is in a group that a test of the other names in <c>[RunAfter]</c>. Ordered by
    /// their first class.
    /// </summary>
    public static IReadOnlyList<PartitionUnit> Build(IReadOnlyList<TestDescriptor> tests)
    {
        var parent = new Dictionary<string, string>(StringComparer.Ordinal);
        var assemblies = new Dictionary<string, string>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var resources = new Dictionary<string, string>(StringComparer.Ordinal);
        var groups = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var limited = new HashSet<string>(StringComparer.Ordinal);
        var runAfter = new List<(string Group, string Before)>();

        foreach (var test in tests)
        {
            var name = test.FullTypeName;
            if (!parent.ContainsKey(name))
            {
                parent.Add(name, name);
                assemblies.Add(name, test.TestClass.Assembly.GetName().Name ?? "");
            }

            counts[name] = counts.GetValueOrDefault(name) + 1;
            foreach (var key in test.Resources)
            {
                if (resources.TryGetValue(key, out var holder))
                {
                    Join(holder, name);
                }
                else
                {
                    resources.Add(key, name);
                }
            }

            if (!groups.TryGetValue(test.ScheduleGroup, out var members))
            {
                members = [];
                groups.Add(test.ScheduleGroup, members);
            }

            members.Add(name);
            if (test.MaxParallel > 0 && test.ScheduleGroup != ScheduleGroupAttribute.DefaultName)
            {
                limited.Add(test.ScheduleGroup);
            }

            foreach (var group in test.RunAfter)
            {
                runAfter.Add((test.ScheduleGroup, group));
            }
        }

        foreach (var group in limited)
        {
            JoinAll(groups[group], null);
        }

        foreach (var (group, before) in runAfter)
        {
            JoinAll(groups[group], groups.GetValueOrDefault(before));
        }

        return parent.Keys.ToArray()
            .GroupBy(Find, StringComparer.Ordinal)
            .Select(unit =>
            {
                var classes = unit.Order(StringComparer.Ordinal).ToArray();
                return new PartitionUnit(assemblies[classes[0]], classes, classes.Sum(name => counts[name]));
            })
            .OrderBy(unit => unit.Classes[0], StringComparer.Ordinal)
            .ToArray();

        string Find(string name)
        {
            while (parent[name] is var next && next != name)
            {
                parent[name] = parent[next];
                name = next;
            }

            return name;
        }

        void Join(string first, string second)
        {
            var a = Find(first);
            var b = Find(second);
            if (a != b)
            {
                parent[a] = b;
            }
        }

        void JoinAll(List<string> members, List<string>? more)
        {
            var first = members[0];
            foreach (var member in more is null ? members : members.Concat(more))
            {
                Join(first, member);
            }
        }
    }

    /// <summary>
    /// The line the runner writes before the first test of <paramref name="partition"/> starts, such as
    /// <c>Partition 2/4 runs 5 of 17 units with 212 of 830 tests. The largest unit has 9 classes and 140 tests.</c>
    /// </summary>
    public static string Describe(TestPartition partition, IReadOnlyList<PartitionUnit> units, IReadOnlyList<PartitionUnit> selected)
    {
        var text = new StringBuilder()
            .Append("Partition ").Append(partition.ToString())
            .Append(" runs ").Append(selected.Count).Append(" of ").Append(Plural(units.Count, "unit"))
            .Append(" with ").Append(selected.Sum(unit => unit.TestCount)).Append(" of ").Append(Plural(units.Sum(unit => unit.TestCount), "test")).Append('.');
        if (selected.Count > 0)
        {
            var largest = selected.OrderByDescending(unit => unit.TestCount).ThenByDescending(unit => unit.Classes.Count).First();
            text.Append(" The largest unit has ").Append(Plural(largest.Classes.Count, "class", "classes"))
                .Append(" and ").Append(Plural(largest.TestCount, "test")).Append('.');
        }

        return text.ToString();
    }

    private static string Plural(int count, string one, string? many = null) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many ?? one + "s");

    /// <summary>SHA-256 of each field's UTF-8 bytes after its byte length as a big-endian <see cref="uint"/>.</summary>
    internal static byte[] Hash(IReadOnlyList<string> fields)
    {
        var encoded = new List<byte>();
        Span<byte> length = stackalloc byte[4];
        foreach (var field in fields)
        {
            var bytes = Encoding.UTF8.GetBytes(field);
            BinaryPrimitives.WriteUInt32BigEndian(length, (uint)bytes.Length);
            encoded.AddRange(length.ToArray());
            encoded.AddRange(bytes);
        }

        return SHA256.HashData(encoded.ToArray());
    }
}
