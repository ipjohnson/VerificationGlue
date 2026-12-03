using System.Reflection;

namespace VerificationGlue.Generator.Specs;

public class LambdaSpecs
{
    private const string Path = "/repo/Project/Tests/Lambdas.cs";

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public sealed record Line(string Sku, int Quantity);

        public sealed class Order(int id, string shipping, List<Line> lines)
        {
            public int Id { get; } = id;
            public string Shipping { get; } = shipping;
            public List<Line> Lines { get; } = lines;
            public int Total => Lines.Sum(line => line.Quantity * 10);
            public override string ToString() => "order " + Id;
        }

        public class Base
        {
            protected int Inherited => 9;
        }

        public sealed class Cases : Base
        {
            private readonly Order _order = NewOrder();
            private static int limit = 3;
            private const int Most = 2;
            private int Expected => 50;
            public int Width { get; } = 4;

            public static Order NewOrder() => new(7, "standard", [new("a", 1), new("b", 3)]);

            public void Local()
            {
                var x = 4;
                Verify(() => x == 7); /*Local*/
            }

            public void Parameter() => WithWidth(4);

            private void WithWidth(int width) => Verify(() => width == 5); /*Parameter*/

            public void MemberChain()
            {
                var order = NewOrder();
                Verify(() => order.Total == 50); /*MemberChain*/
            }

            public void ShortCircuit()
            {
                var order = NewOrder();
                Verify(() => order.Shipping.StartsWith("express") && order.Lines.Count < 3); /*ShortCircuit*/
            }

            public void LoopScope()
            {
                var most = 1;
                for (var i = 0; i < 3; i++)
                {
                    var doubled = i * 2;
                    Verify(() => doubled < most); /*LoopScope*/
                }
            }

            public void ThisMember() => Verify(() => Width == 5); /*ThisMember*/

            public void ThisAndLocal()
            {
                var extra = 1;
                Verify(() => this.Width + extra == 7); /*ThisAndLocal*/
            }

            public void PrivateMembers() => Verify(() => _order.Total == Expected); /*PrivateMembers*/

            public void PrivateMethod()
            {
                var sku = "c";
                Verify(() => HasSku(sku)); /*PrivateMethod*/
            }

            private bool HasSku(string sku) => _order.Lines.Any(line => line.Sku == sku);

            public void PrivateStatic()
            {
                var count = 4;
                Verify(() => count <= limit && count <= Most); /*PrivateStatic*/
            }

            public void Protected() => Verify(() => Inherited == 10); /*Protected*/

            public void NestedLambda()
            {
                var order = NewOrder();
                var minimum = 5;
                Verify(() => order.Lines.Any(line => line.Quantity >= minimum)); /*NestedLambda*/
            }

            public void NoCaptures() => Verify(() => NewOrder().Id == 8); /*NoCaptures*/

            public void SideEffect()
            {
                var queue = new Queue<int>([1, 2, 3]);
                try
                {
                    Verify(() => queue.Dequeue() == 7); /*SideEffect*/
                }
                finally
                {
                    Remaining = queue.Count;
                }
            }

            public int Remaining { get; private set; }

            public void ThrowsInside()
            {
                Order? order = null;
                Verify(() => order!.Total == 1);
            }

            public void Writes()
            {
                var count = 0;
                Verify(() => ++count == 2); /*Writes*/
            }

            public void LocalFunction()
            {
                var n = 3;
                Verify(() => IsEven(n)); /*LocalFunction*/
                static bool IsEven(int value) => value % 2 == 0;
            }

            private sealed record Secret(int Value);

            public void PrivateType()
            {
                var secret = new Secret(3);
                Verify(() => secret.Value == 4); /*PrivateType*/
            }

            public void Generic() => GenericOf(4);

            private static void GenericOf<T>(T value) => Verify(() => value!.Equals(5)); /*Generic*/

            public void Delegate()
            {
                Func<bool> never = () => false;
                Verify(never); /*Delegate*/
            }

            public void CheckWithoutScope()
            {
                var x = 4;
                Check(() => x == 7); /*CheckWithoutScope*/
            }

