using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using MockSweep;

namespace VerificationGlue.Mocks.Generator.Specs;

/// <summary>The diagnostics layer: each case is a snippet and the diagnostics it reports, with the text and line each one points at.</summary>
public class MockAnalyzerSpecs
{
    private const string Contracts = """
        global using System;
        global using VerificationGlue.Mocks;

        public interface ICalculator
        {
            int Add(int a, int b);
            int Length { get; }
            int Mode { get; set; }
            event EventHandler? Changed;
            System.Threading.Tasks.Task<int> ComputeAsync(int value);
        }

        public struct Point { }

        public interface IFactory<TSelf> where TSelf : IFactory<TSelf>
        {
            static abstract TSelf Create();
        }

        public ref struct Cursor { }

        public interface IReader
        {
            int Read(Cursor buffer);
        }

        public interface IRepository<T>
        {
            T Find(int id);
        }

        public static class Helpers
        {
            public static int Sum(int a, int b) => a + b;
        }

        public interface IShop
        {
            IOrders Orders { get; }
        }

        public interface IOrders
        {
            IOrder Find(int id);
            IServiceProvider Services { get; }
        }

        public interface IOrder
        {
            ICustomer Customer { get; }
        }

        public interface ICustomer
        {
            string Name { get; }
        }
        """;

    [VerifyTest]
    public void A_type_that_cannot_be_mocked_reports_VGM0001_at_each_place_that_names_it(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            [assembly: GenerateMock(typeof(Point))]
            [assembly: GenerateMock(typeof(IRepository<>))]
            [assembly: GenerateMock(typeof(Statics))]

            public class Tests
            {
                [Mock] public Point Field;
                [Mock] public IFactory<Impl>? Factory;

                public void Run()
                {
                    Mock.Of<Sealed>();
                }
            }

            public class Impl : IFactory<Impl> { public static Impl Create() => new(); }
            public sealed class Sealed { }
            public static class Statics { }
            """);

        Assert.Equal(
            [
                "VGM0001 line 1 'GenerateMock(typeof(Point))': 'Point' cannot be mocked: it is a struct",
                "VGM0001 line 2 'GenerateMock(typeof(IRepository<>))': 'IRepository<>' cannot be mocked: it is an open generic type. Name a closed type, such as typeof(IRepository<Order>)",
                "VGM0001 line 3 'GenerateMock(typeof(Statics))': 'Statics' cannot be mocked: it is a static class",
                "VGM0001 line 7 'Mock': 'Point' cannot be mocked: it is a struct",
                "VGM0001 line 8 'Mock': 'IFactory<Impl>' cannot be mocked: 'Create' is a static abstract member",
                "VGM0001 line 12 'Mock.Of<Sealed>()': 'Sealed' cannot be mocked: it is a sealed class, so the mock cannot derive from it",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void A_setup_or_check_on_a_member_a_class_mock_does_not_override_reports_VGM0006(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Service
            {
                public virtual int Virtual(int x) => x;
                public int NonVirtual(int x) => x;
                public int Length => 0;
                public virtual int Count => 0;
                public override string ToString() => "";
            }

            public class Tests
            {
                public void Run(Service service)
                {
                    service.Virtual(1).Returns(2);
                    service.Count.Returns(3);
                    service.NonVirtual(1).Returns(2);
                    service.Length.Returns(3);
                    service.Received().Virtual(1);
                    service.Received().NonVirtual(1);
                    _ = service.DidNotReceive().Length;
                    service.Received().ToString();
                    "abc".Length.Returns(3);
                }
            }
            """);

