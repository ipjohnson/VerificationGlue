using System.Globalization;
using System.Reflection;

namespace VerificationGlue.Tests.Generator.Specs;

/// <summary>
/// <c>TestRegistry.AddClass</c> with a hand-written <c>TestClassInfo</c> and <c>TestClassHooks</c>, as
/// docs/design/tests.md "Compact registration" describes. <see cref="CompactEmitterSpecs"/> checks the shape the generator writes.
/// </summary>
public class CompactRegistrationSpecs
{
    private const string OrderTests = """
        using System.Threading;
        using System.Threading.Tasks;
        using VerificationGlue.Tests;

        namespace Shop
        {
            [Trait("Area", "Orders")]
            [ScheduleGroup("orders", MaxParallel = 2)]
            public class OrderTests
            {
                [VerifyTest]
                [TimeLimit(2000)]
                public void Totals_the_lines() { }

                [VerifyTest]
                [Row(1, 2, DisplayName = "one and two", Traits = new[] { "Size=Small" })]
                [Row(2, 3, Skip = "Not yet")]
                [Retry(2)]
                public Task Adds(int a, int b, CancellationToken cancellationToken) => Task.CompletedTask;
            }
        }

        """;

    private const string CompactOrderTests = """
        namespace Shop
        {
            using System;
            using System.Collections.Generic;

            file static class CompactRegistration
            {
                private static readonly TestSchedule s_schedule = new("orders", maxParallel: 2);

                private static readonly TestSettings s_totals = new(
                    traits: [new("Area", "Orders")],
                    schedule: s_schedule,
                    attempts: new TestAttempts(timeLimit: 2000, timeLimitSource: "Shop.OrderTests.Totals_the_lines"));

                private static readonly TestSettings s_adds = new(
                    traits: [new("Area", "Orders")],
                    schedule: s_schedule,
                    attempts: new TestAttempts(retry: 2));

                [System.Runtime.CompilerServices.ModuleInitializer]
                internal static void Register() => TestRegistry.AddClass(
                    new TestClassInfo(
                        typeof(OrderTests), "Shop", "OrderTests", "/repo/Tests/OrderTests.cs",
                        methods:
                        [
                            new("Totals_the_lines", "Shop.OrderTests.Totals_the_lines()", TestReturn.Void, 13, [], s_totals, hasAttributes: true),
                            new("Adds", "Shop.OrderTests.Adds(System.Int32,System.Int32,System.Threading.CancellationToken)", TestReturn.Task, 19,
                                [
                                    new("a", typeof(int), "System.Int32"),
                                    new("b", typeof(int), "System.Int32"),
                                    new("cancellationToken", typeof(CancellationToken), "System.Threading.CancellationToken"),
                                ],
                                s_adds,
                                rows:
                                [
                                    new("#row(System.Int32:1,System.Int32:2)", displayName: "one and two", traits: [new("Size", "Small")]),
                                    new("#row(System.Int32:2,System.Int32:3)", skip: "Not yet"),
                                ],
                                hasAttributes: true),
                        ]),
                    new Hooks());
            }

            file sealed class Hooks : TestClassHooks
            {
                public override object? Create(TestContext context) => new OrderTests();

                public override ValueTask Invoke(int method, TestContext context, object? instance)
                {
                    var self = (OrderTests)instance!;
                    switch (method)
                    {
                        case 0:
                            self.Totals_the_lines();
                            return default;
                        case 1:
                            return new ValueTask(self.Adds((int)TestRuntime.Argument(context, 0)!, (int)TestRuntime.Argument(context, 1)!, (CancellationToken)TestRuntime.Argument(context, 2)!));
                        default:
                            throw new ArgumentOutOfRangeException(nameof(method));
                    }
                }

                public override object?[] RowValues(int method, int row) => (method, row) switch
                {
                    (1, 0) => [1, 2],
                    (1, 1) => [2, 3],
                    _ => throw new ArgumentOutOfRangeException(nameof(row)),
                };

                public override IReadOnlyList<Attribute> ClassAttributes() => [new TraitAttribute("Area", "Orders"), new ScheduleGroupAttribute("orders") { MaxParallel = 2 }];

                public override IReadOnlyList<Attribute> MethodAttributes(int method) => method switch
                {
                    0 => [new VerifyTestAttribute(), new TimeLimitAttribute(2000)],
                    1 => [new VerifyTestAttribute(), new RetryAttribute(2)],
                    _ => [],
                };
            }
        }
        """;