            public async Task Async()
            {
                var order = NewOrder();
                await Task.Yield();
                var shipped = order.Lines.Count;
                Verify(() => shipped == 3); /*Async*/
            }

            private const string Reason = "x is wrong";

            public void MessageLiteral()
            {
                var x = 4;
                Verify(() => x == 7, "x is wrong"); /*MessageLiteral*/
            }

            public void MessageConstant()
            {
                var x = 4;
                Verify(() => x == 7, Reason); /*MessageConstant*/
            }

            public void MessageLocal()
            {
                var x = 4;
                var reason = "x is wrong";
                Verify(() => x == 7, reason); /*MessageLocal*/
            }

            public void MessageNamed()
            {
                var x = 4;
                Verify(message: "x is wrong", condition: () => x == 7); /*MessageNamed*/
            }

            public void CheckMessage()
            {
                var x = 4;
                Check(() => x == 7, "x is wrong"); /*CheckMessage*/
            }

            public void MessageFallback()
            {
                var n = 3;
                Verify(() => IsOdd(n) == false, "n is odd"); /*MessageFallback*/
                static bool IsOdd(int value) => value % 2 == 1;
            }

            public void CheckMessageFallback()
            {
                var n = 3;
                Check(() => IsOdd(n) == false, "n is odd"); /*CheckMessageFallback*/
                static bool IsOdd(int value) => value % 2 == 1;
            }

            public void NamedExpression()
            {
                var x = 4;
                Verify(() => x == 7, expression: "() => the x"); /*NamedExpression*/
            }

            public void Passes()
            {
                var x = 7;
                Verify(() => x == 7);
                Check(() => x == 7);
                Verify(() => HasSku("a") && _order.Total == 40 && Width == 4);
            }
        }