        Assert.Equal(
            [
                "VGM0006 line 16 'service.NonVirtual(1)': A class mock does not override 'Service.NonVirtual(int)', because it is not virtual or abstract, is sealed, or belongs to object, so Returns would apply to whichever mock call came before it",
                "VGM0006 line 17 'service.Length': A class mock does not override 'Service.Length', because it is not virtual or abstract, is sealed, or belongs to object, so Returns would apply to whichever mock call came before it",
                "VGM0006 line 19 'service.Received()': A class mock does not override 'Service.NonVirtual(int)', because it is not virtual or abstract, is sealed, or belongs to object, so Received would check whichever call the mock receives next",
                "VGM0006 line 20 'service.DidNotReceive()': A class mock does not override 'Service.Length', because it is not virtual or abstract, is sealed, or belongs to object, so DidNotReceive would check whichever call the mock receives next",
                "VGM0006 line 21 'service.Received()': A class mock does not override 'Service.ToString()', because it is not virtual or abstract, is sealed, or belongs to object, so Received would check whichever call the mock receives next",
                "VGM0005 line 22 '\"abc\".Length': '\"abc\".Length' is not a call to a mock member, so Returns would apply to whichever mock call came before it",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void Constructor_arguments_that_no_constructor_takes_report_VGM0008(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Priced
            {
                public Priced(string currency, decimal markup) { }
                public Priced(long seed) { }
                public virtual int Price() => 0;
            }

            public abstract class Named
            {
                protected Named(string name) { }
            }

            public class Tests
            {
                [Mock] public Named? Field;

                public void Run(object boxed)
                {
                    Mock.Of<Priced>("USD", 2m);
                    Mock.Of<Priced>(5L);
                    Mock.Of<Priced>(boxed);
                    Mock.Of<Priced>(null, 2m);
                    Mock.Of<Priced>(MockOptions.NoBase, "USD", 2m);
                    Mock.Of<Named>("square");
                    Mock.Of<ICalculator>(MockOptions.NoBase);
                    object?[] arguments = [1];
                    Mock.Of<Priced>(arguments);
                    Mock.Of<Priced>(5);
                    Mock.Of<Priced>(MockOptions.NoBase);
                    Mock.Of<Priced>();
                    Mock.Of<ICalculator>(1);
                    Mock.Of<Func<int, string>>("text");
                }
            }
            """);

        const string Constructors = "Priced(string currency, decimal markup); Priced(long seed)";
        Assert.Equal(
            [
                "VGM0008 line 15 'Mock': No constructor of 'Named' takes the arguments (). Mock.Of<T>() receives each argument as object, so it must be an instance of its parameter's type, or null. The constructors are: Named(string name).",
                $"VGM0008 line 28 'Mock.Of<Priced>(5)': No constructor of 'Priced' takes the arguments (int). Mock.Of<T>() receives each argument as object, so it must be an instance of its parameter's type, or null. The constructors are: {Constructors}.",
                $"VGM0008 line 29 'Mock.Of<Priced>(MockOptions.NoBase)': No constructor of 'Priced' takes the arguments (). Mock.Of<T>() receives each argument as object, so it must be an instance of its parameter's type, or null. The constructors are: {Constructors}.",
                $"VGM0008 line 30 'Mock.Of<Priced>()': No constructor of 'Priced' takes the arguments (). Mock.Of<T>() receives each argument as object, so it must be an instance of its parameter's type, or null. The constructors are: {Constructors}.",
                "VGM0008 line 31 'Mock.Of<ICalculator>(1)': 'ICalculator' is an interface, so its mock has no constructor and takes no constructor arguments",
                "VGM0008 line 32 'Mock.Of<Func<int, string>>(\"text\")': 'System.Func<int, string>' is a delegate, so its mock has no constructor and takes no constructor arguments",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void A_matcher_that_is_not_an_argument_of_a_mock_call_reports_VGM0002(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public void Run(ICalculator calc)
                {
                    var any = Arg.Any<int>();
                    Helpers.Sum(Arg.Is<int>(x => x > 1), 2);
                    calc.Add(any, Arg.Any<int>());
                    calc.Add(Arg.Is(3), 4);
                    Helpers.Sum(Arg.Do<int>(_ => { }), 5);
                    calc.Add(Arg.Do<int>(_ => { }), 6);
                }
            }
            """);

        Assert.Equal(
            [
                "VGM0002 line 5 'Arg.Any<int>()': 'Arg.Any<int>()' is not passed directly as an argument of a mock member, so its argument position is unknown and it waits for the next mock call",
                "VGM0002 line 6 'Arg.Is<int>(x => x > 1)': 'Arg.Is<int>(x => x > 1)' is not passed directly as an argument of a mock member, so its argument position is unknown and it waits for the next mock call",
                "VGM0002 line 9 'Arg.Do<int>(_ => { })': 'Arg.Do<int>(_ => { })' is not passed directly as an argument of a mock member, so its argument position is unknown and it waits for the next mock call",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void An_NSubstitute_style_matcher_passed_to_Setup_or_Calls_reports_VGM0002_as_an_error(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(
            cancellationToken,
            """
            public class Tests
            {
                public bool Run()
                {
                    var calc = Mock.Of<ICalculator>();
                    calc.Setup().Add(1, Arg.Any<int>()).Returns(3);
                    calc.Setup().Add(Arg.Is<int>(x => x > 0), Arg<int>.Any()).Returns(4);
                    calc.Setup().Add(Arg.Do<int>(_ => { }), 1).Returns(5);
                    return calc.Calls().Add(Arg.Is(2), 1) == 1;
                }
            }
            """,
            generate: true);

        Assert.Equal(
            [
                "Error VGM0002 line 6 'Arg.Any<int>()': 'Arg.Any<int>()' is an NSubstitute-style matcher, so this Arg<T> parameter matches only the default value and the matcher waits for the next mock call. Use 'Arg<int>.Any()'.",
                "Error VGM0002 line 7 'Arg.Is<int>(x => x > 0)': 'Arg.Is<int>(x => x > 0)' is an NSubstitute-style matcher, so this Arg<T> parameter matches only the default value and the matcher waits for the next mock call. Use 'Arg<int>.Is(x => x > 0)'.",
                "Error VGM0002 line 8 'Arg.Do<int>(_ => { })': 'Arg.Do<int>(_ => { })' is an NSubstitute-style matcher, so this Arg<T> parameter matches only the default value and the matcher waits for the next mock call. Use 'Arg<int>.Do(_ => { })'.",
                "Error VGM0002 line 9 'Arg.Is(2)': 'Arg.Is(2)' is an NSubstitute-style matcher, so this Arg<T> parameter matches only the default value and the matcher waits for the next mock call. Use 'Arg<int>.Is(2)'.",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void Typed_setup_and_call_counts_report_nothing(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(
            cancellationToken,
            """
            public class Tests
            {
                public bool Run()
                {
                    var calc = Mock.Of<ICalculator>();
                    calc.Setup().Add(1, Arg<int>.Any()).Returns(3);
                    calc.Setup().Length.Returns(4);
                    calc.Add(Arg.Any<int>(), 2).Returns(5);
                    return calc.Calls().Add(Arg<int>.Is(x => x > 0), 1) == 1;
                }
            }
            """,
            generate: true);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void A_member_that_cannot_be_mocked_reports_VGM0003_where_the_mock_is_named(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public void Run()
                {
                    Mock.Of<IReader>();
                }
            }
            """);

        Assert.Equal(
            ["VGM0003 line 5 'Mock.Of<IReader>()': 'IReader.Read' cannot be mocked: parameter 'buffer' is the ref struct 'Cursor'. The generated member throws NotSupportedException."],
            diagnostics);
    }

    [VerifyTest]
    public void A_generic_helper_reached_with_an_undiscovered_type_reports_VGM0004(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            [assembly: GenerateMock(typeof(IRepository<string>))]

            public class Tests
            {
                public void Run()
                {
                    Make<ICalculator>();
                    Make<IRepository<string>>();
                    Make<IRepository<int>>();
                }

                private static T Make<T>() where T : class => Mock.Of<T>();
            }
            """);

        Assert.Equal(
            [
                "VGM0004 line 12 'Mock.Of<T>()': 'Tests.Make<T>()' calls Mock.Of<T>() with T = 'ICalculator', but no mock of 'ICalculator' is generated. Add [assembly: GenerateMock(typeof(ICalculator))].",
                "VGM0004 line 12 'Mock.Of<T>()': 'Tests.Make<T>()' calls Mock.Of<T>() with T = 'IRepository<int>', but no mock of 'IRepository<int>' is generated. Add [assembly: GenerateMock(typeof(IRepository<int>))].",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void Returns_or_Throws_on_a_value_that_is_not_a_mock_call_reports_VGM0005(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public void Run(ICalculator calc)
                {
                    calc.Add(1, 2).Returns(3);
                    calc.Length.Returns(4);
                    "abc".Length.Returns(3);
                    var value = calc.Add(1, 2);
                    value.Throws(new Exception());
                }
            }
            """);

        Assert.Equal(
            [
                "VGM0005 line 7 '\"abc\".Length': '\"abc\".Length' is not a call to a mock member, so Returns would apply to whichever mock call came before it",
                "VGM0005 line 9 'value': 'value' is not a call to a mock member, so Throws would apply to whichever mock call came before it",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void ReturnsForAnyArgs_or_ThrowsAsync_on_a_value_that_is_not_a_mock_call_reports_VGM0005(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public void Run(ICalculator calc)
                {
                    calc.Add(1, 2).ReturnsForAnyArgs(3);
                    calc.ComputeAsync(1).ThrowsAsync(new Exception());
                    calc.ComputeAsync(1).ThrowsAsync<TimeoutException>();
                    "abc".Length.ReturnsForAnyArgs(3);
                    var task = calc.ComputeAsync(1);
                    task.ThrowsAsync(new Exception());
                    System.Threading.Tasks.Task.CompletedTask.ThrowsAsync<TimeoutException>();
                }
            }
            """);

        Assert.Equal(
            [
                "VGM0005 line 8 '\"abc\".Length': '\"abc\".Length' is not a call to a mock member, so ReturnsForAnyArgs would apply to whichever mock call came before it",
                "VGM0005 line 10 'task': 'task' is not a call to a mock member, so ThrowsAsync would apply to whichever mock call came before it",
                "VGM0005 line 11 'System.Threading.Tasks.Task.CompletedTask': 'System.Threading.Tasks.Task.CompletedTask' is not a call to a mock member, so ThrowsAsync would apply to whichever mock call came before it",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void A_Received_or_DidNotReceive_check_that_no_mock_call_follows_reports_VGM0005(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public void Run(ICalculator calc)
                {
                    calc.Received().Add(1, 2);
                    calc.ReceivedWithAnyArgs(2).Add(1, 2);
                    calc.DidNotReceiveWithAnyArgs().Mode = 3;
                    calc.Received().Changed += (sender, args) => { };
                    _ = calc.ReceivedWithAnyArgs().Length;
                    MockSyntax.DidNotReceive(calc).Add(1, 2);
                    calc.ReceivedWithAnyArgs();
                    var check = calc.DidNotReceiveWithAnyArgs();
                    check.Add(1, 2);
                    calc.Received(1).ToString();
                }
            }
            """);

        Assert.Equal(
            [
                "VGM0005 line 11 'calc.ReceivedWithAnyArgs()': 'calc.ReceivedWithAnyArgs()' is not followed directly by a call to a mock member, so ReceivedWithAnyArgs would check whichever call the mock receives next",
                "VGM0005 line 12 'calc.DidNotReceiveWithAnyArgs()': 'calc.DidNotReceiveWithAnyArgs()' is not followed directly by a call to a mock member, so DidNotReceiveWithAnyArgs would check whichever call the mock receives next",
                "VGM0005 line 14 'calc.Received(1)': 'calc.Received(1)' is not followed directly by a call to a mock member, so Received would check whichever call the mock receives next",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void A_member_beyond_the_default_depth_reports_VGM0007_where_the_walk_starts(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public object Run() => Mock.Of<IShop>();
            }
            """);

        Assert.Equal(
            ["VGM0007 line 3 'Mock.Of<IShop>()': 'IOrder.Customer' returns 'ICustomer', which is beyond the recursion depth of 2, so an unconfigured call returns null. Raise VerificationGlueMocksRecursionDepth to return a mock."],
            diagnostics);
    }

    [VerifyTest]
    public void VerificationGlueMocksRecursionDepth_sets_the_depth_VGM0007_reports_beyond(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(
            cancellationToken,
            """
            public class Tests
            {
                public object Run() => Mock.Of<IShop>();
            }
            """,
            depth: "1");

        Assert.Equal(
            ["VGM0007 line 3 'Mock.Of<IShop>()': 'IOrders.Find' returns 'IOrder', which is beyond the recursion depth of 1, so an unconfigured call returns null. Raise VerificationGlueMocksRecursionDepth to return a mock."],
            diagnostics);
    }

    [VerifyTest]
    public void A_type_also_named_at_a_call_site_starts_its_own_walk_and_reports_no_VGM0007(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public object Run() => Mock.Of<IShop>();
                public object Order() => Mock.Of<IOrder>();
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void Correct_use_reports_nothing(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                [Mock] public ICalculator? Calculator { get; set; }

                public void Run()
                {
                    var calc = Mock.Of<ICalculator>();
                    calc.Add(Arg.Any<int>(), Arg.Is<int>(x => x > 0)).Returns(3);
                    calc.Received().Add(1, Arg.Is(2));
                    var repository = Mock.Of<IRepository<string>>();
                    repository.Find(Arg.Any<int>()).Throws(new Exception());
                }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void A_delegate_mock_with_setups_matchers_and_checks_reports_nothing(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public delegate int Parse(string text, out int consumed);

            public class Tests
            {
                [Mock] public Action<string>? Log { get; set; }

                public void Run()
                {
                    var format = Mock.Of<Func<int, string>>();
                    format(Arg.Any<int>()).Returns("any");
                    format.Invoke(Arg.Is<int>(x => x > 0)).Returns("positive");
                    format.Received()(1);
                    format.DidNotReceive().Invoke(Arg.Is(2));
                    format.Setup().Invoke(Arg<int>.Any()).Returns("typed");

                    var parse = Mock.Of<Parse>();
                    parse("7", out Arg.Any<int>()).Returns(7);
                    parse.ReceivedWithAnyArgs(1)("", out _);
                }
            }
            """, generate: true);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void A_mock_of_several_interfaces_with_setups_matchers_and_checks_reports_nothing(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public void Run()
                {
                    var calc = Mock.Of<ICalculator, IShop>();
                    var shop = (IShop)calc;
                    calc.Add(Arg.Any<int>(), 2).Returns(3);
                    shop.Orders.Find(1).Customer.Name.Returns("ana");
                    calc.Received().Add(1, Arg.Is<int>(b => b > 0));
                    shop.DidNotReceive().Orders.Find(2);
                    calc.Setup().Add(Arg<int>.Any(), 1).Returns(4);
                    shop.Setup().Orders.Returns(Mock.Of<IOrders>());

                    var three = Mock.Of<ICalculator, IShop, IOrder>();
                    ((IOrder)three).Customer.Name.Returns("bo");
                }
            }
            """, generate: true);

        Assert.Empty(diagnostics);
    }

    [VerifyTest]
    public void A_mock_of_several_types_reports_VGM0001_once_for_a_type_that_is_not_an_interface(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            public class Tests
            {
                public void Run()
                {
                    Mock.Of<ICalculator, Service>();
                    Mock.Of<Func<int>, ICalculator>();
                    Mock.Of<ICalculator, Sealed>();
                    Mock.Of<ICalculator, IReader>();
                }
            }

            public class Service { }
            public sealed class Sealed { }
            """);

        Assert.Equal(
            [
                "VGM0001 line 5 'Mock.Of<ICalculator, Service>()': 'ICalculator, Service' cannot be mocked: one mock of several types implements only interfaces, and 'Service' is a class",
                "VGM0001 line 6 'Mock.Of<Func<int>, ICalculator>()': 'System.Func<int>, ICalculator' cannot be mocked: one mock of several types implements only interfaces, and 'System.Func<int>' is a delegate",
                "VGM0001 line 7 'Mock.Of<ICalculator, Sealed>()': 'Sealed' cannot be mocked: it is a sealed class, so the mock cannot derive from it",
                "VGM0003 line 8 'Mock.Of<ICalculator, IReader>()': 'IReader.Read' cannot be mocked: parameter 'buffer' is the ref struct 'Cursor'. The generated member throws NotSupportedException.",
            ],
            diagnostics);
    }

    [VerifyTest]
    public void An_attribute_named_in_VerificationGlueMockAttribute_marks_a_mock_like_Mock(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            namespace Hooks;

            public sealed class MockAttribute : Attribute;

            public class Tests
            {
                public void Run([Mock] ICalculator calc, [Mock] Point point)
                {
                    calc.Setup().Add(1, 2).Returns(3);
                }
            }
            """, generate: true, attributes: "Other.MockAttribute; Hooks.MockAttribute;");

        Assert.Equal(["Error VGM0001 line 7 'Mock': 'Point' cannot be mocked: it is a struct"], diagnostics);
    }

    [VerifyTest]
    public void The_DependencyModules_Mock_attribute_marks_a_mock_like_Mock_with_no_build_property(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            namespace DependencyModules.Testing.Attributes;

            public sealed class MockAttribute : Attribute;

            public class Tests
            {
                public void Run([Mock] ICalculator calc, [Mock] Point point)
                {
                    calc.Setup().Add(1, 2).Returns(3);
                }
            }
            """, generate: true);

        Assert.Equal(["Error VGM0001 line 7 'Mock': 'Point' cannot be mocked: it is a struct"], diagnostics);
    }

    [VerifyTest]
    public void An_attribute_not_named_in_VerificationGlueMockAttribute_marks_nothing(CancellationToken cancellationToken)
    {
        var diagnostics = Analyze(cancellationToken, """
            namespace Hooks;

            public sealed class MockAttribute : Attribute;

            public class Tests
            {
                public void Run([Mock] Point point)
                {
                }
            }
            """, attributes: "Other.MockAttribute");

        Assert.Empty(diagnostics);
    }

    /// <summary>
    /// Each diagnostic as "ID line N 'text at its location': message", with lines counted in
    /// <paramref name="source"/>. With <paramref name="generate"/> the generator runs first, so the
    /// source can use the typed <c>Setup()</c> and <c>Calls()</c> surface, and each line starts with
    /// the severity. <paramref name="depth"/> is the <c>VerificationGlueMocksRecursionDepth</c> property, unset when null.
    /// <paramref name="attributes"/> is the <c>VerificationGlueMockAttributes</c> property, unset when null.
    /// </summary>
    private static List<string> Analyze(CancellationToken cancellationToken, string source, bool generate = false, string? depth = null, string? attributes = null)
    {
        var properties = new Dictionary<string, string>();
        if (depth is not null)
        {
            properties["VerificationGlueMocksRecursionDepth"] = depth;
        }

        if (attributes is not null)
        {
            properties["VerificationGlueMockAttributes"] = attributes;
        }

        var options = new BuildProperties(properties);
        var parseOptions = MockCompiler.ParseOptions.WithFeatures([new("InterceptorsNamespaces", "VerificationGlue.Mocks.Generated")]);
        var tree = CSharpSyntaxTree.ParseText(source, parseOptions, "Tests.cs");
        Compilation compilation = CSharpCompilation.Create(
            "AnalyzerCase",
            [CSharpSyntaxTree.ParseText(Contracts, parseOptions, "Contracts.cs"), tree],
            ShapeCase.FrameworkReferences.Append(MockCompiler.RuntimeReference),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        if (generate)
        {
            CSharpGeneratorDriver.Create([new MockGenerator().AsSourceGenerator()], parseOptions: parseOptions, optionsProvider: options)
                .RunGeneratorsAndUpdateCompilation(compilation, out compilation, out _, cancellationToken);
        }

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));

        var diagnostics = compilation
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new MockAnalyzer()), new AnalyzerOptions([], options))
            .GetAnalyzerDiagnosticsAsync(cancellationToken)
            .GetAwaiter()
            .GetResult();

        return diagnostics
            .OrderBy(d => d.Location.SourceSpan.Start)
            .ThenBy(d => d.GetMessage(), StringComparer.Ordinal)
            .Select(d =>
            {
                Assert.Same(tree, d.Location.SourceTree);
                var line = d.Location.GetLineSpan().StartLinePosition.Line + 1;
                var severity = generate ? d.Severity + " " : "";
                return $"{severity}{d.Id} line {line} '{tree.GetText().ToString(d.Location.SourceSpan)}': {d.GetMessage()}";
            })
            .ToList();
    }
}
