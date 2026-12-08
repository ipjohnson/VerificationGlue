using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using VerificationGlue.Mocks.Generator;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// The compact registration of the default build, compared with the <c>TestDescriptor</c> shape that
/// <c>VerificationGlueRegistration=Descriptors</c> writes. Each spec compiles the same tests with both shapes.
/// </summary>
public class CompactEmitterSpecs
{
    private const string Tests = """
        using VerificationGlue.Tests;

        [assembly: Pool<Shop.Box>(Size = 1)]

        namespace Shop
        {
            [Trait("Area", "Orders")]
            [ScheduleGroup("orders", MaxParallel = 2)]
            [RunAfter("setup")]
            public class OrderTests
            {
                public OrderTests(TestContext context)
                {
                    if (context != TestContext.Current) throw new InvalidOperationException("The constructor argument is not the running test.");
                }

                [VerifyTest]
                public void Plain() => TestContext.Current!.Output.WriteLine("Plain ran");

                [VerifyTest]
                public async Task Async_task()
                {
                    await Task.Yield();
                    TestContext.Current!.Output.WriteLine("Async_task ran");
                }

                [VerifyTest]
                public Task<int> Task_of_int() => Task.FromResult(1);

                [VerifyTest]
                public async ValueTask Value_task() => await Task.Yield();

                [VerifyTest]
                public ValueTask<int> Value_task_of_int() => new(2);

                [VerifyTest]
                public void Fails() => throw new InvalidOperationException("Fails failed.");

                [VerifyTest]
                public Task Throws_before_it_returns() => throw new InvalidOperationException("Thrown before the task.");

                [VerifyTest]
                public async Task Fails_after_it_awaits()
                {
                    await Task.Yield();
                    throw new InvalidOperationException("Thrown after the await.");
                }

                [VerifyTest]
                public static void Static_test() { }

                [VerifyTest]
                public void Takes(CancellationToken cancellationToken, TestContext test, int count = 3)
                {
                    if (test != TestContext.Current || count != 3) throw new InvalidOperationException("Wrong arguments.");
                }

                [VerifyTest]
                [TimeLimit(2000)]
                public void Limited() { }

                [VerifyTest]
                [Retry(2, Delay = 5)]
                public void Retried() { }

                [VerifyTest]
                [Repeat(3)]
                public void Repeated() { }

                [VerifyTest]
                [Trait("Size", "Small")]
                [Explicit]
                public void Explicit_test() { }

                [VerifyTest]
                [ScheduleGroup("solo", Exclusive = true)]
                [Resource("database")]
                public void Exclusive_test() { }

                [VerifyTest]
                [Lease<Box>]
                public void Leases() { }

                [VerifyTest]
                [OwnProcess]
                public void Own_process() { }
            }

            public class Hidden
            {
                private Hidden() { }

                [VerifyTest]
                public void Instance_test() { }

                [VerifyTest]
                public static void Static_test() { }
            }

            public static class StaticTests
            {
                [VerifyTest]
                public static Task Runs() => Task.CompletedTask;
            }

            public class RowTests
            {
                [VerifyTest]
                [Row(1)]
                [Row(2)]
                public void Adds(int value) { }
            }

            public sealed class Box : IPooledFixture<Box>
            {
                public static ValueTask<Box> StartAsync(TestFixtureContext context) => new(new Box());

                public ValueTask ResetAsync(PoolResetContext context) => default;

                public ValueTask DisposeAsync() => default;
            }
        }

        """;

    private const string RowTests = """
        using VerificationGlue.Tests;

        namespace Shop
        {
            public enum Kind { Gift, Sale }

            [Trait("Area", "Prices")]
            public class PriceTests
            {
                [VerifyTest]
                public void Plain() { }

                [VerifyTest]
                [Row(1, 2, 3)]
                [Row(2, 3, 5, DisplayName = "two and three")]
                [Row(4, 4, 9, Skip = "Not yet", Traits = ["Size=Large", "Area=Prices"])]
                public void Adds(int a, int b, int sum)
                {
                    if (a + b != sum) throw new InvalidOperationException($"{a} + {b} is not {sum}.");
                }

                [VerifyTest]
                [Row(Kind.Sale, typeof(string), null, new[] { 1, 2 })]
                public void Takes(Kind kind, Type type, string? note, int[] values) =>
                    TestContext.Current!.Output.WriteLine($"Takes ran with {kind} {type.Name} {note ?? "null"} {values.Sum()}");

                [VerifyTest]
                public void Combines([Values(1, 2)] int count, [Values("a", "b")] string name) =>
                    TestContext.Current!.Output.WriteLine($"Combines ran with {count}{name}");

                [VerifyTest]
                [Row("not a number")]
                public void Has_only_an_invalid_row(int value) { }

                [VerifyTest]
                [Row(2, 3)]
                [Row("a", "b")]
                [Row(4, 5)]
                public async Task Swaps<T>(T left, T right)
                {
                    await Task.Yield();
                    TestContext.Current!.Output.WriteLine($"Swaps ran with {typeof(T).Name} {left} {right}");
                }

                [VerifyTest]
                [Row(7)]
                public static void Static_row(int value) => TestContext.Current!.Output.WriteLine($"Static_row ran with {value}");
            }

            [Row("SqlServer")]
            [Row("Postgres", DisplayName = "PG", Skip = "No server", Traits = ["Db=Pg"])]
            [Row(3)]
            public partial class DatabaseTests(string database)
            {
                [VerifyTest]
                public void Saves() => TestContext.Current!.Output.WriteLine($"Saves ran on {database}");

                [VerifyTest]
                [Row(1)]
                [Row(2, Traits = ["Size=Small"])]
                public void Loads(int id) => TestContext.Current!.Output.WriteLine($"Loads ran {id} on {database}");

                [VerifyTest]
                public static void Static_test() { }
            }

            [Row(1)]
            public partial class InvalidClassRowTests(string name)
            {
                [VerifyTest]
                public void Never() => throw new InvalidOperationException(name);
            }

            public abstract class Contract<T>
            {
                protected abstract T Value { get; }

                [VerifyTest]
                public void Holds() => TestContext.Current!.Output.WriteLine($"Holds ran with {Value}");

                [VerifyTest]
                [Row(1)]
                [Row(2)]
                public async ValueTask Counts(int count)
                {
                    await Task.Yield();
                    TestContext.Current!.Output.WriteLine($"Counts ran {count} with {Value}");
                }
            }

            public class Int32Contract : Contract<int>
            {
                protected override int Value => 4;

                public new void Holds() => throw new InvalidOperationException("The hiding method ran.");
            }

            public class StringContract : Contract<string>
            {
                protected override string Value => "text";
            }
        }

        """;

    private const string ParameterTests = """
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;

        namespace Shop
        {
            public interface IClock { DateTime Now { get; } }

            public sealed class FixedClock : IClock
            {
                public DateTime Now { get; set; } = new(2000, 1, 1);
            }

            public sealed class NeedsTime(DateTime now) : IClock
            {
                public DateTime Now => now;
            }

            public sealed class OrderService(IClock clock)
            {
                public IClock Clock { get; } = clock;
            }

            public sealed class BrokenService
            {
                public BrokenService(IClock clock) => throw new InvalidOperationException("BrokenService cannot be built.");
            }

            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class NoteAttribute(string text) : Attribute
            {
                public string Text { get; } = text;

                public int Level { get; set; }
            }

            [AttributeUsage(AttributeTargets.All)]
            public sealed class ThrowsAttribute : Attribute
            {
                public ThrowsAttribute() => throw new InvalidOperationException("ThrowsAttribute cannot be built.");
            }

            public sealed class Shouting : ITestNameFormatter
            {
                public static string Format(in TestNameContext context) => context.MethodName.ToUpperInvariant() + "!";
            }

            public sealed class Counting : ITestNameFormatter
            {
                public static string Format(in TestNameContext context) => context.MethodName + " with " + context.Parameters.Count + " parameters";
            }

            public static class Report
            {
                public static void Write(string line) => TestContext.Current!.Output.WriteLine(line);

                public static string Overrides(TestContext context) =>
                    string.Join(", ", context.Scope.Overrides.Select(entry => entry.ServiceType.Name + (entry.Key is null ? "" : "@" + entry.Key)));
            }

            [Note("class", Level = 1)]
            public partial class ConstructorTests([Mock] IClock clock, OrderService sut)
            {
                [VerifyTest]
                public void Shares_the_constructor_mock([Mock] IClock same, OrderService other, TestContext context) =>
                    Report.Write($"constructor: {ReferenceEquals(clock, same)} {ReferenceEquals(sut, other)} {ReferenceEquals(sut.Clock, clock)} [{Report.Overrides(context)}]");

                [VerifyTest]
                public static void Static_test([Mock] IClock clock) => Report.Write($"static: {clock is not null}");
            }

            public partial class ParameterTests
            {
                [VerifyTest]
                public void Mock_and_constructed([Mock] IClock clock, OrderService sut, TestContext context) =>
                    Report.Write($"mock: {ReferenceEquals(sut.Clock, clock)} {context.Parameters[0].IsMock} {context.Parameters[1].CanConstruct} [{Report.Overrides(context)}]");

                [VerifyTest]
                public void Fake_and_constructed([Fake<IClock>] FixedClock clock, OrderService sut, TestContext context) =>
                    Report.Write($"fake: {ReferenceEquals(sut.Clock, clock)} {context.Parameters[0].FakeService!.Name} [{Report.Overrides(context)}]");

                [VerifyTest]
                public void Two_fakes_share_one([Fake<IClock>] FixedClock first, [Fake<IClock>] FixedClock second) =>
                    Report.Write($"two fakes: {ReferenceEquals(first, second)}");

                [VerifyTest]
                [Row(5)]
                [Row(6)]
                public void Row_and_mock(int count, [Mock] IClock clock, OrderService sut) =>
                    Report.Write($"row {count}: {ReferenceEquals(sut.Clock, clock)}");

                [VerifyTest]
                public void A_mock_and_a_fake_of_one_service([Mock] IClock mock, [Fake<IClock>] FixedClock fake) { }

                [VerifyTest]
                public void A_fake_the_runner_cannot_create([Fake<IClock>] NeedsTime clock) { }

                [VerifyTest]
                public void A_constructor_that_throws([Mock] IClock clock, BrokenService broken) { }

                [VerifyTest]
                public void A_default_value(OrderService? sut = null) => Report.Write($"default: {sut is null}");
            }

            [Note("class", Level = 2)]
            public partial class AttributeTests
            {
                [VerifyTest]
                [Note("method")]
                [Note("second", Level = 3)]
                public void Reads_its_attributes([Note("parameter", Level = 4)] TestContext context, CancellationToken token) =>
                    Report.Write($"attributes: {string.Join(", ", context.Attributes.OfType<NoteAttribute>().Select(note => note.Text + note.Level))} / " +
                        $"{string.Join(", ", context.Parameters[0].Attributes.OfType<NoteAttribute>().Select(note => note.Text + note.Level))} / {context.Parameters[1].Attributes.Count}");

                [VerifyTest]
                [Throws]
                public void Has_a_method_attribute_that_throws() => Report.Write("method attribute ran");

                [VerifyTest]
                public void Has_a_parameter_attribute_that_throws([Throws] TestContext context) => Report.Write("parameter attribute ran");
            }

            [Throws]
            public partial class ThrowingClassTests
            {
                [VerifyTest]
                public void Has_a_class_attribute_that_throws() => Report.Write("class attribute ran");
            }

            public partial class ThrowingConstructorAttributeTests([Throws] TestContext context)
            {
                [VerifyTest]
                public void Has_a_constructor_parameter_attribute_that_throws() => Report.Write("constructor attribute ran");
            }

            [NameFormatter<Shouting>]
            public partial class FormattedTests
            {
                [VerifyTest]
                public void Plain() { }

                [VerifyTest]
                [NameFormatter<Counting>]
                public void Own(TestContext context, CancellationToken token) { }

                [VerifyTest]
                [Row(1)]
                [Row(2, DisplayName = "second row")]
                public void Rows(int value) { }
            }

            public partial class MixedNameTests
            {
                [VerifyTest]
                public void Default_name() { }

                [VerifyTest]
                [NameFormatter<Shouting>]
                public void Shouted() { }
            }
        }

        """;