        public sealed class Primary(int size)
        {
            public void Check() => Verify(() => size == 5); /*Primary*/
        }
        """;

    private static readonly Lazy<Assembly> Compiled = new(() => GeneratorHarness.Load((Path, Source)));

    public static IEnumerable<(string Method, string Expected)> Messages =>
    [
        ("Local", "Verify failed: x == 7\n  x → 4"),
        ("Parameter", "Verify failed: width == 5\n  width → 4"),
        ("MemberChain", "Verify failed: order.Total == 50\n  order.Total → 40\n  order       → order 7"),
        ("ShortCircuit",
            "Verify failed: order.Shipping.StartsWith(\"express\") && order.Lines.Count < 3\n" +
            "  order.Shipping.StartsWith(\"express\") → false\n" +
            "  order.Shipping                       → \"standard\"\n" +
            "  order                                → order 7\n" +
            "  order.Lines.Count < 3                → <not evaluated>\n" +
            "  order.Lines.Count                    → <not evaluated>\n" +
            "  order.Lines                          → <not evaluated>"),
        ("LoopScope", "Verify failed: doubled < most\n  doubled → 2\n  most    → 1"),
        ("ThisMember", "Verify failed: Width == 5\n  Width → 4"),
        ("ThisAndLocal", "Verify failed: this.Width + extra == 7\n  this.Width + extra → 5\n  this.Width         → 4\n  extra              → 1"),
        ("PrivateMembers", "Verify failed: _order.Total == Expected\n  _order.Total → 40\n  _order       → order 7\n  Expected     → 50"),
        ("PrivateMethod", "Verify failed: HasSku(sku)\n  sku → \"c\""),
        ("PrivateStatic", "Verify failed: count <= limit && count <= Most\n  count <= limit → false\n  count          → 4\n  limit          → 3\n  count <= Most  → <not evaluated>"),
        ("Protected", "Verify failed: Inherited == 10\n  Inherited → 9"),
        ("NestedLambda", "Verify failed: order.Lines.Any(line => line.Quantity >= minimum)\n  order.Lines → 2 items\n                  Line { Sku = a, Quantity = 1 }\n                  Line { Sku = b, Quantity = 3 }\n  order       → order 7"),
        ("NoCaptures", "Verify failed: NewOrder().Id == 8\n  NewOrder().Id → 7\n  NewOrder()    → order 7"),
        ("SideEffect", "Verify failed: queue.Dequeue() == 7\n  queue.Dequeue() → 1\n  queue           → 2 items: 2, 3"),
        ("Primary", "Verify failed: size == 5\n  size → 4"),
        ("MessageLiteral", "Verify failed: x == 7\n  x → 4\n  x is wrong"),
        ("MessageConstant", "Verify failed: x == 7\n  x → 4\n  x is wrong"),
        ("MessageLocal", "Verify failed: x == 7\n  x → 4\n  x is wrong"),
        ("MessageNamed", "Verify failed: x == 7\n  x → 4\n  x is wrong"),
    ];

    public static IEnumerable<(string Method, string Expected)> Fallbacks =>
    [
        ("Writes", "Verify failed: ++count == 2\n  expected ++count to equal 2"),
        ("LocalFunction", "Verify failed: IsEven(n)\n  expected IsEven(n) to return true"),
        ("PrivateType", "Verify failed: secret.Value == 4\n  expected secret.Value to equal 4"),
        ("Generic", "Verify failed: value!.Equals(5)\n  expected value!.Equals(5) to return true"),
        ("Delegate", "Verify failed: never"),
        ("MessageFallback", "Verify failed: IsOdd(n) == false\n  expected IsOdd(n) to equal false\n  n is odd"),
        ("NamedExpression", "Verify failed: x == 7\n  expected x to equal 7"),
    ];

    [VerifyTest]
    [RowSource(nameof(Messages))]
    public void A_failed_lambda_lists_the_value_of_each_part(string method, string expected)
    {
        var failure = Fail(method);

        Assert.Equal(expected + $"\n  at Tests/Lambdas.cs:{LineOf(method)}", failure.Message);
    }

    [VerifyTest]
    [RowSource(nameof(Fallbacks))]
    public void A_lambda_the_check_cannot_copy_gets_the_tier_2_message(string method, string expected)
    {
        var failure = Fail(method);

        Assert.Equal(expected + $"\n  at Tests/Lambdas.cs:{LineOf(method)}", failure.Message);
    }

    [VerifyTest]
    public void The_condition_runs_once()
    {
        var cases = Create("Cases");

        Assert.Throws<TargetInvocationException>(() => cases.GetType().GetMethod("SideEffect")!.Invoke(cases, null));

        Assert.Equal(2, cases.GetType().GetProperty("Remaining")!.GetValue(cases));
    }

    [VerifyTest]
    public void An_exception_in_the_condition_reaches_the_test()
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => Invoke("ThrowsInside"));

        Assert.IsType<NullReferenceException>(thrown.InnerException);
    }

    [VerifyTest]
    public async Task A_lambda_in_an_async_method_lists_its_values()
    {
        var cases = Create("Cases");
        var task = (Task)cases.GetType().GetMethod("Async")!.Invoke(cases, null)!;

        var failure = await Assert.ThrowsAsync<VerifyException>(() => task);

        Assert.Equal($"Verify failed: shipped == 3\n  shipped → 2\n  at Tests/Lambdas.cs:{LineOf("Async")}", failure.Message);
    }

    [VerifyTest]
    public Task A_check_lambda_without_a_scope_throws_with_its_values() => OutsideTheRunnersScope(() =>
    {
        var failure = Fail("CheckWithoutScope");

        Assert.Equal($"Check failed: x == 7\n  x → 4\n  at Tests/Lambdas.cs:{LineOf("CheckWithoutScope")}", failure.Message);
    });

    [VerifyTest]
    public void A_check_lambda_in_a_scope_is_reported_when_the_scope_ends()
    {
        var scope = VerifyScope.Begin();
        Invoke("CheckWithoutScope");

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Equal($"1 check failed\n\nCheck failed: x == 7\n  x → 4\n  at Tests/Lambdas.cs:{LineOf("CheckWithoutScope")}", failure.Message);
    }

    [VerifyTest]
    public void A_check_lambda_with_a_message_in_a_scope_reports_the_message()
    {
        var scope = VerifyScope.Begin();
        Invoke("CheckMessage");
        Invoke("CheckMessageFallback");

        var failure = Assert.Throws<VerifyException>(scope.Dispose);

        Assert.Equal(
            "2 checks failed\n\n" +
            $"Check failed: x == 7\n  x → 4\n  x is wrong\n  at Tests/Lambdas.cs:{LineOf("CheckMessage")}\n\n" +
            $"Check failed: IsOdd(n) == false\n  expected IsOdd(n) to equal false\n  n is odd\n  at Tests/Lambdas.cs:{LineOf("CheckMessageFallback")}",
            failure.Message);
    }

    [VerifyTest]
    public Task A_check_lambda_with_a_message_without_a_scope_throws_with_the_message() => OutsideTheRunnersScope(() =>
    {
        var failure = Fail("CheckMessage");

        Assert.Equal($"Check failed: x == 7\n  x → 4\n  x is wrong\n  at Tests/Lambdas.cs:{LineOf("CheckMessage")}", failure.Message);
    });

    [VerifyTest]
    public void Passing_lambdas_do_not_throw()
    {
        Invoke("Passes");
    }

    [VerifyTest]
    public void A_lambda_in_a_rewritten_method_is_rewritten_from_its_body()
    {
        var failure = FailRewritten("Body");

        Assert.Equal("Verify failed: total > 5\n  total → 3\n  at Tests/Rewritten.cs:11", failure.Message);
    }

    [VerifyTest]
    public void A_lambda_that_declares_a_variable_keeps_its_tier_2_form_in_a_rewritten_method()
    {
        var failure = FailRewritten("Declares");

        Assert.Equal("Verify failed: total is int n && n > 5\n  at Tests/Rewritten.cs:17", failure.Message);
    }

    [VerifyTest]
    public void A_lambda_with_a_message_in_a_rewritten_method_keeps_the_message()
    {
        var failure = FailRewritten("BodyMessage");

        Assert.Equal("Verify failed: total > 5\n  total → 3\n  too few\n  at Tests/Rewritten.cs:25", failure.Message);
    }

    [VerifyTest]
    public void A_lambda_with_a_message_that_keeps_its_tier_2_form_keeps_the_message()
    {
        var failure = FailRewritten("DeclaresMessage");

        Assert.Equal("Verify failed: total is int n && n > 5\n  too few\n  at Tests/Rewritten.cs:31", failure.Message);
    }

    [VerifyTest]
    public void A_lambda_with_a_named_expression_in_a_rewritten_method_keeps_its_tier_2_form()
    {
        var failure = FailRewritten("NamedExpression");

        Assert.Equal("Verify failed: () => the total\n  expected total to be greater than 5\n  at Tests/Rewritten.cs:39", failure.Message);
    }

    private static VerifyException FailRewritten(string method)
    {
        var source = """
            using VerificationGlue;
            using static VerificationGlue.VerifySyntax;

