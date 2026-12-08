using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdBuild;

/// <summary>
/// The test files of one benchmark assembly. Each class holds up to ten <c>[VerifyTest]</c> methods.
/// Each test has <c>callsPerTest</c> fluent checks and one <c>VerifyEquivalent</c> call, so the build
/// writes comparers and the module initializer that registers them. With <paramref name="realVerifyTest"/>
/// the tests use <c>[VerifyTest]</c> from VerificationGlue.Tests, and otherwise a stand-in attribute that no
/// generator reads.
/// </summary>
public sealed class TestSources(string assemblyName, int tests, int callsPerTest, bool realVerifyTest = false)
{
    public const int TestsPerClass = 10;

    internal static readonly Func<int, string>[] Shapes =
    [
        _ => "order.Should().NotBeNull()",
        test => $"order.Id.Should().Be({test + 1})",
        _ => "order.Name.Should().NotBe(\"x\")",
        _ => "count.Should().BeGreaterThan(0)",
        _ => "(count <= 3 && order.Id >= 1).Should().BeTrue()",
        test => $"order.Name.Should().Be(\"order{test}\")",
        _ => "order.Name.Should().StartWith(\"order\")",
        _ => "order.Name.Should().NotBeNullOrEmpty()",
        _ => "(order.Lines[0] == 1 || order.Lines[1] == 2).Should().BeTrue()",
        _ => "(order.Lines.Count + count).Should().Be(6)",
    ];

    public int Classes => (tests + TestsPerClass - 1) / TestsPerClass;

    /// <summary>Every call: the fluent checks and the <c>VerifyEquivalent</c> call in each test.</summary>
    public int Calls => (tests * callsPerTest) + EquivalentCalls;

    /// <summary>The <c>VerifyEquivalent</c> calls: one in each test.</summary>
    public int EquivalentCalls => tests;

    public IEnumerable<(string Path, string Text)> Files()
    {
        yield return ("Order.cs", $$"""
            using System.Collections.Generic;

            namespace {{assemblyName}};

            public sealed class Order(int id, string name, IReadOnlyList<int> lines)
            {
                public int Id { get; } = id;

                public string Name { get; } = name;

                public IReadOnlyList<int> Lines { get; } = lines;
            }

            public sealed record Customer(string Name, string City);

            public sealed record Line(string Sku, int Quantity);

            public sealed record Snapshot(int Id, Customer Customer, List<Line> Lines, Dictionary<string, int> Stock);

            """);

        if (!realVerifyTest)
        {
            yield return ("VerifyTestAttribute.cs", $$"""
                namespace {{assemblyName}};

                [System.AttributeUsage(System.AttributeTargets.Method)]
                public sealed class VerifyTestAttribute : System.Attribute
                {
                }

                """);
        }

        for (var index = 0; index < Classes; index++)
        {
            var first = index * TestsPerClass;
            var count = Math.Min(TestsPerClass, tests - first);
            yield return ($"OrderTests{index}.cs", Class(index, Enumerable.Range(first, count)));
        }
    }

    private string Class(int index, IEnumerable<int> testNumbers)
    {
        var methods = string.Join("\n", testNumbers.Select(Test));
        var usings = realVerifyTest ? "using VerificationGlue.Fluent;\nusing VerificationGlue.Tests;" : "using VerificationGlue.Fluent;";
        return $$"""
            {{usings}}
            using static VerificationGlue.VerifySyntax;

            namespace {{assemblyName}};

            public class OrderTests{{index}}
            {{{methods}}
            }

            """;
    }

    private string Test(int test)
    {
        var calls = string.Concat(Enumerable.Range(0, callsPerTest).Select(call => $"        {Shapes[call % Shapes.Length](test)};\n"));
        return $$"""

                [VerifyTest]
                public void Test{{test}}()
                {
                    var order = new Order({{test + 1}}, "order{{test}}", new[] { 1, 2, 3 });
                    var count = order.Lines.Count;
            {{calls}}        var snapshot = new Snapshot(order.Id, new Customer(order.Name, "Paris"), [new Line("A-1", count)], new() { ["A-1"] = 3 });
                    VerifyEquivalent(snapshot, new Snapshot({{test + 1}}, new Customer("order{{test}}", "Paris"), [new Line("A-1", 3)], new() { ["A-1"] = 3 }));
                }
            """;
    }
}
