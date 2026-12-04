using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdBuild;

/// <summary>
/// The test files of one assembly of the <c>--writers</c> benchmark, built against VerificationGlue.Tests. Each
/// class holds up to ten <c>[VerifyTest]</c> methods and one field of a nested type, and each test takes one
/// parameter of a type the runner constructs, so the registration generator writes a JSON writer for each type.
/// </summary>
public sealed class WriterSources(string assemblyName, int tests)
{
    public const int TestsPerClass = 10;

    public int Classes => (tests + TestsPerClass - 1) / TestsPerClass;

    public IEnumerable<(string Path, string Text)> Files()
    {
        yield return ("Order.cs", $$"""
            using System.Collections.Generic;

            namespace {{assemblyName}};

            public sealed record Customer(string Name, string City);

            public sealed record Line(string Sku, int Quantity);

            public sealed class Order
            {
                public int Id { get; set; }

                public string Name { get; set; } = "";

                public IReadOnlyList<int> Lines { get; set; } = [];

                public Customer? Customer { get; set; }

                public List<Line> Items { get; } = new();
            }

            public sealed class Basket
            {
                public int Count { get; set; }

                public Customer? Owner { get; set; }
            }

            """);

        for (var index = 0; index < Classes; index++)
        {
            var first = index * TestsPerClass;
            var count = Math.Min(TestsPerClass, tests - first);
            yield return ($"OrderTests{index}.cs", Class(index, Enumerable.Range(first, count)));
        }
    }

    private string Class(int index, IEnumerable<int> testNumbers) => $$"""
        using VerificationGlue.Tests;

        namespace {{assemblyName}};

        public class OrderTests{{index}}
        {
            private readonly Order _order = new() { Id = {{index + 1}}, Name = "order{{index}}", Lines = [1, 2, 3], Customer = new("customer{{index}}", "Paris") };
        {{string.Concat(testNumbers.Select(Test))}}
        }

        """;

    private static string Test(int test) => $$"""


            [VerifyTest]
            public void Test{{test}}(Basket basket)
            {
                var count = _order.Lines.Count + basket.Count + {{test}};
            }
        """;
}