            namespace Sample;

            public static partial class Rewritten
            {
                [Verify]
                public static void Body(int total)
                {
                    Verify(() => total > 5);
                }

                [Verify]
                public static void Declares(int total)
                {
                    Verify(() => total is int n && n > 5);
                    var n = 1;
                    n++;
                }

                [Verify]
                public static void BodyMessage(int total)
                {
                    Verify(() => total > 5, "too few");
                }

                [Verify]
                public static void DeclaresMessage(int total)
                {
                    Verify(() => total is int n && n > 5, "too few");
                    var n = 1;
                    n++;
                }

                [Verify]
                public static void NamedExpression(int total)
                {
                    Verify(() => total > 5, expression: "() => the total");
                }

                public static void Call(string name)
                {
                    switch (name)
                    {
                        case "Body": Body(3); break;
                        case "Declares": Declares(3); break;
                        case "BodyMessage": BodyMessage(3); break;
                        case "DeclaresMessage": DeclaresMessage(3); break;
                        default: NamedExpression(3); break;
                    }
                }
            }
            """;
        var assembly = GeneratorHarness.Load(rewrite: true, ("/repo/Project/Tests/Rewritten.cs", source));

        var thrown = Assert.Throws<TargetInvocationException>(() => assembly.GetType("Sample.Rewritten")!.GetMethod("Call")!.Invoke(null, [method]));
        return Assert.IsType<VerifyException>(thrown.InnerException);
    }

    [VerifyTest]
    [Row("Verify(() => x == 1)", "VerifyLambda", "condition")]
    [Row("Verify(() => x == 1, \"the total\")", "VerifyLambda", "condition, message")]
    [Row("Verify(() => x == 1, Reason)", "VerifyLambda", "condition, message")]
    [Row("Verify(() => x == 1, reason)", "VerifyLambda", "condition, message")]
    [Row("Verify(() => x == 1, expression: \"the total\")", "VerifyLambda", "condition, expression")]
    [Row("Verify(expression: \"the total\", condition: () => x == 1)", "VerifyLambda", "expression, condition")]
    [Row("Verify(() => x == 1, \"text\", \"the total\")", "VerifyLambda", "condition, message, expression")]
    [Row("Check(() => x == 1)", "CheckLambda", "condition")]
    [Row("Check(() => x == 1, \"text\")", "CheckLambda", "condition, message")]
    [Row("Check(() => x == 1, expression: \"the total\")", "CheckLambda", "condition, expression")]
    public void Each_lambda_call_shape_binds_its_arguments_to_the_named_parameters(string call, string kind, string parameters) =>
        OverloadSpecs.AssertBinding(call, kind, parameters);

    // A static class cannot be the type of an [UnsafeAccessor]'s self parameter, so the accessor for its
    // private static members names it with [UnsafeAccessorType].
    private const string StaticClassSource = """
        using System.Linq;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace Sample;