    /// <summary>
    /// Bootstrap containers and skip conditions at each <c>SkipConditionLevel</c>. <c>Never</c> and <c>Always</c> are
    /// asked at <c>None</c>, <c>Named</c> at <c>Context</c>, and <c>Offline</c> at <c>Services</c>.
    /// </summary>
    private const string ContainerTests = """
        using VerificationGlue.Tests;

        namespace Shop
        {
            public interface IClock { bool Offline { get; } }

            public sealed class Clock : IClock { public bool Offline => true; }

            public sealed class SpecContainer(string name) : ITestContainer, IServiceProvider
            {
                public IServiceProvider Services => this;

                public object? GetService(Type type) => type == typeof(IClock) ? new Clock() : type == typeof(string) ? name : null;

                public bool TryResolve(TestParameter parameter, out object? value)
                {
                    value = GetService(parameter.Type);
                    return value is not null;
                }

                public ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context) => new(new SpecContainer(name + " child"));

                public ValueTask DisposeAsync() => default;
            }

            public sealed class Boot : ITestContainerBootstrap
            {
                public static ValueTask<ITestContainer> BuildAsync(TestContainerContext context) => new(new SpecContainer("boot"));
            }

            public sealed class ExplicitBoot : ITestContainerBootstrap
            {
                static ValueTask<ITestContainer> ITestContainerBootstrap.BuildAsync(TestContainerContext context) => new(new SpecContainer("explicit"));
            }

            public sealed class Never { public static bool Skip => false; }

            public sealed class Always
            {
                public static bool Skip => true;

                public static string Description => "always";
            }

            public sealed class Named { public static bool Skip(TestContext context) => context.DisplayName.Contains("named", StringComparison.Ordinal); }

            public sealed class Offline(IClock clock) { public bool Skip => clock.Offline; }

            public sealed class Broken;

            public static class Report
            {
                public static void Write(string line) => TestContext.Current!.Output.WriteLine(line);
            }

            [Container<Boot>]
            [SkipWhen<Never>]
            public class SharedSettingsTests
            {
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test0(string name) => Report.Write("0 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test1(string name) => Report.Write("1 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test2(string name) => Report.Write("2 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test3(string name) => Report.Write("3 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test4(string name) => Report.Write("4 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test5(string name) => Report.Write("5 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test6(string name) => Report.Write("6 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test7(string name) => Report.Write("7 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test8(string name) => Report.Write("8 " + name);
                [VerifyTest, SkipWhen<Not<Offline>>] public void Test9(string name) => Report.Write("9 " + name);
            }

            [Container<Boot>]
            public class SkipTests
            {
                [VerifyTest]
                [Skip("not today")]
                public void Skipped() => Report.Write("Skipped ran");

                [VerifyTest]
                [SkipWhen<Always>]
                public void Always_skips() => Report.Write("Always_skips ran");

                [VerifyTest]
                [SkipWhen<Not<Never>>]
                public void Not_never_skips() => Report.Write("Not_never_skips ran");

                [VerifyTest]
                [SkipWhen<Named>]
                public void Skips_when_named() => Report.Write("Skips_when_named ran");

                [VerifyTest]
                [SkipWhen<Offline>]
                public void Skips_when_offline(IClock clock) => Report.Write("Skips_when_offline ran");

                [VerifyTest]
                [SkipWhen<Never>]
                public void Runs(string name) => Report.Write("Runs ran with " + name);

                [VerifyTest]
                [SkipWhen<Broken>]
                public void Has_a_broken_condition() => Report.Write("Has_a_broken_condition ran");

                [VerifyTest]
                [SkipWhen<Never>]
                [Row(1)]
                [Row(2, Skip = "row")]
                public void Rows(int value) => Report.Write("Rows ran with " + value);

                [VerifyTest]
                public void Takes_nothing(TestContext context) => Report.Write("Takes_nothing ran with " + (context.Services is null ? "no container" : "a container"));

                [VerifyTest]
                [Container<ExplicitBoot>]
                public void Explicit(string name) => Report.Write("Explicit ran with " + name);
            }

            [Container<Boot>(Scope = ContainerScope.Class)]
            public class ClassScopeTests
            {
                [VerifyTest]
                public void Child(string name) => Report.Write("Child ran with " + name);
            }
        }

        """;

    /// <summary>
    /// The Runtime mode of a DependencyModules container, without DependencyModules.Testing: module attributes,
    /// <c>[Container&lt;T&gt;]</c> naming a module, an environment provider, and a VerificationGlue mock.
    /// </summary>
    private const string RuntimeModuleTests = """
        using Shop;
        using VerificationGlue.Mocks;
        using VerificationGlue.Tests;

        namespace Shop.Tests
        {
            [SutModule]
            public partial class RuntimeModeTests
            {
                [VerifyTest]
                public void Gets_a_module_service(OrderService sut, IOrderStore store)
                {
                    sut.Create();
                    TestContext.Current!.Output.WriteLine("orders: " + store.Count);
                }

                [VerifyTest]
                public void A_mock_reaches_the_module_service(OrderService sut, [Mock] IClock clock)
                {
                    clock.Now.Returns(new DateTime(2026, 11, 17));
                    TestContext.Current!.Output.WriteLine("created: " + sut.Create().ToString("yyyy-MM-dd"));
                }

                [VerifyTest]
                [Environment("Staging")]
                public void The_environment_registers_the_gated_service(IAudit audit, TestContext context) =>
                    TestContext.Current!.Output.WriteLine(audit.GetType().Name + " for " + context.Method?.Name);

                [VerifyTest]
                [ReceiptModule]
                public void A_test_project_module_gives_its_services(ReceiptPrinter printer) => TestContext.Current!.Output.WriteLine("printer: " + (printer is not null));
            }

            [Container<SutModule>]
            public partial class RuntimeContainerTests
            {
                [VerifyTest]
                public void The_module_gives_its_services(OrderService sut, IOrderStore store)
                {
                    sut.Create();
                    TestContext.Current!.Output.WriteLine("orders: " + store.Count);
                }

                [VerifyTest]
                public void Takes_nothing(TestContext context) => TestContext.Current!.Output.WriteLine("services: " + (context.Services is null));
            }
        }
        """;

    /// <summary>
    /// <c>[RowSource]</c> members of each kind, with arguments and of another type, beside a <c>[Row]</c>; a keyed
    /// <c>ITestDataSource</c> and one that throws; a source on a static test and under class rows; and classes that
    /// are not partial, whose <c>WriteState</c> writes their fields.
    /// </summary>
    private const string DataSourceTests = """
        using VerificationGlue.Tests;

        namespace Shop
        {
            public sealed record Customer(string Name, int Total);

            public sealed class CustomersAttribute(bool fails = false) : Attribute, ITestDataSource
            {
                public bool DeterministicReplay => false;

                public async IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext context)
                {
                    await Task.Yield();
                    if (fails) throw new InvalidOperationException("The customer list is offline.");
                    yield return new TestRow(new Customer("ann", 5)) { Key = "ann" };
                    yield return new TestRow(new Customer("bob", 7)) { Key = "bob" };
                }
            }

            public static class OrderCases
            {
                public static IEnumerable<(int Qty, string Item)> Orders() => [(1, "pen"), (2, "ink")];

                public static IEnumerable<int> Above(int min) => [min + 1, min + 2];
            }

            public class SourceTests
            {
                private readonly int _seen = 4;
                private static string s_label = "shared";

                public static IEnumerable<int> Quantities => [1, 2];

                internal static readonly List<(int, string)> Pairs = [(3, "c")];

                public static async IAsyncEnumerable<(int Qty, string Label)> Later()
                {
                    await Task.Yield();
                    yield return (4, "d");
                }

                [VerifyTest]
                public void Plain() => TestContext.Current!.Output.WriteLine($"Plain ran {_seen} {s_label}");

                [VerifyTest, RowSource(nameof(Quantities)), RowSource(nameof(Pairs)), RowSource(nameof(Later)), Row(5, "e")]
                public void Labels(int qty, string label = "none") => TestContext.Current!.Output.WriteLine($"Labels ran {qty} {label}");

                [VerifyTest]
                [RowSource(nameof(OrderCases.Orders), MemberType = typeof(OrderCases))]
                [RowSource(nameof(OrderCases.Above), 10, MemberType = typeof(OrderCases))]
                public static void Adds(int qty, string item = "box") => TestContext.Current!.Output.WriteLine($"Adds ran {qty} {item}");

                [VerifyTest, Customers]
                public void Bills(Customer customer) => TestContext.Current!.Output.WriteLine("Bills ran for " + customer.Name);

                [VerifyTest, Customers(true)]
                public void Bills_offline(Customer customer) => TestContext.Current!.Output.WriteLine("Bills_offline ran");
            }

            [Row("eu")]
            [Row("us")]
            public class RegionTests(string region)
            {
                public static IEnumerable<int> Quantities => [1, 2];

                [VerifyTest, RowSource(nameof(Quantities))]
                public void Ships(int qty) => TestContext.Current!.Output.WriteLine($"Ships ran {qty} to {region}");
            }
        }
        """;