    private const string Ledger = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using VerificationGlue.Tests;

        namespace Shop;

        public sealed class Ledger(TestContext context)
        {
            public static int Recorded;
            public static int StaticRuns;

            public void Records(int amount)
            {
                if (TestContext.Current != context)
                {
                    throw new InvalidOperationException("The constructor argument is not the running test.");
                }

                Recorded = amount;
            }

            public void Throws_in_a_void_method() => throw new InvalidOperationException("The void test threw.");

            public Task Throws_before_the_task_returns() => throw new InvalidOperationException("The Task test threw.");

            public ValueTask Throws_before_the_value_task_returns() => throw new InvalidOperationException("The ValueTask test threw.");

            public async Task Fails_after_an_await()
            {
                await Task.Yield();
                throw new InvalidOperationException("The awaited Task failed.");
            }

            public static void Runs_without_an_instance() => StaticRuns++;
        }

        file static class Registration
        {
            private static readonly TestSettings s_settings = new();

            [System.Runtime.CompilerServices.ModuleInitializer]
            internal static void Register() => TestRegistry.AddClass(
                new TestClassInfo(
                    typeof(Ledger), "Shop", "Ledger", "Ledger.cs",
                    constructorParameters: [new("context", typeof(TestContext), "VerificationGlue.Tests.TestContext")],
                    methods:
                    [
                        new("Records", "Shop.Ledger.Records(System.Int32)", TestReturn.Void, 13, [new("amount", typeof(int), "System.Int32")], s_settings,
                            rows: [new("#row(System.Int32:5)")]),
                        new("Throws_in_a_void_method", "Shop.Ledger.Throws_in_a_void_method()", TestReturn.Void, 23, [], s_settings),
                        new("Throws_before_the_task_returns", "Shop.Ledger.Throws_before_the_task_returns()", TestReturn.Task, 25, [], s_settings),
                        new("Throws_before_the_value_task_returns", "Shop.Ledger.Throws_before_the_value_task_returns()", TestReturn.ValueTask, 27, [], s_settings),
                        new("Fails_after_an_await", "Shop.Ledger.Fails_after_an_await()", TestReturn.Task, 29, [], s_settings),
                        new("Runs_without_an_instance", "Shop.Ledger.Runs_without_an_instance()", TestReturn.Void, 35, [], s_settings, isStatic: true),
                    ]),
                new Hooks());
        }

        file sealed class Hooks : TestClassHooks
        {
            public override object? Create(TestContext context) => new Ledger((TestContext)TestRuntime.ConstructorArgument(context, 0)!);

            public override ValueTask Invoke(int method, TestContext context, object? instance)
            {
                switch (method)
                {
                    case 0:
                        ((Ledger)instance!).Records((int)TestRuntime.Argument(context, 0)!);
                        return default;
                    case 1:
                        ((Ledger)instance!).Throws_in_a_void_method();
                        return default;
                    case 2:
                        return new ValueTask(((Ledger)instance!).Throws_before_the_task_returns());
                    case 3:
                        return ((Ledger)instance!).Throws_before_the_value_task_returns();
                    case 4:
                        return new ValueTask(((Ledger)instance!).Fails_after_an_await());
                    case 5:
                        Ledger.Runs_without_an_instance();
                        return default;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(method));
                }
            }