        public sealed record Token(string Text);

        public static class Tests
        {
            private static readonly Token[] Tokens = [new("a"), new("b")];
            private static int Limit => 3;
            private static int Twice(int value) => value * 2;

            public static void VerifyPasses()
            {
                var count = 2;
                Verify(() => Tokens.Length == count);
                Verify(() => Limit == 3);
                Verify(() => Twice(count) == 4);
                Verify(() => string.Join(",", Tokens.Select(t => $"{t.Text}{Twice(count)}")) == "a4,b4");
                Verify(() => Nested.Secret == 9);
            }

            public static void CheckPasses()
            {
                var count = 2;
                Check(() => Tokens.Length == count);
                Check(() => Limit == 3);
                Check(() => Twice(count) == 4);
                Check(() => string.Join(",", Tokens.Select(t => $"{t.Text}{Twice(count)}")) == "a4,b4");
                Check(() => Nested.Secret == 9);
            }

            public static void Field() => Verify(() => Tokens.Length == 3); /*Field*/

            public static void Property()
            {
                var count = 4;
                Verify(() => count <= Limit); /*Property*/
            }

            public static void Method()
            {
                var count = 2;
                Verify(() => Twice(count) == 5); /*Method*/
            }

            public static void NestedField() => Verify(() => Nested.Secret == 8); /*NestedField*/

            public static void CheckFails()
            {
                var count = 2;
                Check(() => Twice(count) == Limit); /*CheckFails*/
            }

            public static class Nested
            {
                private static int secret = 9;

