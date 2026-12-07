using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdBuild;

/// <summary>A build of the <c>--frameworks</c> benchmark: the same tests under one test framework or none.</summary>
public enum Framework
{
    Plain,
    XunitV3,
    NUnit,
    MSTest,
    VerificationGlue,
    VerificationGlueGeneratorsOff,
}

/// <summary>What each test method of the <c>--frameworks</c> benchmark holds.</summary>
public enum BodyShape
{
    /// <summary>Nothing: the test method and its attribute.</summary>
    Empty,

    /// <summary>The checks of <see cref="TestSources.Shapes"/>, in each framework's own assert style.</summary>
    Checks,
}

/// <summary>
/// The test files of one assembly of the <c>--frameworks</c> benchmark. Each class holds up to ten test methods.
/// The checks of <see cref="BodyShape.Checks"/> test the same conditions in every framework: plain
/// <c>if (...) throw</c> statements in <see cref="Framework.Plain"/>, <c>Assert.*</c> in xunit v3 and MSTest,
/// <c>Assert.That</c> constraints in NUnit, and the fluent checks of <see cref="TestSources"/> in VerificationGlue.
/// </summary>
public sealed class FrameworkSources(Framework framework, BodyShape shape, string assemblyName, int tests, int checksPerTest)
{
    public const int TestsPerClass = 10;

    /// <summary>The same condition as each entry of <see cref="TestSources.Shapes"/>, in the other frameworks.</summary>
    private static readonly Func<int, Check>[] Checks =
    [
        _ => new("order is null", "Assert.NotNull(order)", "Assert.That(order, Is.Not.Null)", "Assert.IsNotNull(order)"),
        test => new($"order.Id != {test + 1}", $"Assert.Equal({test + 1}, order.Id)", $"Assert.That(order.Id, Is.EqualTo({test + 1}))", $"Assert.AreEqual({test + 1}, order.Id)"),
        _ => new("order.Name == \"x\"", "Assert.NotEqual(\"x\", order.Name)", "Assert.That(order.Name, Is.Not.EqualTo(\"x\"))", "Assert.AreNotEqual(\"x\", order.Name)"),
        _ => new("count <= 0", "Assert.True(count > 0)", "Assert.That(count, Is.GreaterThan(0))", "Assert.IsGreaterThan(0, count)"),
        _ => new("!(count <= 3 && order.Id >= 1)", "Assert.True(count <= 3 && order.Id >= 1)", "Assert.That(count <= 3 && order.Id >= 1, Is.True)", "Assert.IsTrue(count <= 3 && order.Id >= 1)"),
        test => new($"order.Name != \"order{test}\"", $"Assert.Equal(\"order{test}\", order.Name)", $"Assert.That(order.Name, Is.EqualTo(\"order{test}\"))", $"Assert.AreEqual(\"order{test}\", order.Name)"),
        _ => new("!order.Name.StartsWith(\"order\", StringComparison.Ordinal)", "Assert.StartsWith(\"order\", order.Name)", "Assert.That(order.Name, Does.StartWith(\"order\"))", "Assert.StartsWith(\"order\", order.Name)"),
        _ => new("string.IsNullOrEmpty(order.Name)", "Assert.NotEmpty(order.Name)", "Assert.That(order.Name, Is.Not.Null.And.Not.Empty)", "Assert.IsFalse(string.IsNullOrEmpty(order.Name))"),
        _ => new("!(order.Lines[0] == 1 || order.Lines[1] == 2)", "Assert.True(order.Lines[0] == 1 || order.Lines[1] == 2)", "Assert.That(order.Lines[0] == 1 || order.Lines[1] == 2, Is.True)", "Assert.IsTrue(order.Lines[0] == 1 || order.Lines[1] == 2)"),
        _ => new("order.Lines.Count + count != 6", "Assert.Equal(6, order.Lines.Count + count)", "Assert.That(order.Lines.Count + count, Is.EqualTo(6))", "Assert.AreEqual(6, order.Lines.Count + count)"),
    ];

    public int Classes => (tests + TestsPerClass - 1) / TestsPerClass;

    public IEnumerable<(string Path, string Text)> Files()
    {
        if (shape == BodyShape.Checks)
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
        var usings = (framework, shape) switch
        {
            (Framework.Plain, BodyShape.Empty) => "",
            (Framework.Plain, _) => "using System;\n",
            (Framework.XunitV3, _) => "using Xunit;\n",
            (Framework.NUnit, _) => "using NUnit.Framework;\n",
            (Framework.MSTest, _) => "using Microsoft.VisualStudio.TestTools.UnitTesting;\n",
            (_, BodyShape.Empty) => "using VerificationGlue.Tests;\n",
            _ => "using VerificationGlue.Fluent;\nusing VerificationGlue.Tests;\n",
        };
        var classAttribute = framework == Framework.MSTest ? "[TestClass]\n" : "";
        return $$"""
            {{usings}}
            namespace {{assemblyName}};

            {{classAttribute}}public class OrderTests{{index}}
            {{{string.Join("\n", testNumbers.Select(Test))}}
            }

            """;
    }

    private string Test(int test)
    {
        var attribute = framework switch
        {
            Framework.Plain => "",
            Framework.XunitV3 => "    [Fact]\n",
            Framework.NUnit => "    [Test]\n",
            Framework.MSTest => "    [TestMethod]\n",
            _ => "    [VerifyTest]\n",
        };
        var body = shape == BodyShape.Empty ? "" : $$"""
                    var order = new Order({{test + 1}}, "order{{test}}", new[] { 1, 2, 3 });
                    var count = order.Lines.Count;
            {{string.Concat(Enumerable.Range(0, checksPerTest).Select(call => $"        {Statement(call % Checks.Length, test)}\n"))}}
            """;
        return $$"""

            {{attribute}}    public void Test{{test}}()
                {
            {{body}}    }
            """;
    }

    private string Statement(int index, int test)
    {
        if (framework is Framework.VerificationGlue or Framework.VerificationGlueGeneratorsOff)
        {
            return TestSources.Shapes[index](test) + ";";
        }

        var check = Checks[index](test);
        return framework switch
        {
            Framework.Plain => $"if ({check.PlainFailure}) throw new InvalidOperationException();",
            Framework.XunitV3 => check.Xunit + ";",
            Framework.NUnit => check.NUnit + ";",
            _ => check.MSTest + ";",
        };
    }

    /// <param name="PlainFailure">The condition under which the plain check throws.</param>
    private sealed record Check(string PlainFailure, string Xunit, string NUnit, string MSTest);
}