            public override object?[] RowValues(int method, int row) => (method, row) switch
            {
                (0, 0) => [5],
                _ => throw new ArgumentOutOfRangeException(nameof(row)),
            };
        }
        """;

    private const string Audits = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using VerificationGlue.Tests;

        namespace Shop;

        [AttributeUsage(AttributeTargets.All)]
        public sealed class AuditedAttribute : Attribute
        {
            public static int Created;

            public AuditedAttribute() => Created++;
        }

        public sealed class BrokenAttribute : Attribute
        {
            public BrokenAttribute() => throw new InvalidOperationException("The attribute constructor failed.");
        }

        public static class HookCalls
        {
            public static int Count;
        }

        public sealed class Audits
        {
            public void Audited(CancellationToken cancellationToken) { }

            public void Broken() { }

            public void Plain() { }
        }

        file static class Registration
        {
            private static readonly TestSettings s_settings = new();

            [System.Runtime.CompilerServices.ModuleInitializer]
            internal static void Register() => TestRegistry.AddClass(
                new TestClassInfo(
                    typeof(Audits), "Shop", "Audits", "Audits.cs",
                    methods:
                    [
                        new("Audited", "Shop.Audits.Audited(System.Threading.CancellationToken)", TestReturn.Void, 29,
                            [new("cancellationToken", typeof(CancellationToken), "System.Threading.CancellationToken")], s_settings, hasAttributes: true),
                        new("Broken", "Shop.Audits.Broken()", TestReturn.Void, 31, [], s_settings, hasAttributes: true),
                        new("Plain", "Shop.Audits.Plain()", TestReturn.Void, 33, [], s_settings),
                    ]),
                new Hooks());
        }

        file sealed class Hooks : TestClassHooks
        {
            public override object? Create(TestContext context) => new Audits();

            public override ValueTask Invoke(int method, TestContext context, object? instance)
            {
                var self = (Audits)instance!;
                switch (method)
                {
                    case 0:
                        self.Audited((CancellationToken)TestRuntime.Argument(context, 0)!);
                        return default;
                    case 1:
                        self.Broken();
                        return default;
                    case 2:
                        self.Plain();
                        return default;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(method));
                }
            }

            public override IReadOnlyList<Attribute> ClassAttributes()
            {
                HookCalls.Count++;
                return [new AuditedAttribute()];
            }

            public override IReadOnlyList<Attribute> MethodAttributes(int method)
            {
                HookCalls.Count++;
                return method switch
                {
                    0 => [new AuditedAttribute()],
                    1 => [new BrokenAttribute()],
                    _ => throw new InvalidOperationException("Plain has no attributes, so the runner must not ask for them."),
                };
            }

            public override IReadOnlyList<Attribute> ParameterAttributes(int method, int position)
            {
                HookCalls.Count++;
                return [new AuditedAttribute()];
            }
        }
        """;

    [VerifyTest]
    public void A_class_registered_with_AddClass_gives_the_tests_of_the_descriptor_constructor()
    {
        var expected = Registered(Registrations.Assembly(OrderTests, [new TestGenerator()]));
        var actual = Registered(Registrations.Assembly(OrderTests + CompactOrderTests, []));

        Assert.Equal(
            [
                "Shop.OrderTests.Totals_the_lines()",
                "Shop.OrderTests.Adds(System.Int32,System.Int32,System.Threading.CancellationToken)#row(System.Int32:1,System.Int32:2)",
                "Shop.OrderTests.Adds(System.Int32,System.Int32,System.Threading.CancellationToken)#row(System.Int32:2,System.Int32:3)",
            ],
            expected.Select(test => test["Uid"].Trim('"')));
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            var differences = expected[i].Keys
                .Where(key => !actual[i].TryGetValue(key, out var value) || value != expected[i][key])
                .Select(key => $"{key}: expected {expected[i][key]}, actual {actual[i].GetValueOrDefault(key)}")
                .ToArray();
            Assert.True(differences.Length == 0, expected[i]["Uid"] + "\n" + string.Join("\n", differences));
        }
    }

    [VerifyTest]
    public void A_class_with_class_rows_joins_the_method_the_class_row_and_the_row_into_each_ID()
    {
        var assembly = Registrations.Assembly("""
            using System;
            using System.Threading.Tasks;
            using VerificationGlue.Tests;

            namespace Shop;

            public sealed class Store(string name)
            {
                public void Saves(int count) { }
            }

            file static class Registration
            {
                [System.Runtime.CompilerServices.ModuleInitializer]
                internal static void Register() => TestRegistry.AddClass(
                    new TestClassInfo(
                        typeof(Store), "Shop", "Store", "Store.cs",
                        constructorParameters: [new("name", typeof(string), "System.String")],
                        methods:
                        [
                            new("Saves", "Shop.Store.Saves(System.Int32)", TestReturn.Void, 9, [new("count", typeof(int), "System.Int32")], new(),
                                rows: [new("#row(System.Int32:1)"), new("#row(System.Int32:2)", traits: [new("Size", "Small")])]),
                        ],
                        classRows: [new("#class-row(System.String:\"Sql\")", displayName: "on Sql", skip: "No Sql here"), new("#class-row(System.String:\"Memory\")", traits: [new("Store", "Memory")])]),
                    new Hooks());
            }

            file sealed class Hooks : TestClassHooks
            {
                public override object? Create(TestContext context) => new Store((string)TestRuntime.ConstructorArgument(context, 0)!);

                public override ValueTask Invoke(int method, TestContext context, object? instance)
                {
                    ((Store)instance!).Saves((int)TestRuntime.Argument(context, 0)!);
                    return default;
                }

                public override object?[] RowValues(int method, int row) => [row + 1];

                public override object?[] ClassRowValues(int row) => [row == 0 ? "Sql" : "Memory"];
            }
            """, []);

        var tests = Registered(assembly);

        Assert.Equal(
            [
                "Shop.Store.Saves(System.Int32)#class-row(System.String:\"Sql\")#row(System.Int32:1)",
                "Shop.Store.Saves(System.Int32)#class-row(System.String:\"Sql\")#row(System.Int32:2)",
                "Shop.Store.Saves(System.Int32)#class-row(System.String:\"Memory\")#row(System.Int32:1)",
                "Shop.Store.Saves(System.Int32)#class-row(System.String:\"Memory\")#row(System.Int32:2)",
            ],
            tests.Select(test => test["Uid"].Trim('"')));
        Assert.Equal(["[\"Sql\"]", "[\"Sql\"]", "[\"Memory\"]", "[\"Memory\"]"], tests.Select(test => test["ClassArguments"]));
        Assert.Equal(["[1]", "[2]", "[1]", "[2]"], tests.Select(test => test["Arguments"]));
        Assert.Equal(["[]", "[[Size, Small]]", "[[Store, Memory]]", "[[Store, Memory], [Size, Small]]"], tests.Select(test => test["Traits"]));
        Assert.Equal(["[None: No Sql here]", "[None: No Sql here]", "[]", "[]"], tests.Select(test => test["SkipConditions"]));
        Assert.Equal("\"on Sql\"", tests[0]["ClassDisplayName"]);
        Assert.Equal("\"#class-row(System.String:\"Memory\")\"", tests[2]["ClassData"]);
    }

    [VerifyTest]
    public async Task A_test_registered_through_its_hooks_runs_with_its_row_and_constructor_values()
    {
        var assembly = Registrations.Assembly(Ledger, []);
        var tests = Registrations.Load(assembly);

        Assert.Empty(await tests["Shop.Ledger.Records(System.Int32)#row(System.Int32:5)"]());
        Assert.Equal(5, Static(assembly, "Shop.Ledger", "Recorded"));

        Assert.Empty(await tests["Shop.Ledger.Runs_without_an_instance()"]());
        Assert.Equal(1, Static(assembly, "Shop.Ledger", "StaticRuns"));
    }

    [VerifyTest]
    [Row("Shop.Ledger.Throws_in_a_void_method()", "The void test threw.")]
    [Row("Shop.Ledger.Throws_before_the_task_returns()", "The Task test threw.")]
    [Row("Shop.Ledger.Throws_before_the_value_task_returns()", "The ValueTask test threw.")]
    [Row("Shop.Ledger.Fails_after_an_await()", "The awaited Task failed.")]
    public async Task A_test_that_throws_fails_with_that_exception(string uid, string message)
    {
        var tests = Registrations.Load(Registrations.Assembly(Ledger, []));

        var failure = Assert.Single(await tests[uid]());

        Assert.IsType<InvalidOperationException>(failure);
        Assert.Equal(message, failure.Message);
    }

    [VerifyTest]
    public async Task Attribute_hooks_run_only_when_the_runner_reads_the_attributes()
    {
        var assembly = Registrations.Assembly(Audits, []);
        var tests = Registrations.Load(assembly);

        Assert.Equal(0, Static(assembly, "Shop.HookCalls", "Count"));
        Assert.Equal(0, Static(assembly, "Shop.AuditedAttribute", "Created"));

        Assert.Empty(await tests["Shop.Audits.Audited(System.Threading.CancellationToken)"]());

        Assert.NotEqual(0, Static(assembly, "Shop.HookCalls", "Count"));
        Assert.NotEqual(0, Static(assembly, "Shop.AuditedAttribute", "Created"));
    }

    [VerifyTest]
    public async Task An_attribute_constructor_that_throws_fails_only_its_own_test()
    {
        var tests = Registrations.Load(Registrations.Assembly(Audits, []));

        var failure = Assert.Single(await tests["Shop.Audits.Broken()"]());
        Assert.Equal("The attribute constructor failed.", failure.Message);

        Assert.Empty(await tests["Shop.Audits.Audited(System.Threading.CancellationToken)"]());
        Assert.Empty(await tests["Shop.Audits.Plain()"]());
    }

    private static int Static(Assembly assembly, string type, string field) =>
        (int)assembly.GetType(type, throwOnError: true)!.GetField(field)!.GetValue(null)!;

    /// <summary>Each registered test of <paramref name="assembly"/> as its properties, formatted, by name.</summary>
    private static List<Dictionary<string, string>> Registered(Assembly assembly)
    {
        var registry = assembly.GetType("VerificationGlue.Tests.TestRegistry", throwOnError: true)!;
        return ((System.Collections.IEnumerable)registry.GetProperty("Tests")!.GetValue(null)!).Cast<object>().Select(Describe).ToList();
    }

    private static Dictionary<string, string> Describe(object test)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in test.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            var value = property.GetValue(test);
            fields[property.Name] = property.Name is "CreateClassAttributes" or "CreateMethodAttributes"
                ? Format(((Delegate)value!).DynamicInvoke())
                : Format(value);
        }

        return fields;
    }

    private static string Format(object? value) => value switch
    {
        null => "null",
        string text => "\"" + text + "\"",
        Type type => type.FullName!,
        Delegate => "delegate",
        MemberInfo member => member.ToString()!,
        Attribute attribute => attribute.GetType().FullName!,
        System.Collections.IEnumerable list => "[" + string.Join(", ", list.Cast<object?>().Select(Format)) + "]",
        _ when value.GetType().Name == "TestSkipCondition" => SkipCondition(value),
        _ when value.GetType().Namespace == "VerificationGlue.Tests" && !value.GetType().IsEnum =>
            "{" + string.Join(", ", value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Select(property => property.Name + "=" + Format(property.GetValue(value)))) + "}",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    private static string SkipCondition(object condition)
    {
        var level = condition.GetType().GetProperty("Level")!.GetValue(condition)!.ToString()!;
        if (level != "None")
        {
            return level;
        }

        var ask = (ValueTask<string?>)condition.GetType().GetMethod("AskAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(condition, [null])!;
        return level + ": " + ask.Result;
    }
}