                public static int Secret => secret;
            }
        }
        """;

    private static readonly Lazy<Assembly> StaticClass = new(() => GeneratorHarness.Load(("/repo/Project/Tests/Statics.cs", StaticClassSource)));

    public static IEnumerable<(string Method, string Expected)> StaticClassMessages =>
    [
        ("Field", "Verify failed: Tokens.Length == 3\n  Tokens.Length → 2\n  Tokens        → 2 items\n                    Token { Text = a }\n                    Token { Text = b }"),
        ("Property", "Verify failed: count <= Limit\n  count → 4\n  Limit → 3"),
        ("Method", "Verify failed: Twice(count) == 5\n  Twice(count) → 4"),
        ("NestedField", "Verify failed: Nested.Secret == 8\n  Nested.Secret → 9"),
    ];

    [VerifyTest]
    public void A_lambda_that_reads_private_static_members_of_a_static_class_passes() => InvokeStatic(StaticClass.Value, "Sample.Tests", "VerifyPasses");

    [VerifyTest]
    public void A_check_lambda_that_reads_private_static_members_of_a_static_class_passes() =>
        InScope(() => InvokeStatic(StaticClass.Value, "Sample.Tests", "CheckPasses"));

    [VerifyTest]
    [RowSource(nameof(StaticClassMessages))]
    public void A_failed_lambda_in_a_static_class_lists_the_value_of_each_part(string method, string expected)
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => InvokeStatic(StaticClass.Value, "Sample.Tests", method));

        Assert.Equal(expected + $"\n  at Tests/Statics.cs:{MarkedLine(StaticClassSource, method)}", Assert.IsType<VerifyException>(thrown.InnerException).Message);
    }

    [VerifyTest]
    public void A_failed_check_lambda_in_a_static_class_lists_the_value_of_each_part()
    {
        var failure = Assert.Throws<VerifyException>(() => InScope(() => InvokeStatic(StaticClass.Value, "Sample.Tests", "CheckFails")));

        Assert.Equal(
            "1 check failed\n\nCheck failed: Twice(count) == Limit\n  Twice(count) → 4\n  Limit        → 3\n" +
            $"  at Tests/Statics.cs:{MarkedLine(StaticClassSource, "CheckFails")}",
            failure.Message);
    }

    // Interpolation holes in a body that the check copies with qualified names, such as
    // global::GlobalRepro.Esc. The first ':' of such a name would start the hole's format specifier.
    private const string HolesSource = """
        using System;
        using System.Linq;
        using VerificationGlue;
        using static VerificationGlue.VerifySyntax;

        namespace GlobalRepro;

        public enum Kind { Word, Arrow }

        public sealed record Token(Kind Kind, string Text);

        public static class Esc
        {
            public static string Escape(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n");
            public static int Count(string s) => s.Length;
            public static string Marker => "#";
            public static string Name<T>() => typeof(T).Name;
        }

        public class Tests
        {
            static readonly Token[] Tokens = [new(Kind.Word, "A"), new(Kind.Arrow, "\r\n")];
            static string Prefix => ">";
            static string Wrap(string s) => "[" + s + "]";

            public static void EnumHole() => Verify(() => string.Join(",", Tokens.Select(t => $"{t.Kind}")) == "Word,Arrow");
            public static void MethodHole() => Verify(() => string.Join(",", Tokens.Select(t => $"{Esc.Escape(t.Text)}")) == "A,\\r\\n");
            public static void Both() => Verify(() => string.Join(",", Tokens.Select(t => $"{t.Kind}:{Esc.Escape(t.Text)}")) == "Word:A,Arrow:\\r\\n");

            public static void VerifyPasses()
            {
                var text = "ab";
                Verify(() => $"{Esc.Escape(text)}" == "ab");
                Verify(() => $"{Esc.Marker}{text}" == "#ab");
                Verify(() => $"{Esc.Name<Kind>()}" == "Kind");
                Verify(() => $"{Esc.Escape(text),4}" == "  ab");
                Verify(() => $"{Esc.Count(text):D3}" == "002");
                Verify(() => $"{Prefix}{Wrap(text)}" == ">[ab]");
            }

            public static void CheckPasses()
            {
                var text = "ab";
                Check(() => $"{Esc.Escape(text)}" == "ab");
                Check(() => $"{Esc.Marker}{text}" == "#ab");
                Check(() => $"{Esc.Name<Kind>()}" == "Kind");
                Check(() => $"{Esc.Escape(text),4}" == "  ab");
                Check(() => $"{Esc.Count(text):D3}" == "002");
                Check(() => $"{Prefix}{Wrap(text)}" == ">[ab]");
            }

            public static void VerifyFails()
            {
                var text = "ab";
                Verify(() => $"{Esc.Escape(text),4}|{Esc.Count(text):D3}|{Esc.Marker}|{Esc.Name<Kind>()}|{Prefix}{Wrap(text)}" == "");
            }