    /// <summary>
    /// Test classes with parameter types that <see cref="GeneratedTypeParameterSpecs.OptionsGenerator"/> writes, beside
    /// <see cref="GeneratedTypeParameterSpecs.Tests"/>: nested namespace declarations with an alias, overloads that differ
    /// only in the namespace of such a type, rows and a row source, state to write, a user type named <c>Hooks</c> in
    /// the registration's namespace, the global namespace, and an extern alias inside such a type.
    /// </summary>
    private const string GeneratedTypeTests = """
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        namespace Shop
        {
            using Config = Shop.Configuration;

            namespace Tests
            {
                using Shop.Configuration;

                public static class Hooks
                {
                    public static int Count => 1;
                }

                [Container<OptionsBootstrap>]
                public class NestedTests
                {
                    private readonly int _hooks = Hooks.Count;

                    public static IEnumerable<int> Counts => [1, 2];

                    [VerifyTest]
                    public void Aliased(Config.IOrdersOptions options, ISettings<IOrdersOptions> settings)
                    {
                        options.Region.Should().Be("eu");
                        settings.Value.Region.Should().Be("us");
                    }

                    [VerifyTest]
                    public void Reads(Config.IOrdersOptions options) => options.Region.Should().Be("eu");

                    [VerifyTest]
                    public void Reads(Shop.Legacy.IOrdersOptions options) { }

                    [VerifyTest, Row(3), RowSource(nameof(Counts))]
                    public void Rowed(int count, ISettings<Config.IOrdersOptions[]>? settings = null) =>
                        TestContext.Current!.Output.WriteLine($"Rowed ran {count} {settings is null} {_hooks}");
                }
            }
        }
        """;

    private const string GlobalTypeTests = """
        using Shop;
        using Shop.Configuration;
        using VerificationGlue.Fluent;
        using VerificationGlue.Tests;

        [Container<OptionsBootstrap>]
        public class GlobalTests
        {
            [VerifyTest]
            public void Direct(IOrdersOptions options) => options.Region.Should().Be("eu");
        }
        """;

    private const string AliasTypeTests = """
        extern alias First;
        using Shop;
        using Shop.Configuration;
        using VerificationGlue.Tests;

        namespace Shop.Aliased;

        [Container<OptionsBootstrap>]
        public class AliasTests
        {
            [VerifyTest]
            public void Pairs(ISettings<(First::Vendor.Level, IOrdersOptions)>? settings = null) =>
                TestContext.Current!.Output.WriteLine("Pairs ran " + (settings is null));
        }
        """;

    private static readonly Dictionary<string, string> Compact = new() { ["VerificationGlueRegistration"] = TestGenerator.CompactRegistration };

    private static readonly Dictionary<string, string> Descriptors = new() { ["VerificationGlueRegistration"] = TestGenerator.DescriptorsRegistration };