            public static void CheckFails()
            {
                var text = "ab";
                Check(() => $"{Esc.Escape(text),4}|{Esc.Count(text):D3}|{Esc.Marker}|{Esc.Name<Kind>()}|{Prefix}{Wrap(text)}" == "");
            }
        }
        """;

    private const string HoleCondition = "$\"{Esc.Escape(text),4}|{Esc.Count(text):D3}|{Esc.Marker}|{Esc.Name<Kind>()}|{Prefix}{Wrap(text)}\" == \"\"";

    private static readonly Lazy<Assembly> Holes = new(() => GeneratorHarness.Load(("/repo/Project/Tests/Holes.cs", HolesSource)));

    public static IEnumerable<string> PassingHoles => ["EnumHole", "MethodHole", "Both", "VerifyPasses"];

    [VerifyTest]
    [RowSource(nameof(PassingHoles))]
    public void A_lambda_with_a_qualified_name_in_a_hole_passes(string method) => InvokeStatic(Holes.Value, "GlobalRepro.Tests", method);

    [VerifyTest]
    public void A_check_lambda_with_a_qualified_name_in_a_hole_passes() => InScope(() => InvokeStatic(Holes.Value, "GlobalRepro.Tests", "CheckPasses"));

    [VerifyTest]
    public void A_failed_lambda_shows_the_text_of_its_holes()
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => InvokeStatic(Holes.Value, "GlobalRepro.Tests", "VerifyFails"));

        Assert.Equal(ExpectedHoles("Verify", "VerifyFails"), Assert.IsType<VerifyException>(thrown.InnerException).Message);
    }

    [VerifyTest]
    public void A_failed_check_lambda_shows_the_text_of_its_holes()
    {
        var failure = Assert.Throws<VerifyException>(() => InScope(() => InvokeStatic(Holes.Value, "GlobalRepro.Tests", "CheckFails")));

        Assert.Equal("1 check failed\n\n" + ExpectedHoles("Check", "CheckFails"), failure.Message);
    }

    // The text a hand-written $"{"ab",4}|{2:D3}|{"#"}|{"Kind"}|{">"}{"[ab]"}" gives.
    private static string ExpectedHoles(string kind, string method) =>
        $"{kind} failed: {HoleCondition}\n" +
        $"  {HoleCondition[..^6]} → \"{$"{"ab",4}|{2:D3}|{"#"}|{"Kind"}|{">"}{"[ab]"}"}\"\n" +
        $"  at Tests/Holes.cs:{Array.FindIndex(HolesSource.Split('\n'), line => line.Contains($"void {method}(", StringComparison.Ordinal)) + 4}";

    private static void InvokeStatic(Assembly assembly, string type, string method) =>
        assembly.GetType(type, throwOnError: true)!.GetMethod(method)!.Invoke(null, null);

    private static void InScope(Action body)
    {
        var scope = VerifyScope.Begin();
        try
        {
            body();
        }
        finally
        {
            scope.Dispose();
        }
    }

    private static int MarkedLine(string source, string method) =>
        Array.FindIndex(source.Split('\n'), line => line.Contains($"/*{method}*/", StringComparison.Ordinal)) + 1;

    // VerificationGlue.Tests runs each test inside a VerifyScope, and CheckWithoutScope needs none.
    private static Task OutsideTheRunnersScope(Action body)
    {
        using (ExecutionContext.SuppressFlow())
        {
            return Task.Run(body);
        }
    }

    private static object Create(string type) => Activator.CreateInstance(Compiled.Value.GetType("Sample." + type, throwOnError: true)!)!;

    private static object? Invoke(string method)
    {
        var target = method == "Primary" ? Compiled.Value.GetType("Sample.Primary", throwOnError: true)!.GetConstructors()[0].Invoke([4]) : Create("Cases");
        return target.GetType().GetMethod(method == "Primary" ? "Check" : method)!.Invoke(target, null);
    }

    private static VerifyException Fail(string method)
    {
        var thrown = Assert.Throws<TargetInvocationException>(() => Invoke(method));
        return Assert.IsType<VerifyException>(thrown.InnerException);
    }

    private static int LineOf(string method)
    {
        var lines = Source.Split('\n');
        var marked = Array.FindIndex(lines, line => line.Contains($"/*{method}*/", StringComparison.Ordinal));
        return marked >= 0 ? marked + 1 : Array.FindIndex(lines, line => line.Contains($"void {method}(", StringComparison.Ordinal)) + 3;
    }
}