    [VerifyTest]
    public void Registers_the_same_tests_as_the_descriptor_shape()
    {
        var expected = Describe(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], Descriptors));
        var actual = Describe(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], Compact));

        Assert.Equal(expected.Select(test => test.Uid), actual.Select(test => test.Uid));
        Assert.Equal(22, actual.Length);
        foreach (var (test, compact) in expected.Zip(actual))
        {
            Assert.Equal(test.Text, compact.Text);
        }
    }

    [VerifyTest]
    public void Sets_the_display_name_traits_time_limit_attempts_and_schedule_group()
    {
        var tests = Registrations.Descriptors(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], Compact))
            .ToDictionary(descriptor => Read<string>(descriptor, "Uid"));

        var limited = tests["Shop.OrderTests.Limited()"];
        Assert.Equal("Limited", Read<string>(limited, "DisplayName"));
        Assert.Equal(2000, Read<int>(limited, "TimeLimit"));
        Assert.Equal("Shop.OrderTests.Limited", Read<string>(limited, "TimeLimitSource"));
        Assert.Equal("orders", Read<string>(limited, "ScheduleGroup"));
        Assert.Equal(2, Read<int>(limited, "MaxParallel"));
        Assert.Equal(["setup"], Read<IReadOnlyList<string>>(limited, "RunAfter"));

        var retried = tests["Shop.OrderTests.Retried()"];
        Assert.Equal((2, 5, 0), (Read<int>(retried, "Retry"), Read<int>(retried, "RetryDelay"), Read<int>(retried, "Repeat")));
        Assert.Equal(3, Read<int>(tests["Shop.OrderTests.Repeated()"], "Repeat"));

        var explicitTest = tests["Shop.OrderTests.Explicit_test()"];
        Assert.True(Read<bool>(explicitTest, "IsExplicit"));
        Assert.Equal(
            [new("Area", "Orders"), new("Size", "Small")],
            Read<IReadOnlyList<KeyValuePair<string, string>>>(explicitTest, "Traits"));

        var exclusive = tests["Shop.OrderTests.Exclusive_test()"];
        Assert.Equal("solo", Read<string>(exclusive, "ScheduleGroup"));
        Assert.True(Read<bool>(exclusive, "Exclusive"));
        Assert.Equal(["database"], Read<IReadOnlyList<string>>(exclusive, "Resources"));
        Assert.True(Read<bool>(tests["Shop.OrderTests.Own_process()"], "OwnProcess"));
    }

    [VerifyTest]
    public async Task Runs_each_test_with_the_same_outcome_as_the_default_build()
    {
        var expected = Registrations.LoadOutcomes(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], Descriptors));
        var actual = Registrations.LoadOutcomes(Registrations.Assembly([("/repo/Tests/OrderTests.cs", Tests)], Compact));

        // A child process and a pool need the platform, which these specs do not start.
        var run = expected.Keys.Where(uid => !uid.EndsWith(".Own_process()", StringComparison.Ordinal) && !uid.EndsWith(".Leases()", StringComparison.Ordinal)).ToList();
        foreach (var uid in run)
        {
            var test = await expected[uid]();
            var compact = await actual[uid]();
            Assert.Equal(Outcome(test), Outcome(compact));
        }

        var failed = new List<string>();
        foreach (var uid in run)
        {
            if ((await actual[uid]()).Failures.Count > 0)
            {
                failed.Add(uid);
            }
        }

        Assert.Equal(
            ["Shop.Hidden.Instance_test()", "Shop.OrderTests.Fails()", "Shop.OrderTests.Throws_before_it_returns()", "Shop.OrderTests.Fails_after_it_awaits()"],
            failed);
        Assert.Contains("Plain ran", (await actual["Shop.OrderTests.Plain()"]()).Output, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Writes_no_lambda_and_no_state_machine_for_a_test()
    {
        var file = Generate(Compact)["Shop.OrderTests.Tests.g.cs"];
        var root = CSharpSyntaxTree.ParseText(file).GetRoot();

        Assert.Contains("TestRegistry.AddClass(", file, StringComparison.Ordinal);
        Assert.DoesNotContain("TestDescriptor", file, StringComparison.Ordinal);
        Assert.Empty(root.DescendantNodes().OfType<AnonymousFunctionExpressionSyntax>());

        Assert.DoesNotContain(root.DescendantNodes().OfType<MethodDeclarationSyntax>(), method => method.Modifiers.Any(SyntaxKind.AsyncKeyword));
        Assert.Contains("return new global::System.Threading.Tasks.ValueTask(", file, StringComparison.Ordinal);
        Assert.Contains(".AsTask())", file, StringComparison.Ordinal);
        Assert.Single(root.DescendantNodes().OfType<MethodDeclarationSyntax>(), method => method.Identifier.Text == "Create");

        // The tests without attributes of their own share one TestSettings, and each other set is written once.
        var settings = root.DescendantNodes().OfType<FieldDeclarationSyntax>()
            .Where(field => field.Declaration.Type.ToString() == "global::VerificationGlue.Tests.TestSettings")
            .ToList();
        Assert.Equal(8, settings.Count);
        Assert.Equal(10, Count(file, "s_settings0, "));
    }

    /// <summary>
    /// Discovery registers only <c>Task</c> and <c>ValueTask</c> forms, so the spec changes the model of a
    /// <c>Task</c> test to call a method that returns <c>YieldAwaitable</c>. The test keeps its ID.
    /// </summary>
    [VerifyTest]
    public async Task Awaits_any_other_awaitable_in_a_static_async_method()
    {
        const string source = """
            using System.Runtime.CompilerServices;
            using VerificationGlue.Tests;

            namespace Shop
            {
                public class AwaitTests
                {
                    [VerifyTest]
                    public Task Waits() => Task.CompletedTask;

                    public YieldAwaitable Yields()
                    {
                        TestContext.Current!.Output.WriteLine("Yields ran");
                        return Task.Yield();
                    }
                }
            }

            """;
        var file = ClassFile("/repo/Tests/AwaitTests.cs", source);
        var method = file.Methods.Single() with
        {
            Name = "Yields",
            Return = ReturnKind.Awaitable,
            ReturnTypeName = "System.Runtime.CompilerServices.YieldAwaitable",
        };

        var text = TestEmitter.EmitCompact(file with { Methods = new[] { method } });

        Assert.Contains("private static async global::System.Threading.Tasks.ValueTask Invoke0(global::VerificationGlue.Tests.TestContext context, object? instance)", text, StringComparison.Ordinal);
        Assert.Contains("return Invoke0(context, instance);", text, StringComparison.Ordinal);
        Assert.Contains("TestReturn.Other", text, StringComparison.Ordinal);

        var assembly = CompileWith("/repo/Tests/AwaitTests.cs", source, "Shop.AwaitTests.Tests.g.cs", text);
        var outcome = await Registrations.LoadOutcomes(assembly)["Shop.AwaitTests.Waits()"]();
        Assert.Empty(outcome.Failures);
        Assert.Contains("Yields ran", outcome.Output, StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Writes_a_switch_arm_and_a_row_info_for_each_row()
    {
        const string source = """
            using VerificationGlue.Tests;

            namespace Shop
            {
                public class SumTests
                {
                    [VerifyTest]
                    public void Plain() { }

                    [VerifyTest]
                    [Row(1, 2, 3)]
                    [Row(2, 3, 5)]
                    [Row(4, 4, 8)]
                    public void Adds(int a, int b, int sum) { }
                }
            }

            """;
        var file = Generate(Compact, source)["Shop.SumTests.Tests.g.cs"];
        var root = CSharpSyntaxTree.ParseText(file).GetRoot();

        var methods = root.DescendantNodes().OfType<SwitchExpressionSyntax>()
            .Single(expression => expression.Parent is ArrowExpressionClauseSyntax { Parent: MethodDeclarationSyntax { Identifier.Text: "RowValues" } });
        Assert.Equal(["1", "_"], methods.Arms.Select(arm => arm.Pattern.ToString()));
        var rows = Assert.IsType<SwitchExpressionSyntax>(methods.Arms[0].Expression);
        Assert.Equal(
            [
                "0 => [(object?)(1), (object?)(2), (object?)(3)]",
                "1 => [(object?)(2), (object?)(3), (object?)(5)]",
                "2 => [(object?)(4), (object?)(4), (object?)(8)]",
                "_ => throw new global::System.ArgumentOutOfRangeException(nameof(row))",
            ],
            rows.Arms.Select(arm => arm.ToString()));

        var infos = root.DescendantNodes().OfType<ArgumentSyntax>().Single(argument => argument.NameColon?.Name.Identifier.Text == "rows");
        Assert.Equal(
            [
                "new(\"#row(System.Int32:1,System.Int32:2,System.Int32:3)\")",
                "new(\"#row(System.Int32:2,System.Int32:3,System.Int32:5)\")",
                "new(\"#row(System.Int32:4,System.Int32:4,System.Int32:8)\")",
            ],
            Assert.IsType<ArrayCreationExpressionSyntax>(infos.Expression).Initializer!.Expressions.Select(expression => expression.ToString()));

        static (string Uid, string Arguments)[] Tests(Assembly assembly) => Registrations.Descriptors(assembly)
            .Select(descriptor => (Read<string>(descriptor, "Uid"), DescriptorFields.Text(Read<object>(descriptor, "Arguments"), 0)))
            .ToArray();
        var expected = Tests(Registrations.Assembly([("/repo/Tests/SumTests.cs", source)], Descriptors));
        Assert.Equal(expected, Tests(Registrations.Assembly([("/repo/Tests/SumTests.cs", source)], Compact)));
        Assert.Equal(
            [
                ("Shop.SumTests.Plain()", "[]"),
                ("Shop.SumTests.Adds(System.Int32,System.Int32,System.Int32)#row(System.Int32:1,System.Int32:2,System.Int32:3)", "[1, 2, 3]"),
                ("Shop.SumTests.Adds(System.Int32,System.Int32,System.Int32)#row(System.Int32:2,System.Int32:3,System.Int32:5)", "[2, 3, 5]"),
                ("Shop.SumTests.Adds(System.Int32,System.Int32,System.Int32)#row(System.Int32:4,System.Int32:4,System.Int32:8)", "[4, 4, 8]"),
            ],
            expected);
    }

    [VerifyTest]
    public void Registers_the_same_row_class_row_generic_and_inherited_tests_as_the_default_build()
    {
        var files = Generate(Compact, RowTests).Where(file => file.Key.EndsWith(".Tests.g.cs", StringComparison.Ordinal)).ToList();
        Assert.Equal(
            ["Shop.DatabaseTests", "Shop.Int32Contract", "Shop.InvalidClassRowTests", "Shop.PriceTests", "Shop.StringContract"],
            files.Select(file => file.Key[..^".Tests.g.cs".Length]).Order(StringComparer.Ordinal));
        Assert.All(files, file =>
        {
            Assert.Contains("TestRegistry.AddClass(", file.Value, StringComparison.Ordinal);
            Assert.DoesNotContain("TestDescriptor", file.Value, StringComparison.Ordinal);
        });

        var expected = Registrations.Descriptors(Registrations.Assembly([("/repo/Tests/RowTests.cs", RowTests)], Descriptors));
        var actual = Registrations.Descriptors(Registrations.Assembly([("/repo/Tests/RowTests.cs", RowTests)], Compact));

        var differences = DescriptorFields.Differences("Descriptors", expected, "Compact", actual);
        Assert.True(differences.Count == 0, string.Join("\n", differences));
        Assert.Equal(27, actual.Length);
        var uids = actual.Select(descriptor => Read<string>(descriptor, "Uid")).ToList();
        Assert.DoesNotContain(uids, uid => uid.Contains("Has_only_an_invalid_row", StringComparison.Ordinal) || uid.Contains("InvalidClassRowTests", StringComparison.Ordinal));
        Assert.Equal(3, uids.Count(uid => uid.Contains(".Swaps<", StringComparison.Ordinal)));
        Assert.Equal(8, uids.Count(uid => uid.StartsWith("Shop.DatabaseTests.", StringComparison.Ordinal)));
        Assert.Equal(3, uids.Count(uid => uid.StartsWith("Shop.StringContract.", StringComparison.Ordinal)));
    }

    [VerifyTest]
    public async Task Runs_each_row_class_row_generic_and_inherited_test_with_the_same_outcome_as_the_default_build()
    {
        var expected = Registrations.LoadOutcomes(Registrations.Assembly([("/repo/Tests/RowTests.cs", RowTests)], Descriptors));
        var actual = Registrations.LoadOutcomes(Registrations.Assembly([("/repo/Tests/RowTests.cs", RowTests)], Compact));

        Assert.Equal(expected.Keys, actual.Keys);
        var output = new StringBuilder();
        foreach (var uid in expected.Keys)
        {
            var compact = await actual[uid]();
            Assert.Equal(Outcome(await expected[uid]()), Outcome(compact));
            output.Append(compact.Output);
        }

        var text = output.ToString();
        Assert.Contains("Takes ran with Sale String null 3", text, StringComparison.Ordinal);
        Assert.Contains("Combines ran with 2b", text, StringComparison.Ordinal);
        Assert.Contains("Swaps ran with String a b", text, StringComparison.Ordinal);
        Assert.Contains("Swaps ran with Int32 4 5", text, StringComparison.Ordinal);
        Assert.Contains("Static_row ran with 7", text, StringComparison.Ordinal);
        Assert.Contains("Loads ran 2 on SqlServer", text, StringComparison.Ordinal);
        Assert.Contains("Holds ran with 4", text, StringComparison.Ordinal);
        Assert.Contains("Counts ran 2 with text", text, StringComparison.Ordinal);
        Assert.Empty((await actual["Shop.Int32Contract.Holds()"]()).Failures);
    }

    [VerifyTest]
    public void Registers_the_same_mock_fake_constructed_attribute_and_formatter_tests_as_the_default_build()
    {
        var files = Generate(Compact, ParameterTests, new MockGenerator()).Where(file => file.Key.EndsWith(".Tests.g.cs", StringComparison.Ordinal)).ToList();
        Assert.Equal(
            [
                "Shop.AttributeTests", "Shop.ConstructorTests", "Shop.FormattedTests", "Shop.MixedNameTests", "Shop.ParameterTests",
                "Shop.ThrowingClassTests", "Shop.ThrowingConstructorAttributeTests",
            ],
            files.Select(file => file.Key[..^".Tests.g.cs".Length]).Order(StringComparer.Ordinal));
        Assert.All(files, file =>
        {
            Assert.Contains("TestRegistry.AddClass(", file.Value, StringComparison.Ordinal);
            Assert.DoesNotContain("TestRegistry.Add(", file.Value, StringComparison.Ordinal);
            Assert.Empty(CSharpSyntaxTree.ParseText(file.Value).GetRoot().DescendantNodes().OfType<AnonymousFunctionExpressionSyntax>());
        });

        var expected = Registrations.Descriptors(ParameterAssembly(Descriptors));
        var actual = Registrations.Descriptors(ParameterAssembly(Compact));

        var differences = DescriptorFields.Differences("Descriptors", expected, "Compact", actual);
        Assert.True(differences.Count == 0, string.Join("\n", differences));
        Assert.Equal(22, actual.Length);
    }

    [VerifyTest]
    public async Task Runs_each_mock_fake_constructed_attribute_and_formatter_test_with_the_same_outcome_as_the_default_build()
    {
        var expected = Registrations.LoadOutcomes(ParameterAssembly(Descriptors));
        var actual = Registrations.LoadOutcomes(ParameterAssembly(Compact));

        Assert.Equal(expected.Keys, actual.Keys);
        var outcomes = new Dictionary<string, string>();
        foreach (var uid in expected.Keys)
        {
            var compact = Outcome(await actual[uid]());
            Assert.Equal(Outcome(await expected[uid]()), compact);
            outcomes.Add(uid, compact);
        }

        string Of(string uid) => outcomes[uid].ReplaceLineEndings("\n").TrimEnd('\n');

        // The test, the constructor and the class under test share one mock or fake, which the runner registers as an override.
        Assert.Equal("\nconstructor: True True True [IClock]", Of("Shop.ConstructorTests.Shares_the_constructor_mock(Shop.IClock,Shop.OrderService,VerificationGlue.Tests.TestContext)"));
        Assert.Equal("\nstatic: True", Of("Shop.ConstructorTests.Static_test(Shop.IClock)"));
        Assert.Equal("\nmock: True True True [IClock]", Of("Shop.ParameterTests.Mock_and_constructed(Shop.IClock,Shop.OrderService,VerificationGlue.Tests.TestContext)"));
        Assert.Equal(
            "\nfake: True IClock [IClock]",
            Of("Shop.ParameterTests.Fake_and_constructed(Shop.FixedClock,Shop.OrderService,VerificationGlue.Tests.TestContext)"));
        Assert.Equal("\ntwo fakes: True", Of("Shop.ParameterTests.Two_fakes_share_one(Shop.FixedClock,Shop.FixedClock)"));
        Assert.Equal("\nrow 6: True", Of("Shop.ParameterTests.Row_and_mock(System.Int32,Shop.IClock,Shop.OrderService)#row(System.Int32:6)"));
        Assert.Equal("\ndefault: True", Of("Shop.ParameterTests.A_default_value(Shop.OrderService)"));
        Assert.StartsWith(
            "System.InvalidOperationException: Test parameter 'fake' of type Shop.FixedClock has no value, because the parameter 'mock' of type Shop.IClock already registers its mock",
            Of("Shop.ParameterTests.A_mock_and_a_fake_of_one_service(Shop.IClock,Shop.FixedClock)"),
            StringComparison.Ordinal);
        Assert.Contains("VGT0016: The runner cannot create the [Fake<IClock>] parameter 'clock'", Of("Shop.ParameterTests.A_fake_the_runner_cannot_create(Shop.NeedsTime)"), StringComparison.Ordinal);
        Assert.Contains(
            "the constructor of Shop.BrokenService threw InvalidOperationException: BrokenService cannot be built.",
            Of("Shop.ParameterTests.A_constructor_that_throws(Shop.IClock,Shop.BrokenService)"),
            StringComparison.Ordinal);

        // The attributes of the class, the method and each parameter, and a failure for each attribute whose constructor throws.
        Assert.Equal(
            "\nattributes: class2, method0, second3 / parameter4 / 0",
            Of("Shop.AttributeTests.Reads_its_attributes(VerificationGlue.Tests.TestContext,System.Threading.CancellationToken)"));
        foreach (var uid in (string[])
            [
                "Shop.AttributeTests.Has_a_method_attribute_that_throws()",
                "Shop.AttributeTests.Has_a_parameter_attribute_that_throws(VerificationGlue.Tests.TestContext)",
                "Shop.ThrowingClassTests.Has_a_class_attribute_that_throws()",
                "Shop.ThrowingConstructorAttributeTests.Has_a_constructor_parameter_attribute_that_throws()",
            ])
        {
            Assert.Contains("ThrowsAttribute cannot be built.", Of(uid), StringComparison.Ordinal);
            Assert.DoesNotContain(" ran", Of(uid), StringComparison.Ordinal);
        }
    }

    [VerifyTest]
    public void Shows_the_display_name_of_the_name_formatter_in_each_shape()
    {
        static (string Uid, string DisplayName)[] Names(Assembly assembly) => Registrations.Descriptors(assembly)
            .Select(descriptor => (Read<string>(descriptor, "Uid"), Read<string>(descriptor, "DisplayName")))
            .Where(test => test.Item1.Contains("NameTests.", StringComparison.Ordinal) || test.Item1.Contains("FormattedTests.", StringComparison.Ordinal))
            .ToArray();

        var actual = Names(ParameterAssembly(Compact));

        Assert.Equal(Names(ParameterAssembly(Descriptors)), actual);
        Assert.Equal(
            [
                ("Shop.FormattedTests.Plain()", "PLAIN!"),
                ("Shop.FormattedTests.Own(VerificationGlue.Tests.TestContext,System.Threading.CancellationToken)", "Own with 2 parameters"),
                ("Shop.FormattedTests.Rows(System.Int32)#row(System.Int32:1)", "ROWS!"),
                ("Shop.FormattedTests.Rows(System.Int32)#row(System.Int32:2)", "second row"),
                ("Shop.MixedNameTests.Default_name()", "Default_name"),
                ("Shop.MixedNameTests.Shouted()", "SHOUTED!"),
            ],
            actual);
    }

    [VerifyTest]
    public void Writes_a_hook_arm_for_each_mock_fake_constructed_and_attributed_parameter()
    {
        var files = Generate(Compact, ParameterTests, new MockGenerator());
        var constructor = files["Shop.ConstructorTests.Tests.g.cs"];
        var parameters = files["Shop.ParameterTests.Tests.g.cs"];

        Assert.Contains("(global::VerificationGlue.Tests.TestClassHooks.Constructor, 0) => global::VerificationGlue.Mocks.Mock.Of<global::Shop.IClock>(),", constructor, StringComparison.Ordinal);
        Assert.Contains("(0, 0) => global::VerificationGlue.Mocks.Mock.Of<global::Shop.IClock>(),", constructor, StringComparison.Ordinal);
        Assert.Contains("(1, 0) => global::VerificationGlue.Mocks.Mock.Of<global::Shop.IClock>(),", constructor, StringComparison.Ordinal);
        Assert.Contains("(global::VerificationGlue.Tests.TestClassHooks.Constructor, 1) => new global::Shop.OrderService(", constructor, StringComparison.Ordinal);
        Assert.Contains("context.ConstructorParameters[1]", constructor, StringComparison.Ordinal);
        Assert.Contains("case (global::VerificationGlue.Tests.TestClassHooks.Constructor, 0):", constructor, StringComparison.Ordinal);

        Assert.Contains("(1, 0) => new global::Shop.FixedClock(),", parameters, StringComparison.Ordinal);
        Assert.Contains("(5, 0) => throw global::VerificationGlue.Tests.TestRuntime.FakeNotCreated(", parameters, StringComparison.Ordinal);
        Assert.Contains("(6, 1) => new global::Shop.BrokenService(", parameters, StringComparison.Ordinal);
        Assert.Contains("context.Parameters[1]", parameters, StringComparison.Ordinal);
        Assert.Contains(
            "new(\"clock\", typeof(global::Shop.FixedClock), \"Shop.FixedClock\", global::VerificationGlue.Tests.TestParameterFlags.Fake, fakeService: typeof(global::Shop.IClock))",
            parameters,
            StringComparison.Ordinal);
        Assert.Contains(
            "new(\"sut\", typeof(global::Shop.OrderService), \"Shop.OrderService\", global::VerificationGlue.Tests.TestParameterFlags.Construct),",
            parameters,
            StringComparison.Ordinal);
        Assert.Contains(
            "new(\"sut\", typeof(global::Shop.OrderService), \"Shop.OrderService\", global::VerificationGlue.Tests.TestParameterFlags.HasDefaultValue, defaultValue: (object?)default(global::Shop.OrderService)),",
            parameters,
            StringComparison.Ordinal);

        Assert.Contains("public override string FormatName(int method, global::VerificationGlue.Tests.TestNameContext context)", files["Shop.MixedNameTests.Tests.g.cs"], StringComparison.Ordinal);
        Assert.DoesNotContain("FormatName", files["Shop.AttributeTests.Tests.g.cs"], StringComparison.Ordinal);
        Assert.DoesNotContain("CreateMock", files["Shop.AttributeTests.Tests.g.cs"], StringComparison.Ordinal);
    }

    /// <summary>
    /// Discovery writes a lookup only for a container that loads DependencyModules modules, so the spec sets the
    /// lookup in the model of a class without a container. <see cref="Registers_and_runs_the_DependencyModules_tests_the_same_in_the_Testing_mode"/>
    /// runs the lookups that discovery writes.
    /// </summary>
    [VerifyTest]
    public void Looks_up_the_method_of_a_test_that_needs_a_MethodInfo()
    {
        const string source = """
            using VerificationGlue.Tests;

            namespace Shop
            {
                public class LookupTests
                {
                    [VerifyTest]
                    public void Plain() { }

                    [VerifyTest]
                    public void Takes(CancellationToken token) { }

                    [VerifyTest]
                    [Row(1)]
                    public void Generic<T>(T value) { }
                }
            }

            """;
        var file = ClassFile("/repo/Tests/LookupTests.cs", source);
        const string Flags = "global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.DeclaredOnly";
        var methods = file.Methods.ToArray();
        methods[1] = methods[1] with
        {
            MethodLookup = "typeof(global::Shop.LookupTests).GetMethod(\"Takes\", " + Flags + ", new global::System.Type[] { typeof(global::System.Threading.CancellationToken) })!",
        };
        methods[2] = methods[2] with
        {
            MethodLookup = "global::System.Linq.Enumerable.First(typeof(global::Shop.LookupTests).GetMethods(" + Flags + "), " +
                "static candidate => candidate.Name == \"Generic\" && candidate.IsGenericMethodDefinition)",
        };

        var text = TestEmitter.EmitCompact(file with { Methods = methods });

        Assert.Contains("public override global::System.Reflection.MethodInfo? Method(int method) => method switch", text, StringComparison.Ordinal);
        var tests = Registrations.Descriptors(CompileWith("/repo/Tests/LookupTests.cs", source, "Shop.LookupTests.Tests.g.cs", text))
            .ToDictionary(descriptor => Read<string>(descriptor, "Uid"), descriptor => Read<MethodInfo?>(descriptor, "Method"));
        Assert.Null(tests["Shop.LookupTests.Plain()"]);
        Assert.Equal("Void Takes(System.Threading.CancellationToken)", tests["Shop.LookupTests.Takes(System.Threading.CancellationToken)"]?.ToString());
        Assert.Equal("Void Generic[T](T)", Assert.Single(tests, test => test.Key.StartsWith("Shop.LookupTests.Generic<", StringComparison.Ordinal)).Value?.ToString());
    }

    [VerifyTest]
    public void Registers_the_same_container_and_skip_tests_as_the_default_build()
    {
        var files = Generate(Compact, ContainerTests).Where(file => file.Key.EndsWith(".Tests.g.cs", StringComparison.Ordinal)).ToList();
        Assert.Equal(["Shop.ClassScopeTests", "Shop.SharedSettingsTests", "Shop.SkipTests"], files.Select(file => file.Key[..^".Tests.g.cs".Length]).Order(StringComparer.Ordinal));
        Assert.All(files, file => Assert.Contains("TestRegistry.AddClass(", file.Value, StringComparison.Ordinal));

        var expected = Registrations.Descriptors(Registrations.Assembly([("/repo/Tests/ContainerTests.cs", ContainerTests)], Descriptors));
        var actual = Registrations.Descriptors(Registrations.Assembly([("/repo/Tests/ContainerTests.cs", ContainerTests)], Compact));

        var differences = DescriptorFields.Differences("Descriptors", expected, "Compact", actual);
        Assert.True(differences.Count == 0, string.Join("\n", differences));
        Assert.Equal(22, actual.Length);
        var levels = actual.ToDictionary(
            descriptor => Read<string>(descriptor, "Uid"),
            descriptor => string.Join(", ", Read<System.Collections.IEnumerable>(descriptor, "SkipConditions").Cast<object>().Select(skip => Read<object>(skip, "Level").ToString())));
        Assert.Equal("None, Services", levels["Shop.SharedSettingsTests.Test0(System.String)"]);
        Assert.Equal("None, None", levels["Shop.SkipTests.Rows(System.Int32)#row(System.Int32:2)"]);
        Assert.Equal("Context", levels["Shop.SkipTests.Skips_when_named()"]);
        Assert.Equal("Services", levels["Shop.SkipTests.Skips_when_offline(Shop.IClock)"]);
        Assert.True(Read<bool>(actual.Single(descriptor => Read<string>(descriptor, "Uid") == "Shop.SkipTests.Takes_nothing(VerificationGlue.Tests.TestContext)"), "TakesNoContainer"));
    }

    [VerifyTest]
    public async Task Runs_each_container_and_skip_test_with_the_same_outcome_as_the_default_build()
    {
        var expected = await SkipOutcomes(Registrations.Assembly([("/repo/Tests/ContainerTests.cs", ContainerTests)], Descriptors));
        var actual = await SkipOutcomes(Registrations.Assembly([("/repo/Tests/ContainerTests.cs", ContainerTests)], Compact));

        Assert.Equal(expected, actual);
        string Of(string uid) => actual[uid].ReplaceLineEndings("\n").TrimEnd('\n');
        Assert.Equal("skip: null\n0 boot", Of("Shop.SharedSettingsTests.Test0(System.String)"));
        Assert.Equal("skip: null\n9 boot", Of("Shop.SharedSettingsTests.Test9(System.String)"));
        Assert.Equal("skip: not today", Of("Shop.SkipTests.Skipped()"));
        Assert.Equal("skip: always", Of("Shop.SkipTests.Always_skips()"));
        Assert.Equal("skip: Skipped because Never is false.", Of("Shop.SkipTests.Not_never_skips()"));
        Assert.Equal("skip: Skipped because Named is true.", Of("Shop.SkipTests.Skips_when_named()"));
        Assert.Equal("skip: Skipped because Offline is true.", Of("Shop.SkipTests.Skips_when_offline(Shop.IClock)"));
        Assert.Equal("skip: null\nRuns ran with boot", Of("Shop.SkipTests.Runs(System.String)"));
        Assert.StartsWith(
            "System.InvalidOperationException: VGT0013: The skip condition 'Broken' has no member named Skip or SkipAsync.",
            Of("Shop.SkipTests.Has_a_broken_condition()"),
            StringComparison.Ordinal);
        Assert.Equal("skip: null\nRows ran with 1", Of("Shop.SkipTests.Rows(System.Int32)#row(System.Int32:1)"));
        Assert.Equal("skip: row", Of("Shop.SkipTests.Rows(System.Int32)#row(System.Int32:2)"));
        Assert.Equal("skip: null\nTakes_nothing ran with no container", Of("Shop.SkipTests.Takes_nothing(VerificationGlue.Tests.TestContext)"));
        Assert.Equal("skip: null\nExplicit ran with explicit", Of("Shop.SkipTests.Explicit(System.String)"));
        Assert.Equal("skip: null\nChild ran with boot child", Of("Shop.ClassScopeTests.Child(System.String)"));
    }

    [VerifyTest]
    public void Ten_tests_with_the_same_container_and_skip_conditions_share_one_settings_field()
    {
        var text = Generate(Compact, ContainerTests)["Shop.SharedSettingsTests.Tests.g.cs"];

        Assert.Equal(1, Count(text, "new global::VerificationGlue.Tests.TestSettings("));
        Assert.Equal(1, Count(text, "new global::VerificationGlue.Tests.TestContainerBinding("));
        Assert.Equal(1, Count(text, "skipConditions:"));
        Assert.Equal(11, Count(text, "s_settings0"));
        Assert.DoesNotContain("s_settings1", text, StringComparison.Ordinal);
        Assert.Contains("static context => global::Shop.Boot.BuildAsync(context),", text, StringComparison.Ordinal);
        Assert.Contains("global::VerificationGlue.Tests.SkipConditionLevel.Services, static context => global::VerificationGlue.Tests.Generated.", text, StringComparison.Ordinal);

        var skips = Generate(Compact, ContainerTests)["Shop.SkipTests.Tests.g.cs"];
        Assert.Contains("static context => global::VerificationGlue.Tests.TestRuntime.BuildContainerAsync<global::Shop.ExplicitBoot>(context),", skips, StringComparison.Ordinal);
        Assert.Contains("takesNoContainer: true", skips, StringComparison.Ordinal);
        Assert.Contains("new(\"not today\")", skips, StringComparison.Ordinal);
    }

    /// <summary>
    /// The tests of <see cref="DependencyModulesSpecs"/>: module attributes, <c>[Container&lt;T&gt;]</c> naming a module
    /// or a bootstrap, environments, generic tests that need their <c>MethodInfo</c>, and <c>[ServiceCollection]</c>.
    /// </summary>
    [VerifyTest]
    public async Task Registers_and_runs_the_DependencyModules_tests_the_same_in_the_Testing_mode()
    {
        var files = ModuleFiles(DependencyModulesSpecs.Tests, DependencyModulesSpecs.References);
        Assert.Contains("Shop.Tests.ServiceCollectionTests.Tests.g.cs", files.Keys);
        Assert.All(files, file => Assert.Contains("TestRegistry.AddClass(", file.Value, StringComparison.Ordinal));

        var expected = ModuleAssembly(DependencyModulesSpecs.Tests, DependencyModulesSpecs.References, Descriptors);
        var actual = ModuleAssembly(DependencyModulesSpecs.Tests, DependencyModulesSpecs.References, Compact);

        var differences = DescriptorFields.Differences("Descriptors", Registrations.Descriptors(expected), "Compact", Registrations.Descriptors(actual));
        Assert.True(differences.Count == 0, string.Join("\n", differences));
        var outcomes = await Outcomes(expected, actual);
        Assert.Equal(16, outcomes.Count);
        Assert.All(outcomes, outcome => Assert.DoesNotContain("Exception", outcome.Value, StringComparison.Ordinal));
    }

    /// <summary>
    /// The tests of <see cref="DependencyModulesTestingSpecs"/>: <c>[TestExport]</c>, <c>[InjectValues]</c>, startup
    /// attributes and <c>[Shared]</c> services of a class or assembly scope. They are not run here, because some of them
    /// read <c>CurrentTest.Provider</c>, which <see cref="DependencyModulesTestingSpecs"/> sets for its own input.
    /// </summary>
    [VerifyTest]
    public void Registers_the_DependencyModules_Testing_tests_the_same_in_each_shape()
    {
        var files = ModuleFiles(DependencyModulesTestingSpecs.Tests, DependencyModulesSpecs.References);
        Assert.All(files, file => Assert.Contains("TestRegistry.AddClass(", file.Value, StringComparison.Ordinal));

        var expected = Registrations.Descriptors(ModuleAssembly(DependencyModulesTestingSpecs.Tests, DependencyModulesSpecs.References, Descriptors));
        var actual = Registrations.Descriptors(ModuleAssembly(DependencyModulesTestingSpecs.Tests, DependencyModulesSpecs.References, Compact));

        var differences = DescriptorFields.Differences("Descriptors", expected, "Compact", actual);
        Assert.True(differences.Count == 0, string.Join("\n", differences));
        Assert.Contains(actual, descriptor => Read<object?>(descriptor, "Container") is { } container && Read<bool>(container, "SupportsChildOverrides"));
    }

    [VerifyTest]
    public async Task Registers_and_runs_the_DependencyModules_tests_the_same_in_the_Runtime_mode()
    {
        var files = ModuleFiles(RuntimeModuleTests, DependencyModulesSpecs.RuntimeReferences);
        Assert.Equal(2, files.Count);
        Assert.All(files, file => Assert.Contains("TestRegistry.AddClass(", file.Value, StringComparison.Ordinal));
        Assert.Contains("supportsChildOverrides: false", files["Shop.Tests.RuntimeContainerTests.Tests.g.cs"], StringComparison.Ordinal);

        var expected = ModuleAssembly(RuntimeModuleTests, DependencyModulesSpecs.RuntimeReferences, Descriptors);
        var actual = ModuleAssembly(RuntimeModuleTests, DependencyModulesSpecs.RuntimeReferences, Compact);

        var differences = DescriptorFields.Differences("Descriptors", Registrations.Descriptors(expected), "Compact", Registrations.Descriptors(actual));
        Assert.True(differences.Count == 0, string.Join("\n", differences));
        var outcomes = await Outcomes(expected, actual);
        string Of(string name) => outcomes.Single(outcome => outcome.Key.Contains(name, StringComparison.Ordinal)).Value.ReplaceLineEndings("\n").Trim('\n');
        Assert.Equal("orders: 1", Of("RuntimeModeTests.Gets_a_module_service"));
        Assert.Equal("created: 2026-11-17", Of("A_mock_reaches_the_module_service"));
        Assert.Equal("StagingAudit for The_environment_registers_the_gated_service", Of("The_environment_registers_the_gated_service"));
        Assert.Equal("printer: True", Of("A_test_project_module_gives_its_services"));
        Assert.Equal("orders: 1", Of("RuntimeContainerTests.The_module_gives_its_services"));
        Assert.Equal("services: True", Of("RuntimeContainerTests.Takes_nothing"));
    }

    [VerifyTest]
    public async Task Expands_row_sources_and_data_sources_into_the_same_rows_with_the_same_ids_as_the_default_build()
    {
        var files = Generate(Compact, DataSourceTests).Where(file => file.Key.EndsWith(".Tests.g.cs", StringComparison.Ordinal)).ToList();
        Assert.Equal(["Shop.RegionTests", "Shop.SourceTests"], files.Select(file => file.Key[..^".Tests.g.cs".Length]).Order(StringComparer.Ordinal));
        Assert.All(files, file => Assert.Contains("TestRegistry.AddClass(", file.Value, StringComparison.Ordinal));

        var expected = Registrations.Assembly([("/repo/Tests/SourceTests.cs", DataSourceTests)], Descriptors);
        var actual = Registrations.Assembly([("/repo/Tests/SourceTests.cs", DataSourceTests)], Compact);

        var differences = DescriptorFields.Differences("Descriptors", Registrations.Descriptors(expected), "Compact", Registrations.Descriptors(actual));
        Assert.True(differences.Count == 0, string.Join("\n", differences));
        var outcomes = await Outcomes(expected, actual);
        const string Ships = "Shop.RegionTests.Ships(System.Int32)";
        const string Adds = "Shop.SourceTests.Adds(System.Int32,System.String)";
        const string Bills = "Shop.SourceTests.Bills(Shop.Customer)";
        const string Labels = "Shop.SourceTests.Labels(System.Int32,System.String)";
        Assert.Equal(
            [
                Ships + "#class-row(System.String:\"eu\")#row(System.Int32:1)",
                Ships + "#class-row(System.String:\"eu\")#row(System.Int32:2)",
                Ships + "#class-row(System.String:\"us\")#row(System.Int32:1)",
                Ships + "#class-row(System.String:\"us\")#row(System.Int32:2)",
                Adds + "#row(System.Int32:1,System.String:\"pen\")",
                Adds + "#row(System.Int32:11)",
                Adds + "#row(System.Int32:12)",
                Adds + "#row(System.Int32:2,System.String:\"ink\")",
                Bills + "#key(\"ann\")",
                Bills + "#key(\"bob\")",
                "Shop.SourceTests.Bills_offline(Shop.Customer)",
                Labels + "#row(System.Int32:1)",
                Labels + "#row(System.Int32:2)",
                Labels + "#row(System.Int32:3,System.String:\"c\")",
                Labels + "#row(System.Int32:4,System.String:\"d\")",
                Labels + "#row(System.Int32:5,System.String:\"e\")",
                "Shop.SourceTests.Plain()",
            ],
            outcomes.Keys.Order(StringComparer.Ordinal));

        string Of(string uid) => outcomes[uid].ReplaceLineEndings("\n").Trim('\n');
        Assert.Equal("Ships ran 2 to us", Of(Ships + "#class-row(System.String:\"us\")#row(System.Int32:2)"));
        Assert.Equal("Adds ran 11 box", Of(Adds + "#row(System.Int32:11)"));
        Assert.Equal("Adds ran 2 ink", Of(Adds + "#row(System.Int32:2,System.String:\"ink\")"));
        Assert.Equal("Bills ran for bob", Of(Bills + "#key(\"bob\")"));
        Assert.Contains("threw while it listed its rows: The customer list is offline.", Of("Shop.SourceTests.Bills_offline(Shop.Customer)"), StringComparison.Ordinal);
        Assert.Equal("Labels ran 3 c", Of(Labels + "#row(System.Int32:3,System.String:\"c\")"));
        Assert.Equal("Labels ran 5 e", Of(Labels + "#row(System.Int32:5,System.String:\"e\")"));
        Assert.Equal("Plain ran 4 shared", Of("Shop.SourceTests.Plain()"));
    }

    [VerifyTest]
    public void Writes_a_DataSources_arm_for_each_method_with_a_source_and_the_WriteState_of_the_class()
    {
        var files = Generate(Compact, DataSourceTests);
        var text = files["Shop.SourceTests.Tests.g.cs"];

        Assert.Equal(4, Count(text, "hasDataSources: true"));
        Assert.Contains("writesState: true", text, StringComparison.Ordinal);
        Assert.Contains(
            "public override global::System.Collections.Generic.IReadOnlyList<global::VerificationGlue.Tests.ITestDataSource> DataSources(int method, global::VerificationGlue.Tests.TestDescriptor test) => method switch",
            text,
            StringComparison.Ordinal);
        Assert.Equal(4, Count(text, "global::VerificationGlue.Tests.TestDataSources.With(test"));
        Assert.Contains(
            "public override void WriteState(object? instance, global::VerificationGlue.Tests.TestClassState state) => global::VerificationGlue.Tests.Generated.ClassState_Shop_SourceTests.Write(instance, state);",
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain("static test =>", text, StringComparison.Ordinal);
        Assert.Contains("writesState: true", files["Shop.RegionTests.Tests.g.cs"], StringComparison.Ordinal);

        var expected = Registrations.Assembly([("/repo/Tests/SourceTests.cs", DataSourceTests)], Descriptors);
        var actual = Registrations.Assembly([("/repo/Tests/SourceTests.cs", DataSourceTests)], Compact);
        string[] written = ["_seen, s_label (shared), Pairs (shared); not read: ", "; not read: region"];
        Assert.Equal(written, WrittenState(expected));
        Assert.Equal(written, WrittenState(actual));
    }

    [VerifyTest]
    public async Task A_test_whose_parameter_type_another_generator_writes_has_the_same_id_and_outcome_in_each_shape()
    {
        var expected = GeneratedTypeAssembly(Descriptors);
        var actual = GeneratedTypeAssembly(Compact);

        var differences = DescriptorFields.Differences("Descriptors", Registrations.Descriptors(expected), "Compact", Registrations.Descriptors(actual));
        Assert.True(differences.Count == 0, string.Join("\n", differences));
        var outcomes = await Outcomes(expected, actual);
        const string Rowed = "Shop.Tests.NestedTests.Rowed(System.Int32,Shop.ISettings<Shop.Configuration.IOrdersOptions[]>)";
        Assert.Equal(
            [
                "GlobalTests.Direct(Shop.Configuration.IOrdersOptions)",
                "Shop.Aliased.AliasTests.Pairs(Shop.ISettings<System.ValueTuple<Vendor.Level,Shop.Configuration.IOrdersOptions>>)",
                "Shop.Tests.NestedTests.Aliased(Shop.Configuration.IOrdersOptions,Shop.ISettings<Shop.Configuration.IOrdersOptions>)",
                "Shop.Tests.NestedTests.Reads(Shop.Configuration.IOrdersOptions)",
                "Shop.Tests.NestedTests.Reads(Shop.Legacy.IOrdersOptions)",
                Rowed + "#row(System.Int32:1)",
                Rowed + "#row(System.Int32:2)",
                Rowed + "#row(System.Int32:3)",
                "Shop.Tests.OrderTests.Constructor()",
                "Shop.Tests.OrderTests.Direct(Shop.Configuration.IOrdersOptions)",
                "Shop.Tests.OrderTests.Enclosing_namespace(Shop.IPaymentOptions)",
                "Shop.Tests.OrderTests.Generic_argument(Shop.ISettings<Shop.Configuration.IOrdersOptions>)",
            ],
            outcomes.Keys.Order(StringComparer.Ordinal));

        Assert.All(
            outcomes.Where(outcome => outcome.Key != "Shop.Tests.NestedTests.Reads(Shop.Legacy.IOrdersOptions)"),
            outcome => Assert.DoesNotContain("Exception", outcome.Value, StringComparison.Ordinal));
        Assert.Contains("Test parameter 'options' of type Shop.Legacy.IOrdersOptions has no value", outcomes["Shop.Tests.NestedTests.Reads(Shop.Legacy.IOrdersOptions)"], StringComparison.Ordinal);
        Assert.Equal("Rowed ran 2 True 1", outcomes[Rowed + "#row(System.Int32:2)"].ReplaceLineEndings("\n").Trim('\n'));
        Assert.Equal("Pairs ran True", outcomes.Single(outcome => outcome.Key.StartsWith("Shop.Aliased.", StringComparison.Ordinal)).Value.ReplaceLineEndings("\n").Trim('\n'));
    }

    [VerifyTest]
    public void Copies_the_extern_aliases_usings_and_namespace_declarations_of_a_file_with_a_type_another_generator_writes()
    {
        GeneratorHarness.Driver(Compact, new GeneratedTypeParameterSpecs.OptionsGenerator(), new TestGenerator()).RunGeneratorsAndUpdateCompilation(
            GeneratorHarness.Compilation(GeneratedTypeSources, Vendor.Value.Reference),
            out var output,
            out _,
            CancellationToken.None);
        Assert.Empty(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        var files = output.SyntaxTrees
            .Where(tree => tree.FilePath.EndsWith(".Tests.g.cs", StringComparison.Ordinal))
            .ToDictionary(tree => Path.GetFileName(tree.FilePath), tree => tree.ToString());
        Assert.All(files.Values, file => Assert.Contains("TestRegistry.AddClass(", file, StringComparison.Ordinal));
        const string Header = "// <auto-generated/>\n#nullable enable\n#pragma warning disable\n";

        var orders = files["Shop.Tests.OrderTests.Tests.g.cs"];
        Assert.StartsWith(
            Header + "using Shop.Configuration;\nusing VerificationGlue.Fluent;\nusing VerificationGlue.Tests;\nusing static System.Math;\n" +
            "namespace Shop.Tests\n{\n    file static class Registration\n",
            orders,
            StringComparison.Ordinal);
        Assert.Contains("    file sealed class Hooks : global::VerificationGlue.Tests.TestClassHooks\n", orders, StringComparison.Ordinal);
        Assert.Contains("new Hooks());", orders, StringComparison.Ordinal);
        Assert.Contains("global::VerificationGlue.Tests.TestRuntime.TypeName(typeof(IOrdersOptions))", orders, StringComparison.Ordinal);

        var nested = files["Shop.Tests.NestedTests.Tests.g.cs"];
        Assert.StartsWith(
            Header + "using VerificationGlue.Fluent;\nusing VerificationGlue.Tests;\n" +
            "namespace Shop\n{\n    using Config = Shop.Configuration;\n\n    namespace Tests\n    {\n        using Shop.Configuration;\n\n        file static class Registration\n",
            nested,
            StringComparison.Ordinal);
        Assert.Contains("writesState: true", nested, StringComparison.Ordinal);
        Assert.Contains("hasDataSources: true", nested, StringComparison.Ordinal);

        var global = files["GlobalTests.Tests.g.cs"];
        Assert.DoesNotContain("namespace", global, StringComparison.Ordinal);
        Assert.StartsWith(Header + "using Shop;\nusing Shop.Configuration;\nusing VerificationGlue.Fluent;\nusing VerificationGlue.Tests;\nfile static class Registration\n", global, StringComparison.Ordinal);

        Assert.StartsWith(
            Header + "extern alias First;\nusing Shop;\nusing Shop.Configuration;\nusing VerificationGlue.Tests;\nnamespace Shop.Aliased\n{\n    file static class Registration\n",
            files["Shop.Aliased.AliasTests.Tests.g.cs"],
            StringComparison.Ordinal);
    }

    [VerifyTest]
    public void Writes_the_compact_shape_without_the_property()
    {
        var files = Generate(new Dictionary<string, string>());

        Assert.Equal(files, Generate(Compact));
        Assert.Equal(files, Generate(new Dictionary<string, string> { ["VerificationGlueRegistration"] = "" }));
        Assert.All(files.Values, file => Assert.DoesNotContain("new global::VerificationGlue.Tests.TestDescriptor(", file, StringComparison.Ordinal));
        Assert.Contains("TestRegistry.AddClass(", files["Shop.OrderTests.Tests.g.cs"], StringComparison.Ordinal);
    }

    [VerifyTest]
    [Row("Descriptors")]
    [Row(" descriptors ")]
    public void Writes_the_descriptor_shape_when_the_property_says_so(string value)
    {
        var files = Generate(new Dictionary<string, string> { ["VerificationGlueRegistration"] = value });

        Assert.All(files.Values, file => Assert.DoesNotContain("AddClass", file, StringComparison.Ordinal));
        Assert.Contains("TestRegistry.Add(new global::VerificationGlue.Tests.TestDescriptor(", files["Shop.OrderTests.Tests.g.cs"], StringComparison.Ordinal);
    }

    private static Dictionary<string, string> Generate(IReadOnlyDictionary<string, string> properties, string source = Tests, params IIncrementalGenerator[] others)
    {
        var input = GeneratorHarness.Compilation([("/repo/Tests/OrderTests.cs", source)]);
        var result = GeneratorHarness.Driver(properties, [new TestGenerator(), .. others])
            .RunGeneratorsAndUpdateCompilation(input, out var output, out _, CancellationToken.None)
            .GetRunResult();
        var errors = output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
        return result.Results[0].GeneratedSources.ToDictionary(source => source.HintName, source => source.SourceText.ToString());
    }

    /// <summary>The assembly that <see cref="AliasTypeTests"/> references through the extern alias <c>First</c>.</summary>
    private static readonly Lazy<Library> Vendor = new(() => Library.Compile("Vendor", "namespace Vendor { public enum Level { Low, High } }", "First"));

    private static readonly (string Path, string Text)[] GeneratedTypeSources =
    [
        ("/repo/Tests/Container.cs", GeneratedTypeParameterSpecs.Container),
        ("/repo/Tests/OrderTests.cs", GeneratedTypeParameterSpecs.Tests),
        ("/repo/Tests/NestedTests.cs", GeneratedTypeTests),
        ("/repo/Tests/GlobalTests.cs", GlobalTypeTests),
        ("/repo/Tests/AliasTests.cs", AliasTypeTests),
    ];

    private static Assembly GeneratedTypeAssembly(IReadOnlyDictionary<string, string> properties) =>
        Registrations.Assembly(GeneratedTypeSources, properties, [Vendor.Value], [], [new GeneratedTypeParameterSpecs.OptionsGenerator(), new TestGenerator()]);

    /// <summary>
    /// What the <c>WriteState</c> of the first test of <c>Shop.SourceTests</c> and of <c>Shop.RegionTests</c> writes
    /// for a new instance: the members it reads, then those it cannot read.
    /// </summary>
    private static string[] WrittenState(Assembly assembly)
    {
        var descriptors = Registrations.Descriptors(assembly);
        var stateType = assembly.GetType("VerificationGlue.Tests.TestClassState", throwOnError: true)!;
        return [Written("Shop.SourceTests", []), Written("Shop.RegionTests", ["eu"])];

        string Written(string typeName, object[] arguments)
        {
            var type = assembly.GetType(typeName, throwOnError: true)!;
            var descriptor = descriptors.First(descriptor => Read<Type>(descriptor, "TestClass") == type);
            var state = Activator.CreateInstance(stateType, nonPublic: true)!;
            Read<Delegate>(descriptor, "WriteState").DynamicInvoke(Activator.CreateInstance(type, arguments), state);
            var members = Read<System.Collections.IEnumerable>(state, "Members").Cast<object>()
                .Select(member => Read<string>(member, "Name") + (Read<bool>(member, "IsShared") ? " (shared)" : ""));
            return string.Join(", ", members) + "; not read: " + string.Join(", ", Read<IEnumerable<string>>(state, "NotReadable"));
        }
    }

    private static Assembly ParameterAssembly(IReadOnlyDictionary<string, string> properties) =>
        Registrations.Assembly([("/repo/Tests/ParameterTests.cs", ParameterTests)], properties, [new TestGenerator(), new MockGenerator()]);

    /// <summary><paramref name="source"/> with the DependencyModules inputs and generators of <see cref="DependencyModulesSpecs"/>, compiled and loaded.</summary>
    private static Assembly ModuleAssembly(string source, IReadOnlyList<MetadataReference> references, IReadOnlyDictionary<string, string> properties) =>
        Registrations.Assembly(DependencyModulesSpecs.Sources(source), properties, [DependencyModulesSpecs.Shop.Value], references, DependencyModulesSpecs.Generators());

    /// <summary>The compact registration file of each test class of <paramref name="source"/>, by hint name.</summary>
    private static Dictionary<string, string> ModuleFiles(string source, IReadOnlyList<MetadataReference> references)
    {
        GeneratorHarness.Driver(Compact, DependencyModulesSpecs.Generators()).RunGeneratorsAndUpdateCompilation(
            DependencyModulesSpecs.Input(DependencyModulesSpecs.Sources(source), [DependencyModulesSpecs.Shop.Value.Reference, .. references]),
            out var output,
            out _,
            CancellationToken.None);
        return output.SyntaxTrees
            .Where(tree => tree.FilePath.EndsWith(".Tests.g.cs", StringComparison.Ordinal))
            .ToDictionary(tree => Path.GetFileName(tree.FilePath), tree => tree.ToString());
    }

    /// <summary>
    /// Runs each test of both assemblies, asserts that each has the same failures and output in both, and returns the
    /// outcomes of <paramref name="actual"/> by ID.
    /// </summary>
    private static async Task<Dictionary<string, string>> Outcomes(Assembly expected, Assembly actual)
    {
        var expectedTests = Registrations.LoadOutcomes(expected);
        var actualTests = Registrations.LoadOutcomes(actual);
        Assert.Equal(expectedTests.Keys, actualTests.Keys);

        var outcomes = new Dictionary<string, string>();
        foreach (var uid in expectedTests.Keys)
        {
            var outcome = Outcome(await actualTests[uid]());
            Assert.Equal(Outcome(await expectedTests[uid]()), outcome);
            outcomes.Add(uid, outcome);
        }

        return outcomes;
    }

    /// <summary>The failures, the skip reason and the output of each test of <paramref name="assembly"/>, by ID.</summary>
    private static async Task<Dictionary<string, string>> SkipOutcomes(Assembly assembly)
    {
        var skips = Registrations.LoadSkips(assembly);
        var outcomes = new Dictionary<string, string>();
        foreach (var (uid, run) in Registrations.LoadOutcomes(assembly))
        {
            var (failures, output) = await run();
            var (_, reason) = await skips[uid]();
            outcomes.Add(uid, string.Concat(failures.Select(failure => failure.GetType().FullName + ": " + failure.Message + "\n")) + "skip: " + (reason ?? "null") + "\n" + output);
        }

        return outcomes;
    }

    /// <summary>The model of the one test class in <paramref name="source"/>, as the generator's classes step gives it.</summary>
    private static TestClassFile ClassFile(string path, string source)
    {
        var input = GeneratorHarness.Compilation([(path, source)]);
        var result = CSharpGeneratorDriver.Create(
                [new TestGenerator().AsSourceGenerator()],
                parseOptions: GeneratorHarness.ParseOptions,
                driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true))
            .RunGenerators(input, CancellationToken.None)
            .GetRunResult();
        return result.Results.Single().TrackedSteps[TestGenerator.ClassesStep]
            .SelectMany(step => step.Outputs)
            .Select(output => output.Value)
            .OfType<TestClassFile>()
            .Single();
    }

    /// <summary><paramref name="source"/> compiled with <paramref name="registration"/> in place of the generators' output, and loaded.</summary>
    private static Assembly CompileWith(string path, string source, string hintName, string registration)
    {
        var compilation = GeneratorHarness.Compilation([(path, source), (hintName, registration)]);
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream, cancellationToken: CancellationToken.None);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));

        stream.Position = 0;
        return new System.Runtime.Loader.AssemblyLoadContext(hintName, isCollectible: true).LoadFromStream(stream);
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + 1, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static string Outcome((IReadOnlyList<Exception> Failures, string Output) outcome) =>
        string.Join("\n", outcome.Failures.Select(failure => failure.GetType().FullName + ": " + failure.Message)) + "\n" + outcome.Output;

    private static T Read<T>(object descriptor, string property) =>
        (T)descriptor.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(descriptor)!;

    /// <summary>Each registered test of <paramref name="assembly"/> with every property of its descriptor as text.</summary>
    private static (string Uid, string Text)[] Describe(Assembly assembly) =>
        Registrations.Descriptors(assembly).Select(descriptor => (Read<string>(descriptor, "Uid"), DescriptorFields.Text(descriptor, 0))).ToArray();
}
