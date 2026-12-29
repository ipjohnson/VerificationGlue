# VerificationGlue.Tests: a test framework on Microsoft.Testing.Platform

Status: design. Parent: `docs/north-star.md`. Research: `docs/research/design-report.md`, sections 1, 2 and 4.

## What the user gets

- A test project installs one package, `VerificationGlue.Tests`, and adds one line to `global.json`. `dotnet test` and `dotnet run` run its tests; support for discovery, navigation and debugging in Visual Studio, Rider and VS Code is gated on the pinned phase 0 results below.
- A method marked `[VerifyTest]` is a test. A failed fluent check in it gives both values, and the failure record adds the tracked objects, the class state, the parameters and the mock calls.
- Test parameters come from a DI container built for that test, with `[Mock]` parameters registered in the same container. The container is disposed as soon as the test ends, and disposal is awaited.
- Each data row gets its own container and its own result.
- Test IDs are stable across renames of display names, so retries, filters and IDE history keep working.
- Tests run in parallel by group, each group with its own limit, not at one assembly-wide level.
- The test project publishes with Native AOT and runs with no reflection.

```csharp
using VerificationGlue.Fluent;

[assembly: ServiceCollection]

[SutModule]
public class OrderTests
{
    [VerifyTest]
    [Row(2, 10)]
    [Row(3, 5)]
    public async Task Totals(int qty, int price, [Mock] IClock clock, OrderService sut)
    {
        clock.Now.Returns(new DateTime(2026, 11, 16));

        var order = await sut.CreateAsync(qty, price);

        order.Total.Should().Be(qty * price);
        order.Created.Should().Be(clock.Now);
    }
}
```

A failed fluent check throws, so the second check does not run when the first fails. With `[SoftChecks]` on the test, the class or the assembly, the runner's `VerifyScope` for the attempt records fluent failures, and the second check runs. Until 2026-12-04 the example used `Verify(condition)` and `Check(condition)` in a `partial` class, so that tier 3 rewrote it. The owner removed both calls and tier 3 that day, as [open decision 3 of the next star](../next-star.md#open-decisions) records.

## Package

`VerificationGlue.Tests` depends on exact versions of `VerificationGlue` and `VerificationGlue.Mocks`, and on `Microsoft.Testing.Platform`, `Microsoft.Testing.Platform.MSBuild` and `Microsoft.Testing.Extensions.TrxReport.Abstractions`. `Microsoft.Testing.Platform` has no dependencies of its own and is marked AOT compatible.

`build/VerificationGlue.Tests.props` sets:

- `OutputType=Exe` and `IsTestingPlatformApplication=true`.
- One `TestingPlatformBuilderHook` item, so the MTP MSBuild package generates an entry point that registers this framework.

The registrations call test methods directly, so they need no `InterceptorsNamespaces` entry. A project that publishes with Native AOT must also set `OutputType=Exe` itself: restore evaluates the project before the package props are imported, so without it the restore has no runtime identifier and the publish fails with NETSDK1047.

`VerificationGlue.Tests` depends on MTP 2.5.3, which is on nuget.org. The repository's `NuGet.config` names nuget.org alone.

`build/VerificationGlue.Tests.targets` checks `global.json` for `"test": {"runner": "Microsoft.Testing.Platform"}` only when `dotnet test` runs in VSTest mode, in a target that runs before the `VSTest` target and before MTP's own `_MTPBeforeVSTest` check. When the setting is missing there, it fails with VGT1001 and prints the exact JSON to add. It never fails `dotnet build`, `dotnet run` or `dotnet publish`, which do not need the setting. A package cannot set this itself, because the `dotnet` CLI reads `global.json` before it evaluates any project. `dotnet run` on the test project works without it, because the project is an executable.

## Attributes

| Attribute | Placement | Meaning |
|---|---|---|
| `[VerifyTest]` | Method | A test. |
| `[XxxTest]` whose class implements `ITestAttribute` | Method | A test, as `[VerifyTest]` is. `VerifyTestAttribute` implements the interface. |
| `[BenchmarkTest<T>]` | Method | From VerificationGlue.Tests.Benchmarks. A test that runs the BenchmarkDotNet class `T`, with no `[VerifyTest]` beside it. Its class implements `ITestAttribute` and declares the exclusive schedule group `benchmarks`. |
| `[Row(params object?[])]` | Method or class, many | One data row. Types are checked at compile time. `DisplayName`, `Skip`, `Traits` and `Categories` apply to that row only. Each of `Categories` is the trait `Category=value`. On a class, the values go to the constructor and every test of the class runs once for each row. |
| `[Values(params object?[])]` | Parameter | The values of one of the method's first parameters. Each combination of the lists is a row with the ID of a `[Row]` with its values. |
| `[RowSource(nameof(Member), arguments...)]` | Method | A static member returning rows, of the test class or of `MemberType`. A method gets the arguments. The call is generated and typed. |
| `[Container<T>]` | Assembly, class, method | The container for these tests. `Scope = Test` (default), `Class` or `Assembly`. The generator writes `T.BuildAsync` into the test's `TestContainerBinding` when `T` implements `ITestContainerBootstrap`. |
| `[NameFormatter<T>] where T : ITestNameFormatter` | Assembly, class, method | Display names |
| `[Use<T>] where T : ITestMiddleware` | Assembly, class, method, many | Middleware around each test |
| `[ScheduleGroup(name, MaxParallel = n, Exclusive = b)]` | Assembly, class, method, attribute class | Schedule group, its limit, and whether it runs alone |
| `[Resource(key)]` | Class, method, many | Tests holding the same key never overlap |
| `[NotInParallel(params keys)]` | Assembly, class, method, attribute class | Without keys, the exclusive group `not-in-parallel` with `MaxParallel = 1`. With keys, resource keys |
| `[RunAfter(group)]` | Class | This class's group starts after the named group finishes |
| `[Scheduler<T>] where T : ITestScheduler` | Assembly | Replaces the scheduling policy |
| `[SessionSetup<T>] where T : ITestSessionSetup` | Assembly, many | Registers MTP extensions and options |
| `[Mock]` | Parameter | From `VerificationGlue.Mocks`. A generated mock, also registered in the container. |
| `[Skip(reason)]` | Class, method | Always skips. Asked before any scope is created. |
| `[SkipWhen<T>(reason)]` | Class, method, many | Skips when the condition `T` answers true. `[SkipWhen<Not<T>>]` skips when it answers false. The generator calls `T`'s `Skip` or `SkipAsync` member, so `T` has no constraint. |
| `[RunWhen<T>(reason)]` | Class, method, many | `[SkipWhen<Not<T>>]`: runs the test only when `T` answers true. Without a reason, the skip reads `Runs only when T is true.` |
| `[Trait(name, value)]` | Class, method, many | A trait that `--vg-filter trait:` and `--filter` select. |
| `[Category(name)]` | Class, method, many | The trait `Category=name`. |

Placement rules:

- Single-valued attributes resolve method first, then class, then assembly.
- Multi-valued attributes add up, widest first. DependencyModules uses the same rule today.
- Generic attributes give the generator the type as a type argument, so it calls the type's static members directly. An adapter can derive its own attribute, as `ServiceCollectionAttribute : ContainerAttribute<ServiceCollectionBootstrap>` in `VerificationGlue.Tests.DependencyInjection` does.

## Generated code

The generator emits one file per test class. Registration runs from a module initializer, so startup does no scanning. The file holds the data of the class and one hook class, as "Compact registration" below describes. Types are written from `global::` in the real file and are shortened here. `docs/guide/generated/test-registrations.md` shows real files from the snapshots of `test/VerificationGlue.Tests.Generator.Specs/GeneratedCodeSpecs.cs`.

```csharp
file static class Registration
{
    private static readonly TestSettings s_settings0 = new(
        container: new TestContainerBinding(
            static context => ServiceCollectionBootstrap.BuildAsync(context),
            supportsChildOverrides: false));

    [ModuleInitializer]
    internal static void Register() => TestRegistry.AddClass(new TestClassInfo(
        typeof(OrderTests), "MyApp", "OrderTests", "OrderTests.cs",
        [
            new("Totals", "MyApp.OrderTests.Totals(System.Int32,System.Int32,MyApp.IClock,MyApp.OrderService)", TestReturn.Task, 9,
                [
                    new("subtotal", typeof(int), "System.Int32"),
                    new("tax", typeof(int), "System.Int32"),
                    new("clock", typeof(IClock), "MyApp.IClock", TestParameterFlags.Mock),
                    new("orders", typeof(OrderService), "MyApp.OrderService"),
                ],
                s_settings0, hasAttributes: true,
                rows: [new("#row(System.Int32:2,System.Int32:10)"), new("#row(System.Int32:3,System.Int32:5)")]),
        ]),
        new Hooks());
}

file sealed class Hooks : TestClassHooks
{
    public override object? Create(TestContext context) => new OrderTests();

    public override ValueTask Invoke(int method, TestContext context, object? instance)
    {
        switch (method)
        {
            case 0:
                return new ValueTask(((OrderTests)instance!).Totals(
                    (int)TestRuntime.Argument(context, 0)!, (int)TestRuntime.Argument(context, 1)!,
                    (IClock)TestRuntime.Argument(context, 2)!, (OrderService)TestRuntime.Argument(context, 3)!));
            default:
                throw new ArgumentOutOfRangeException(nameof(method));
        }
    }

    public override object?[] RowValues(int method, int row) => method switch
    {
        0 => row switch { 0 => [2, 10], 1 => [3, 5], _ => throw new ArgumentOutOfRangeException(nameof(row)) },
        _ => throw new ArgumentOutOfRangeException(nameof(method)),
    };

    public override object CreateMock(int method, int position) => (method, position) switch
    {
        (0, 2) => Mock.Of<IClock>(),
        _ => throw new ArgumentOutOfRangeException(nameof(method)),
    };

    public override IReadOnlyList<Attribute> ClassAttributes() => [new SutModuleAttribute()];

    public override IReadOnlyList<Attribute> MethodAttributes(int method) => method switch
    {
        0 => [new VerifyTestAttribute()],
        _ => [],
    };
}
```

Points to note:

- Every attribute on the test method, its class and its assembly is materialised as a `new XAttribute(args)` expression, except attributes from `System` namespaces. The generator does not need to understand an attribute to pass it through. Extension points find the ones they care about with `OfType<T>()`, without reflection. An attribute is skipped and reported as VGT0006, with the reason, when the generated file cannot access it, such as an `internal` attribute from another assembly, when its arguments cannot be written as C#, or when another generator produces its type, which this generator cannot see. When `DependencyModules.Runtime` is referenced and a `ServiceCollectionAttribute` applies to the test, an unresolved `[X(args)]` is written from its syntax as `new global::Ns.XAttribute(args)`, where `Ns` is the namespace of the type `X` at the usage. When the test has a DependencyModules container, the same is done for an `[X(args)]` whose `X` is a class marked `[DependencyModule]`, and only when its positional arguments fit a public constructor of `X`.
- `Invoke` calls `Totals` itself. Until 2026-12-04 it called a tier 3 copy, `Totals__Verified`, when the shared `WillRewrite` function returned true. Tier 3 was removed that day.
- `[Mock]` parameters become `Mock.Of<T>()` calls in `CreateMock`. The test generator never names a generated mock class, because it cannot see the mock generator's output.
- Mocks are registered as overrides before the container is built, so the system under test receives the same instance as the parameter. A `[Mock]` parameter that also carries `[FromKeyedServices(key)]` registers its mock under that key.
- `Create` writes `new OrderTests()` because `OrderTests` has no constructor parameters. A class with constructor parameters is built with each argument resolved in the order under "Parameters".
- The registration file is in the namespace `VerificationGlue.Tests.Generated` and has no using directives. Every type it names is written from `global::`, or from `alias::` for an extern alias that the file declares.
- A parameter type of a test method or of its class's constructor can contain a type that the generator cannot resolve, at any depth, such as `IOptions<IOrdersOptions>` where another generator writes `IOrdersOptions`. A generator does not see another generator's output, so the type is written as it is in source. The generator does not guess a namespace for it. For that class only, the registration file copies the extern alias and using directives of the file that declares the parameter, including static and alias usings and those inside namespace declarations, and places the registration in the same namespace declarations. A class in the global namespace gets a registration in the global namespace. The name then binds as it does in the test. The test ID and the parameter's type name use the same `typeof`, as "Naming and identity" describes. Global usings apply already, and the other names in the file are written from `global::`, so the copied directives change nothing else. The model holds the directives as strings, so it stays equatable. A class whose parameter types all resolve gets the same file as before.
- A partial class whose unresolved parameter types are declared in several files gets one registration file. It takes the namespace declarations of the file whose path sorts first, and adds each directive of the other files that it does not have yet. A compilation unit directive goes to the compilation unit. A namespace directive goes to the same namespace declaration when the files declare the same namespace names, or else to the innermost one. A name that two of the combined namespaces both declare fails with CS0104 in the registration, and the user writes that type from `global::`. `TestAnalyzer` cannot warn about this, because it runs on the compilation that includes the other generator's output, where the type resolves.
- A name that binds only as a member type of the test class, its base class or a class around it is not covered, because the registration is outside those classes. `test/VerificationGlue.Tests.Generator.Specs/GeneratedTypeParameterSpecs.cs` runs the supported cases with a second generator in the driver (ipjohnson/VerificationGlue#216).

The attribute hooks in the sketch are called lazily inside the owning test or scope failure boundary, never during module registration. Parameter attributes follow the same rule. Constructor failures produce an attributed test or scope result and do not terminate discovery for unrelated tests. UID spelling above is illustrative. The rules below define the canonical identity encoding.

Before Phase 5 the generator wrote a `TestDescriptor` for each test, with a lambda for each of its attributes, its parameters, its constructor and its body. The last step of Phase 5 removed that shape and the build property `VerificationGlueRegistration` that chose it.

## Compact registration

The registration file of a test class holds data and one hook class, and no lambda for each test. A test costs one `case` in a `switch` and one object creation of constants. A row costs one more `case` and one object creation. The file is still one per test class, so an edit to one class regenerates only that file.

### Why

The descriptors shape gives each test a full `TestDescriptor` constructor call with at least five lambdas, one of them `async`, so each test compiles a state machine. Each parameter adds a lambda for its attributes. A `[Row]`, a `[Values]` combination and a class row each repeat the whole call, with the `TestParameter` array, the attribute lambdas, the constructor lambda and the invoker. Only the ID and the values differ between rows. The `TestDescriptor` constructor has 41 parameters, because each feature from 2026-11-17 to 2026-12-04 added an optional parameter to it.

[verify-build-cost.md](../research/verify-build-cost.md#6-what-the-rest-of-a-test-project-costs) measured the cost on 3,334 tests: registration adds about 13 CPU seconds to a plain build of about 26. The [registration spike](../../spikes/README.md#registration) measured the same shape on 1,000 tests in 10 classes:

| 1,000 tests | Generated lines | Test DLL, Release |
|---|---:|---:|
| Plain methods, no `[VerifyTest]` | 0 | 26 KB |
| Today's registration | 20,140 | 1,147 KB |
| Compact registration | 1,200 | 55 KB |
| Plain methods with two `int` parameters | 0 | 38 KB |
| Today's registration, three `[Row]` each | 72,140 | 4,946 KB |
| Compact registration, three `[Row]` each | 1,200 | 93 KB |

The compact rows of the table hold their data in one UTF-8 string literal for each class, with the row values in it. This design writes the data as C# object creation and the row values as C#, which adds 1,064 lines to the 1,000 tests with rows. The spike compiled the three forms in the same time within its spread: 714 ms of CPU time on one thread for the string literal, 617 ms with the row values as C#, and 788 ms for C# object creation with the row values as C#. Plain methods took 182 ms in the same run.

The compile times of the spike are not exact, because other builds loaded the machine during each run. In one run, today's registration of 1,000 tests with three rows each compiled in 4,020 ms and the string literal form in 85 ms, measured as wall time on all cores. In another run, measured as CPU time on one thread, today's registration took 4,938 ms and the form with the row values as C# took 901 ms. Phase 5 measures the change with `test/ColdBuild` on a quiet machine.

### The registration file

For a class with a constructor service, a sync test, an async test, two rows, a `[Mock]` parameter and a user attribute, the generator writes this file. Types are written from `global::` in the real file and are shortened here.

```csharp
file static class Registration
{
    private static readonly TestSettings s_settings0 = new();
    private static readonly TestSettings s_settings1 = new(
        traits: [new("Category", "Slow")],
        attempts: new TestAttempts(timeLimit: 2000, timeLimitSource: "Shop.Tests.OrderTests.Bills"));

    [ModuleInitializer]
    internal static void Register() => TestRegistry.AddClass(new TestClassInfo(
        typeof(OrderTests), "Shop.Tests", "OrderTests", "/src/Shop.Tests/OrderTests.cs",
        constructorParameters: [new("store", typeof(IOrderStore), "Shop.Tests.IOrderStore")],
        methods:
        [
            new("Totals_the_lines", "Shop.Tests.OrderTests.Totals_the_lines()", TestReturn.Void, 17, [], s_settings0),
            new("Saves_the_order", "Shop.Tests.OrderTests.Saves_the_order(System.Threading.CancellationToken)", TestReturn.Task, 20,
                [new("cancellationToken", typeof(CancellationToken), "System.Threading.CancellationToken")], s_settings0),
            new("Adds", "Shop.Tests.OrderTests.Adds(System.Int32,System.Int32,System.Int32)", TestReturn.Void, 25,
                [new("a", typeof(int), "System.Int32"), new("b", typeof(int), "System.Int32"), new("sum", typeof(int), "System.Int32")], s_settings0,
                rows: [new("#row(System.Int32:1,System.Int32:2,System.Int32:3)"), new("#row(System.Int32:2,System.Int32:3,System.Int32:5)")]),
            new("Stamps_the_time", "Shop.Tests.OrderTests.Stamps_the_time(Shop.Tests.IClock)", TestReturn.Void, 28,
                [new("clock", typeof(IClock), "Shop.Tests.IClock", TestParameterFlags.Mock)], s_settings0),
            new("Bills", "Shop.Tests.OrderTests.Bills()", TestReturn.Void, 34, [], s_settings1, hasAttributes: true),
        ]),
        new Hooks());
}

file sealed class Hooks : TestClassHooks
{
    public override object? Create(TestContext context) =>
        new OrderTests((IOrderStore)TestRuntime.ConstructorArgument(context, 0)!);

    public override ValueTask Invoke(int method, TestContext context, object? instance)
    {
        var self = (OrderTests)instance!;
        switch (method)
        {
            case 0:
                self.Totals_the_lines();
                return default;
            case 1:
                return new ValueTask(self.Saves_the_order((CancellationToken)TestRuntime.Argument(context, 0)!));
            case 2:
                self.Adds((int)TestRuntime.Argument(context, 0)!, (int)TestRuntime.Argument(context, 1)!, (int)TestRuntime.Argument(context, 2)!);
                return default;
            case 3:
                self.Stamps_the_time((IClock)TestRuntime.Argument(context, 0)!);
                return default;
            case 4:
                self.Bills();
                return default;
            default:
                throw new ArgumentOutOfRangeException(nameof(method));
        }
    }

    public override object?[] RowValues(int method, int row) => method switch
    {
        2 => row switch { 0 => [1, 2, 3], 1 => [2, 3, 5], _ => throw new ArgumentOutOfRangeException(nameof(row)) },
        _ => throw new ArgumentOutOfRangeException(nameof(method)),
    };

    public override object CreateMock(int method, int position) => (method, position) switch
    {
        (3, 0) => Mock.Of<IClock>(),
        _ => throw new ArgumentOutOfRangeException(nameof(method)),
    };

    public override IReadOnlyList<Attribute> MethodAttributes(int method) => method switch
    {
        4 => [new AuditedAttribute("billing")],
        _ => [],
    };
}
```

### Data

The data is C# object creation of types in `VerificationGlue.Tests`, with constants, `typeof` and arrays as arguments, and the few lambdas that `TestSettings` keeps. It has no text format, so the compiler checks every field and the runtime has no parser. Each type holds the fields of one level, so a feature adds a field to the type it belongs to and not to one constructor for everything.

| Type | One per | Holds |
|---|---|---|
| `TestClassInfo` | test class | the class, namespace, type name, file, constructor parameters, methods, class rows, and whether `WriteState` writes its fields |
| `TestMethodInfo` | test method, or closed form of a generic test method | the name, the method part of the ID, `TestReturn`, the line, the parameters, the `TestSettings`, the rows, the type arguments, whether it has user attributes or data sources, whether it is static, the return type name for `TestReturn.Other`, and its file when that is not the class's file |
| `TestParameterInfo` | parameter | the name, `Type`, type name, `TestParameterFlags` such as `Mock`, `Fake`, `Construct` and `HasDefaultValue`, the service key, the default value and the `TService` of `[Fake<TService>]` |
| `TestSettings` | distinct set of values | traits, `[Explicit]`, `[OwnProcess]`, the container binding, `takesNoContainer`, the skip conditions, a `TestSchedule` and a `TestAttempts` |
| `TestSchedule` | distinct set of values | the schedule group, `MaxParallel`, `Exclusive`, `[RunAfter]` groups, `[Resource]` keys and leases |
| `TestAttempts` | distinct set of values | the time limit and its source, `[Retry]` with its delay, and `[Repeat]` |
| `TestRowInfo` | `[Row]` or `[Values]` combination | the ID segment, the display name, the skip reason and the traits |
| `TestClassRowInfo` | class `[Row]` | the ID segment, the display name, the skip reason and the traits |

The generator resolves the narrowest attribute for each setting, as it does today. It writes each distinct `TestSettings` once, as a `static readonly` field, and each method names its field. The methods of a class that sets nothing on its methods share one instance. A container binding and a skip condition keep the lambdas they have today, inside the shared `TestSettings`, so they are written once for each distinct set and not once for each test.

### Hooks

`TestClassHooks` is an abstract class in `VerificationGlue.Tests`. Each member takes the index of the method in `TestClassInfo.methods`, and a row member takes the index of the row too. Every member except `Invoke` has a default, so a class without the feature writes nothing for it, and a new hook does not change the files of classes that do not use it.

| Member | Written when | Replaces |
|---|---|---|
| `Invoke(method, context, instance)` | always | the `invoke` lambda |
| `Create(context)` | the class has instance tests | the `createInstance` lambda, once per class |
| `RowValues(method, row)` | a method has `[Row]` or `[Values]` | the `arguments` array |
| `ClassRowValues(row)` | the class has class rows | the `classArguments` array |
| `ClassAttributes()`, `MethodAttributes(method)`, `ParameterAttributes(method, position)` | a user attribute applies | the attribute lambdas |
| `CreateMock(method, position)`, `CreateFake(method, position)`, `Construct(method, position, context)` | a parameter is `[Mock]`, `[Fake<T>]` or a class to construct | the `TestParameter` lambdas |
| `DataSources(method, test)` | a method has `[RowSource]` or an `ITestDataSource` attribute | the `createDataSources` lambda |
| `FormatName(method, context)` | a `[NameFormatter<T>]` applies | the `formatName` lambda |
| `Method(method)` | a `MethodInfo` is needed | the `method` lambda |
| `WriteState(instance, state)` | the class has state to write | the `writeState` delegate |

A constructor parameter uses the position of the parameter and the method index `TestClassHooks.Constructor`.

`Invoke` has no state machine for the common return types. A `void` test returns `default`. A `Task` or `Task<T>` test returns `new ValueTask(task)`. A `ValueTask` test returns its value, and a `ValueTask<T>` test returns `new ValueTask(value.AsTask())`. Any other awaitable gets a `static async ValueTask` method of its own, which its `case` calls. `TestRunner` awaits `Invoke` inside `BodyAsync`, so a test that throws before it returns fails as it does today.

The hooks keep the rule above: attribute constructors run lazily inside the owning failure boundary. The module initializer creates only the data, which holds constants and `typeof`, so no user code runs during registration.

### Rows

Row values are C#, written in `RowValues`. The compiler converts each value to its parameter type, and enums, `typeof`, arrays and `null` need no encoding. `RowReader` still converts each value at build time to write the ID segment, as it does today. A large data set belongs in `[RowSource]` or an `ITestDataSource`, which do not change.

### Identity

The generator writes every ID part: the method part in `TestMethodInfo`, and each row and class row segment in its info. The runtime joins them as `method + class row segment + row segment`, which is the order "Naming and identity" gives. It computes no part of an ID itself, except where the generator writes `TestRuntime.TypeName(typeof(T))` today for a type that another generator writes. That expression stays in the data, as a string concatenation without a lambda.

### Runtime

`TestRegistry.AddClass` keeps the `TestClassInfo` and its hooks. At discovery the runtime creates one `TestDescriptor` for each class row, method and row. The descriptor reads its values from the info objects and calls the hooks with its indexes. The runner reads the same `TestDescriptor` properties as today, so it changes only where it reads a field that moved. `TestClassInfo` calls the 41-parameter constructor, which is internal. `TestDescriptor` has no public constructor, and `TestRegistry.Add` is removed.

The new types and `TestClassHooks` are public and `[EditorBrowsable(Never)]`, as `TestDescriptor` is. They are the contract between the generator and the runtime. The generator ships in the `VerificationGlue.Tests` package with the runtime, so the two have one version. A registration file whose shape does not match the referenced types fails to compile, so a mismatch fails the build and not the run.

### How the change is checked

- Until its last step, Phase 5 wrote both shapes, chosen with the build property `VerificationGlueRegistration`, `Descriptors` or `Compact`. A spec compiled each sample and fixture project with each shape in `GeneratorHarness`, ran the registrations, and compared every descriptor field: the ID, the display name, the arguments, the attributes, the parameters and every setting. It also ran each test of `test/VerificationGlue.Tests.Fixture` with each shape and compared the outcomes. With the old shape removed, `ProjectRegistrationSpecs` compiles each project and reads every field of each descriptor, and `test/VerificationGlue.Tests.Specs` runs the tests of the fixture.
- 29 of the 32 spec files in `test/VerificationGlue.Tests.Generator.Specs` compile their input with the generators and run or read the registered tests through `Registrations` or `TestRegistry`. Those checks run unchanged against the compact shape. The checks that read the generated text, and the snapshots of `GeneratedCodeSpecs`, change with it.
- A shape sweep, as [mocks-shape-sweep.md](mocks-shape-sweep.md) does for mocks, writes test classes that combine rows, `[Values]`, class rows, inherited tests, generic methods, each return type, `[Mock]`, `[Fake<T>]`, containers, skip conditions, `[RowSource]` and user attributes. Each class compiled with no warning and matched the old shape. Since the old shape was removed, each test of the sweep must write its display name, attributes and arguments as the sweep expects. [tests-shape-sweep.md](tests-shape-sweep.md) describes the sweep and its results.
- `test/ColdBuild` with `--registration` builds its tests with `[VerifyTest]` and the real registration in place of its stand-in, without and with the registration generator. It reports the CPU seconds that registration adds to one assembly and the time `--list-tests` takes for each build. Until the old shape was removed it built each shape. From its figures, the owner set the budget for the CPU time at 8 seconds for an assembly of 3,334 tests.

## The MTP adapter

The runtime implements `ITestFramework` and `IDataProducer`:

- `CreateTestSessionAsync` reads the registry.
- `ExecuteRequestAsync` handles `DiscoverTestExecutionRequest` and `RunTestExecutionRequest`, honours `TestNodeUidListFilter`, `--vg-filter` and `--filter` together, publishes a `TestNodeUpdateMessage` per state change, and calls `context.Complete()`.
- `CloseTestSessionAsync` disposes the assembly scope.

`CreateTestSessionAsync` also sets `Environment.CurrentDirectory` to `AppContext.BaseDirectory`, so tests and data sources run in the output directory. Decided on 2026-12-29 for #603. The points of the decision:

- Every project gets it, and no option turns it off. MSTest 4.5.3, NUnit 4.6.1, xunit v3 4.0.3 and TUnit 1.85.0 run tests and data sources there under `dotnet test` and in a direct start, so a project that moves from one of them keeps its relative paths. `WebApplicationFactory` looks for `MvcTestingAppManifest.json` in the current directory, and without that file it finds only an app in `<solution root>/<app name>`.
- It happens after the quarantine list and the history file are read, and before the data sources are read. `AddVerificationGlueTests` reads the caller's directory and resolves `--results-directory`, `--vg-history` and `--vg-quarantine` against it. In server mode an IDE creates a test framework for each request, and the current directory of the second request is already the output directory.
- The runner sets it, and not the `RunWorkingDirectory` property of the package. That property moves the whole process, so `--vg-quarantine` finds no file, and `--vg-history` and, under `dotnet run`, `--results-directory` write under `bin`. It also does not cover a direct start of the executable.
- The process that `--retry-failed-tests` starts first runs no test and keeps the caller's directory. Each process it starts then resolves relative paths as the first one did.
- A child process of `[OwnProcess]` runs its test in the directory that [its middleware](processes.md#middleware-in-the-parent) sets.

Capabilities: `ITrxReportCapability`. Test nodes carry file and line through `TestFileLocationProperty` for IDE navigation. A class or assembly scope failure is published as a node with its own UID, and the affected tests name it as parent.

What MTP gives for free once UIDs are stable and the UID filter is honoured: `--list-tests`, `--filter-uid`, `--timeout`, `--results-directory`, `--minimum-expected-tests`, IDE server mode, and the Retry extension. TRX, HangDump, CrashDump and coverage are separate MTP extension packages a user can add.

Experimental MTP APIs marked `TPEXP`, such as `--treenode-filter` and graceful stop, are not used. `ITestPartitioningCapability`, which turns on `--shard-count`, is one of them. [processes.md](processes.md#--shard-count-and-itestpartitioningcapability) records the decision not to declare it yet. Filtering by name, trait or group is a framework option, `--vg-filter`, so an MTP major cannot break it. `--filter` is a framework option for the same reason. It takes the VSTest filter syntax, so `dotnet test --filter` works on a solution that mixes VerificationGlue.Tests projects with xunit.v3, NUnit and MSTest projects. `VsTestFilter` parses it, and `TestFramework.ReadSelection` joins it to `--vg-filter`, so a test runs only when it matches both.

The research spike built this adapter by hand against MTP 2.5.3. `--list-tests` and `--filter-uid` worked, and a Native AOT publish produced a 10.9 MB binary with no warnings that ran two tests in 32 ms.

The product pins MTP 2.5.3 since 2026-12-07. [The MTP 2.5.3 report](../research/mtp-2-report.md) records the runs of the full product on that version.

## Scopes

There are three levels: assembly, class and test. Each data row and each retry attempt is its own test scope.

```mermaid
flowchart TD
    A["Assembly scope created when the first selected test starts"] --> C["Class scope created when the first selected test of the class starts"]
    C --> T1["Test scope: one per test, row and retry"]
    T1 --> S1["Create mocks and register overrides"]
    S1 --> S2["Build container, or a child of the class or assembly container"]
    S2 --> S3["Enter middleware"]
    S3 --> S4["Construct the class and resolve parameters"]
    S4 --> S5["Invoke the test"]
    S5 --> S6["Dispose runner-owned instance, if any"]
    S6 --> S7["Leave middleware"]
    S7 --> S8["Dispose the container"]
    S8 --> S9["Report Check failures and publish the result"]
```

Rules:

- A scope is created when its first selected test starts, so a filtered-out test builds nothing.
- A scope is disposed after its last test, in reverse creation order, with `await` inside `try/finally`.
- Every instance and acquired resource has exactly one disposal owner. The container disposes instances it creates; the runner disposes only instances it creates, including a test instance constructed directly. Externally supplied overrides retain an explicit owner unless ownership is transferred; registration alone must not create a second owner.
- Cleanup continues after any failure and awaits disposal of every successfully acquired resource in reverse ownership order, including cancellation or partial failure during setup. A failing cleanup operation must not prevent later cleanup.
- Preserve invocation, middleware-exit, instance-disposal, container-disposal and `Check` failures together in the final result. Keep the original failure and attach subsequent failures in occurrence order rather than replacing it with the last exception. A cleanup or `Check` failure makes an otherwise successful test fail. A class or assembly disposal failure fails that scope's node.
- Test output written at any point, including during container build, goes to that test's result. The test scope exists before the container does.
- The test scope opens a `VerifyScope`, so `Check` failures are collected and reported when the test ends.

When more than one step fails, each failure goes to the test or scope it belongs to, in the order it happened. A test's result holds the failures of its own steps: a scope listener's `OnCreatedAsync`, middleware entry, class construction, parameter resolution, the body, the instance's disposal, middleware exit, a listener's `OnDisposingAsync` and the container's disposal. A class or assembly scope's node holds the failures of its listeners' `OnDisposingAsync` and of its container's disposal. A class or assembly scope that fails to be created, or whose container fails to build, fails each test that uses it, and the runner does not try again.

When the run is cancelled, cleanup still runs every remaining step, including the class and assembly scopes, and no further test starts. MTP then reports the session as aborted with exit code 3. It drops every result published after the cancellation, so a failure that happens after it, such as a cleanup failure, is not in the TRX file or the test run summary. The runner therefore also writes each failed test's and scope's failures to the MTP output device once the run is cancelled. The console output shows the test UID or the scope node's name, such as `Disposing the class scope Shop.OrderTests`, followed by each failure's type, message and stack trace in the order they happened.

A test skips by throwing `SkipException`, which `Skip.When`, `Skip.Unless` and `Skip.Test` throw. `Skip` lives in VerificationGlue.Tests and not in VerificationGlue, because `Verify` also runs under xunit, NUnit, MSTest and TUnit, which have skips of their own. The runner records the exception as it records any failure, so every cleanup step still runs and middleware sees it pass through. `TestRunner.RunAsync` then drops each `SkipException` from the test's failures. When no failure is left, `TestOutcome.SkipReason` holds the first skip's reason, and `TestFramework` publishes a `SkippedTestNodeStateProperty` with the reason, the timing and the output. Any other failure beats the skip, and the test is reported as failed without it. `TestRuntime.Resolve` lets a skip from a parameter provider or a container's `TryResolve` through without wrapping it. A skip while a class or assembly scope is created, or while its container is built, skips each test of that scope with the same reason, and nothing fails. With TRX enabled, a skipped node carries the reason as a `TrxExceptionProperty`, which the TRX extension writes to `Output/ErrorInfo/Message` of the `NotExecuted` result. `SkipException` is not a failure, so the Retry extension does not run the test again.

`[Skip]` and `[SkipWhen<T>]` skip a test before its body runs. `SkipConditionReader`, which the generator and `TestAnalyzer` share, collects the members of `T` and its base classes named `Skip`, `SkipAsync`, `Description` and `DescriptionAsync` in one pass. `T` needs exactly one of `Skip` and `SkipAsync`, and may have one of `Description` and `DescriptionAsync`. Each is a method or a property, static or instance. An instance member needs the constructor `TestDiscovery.Constructor` picks. A parameter of a member or of that constructor is a built-in value by its type, `TestContext`, `CancellationToken` or `ITestOutput`, and otherwise a service. A `[Mock]` parameter, a `ref`, `out` or `in` parameter, and a parameter type that cannot be boxed are VGT0013. A service on a test that `TestDiscovery.HasNoContainer` says has no container is VGT0013 too. When an attribute of the test, its class or the assembly has an unresolved type, the generator cannot know, and `TestRuntime.SkipConditionArgument` fails the test at run time with a message that names the condition and the parameter. When `T` has no `Skip` or `SkipAsync` of its own and implements `ISkipCondition` or `IAsyncSkipCondition`, the generated code calls the interface's member through the interface, which reaches a default body. The same holds for `Description`. `[SkipWhen<Not<T>>]` matches `T` and writes `!` on its answer, and does not show `T`'s `Description`. `[RunWhen<T>]` derives from `SkipWhenAttribute<Not<T>>`, so `TestDiscovery.TypeArgument` reads `Not<T>` from its base. `SkipConditionReader` names it by its own `T` in VGT0013 and passes `Runs only when T is true.` as the reason when the attribute has none. A shape that does not fit is VGT0013. The generator reports the case where another generator writes `T`, because only it fails to see `T`.

`SkipConditionEmitter` writes one invoker per condition type with CSharpAuthor, with a `When` method, an `Unless` method for `Not<T>`, or both. Each returns a `ValueTask<string?>` with the reason to skip, and is an async method only when `T` answers asynchronously or the invoker disposes the instance. The registration writes a `TestSkipCondition` for each attribute, with the invoker call and its `SkipConditionLevel`: `None` when `Skip`, the constructor and the `Description` it shows take nothing, `Services` when one of them takes a service, and `Context` otherwise. The conditions are written in the order the runner asks them: each `[Skip]`, then `None`, then `Context`, then `Services`, and within each the class's before the method's. The invoker passes a service as `TestRuntime.SkipConditionArgument`, which asks the test's container through `ITestContainer.TryResolve` with a constructor `TestParameter`, as `TestRuntime.ConstructorArgument` does for a test class, and falls back to the parameter's default value. A `Services` invoker of a class first asks `TestContext.Services` for `T`, as the runner does for a test class, and creates `T` only when the container has none. When `T` implements `IDisposable` or `IAsyncDisposable`, the invoker disposes an instance it created in a `finally` block after it asks it, and leaves an instance the container resolved to the container. A disposal failure fails the test. `TestRunner.RunAsync` asks the `None` conditions before it creates any scope, so a class whose tests all skip this way creates no class scope and no shared container. It asks the `Context` conditions after it creates the test scope and its `TestContext`, before the listeners' `OnCreatedAsync`, the container and the test class, and throws a `SkipException` with the reason, so the skip goes through the same cleanup and reporting as a skip from the body. It asks the `Services` conditions after it builds the test's container and sets `TestContext.Container`, before middleware and the test class, and throws a `SkipException` the same way, so the container is disposed as for any test. A condition that throws fails the test.

This is the answer to contract decision `CD-05` in `docs/design/hardening.md`. `test/Hardening.Lifecycle.Specs` checks it by injecting an exception and a cancellation at each step.

## Containers

```csharp
public interface ITestContainerBootstrap
{
    static abstract ValueTask<ITestContainer> BuildAsync(TestContainerContext context);
}

public interface ITestContainer : IAsyncDisposable
{
    IServiceProvider Services { get; }
    bool TryResolve(TestParameter parameter, out object? value);
    ValueTask<ITestContainer> CreateChildAsync(TestContainerContext context);
}
```

`TestContainerContext` carries the test UID, the attributes in order, the parameters with their attributes, the overrides (mocks and anything middleware registered), each with its service type, instance and an optional service key, the parent container, the test output writer and a cancellation token.

The core depends only on `System.IServiceProvider`. A `[Container<T>(Scope = Class)]` builds one container per class and gives each test a child. A `[Container<T>(Scope = Assembly)]` builds one root container per assembly, for resources the whole run shares, and gives each class or test a child. It is created when the first selected test starts and disposed in `CloseTestSessionAsync`.

A child of a shared container, under `Scope = Class` or `Scope = Assembly`, can take per-test overrides only if its bootstrap supports that. `Microsoft.Extensions.DependencyInjection` cannot: `CreateScope()` adds no registrations, so a service resolved through the child keeps the shared container's registrations, not the test's mocks. A bootstrap declares the capability by implementing `ISupportsChildOverrides`. The generator reports VGT0008 when a test with `[Mock]` parameters or other overrides uses a shared container whose bootstrap does not implement it, and the runner checks again before invoking the test. The bootstraps built on MS.DI, including `ServiceCollectionBootstrap`, do not declare it.

### DependencyModules modules

No adapter package exists, and no VerificationGlue package references DependencyModules. `[SutModule]` in the example is the application's own module, declared as `[DependencyModule] public partial class SutModule`. A module attribute on the assembly, a test class or a method gives the test a container with that module's registrations. `docs/design/verificationglue.md` in ipjohnson/DependencyModules is the design. Its Part 1 to Part 9 are built, with both modes of Part 1. The user's pages are `docs/guide/dependency-modules.md` and `docs/guide/migrate-from-dependencymodules-xunit.md`.

The Tests generator decides each test's container in this order. `TestDiscovery.Container` holds the rule, and `TestAnalyzer` calls it too.

0. A test that takes nothing from a container gets none. `TestDiscovery.TakesNothingFromContainer` holds when the method and the constructor the runner calls take only row values and the built-in values `CancellationToken`, `TestContext` and `ITestOutput`, the method has no `[Container<T>]`, module attribute, `[ServiceCollection]` or DependencyModules.Testing attribute, and no `[SkipWhen<T>]` of the method or its class takes a service (`SkipConditionReader.ReadsContainer`). A method parameter is a row value when every `[Row]` gives it a value. A method with `[RowSource]` or an `ITestDataSource` gets its rows at discovery, so the generator counts none of its parameters as row values. A built-in value with an attribute, a parameter with a default value and a parameter whose type is unresolved count as services. The DependencyModules.Testing attribute on the method is a conservative choice: its author wrote it for that test. When a container would otherwise apply, the registration writes no `container:` binding and passes `takesNoContainer: true`, and the runner builds no container and skips its VGT0009 check for the test. `TestContext.Container` and `TestContext.Services` are null, and a class or assembly container is built only when the first test that takes from it starts. Under DependencyModules.xUnit a parameterless `[ModuleTest]` built a container. Hardened's `[assembly: HardenedTestEntryPoint]` built an application and ran its startup hooks for every test before this rule (issue #223). VGT0009, VGT0010 and VGT0011 report from the decision, so they do not report a test that builds no container. VGT0008 reports only a test with `[Mock]` parameters, which always builds its container.
1. The narrowest `[Container<T>]` wins: the method's, then the class's, then the assembly's. A `T` that implements `ITestContainerBootstrap` is built by `T.BuildAsync`. A recognized module attribute still reaches it in `context.Attributes`. A `T` that implements `IDependencyModule`, or is a class marked `[DependencyModule]`, gets the module container with `new T()` as its first module. When `T` has no public parameterless constructor, a `[T(...)]` on the method, the class or the assembly must supply it. The module attributes in scope load with `T`, and `AddModules` removes a module that both name. `[ServiceCollection]` is a `[Container<T>]` and takes this path.
2. Otherwise each recognizer is asked. The DependencyModules recognizer claims a test when an attribute on the method, the class or the assembly implements `IDependencyModuleProvider`, or is unresolved and its name finds a class marked `[DependencyModule]` whose `GenerateAttribute` is not `false`. The container is the module container with no first module.
3. Two recognizers that claim one test are VGT0010. Only one recognizer exists, so today VGT0010 reports only a `T` that is both a bootstrap and a module. VGT0009 reports a `T` that is neither, a module `T` whose constructor needs arguments that no attribute supplies, a module container without `Microsoft.Extensions.DependencyInjection`, and, in the Runtime mode only, a module `T` with `Scope = Class` or `Scope = Assembly`. A shared module `T` whose constructor needs arguments takes them from a `[T(...)]` on the scope that owns the container: the class or the assembly for `Scope = Class`, the assembly for `Scope = Assembly`. The runner fails a test whose `ContainerAttribute` has no generated build call with a message that starts with `VGT0009:`, and the Runtime-mode module container fails a shared scope the same way.

The module container is `VerificationGlue.Tests.Generated.DependencyModulesContainer`, which the Tests generator writes once per assembly in `VerificationGlue.Tests.DependencyModules.g.cs` when some test uses it. It has two modes, chosen by what resolves in the compilation.

The Testing mode applies when `DependencyModules.Testing.Impl.ModuleTestComposition` resolves, which DependencyModules.Testing has from 1.8.0. A test's container is `ModuleTestComposition.BuildAsync`, so `[TestExport]`, `[InjectValues]`, environments, `ITestStartupAttribute`, `IServiceProviderBuilderAttribute`, `ITestParameterValueProvider` and `[Shared]` apply as they do under `DependencyModules.xUnit`. The modules are passed in declaration order, the `[Container<T>]` module first, and the entry point reverses them as `DependencyModules.xUnit` does. The test's overrides, such as its `[Mock]` parameters, are passed as `TestServiceOverride`s and registered after the setup attributes, so a `[Mock]` beats a `[TestExport]` for the same service. A class or assembly container is `ModuleTestComposition.BuildScopeAsync` over that scope's attributes, and each test gets a child from `BuildAsync` with the parent set. The child takes the parent's instance of each `[Shared]` parameter and each `[TestExport(Shared = true)]` service, and its own overrides after them, so a shared service is one instance for the class while each test gets its own mock. The binding sets `supportsChildOverrides: true`. The file also writes `DependencyModulesCurrentTest`, an `ICurrentTestProvider` over `TestContext`. A module initializer installs one in `CurrentTest.Provider` when none is set, and each test container registers one bound to its test. A container is built inside the test, so the hooks that build it see the running test, where under `DependencyModules.xUnit` they see none. `test/VerificationGlue.Tests.Generator.Specs/DependencyModulesTestingSpecs.cs` repeats the matching `DependencyModules.xUnit` and `DependencyModules.NUnit` tests. Under Native AOT, DependencyModules.Testing 1.8.0 reports IL2072 in `TestExportAttribute.Register` and `TestParameterResolver.ConstructValueFromType`, summarized as IL2104, and those two cannot construct a type that only they name. That needs trimming annotations in DependencyModules.Testing. Until then `samples/ModulesConsumer` checks the Runtime mode under Native AOT.

Two cases ship unsupported, as open questions 3 and 6 of the DependencyModules design recommend, and both guide pages say so. A class or assembly parent is built before any test, so it uses the default environment and runs no `ITestStartupAttribute`, and a `[Shared]` service can come from another environment than its test declares. `SharedNotifierTests` in `samples/TestsModuleContainers` shows it. A test class constructor parameter gets a registered service or a mock, and its DependencyModules parameter attributes, such as `[InjectValues]`, do not run.

The Runtime mode applies when DependencyModules.Testing 1.8.0 does not resolve. The container is built for each test. It reads the narrowest `IModuleEnvironmentProvider` in the test's attributes, adds the modules with that environment in one `AddModules` call, registers the overrides as instances, and calls `BuildServiceProvider()`. `IModuleEnvironmentProvider.ProvideEnvironment` takes a `MethodInfo`, so a test with a module container gets a `method:` lookup, a typed `typeof(X).GetMethod(name, flags, types)` call. That lookup is the one reflection call of this design, and Native AOT keeps the method because its name and types are constants. The Testing mode passes the same `MethodInfo` to `ModuleTestComposition` and reads its `ParameterInfo`s from it.

`[ServiceCollection]` with modules stays the explicit form, and it builds the same container. Its module source applies the environment the same way, so a test gets the same services whichever attribute it uses. `ServiceCollection_and_the_module_attribute_alone_give_the_same_services` in `test/VerificationGlue.Tests.Generator.Specs/DependencyModulesSpecs.cs` checks it. The differences are what `[ServiceCollection]` adds: `Configure` methods from `[ServiceCollection<T>]`, and `Scope = Class` and `Scope = Assembly`. The Tests generator writes a `method:` lookup for a `[ServiceCollection]` test too when `IModuleEnvironmentProvider` resolves.

DependencyModules.Testing's `[Mock]` is a VerificationGlue mock. The Tests generator and the mocks generator read both names from `src/Shared.Generator/MockAttributeNames.cs`. A file that imports both `VerificationGlue.Mocks` and `DependencyModules.Testing.Attributes` compiles, because `VerificationGlue.Tests.targets` adds a global `MockAttribute` alias (ipjohnson/VerificationGlue#196).

Under `[ServiceCollection]`, three parts wire the modules:

- The Tests generator writes each attribute it cannot resolve from its syntax when `DependencyModules.Runtime` is referenced and a `ServiceCollectionAttribute` applies to the test. A module declared in the test project gets its `{Name}Attribute` class from the DependencyModules generator, which no other generator can see, so this is how such an attribute reaches `TestContainerContext.Attributes`. The rule is under "Generated code".
- The generator of `VerificationGlue.Tests.DependencyInjection` writes a source into the test project and registers it with `ServiceCollectionRegistry.AddSource`. The source names the DependencyModules types, so the package does not. It reads the attributes and adds each `IDependencyModuleProvider` through `GetModule()`, each `IDependencyModule`, and `new T()` for each `[ServiceCollection<T>]` whose `T` is a module. `T` is a module when it implements `IDependencyModule` or is a class marked `[DependencyModule]`. It passes them all to one `AddModules` call, which removes duplicate modules and their dependencies. The module's own generated attribute maps its constructor arguments and properties in `GetModule()`.
- `ServiceCollectionBootstrap` calls the registered sources first, then the `Configure` method of each `[ServiceCollection<T>]`, and registers the overrides last.

Modules are applied from the assembly to the class to the method, as `DependencyModules.xUnit` applies them. `DependencyRegistry.GetAllModules` inserts each module at index 0, so the source reads the attributes from the method back to the assembly, as `ModuleTestCase.SetupModules` reverses its list. A `Configure` method comes after every module, so a test can replace a module's registration with `[ServiceCollection<T>]`. Overrides are registered under their service key when they have one, so a keyed `[Mock]` reaches a service that injects that key.

A test project that does not reference DependencyModules gets no module source, and its generated code names no DependencyModules type. `samples/TestsDependencyModules` and `samples/ModulesShop` test both a referenced module and one declared in the test project. `samples/TestsModuleContainers` runs the Testing mode with no `[ServiceCollection]`, including environments, a shared parent and `CurrentTest`, and `samples/TestsModuleContainersRuntime` runs the Runtime mode. `samples/MigrateFromDependencyModulesXunit` holds the same tests on `DependencyModules.xUnit4` and on `VerificationGlue.Tests`. `samples/ModulesConsumer` publishes with Native AOT in `eng/pack-and-consume.sh`.

`[ServiceCollection]` does not apply DependencyModules.Testing attributes other than `[Mock]`, and neither does the Runtime mode. VGT0011 warns at each such attribute of a test whose container is `[ServiceCollection]`, or a module container with a DependencyModules.Testing older than 1.8.0.

## Parameters

Each test parameter, and each constructor parameter of the test class, is resolved in this order:

1. The data row's value.
2. A parameter-level provider: `[Mock]`, which the generator turns into `Mock.Of<T>()`, or an attribute implementing `ITestParameterProvider`. `[Mock]` comes from `VerificationGlue.Mocks`, which has no dependencies, so it cannot implement that interface.
3. Method, class and assembly providers, narrowest first.
4. The container.
5. Built-ins: `CancellationToken`, `TestContext`, `ITestOutput`.
6. The parameter's default value.

Anything else fails the test, and the message names the parameter and the providers that were tried.

A provider or the container that throws while it resolves a parameter fails the test. The message names the parameter and the source that threw, and the `InnerException` is the exception it threw. The test body does not run, and cleanup runs as it does after any other failure. Other tests are not affected. This is the answer to contract decision `CD-08` in `docs/design/hardening.md`.

## Naming and identity

- The method identity uses the fully qualified class the test runs on and the parameter types, including generic and overload distinctions. For a test that a concrete class inherits from a base class, that is the concrete class, not the class that declares the method. It never depends on the display name.
- A parameter type that another generator writes is fully qualified too, although the generator cannot resolve it. The registration builds that part of the ID when it runs, with `TestRuntime.TypeName(typeof(T))`, which writes a type as the generator does. The ID is then the one `TestAnalyzer` computes for VGT0001, where the type resolves. It does not change when a using alias is renamed or the type is written from `global::`. The same holds for `[Row]` IDs and `TestParameter.TypeName`. `test/VerificationGlue.Tests.Generator.Specs/GeneratedTypeParameterSpecs.cs` checks this with two overloads whose parameter types differ only in namespace.
- Literal `[Row]` identities are computed at compile time from canonical typed literal values, not source position, so inserting or reordering distinct rows preserves their UIDs. Identical duplicate literal rows use an occurrence suffix.
- Runtime row identities are completed at discovery. A row whose values are all primitives, strings or enums takes its identity from those values. Any other row uses `TestRow.Key`, a stable unique source key. The index is the last resort, and it is not stable across processes. An index identity is allowed only when the source explicitly guarantees deterministic replay of the same data at the same indices across discovery, execution and fresh-process retries; an unkeyed source without that contract fails discovery. A tuple-returning source whose values are not all primitives, strings or enums must make this replay guarantee or supply keyed rows through `ITestDataSource`.
- A duplicate compile-time UID is build error VGT0001. Duplicate runtime keys fail discovery with the source and key identified; they must never silently overwrite a test.
- The display name comes from `ITestNameFormatter`. The default is `Totals(qty: 2, price: 10)`.
- [test-data.md](test-data.md) extends these rules to class rows, inherited tests, generic tests, combined values and rows with metadata.

## Data rows

- `[Row(...)]` emits one descriptor per row with literal arguments. A type mismatch is build error VGT0002. A row's `DisplayName` goes to the descriptor's `displayName`, its `Traits` follow the test's traits, and its `Skip` is the first skip condition. A `TestRow` from a runtime source carries the same through `TestDescriptor.WithRow`.
- `[Values(...)]` on the method's first parameters emits one descriptor per combination, as the `[Row]` with those values would. `RowReader` expands the combinations at build time, after the `[Row]` attributes.
- `[Row(...)]` on a test class emits each of the class's descriptors once for each class row. `RowReader.ReadClass` checks the values against the constructor that the runner calls. The ID adds `#class-row(...)` after the method part, and the runner keys the class scope by the class and that segment, as [test-data.md](test-data.md) gives.
- `[RowSource(nameof(X))]` emits a typed call to `X`, of the test class or of `MemberType`, with the attribute's arguments each cast to its parameter type. `X` returns `IEnumerable<(T1, T2, ...)>` or `IAsyncEnumerable<...>`. Rows are expanded at discovery and use the stable-key or explicit deterministic-replay identity contract above.
- Any attribute implementing `ITestDataSource` works the same way.
- A source that yields zero rows fails the test. It does not pass silently.

## Scheduling

Each test belongs to exactly one schedule group, assigned at compile time from `[ScheduleGroup]`, narrowest first: the method's, then the one declared on the class of an attribute on the method, then the class's, then the assembly's. `[ScheduleGroup]` is single-valued at each level. Among the method's attributes, the last one whose class declares a group wins. A generic attribute is read from its definition, such as `BenchmarkTestAttribute<T>`, and a base class of the attribute class is not read. A package declares the group its tests need on its attribute class, so a user adds only the attribute. A group from an attribute class counts as the method's under `[assembly: RunClassTestsOneAtATime]`, so the test gets no class key. A need that looks like a second group is expressed with `[Resource]`. Each group has its own concurrency limit, and groups run side by side. `[NotInParallel]` without keys stands for `[ScheduleGroup("not-in-parallel", Exclusive = true, MaxParallel = 1)]` at the level where it is written, and a `[ScheduleGroup]` at the same level wins over it. It counts as a group under `[assembly: RunClassTestsOneAtATime]`. `[NotInParallel("key", ...)]` changes no group, and its keys join the `[Resource]` keys, with the assembly's keys first.

```csharp
[assembly: ScheduleGroup("default", MaxParallel = 0)]   // 0 = processor count

[ScheduleGroup("database", MaxParallel = 2)]
public partial class OrderRepositoryTests { ... }

[ScheduleGroup("ui", MaxParallel = 1)]
public partial class CheckoutPageTests { ... }

[Resource("payments-sandbox")]
[VerifyTest] public async Task Refund(...) { ... }

[RunAfter("database")]
public partial class ReportTests { ... }

[ScheduleGroup("process-settings", MaxParallel = 1, Exclusive = true)]
public partial class RegionSettingTests { ... }
```

The default scheduler runs one queue per group with that group's limit. It holds a test until its resource keys are free, and starts a group after the groups it waits on. A cycle in `[RunAfter]` is build error VGT0003. An exclusive group waits on every selected group that is not exclusive, and exclusive groups run one at a time, so no test of another group runs beside one. This replaces xunit's collection with `DisableParallelization`. A group is exclusive when any of its declarations says so, as the smallest `MaxParallel` applies. A group that is not exclusive and runs after an exclusive group can never start, so it is VGT0003 too. `ScheduledTest.Exclusive` carries the flag to a custom scheduler. Class scopes are created when the first test of the class starts, in whichever group it runs.

[Fixtures, pools and leases](fixtures-and-leases.md) designs pooled resources, which the scheduler counts with the resource keys.

`ITestScheduler` replaces the whole policy, for example to run slow tests first, to shard across machines, or to read limits from configuration.

## Extension points

```csharp
interface ITestContainerBootstrap { static abstract ValueTask<ITestContainer> BuildAsync(TestContainerContext c); }
interface ITestParameterProvider  { bool TryProvide(TestContext c, TestParameter p, out object? value); }
interface ITestNameFormatter      { static abstract string Format(in TestNameContext c); }
interface ITestDataSource         { IAsyncEnumerable<TestRow> GetRowsAsync(TestDataContext c); }
interface ITestMiddleware         { ValueTask InvokeAsync(TestContext c, Func<ValueTask> next); }
interface ITestScopeListener      { ValueTask OnCreatedAsync(TestScope s); ValueTask OnDisposingAsync(TestScope s); }
interface ITestScheduler          { ValueTask RunAsync(IReadOnlyList<ScheduledTest> tests, Func<ScheduledTest, ValueTask> run, CancellationToken ct); }
interface ITestSessionSetup       { static abstract void Configure(ITestApplicationBuilder b, string[] args); }
```

Every interface is public and versioned with the package. A breaking change to any of them needs a major version.

## Pipeline and caching

- Discovery uses one `CreateSyntaxProvider`. Its syntax filter keeps a method when the name written for one of its attributes has a rightmost identifier that ends in `Test` or `TestAttribute`, whether simple, qualified, alias-qualified or generic. Its transform binds the method and keeps it when `TestDiscovery.IsTest` holds: an attribute's class name ends in `Test` or `TestAttribute`, and the class implements `VerificationGlue.Tests.ITestAttribute` or is `VerificationGlue.Tests.VerifyTestAttribute` by name. So a test attribute needs both names, the class name and the written name, to end in `Test` or `TestAttribute`. The class-name check keeps the analyzers, inherited tests and the generator in agreement on what a test is, because the analyzers and `TestDiscovery.Inherited` read symbols and not the written name. A method with two test attributes is one method, so it registers once. The analyzers call the same `TestDiscovery.IsTestAttribute`, and `ConfigurationAnalyzer` in VerificationGlue.Tests.AspNetCore.Generator repeats its check. VGT0024 warns for a method with an `ITestAttribute` attribute that the generator does not discover: a class whose name does not end in `Test`, or a using alias that drops the suffix, such as `[Quick]` for `SmokeTestAttribute`.
- Until 2026-12-13 discovery used `ForAttributeWithMetadataName` on `[VerifyTest]`. That API matches one metadata name, so it cannot find an attribute that a user or a package such as VerificationGlue.Tests.Benchmarks defines. The owner chose the open rule on 2026-12-13 so that any package or project can write its own test attribute. The owner chose it without a measurement, because the load on the build machine that day made one unreliable. The name filter keeps the syntax step cheap, because only methods with a `[XxxTest]` attribute are bound. If `test/ColdBuild` shows a cost, a fast path through `ForAttributeWithMetadataName` for `[VerifyTest]` can be added beside the open rule.
- `TestClassModel` holds the class's metadata name, its partial type chain, and an `EquatableArray<TestMethodModel>`. Each method model holds the signature as CSharpAuthor `ITypeDefinition` values, the materialised attributes as our own records (type, constructor arguments, named arguments), the rows, the computed UIDs, the schedule group, and diagnostics as plain values.
- Attributes are read with the CSharpAuthor Roslyn bridge and copied into those records. Once required CSharpAuthor change 4 ships, its equatable `AttributeInstance` snapshot replaces the copy.
- One output file per test class. An edit to one class regenerates only that file.
- `KnownTypes` holds `static readonly` definitions for `TestRegistry`, `TestDescriptor`, `TestParameter`, `Mock`, `ModuleInitializerAttribute` and the rest.

## Analyzers and build checks

| ID | Severity | Reports |
|---|---|---|
| VGT0001 | Error | Duplicate test UID |
| VGT0002 | Error | A `[Row]` or `[Values]` value that does not match its parameter type |
| VGT0003 | Error | A cycle in `[RunAfter]`, including a group that runs after an exclusive group |
| VGT0004 | Warning | A `[VerifyTest]` method that is not public, is generic with no `[Row]` values to close it, or is in a generic class that no closed class derives from |
| VGT0005 | Error | A `[RowSource]` member that is missing or returns the wrong shape |
| VGT0006 | Warning | An attribute that cannot be materialised, so extension points will not see it, with the reason |
| VGT0007 | Error | The referenced `VerificationGlue` has a different version from `VerificationGlue.Tests` |
| VGT0008 | Error | A test with `[Mock]` parameters or other overrides under a shared container whose bootstrap does not implement `ISupportsChildOverrides` |
| VGT0009 | Error | A test's container that cannot be wired, such as `[Container<string>]` |
| VGT0010 | Error | A test's container that can be wired more than one way, such as a `T` that is both a bootstrap and a module |
| VGT0011 | Warning | A DependencyModules.Testing attribute that the test's container does not apply, under `[ServiceCollection]` or with a DependencyModules.Testing older than 1.8.0 |
| VGT0012 | Warning | A `VerificationGlue.Mocks.MockAttribute` on a parameter that the runner does not supply, which is a parameter of neither a `[VerifyTest]` method nor the constructor of its class |
| VGT0013 | Error | A `[SkipWhen<T>]` whose `T` does not fit the shape the generated code calls, with the reason |
| VGT0024 | Warning | An attribute whose class implements `ITestAttribute` and whose written name does not end in `Test`, so the generator does not discover its method |
| VGT0025 | Error | A `[BenchmarkTest<T>]` whose `BenchmarkResult` parameter or filter string names no `[Benchmark]` method of `T` that the run holds |
| VGT0026 | Warning | A `[RowSource]` without `DeterministicReplay` whose rows hold a value that gives no test ID, such as a class, a `Guid` or an array |
| VGT1001 | Error, under `dotnet test` only | `global.json` lacks the MTP test runner setting |

## Versioning

- Each MTP major gets a VerificationGlue major. The previous major stays on a `release/N.x` branch that receives fixes.
- `VerificationGlue.Tests` and `VerificationGlue.Tests.DependencyInjection` target net10.0 and net8.0, and on net8.0 they use the `net8.0` asset of MTP 2.5.3. MTP 3 drops the net8 and net9 assets, so on MTP 3 they would use its `netstandard2.0` asset. `VerificationGlue.Tests.AspNetCore` targets both too, with TestHost 10.0.0 on net10.0 and 8.0.0 on net8.0.
- `VerificationGlue.Tests` builds against MTP 2.5.3 from nuget.org. From Phase 1 until 2026-12-07 it built against the MTP 3 previews. Its first public release is 1.0.0 on MTP 2.5, and 2.0.0 ships when MTP 3 is stable. Until 1.0.0 `VerificationGlue.Tests` ships previews only.
- `VerificationGlue`, `VerificationGlue.Mocks` and `VerificationGlue.Tests` share one version number, because the test generator depends on `Mock.Of<T>()` and on the `VerificationGlue` types it names.
- One version number alone does not stop a restore from pairing different versions. `VerificationGlue.Tests` therefore depends on exact versions of the other two, and VGT0007 reports a referenced `VerificationGlue` of a different version.
- A major caused by MTP does not break the public surface of `VerificationGlue` or `VerificationGlue.Mocks`. The north star states the rule and the CI check.

## Documentation

This package owns these pages. The rules for producing and checking them are in the north star.

- README and `docs/guide/getting-started-tests.md`, including the `global.json` line and the IDE setup for Visual Studio, Rider and VS Code.
- Guides: "Containers and scopes", "Parameters and where they come from", "Data rows", "Scheduling groups and resources", "Running under Native AOT", "CI setup with TRX and retries".
- `docs/guide/extending.md`, covering every extension interface.
- Migration guides from xunit, NUnit and `DependencyModules.xUnit`, as paired samples that both compile. The xunit guide ships with the first release. The `DependencyModules.xUnit` guide ships with Phase 4. The NUnit guide follows the first release.
- `docs/diagnostics/VGT0001.md` to `VGT0013.md` and `VGT1001.md`.
- "Skip a test" (`docs/guide/skip-a-test.md`), with `samples/TestsSkipping`.
- A generated-code page showing a test class's registration file.
- A lifecycle page built around the scope diagram, with a sample that logs every step.

## Delivery

Phases 1 and 2 ship as previews. Phases 1 to 3 together are the first public release, 1.0.0. Phase 4 follows it. The release map for all three packages is in the north star.

### Phase 0: IDE discovery spike

When done, we know that a generated MTP framework shows tests with source navigation in Visual Studio, Rider and VS Code.

Needs: the runner spike committed under `spikes/`, which is the first action of "Repository foundation" in the north star. It shares its IDE setup with the debugging spike in `verification-glue.md` Phase 0.

- [ ] Write down the fallback for each IDE before the spike runs: what the docs promise for that IDE if discovery, run, debug or navigation fails there.
- [ ] Run the adapter on MTP 2.5.3 as well as on the MTP 3 preview, so a failure can be attributed to the preview or to a generated framework.
- [ ] Run the adapter on pinned .NET 10 SDK, MTP, IDE and IDE-plugin versions; record discovery, UID-filtered execution, navigation and debugging per IDE in `docs/research/ide-report.md`, alongside the assertion debugging spike.
- [ ] Publish and execute the same stack under Native AOT with no trim or AOT warnings.
- [ ] Record supported limitations and fallback behavior in that report before making release promises.
- [x] Decide the tier 3 default. The gate kept tier 3 opt-in until every advertised IDE passed breakpoint binding and stepping and a user-approved cold-build budget passed at 100,000 calls. On 2026-12-02 the owner made tier 3 on by default without those results, with `-p:VerificationGlueRewrite=false` as the debugging fallback in Visual Studio and VS Code. On 2026-12-04 the owner removed tier 3 and the property.

### Phase 1: run tests

When done, a user marks methods `[VerifyTest]`, runs `dotnet test`, filters by UID, gets TRX, and publishes the test project with Native AOT.

Needs: Phase 0, and "Repository foundation" in the north star.

- [x] Runtime adapter for discovery and execution, first built against the MTP 3 preview 3.0.0-preview.26566.9, the version Phase 0 checked. It pins MTP 2.5.3 since 2026-12-07. It runs the selected tests one at a time until Phase 3 adds schedule groups. The MTP 3 preview has no cancelled state, and MTP 2.5.3 marks `CancelledTestNodeStateProperty` obsolete, so a cancelled test is reported as an error.
- [x] Generator for registration, UIDs and attribute materialisation, built on CSharpAuthor. `CancellationToken` and `TestContext` are the built-in parameters; any other parameter fails its test until Phase 2.
- [x] The props and targets, including VGT1001, with acceptance cases: build, run and AOT publish succeed without the `global.json` setting, and `dotnet test` without it prints the guidance on the chosen MTP stack. `eng/pack-and-consume.sh` runs these on `samples/PackageConsumer`.
- [x] Exact-version dependencies on `VerificationGlue` and `VerificationGlue.Mocks`, and VGT0007.
- [x] Calls to `__Verified` through `WillRewrite`. Removed with tier 3 on 2026-12-04, and the registration calls the test method.
- [x] Analyzers VGT0001 and VGT0004, and VGT0006 for the attributes the registration leaves out.
- [x] A Native AOT test project in CI, with startup time recorded in the job summary.
- [x] Pages: README, `docs/guide/getting-started-tests.md`, the guide "Running under Native AOT" (`docs/guide/run-tests-under-native-aot.md`), `docs/diagnostics/VGT0001.md`, `VGT0004.md`, `VGT0006.md`, `VGT0007.md` and `VGT1001.md`, and the generated-code page (`docs/guide/generated/test-registrations.md`).

### Phase 2: scopes and containers

When done, tests take services and mocks as parameters from a per-test container that is disposed when the test ends.

Needs: Phase 1. `Check` failures need `Check` and `VerifyScope` from `verification-glue.md` Phase 2. `[Mock]` parameters need `Mock.Of<T>()` from `mocks.md` Phase 1.

- [x] Assembly, class and test scopes with the order above. The runner reads the narrowest `[Container<T>]`, the `[Use<T>]` middleware, and the attributes that implement `ITestScopeListener` or `ITestParameterProvider` from each scope's materialised attributes, so the generator emits no container binding. A class or assembly scope is published as a node of its own only when its disposal fails; a scope that fails to be created fails each of its tests with the scope named in the message.
- [x] `ITestContainerBootstrap`, `ITestContainer`, `[Container<T>]` with test, class and assembly scope.
- [x] `ISupportsChildOverrides`, VGT0008, and the same check before each test is invoked.
- [x] Parameter resolution order and its failure message. The runner uses the accessible constructor with the most parameters.
- [x] `[Mock]` parameters through `Mock.Of<T>()` and overrides. Parameters of the same type and key share one mock within a test.
- [x] Middleware, scope listeners and test output during container build. `[Use<T>]` needs `T : new()`. Output reaches TRX through `TrxMessagesProperty`, because the MTP 3 preview's TRX report ignores `StandardOutputProperty`. Whether the MTP 2.5.3 TRX report reads it has not been checked.
- [x] `Check` failures reported per test.
- [x] Lifecycle acceptance cases: exactly-once disposal for container-owned and runner-owned instances; cancellation during setup; invocation plus multiple cleanup and `Check` failures with all failures retained; lazy attribute-construction failure attributed to its owner while unrelated tests run; fresh per-attempt state and cleanup on retries. `test/VerificationGlue.Tests.Specs/LifecycleSpecs.cs` runs them, the retries with `Microsoft.Testing.Extensions.Retry`.
- [x] Pages: the guides "Containers and scopes" (`docs/guide/containers-and-scopes.md`) and "Parameters and where they come from" (`docs/guide/test-parameters.md`), the lifecycle page (`docs/guide/test-lifecycle.md`), `docs/diagnostics/VGT0008.md`, and the sections of `docs/guide/extending.md` for containers, parameter providers, middleware and scope listeners.

### Phase 3: data, naming and scheduling

When done, data-driven tests get a result and a container per row, names are pluggable, and tests are scheduled by group.

Needs: Phase 2. Nothing new from the other packages.

- [x] `[Row]`, `[RowSource]`, `ITestDataSource`, and analyzers VGT0002 and VGT0005. A row's values go to the method's first parameters, and the rest resolve as usual. A method with runtime sources registers one descriptor that `TestFramework.CreateTestSessionAsync` expands into its rows in every process. `[RowSource(DeterministicReplay = true)]` and `ITestDataSource.DeterministicReplay` declare deterministic replay. A `TestRow.Key` takes precedence over a value identity. A source that fails is published as an error node under the method UID, in discovery and in a run, and a filter on any of the method's row UIDs selects it.
- [x] `ITestNameFormatter` and the default format.
- [x] Schedule groups, resources, `[RunAfter]`, VGT0003 and `ITestScheduler`. The generator writes each test's group, limit, `[RunAfter]` groups and `[Resource]` keys into its descriptor. A test with no `[ScheduleGroup]` is in `default` with the processor count as its limit. A group declared with different limits takes the smallest, and its `[RunAfter]` groups are the union over its classes. `DefaultTestScheduler` is public, so a custom scheduler can pass its share of the tests to it. `[Scheduler<T>]` needs `T : new()`. A test the scheduler does not run is reported as skipped. `test/VerificationGlue.Tests.Specs/SchedulingSpecs.cs` and `SchedulerSpecs.cs` check them, and the Phase 2 lifecycle cases pass with tests running in parallel.
- [x] `--vg-filter` and `[Trait]`. The option takes terms `name:`, `trait:` and `group:` joined by `&` and `|`, with `!` and `*`. An expression that does not parse fails the run with exit code 5 before any test runs. A test runs only when it matches both `--vg-filter` and the request's UID filter, so a retry stays inside the selection. The generator writes the `[Trait]` names and values of the class and the method into the descriptor, with each `[Category(name)]` as the trait `Category=name`, and each test node carries them as `TestMetadataProperty`. `test/VerificationGlue.Tests.Specs/FilterSpecs.cs` and `CiSampleSpecs.cs` check them.
- [x] `--filter` with the VSTest filter syntax (ipjohnson/VerificationGlue#222). A condition is `FullyQualifiedName`, `Name`, `DisplayName` or a trait name, an operator `=`, `!=`, `~` or `!~`, and a value. A value alone means `FullyQualifiedName~value`. `&` applies before `|`, parentheses group, and `\` escapes. Property names and values are compared without case, and any other property reads a trait, as in xunit.v3.mtp-v2 4.0.3. Unlike xunit.v3, `Name` is the method name, and an expression that does not parse exits 5 with a message before any test runs instead of running no test. An expression that selects no test exits 8, as xunit.v3 does. A test runs only when it matches `--filter`, `--vg-filter` and the request's UID filter. `test/VerificationGlue.Tests.Specs/VsTestFilterSpecs.cs`, `CiSampleSpecs.cs` and `MixedSolutionFilterSpecs.cs` check them, the last on a solution of `samples/MigrateFromXunit/Before` and `After`.
- [x] A runtime skip with `Skip.When`, `Skip.Unless` and `Skip.Test` (ipjohnson/VerificationGlue#182). "Scopes" describes how the runner reports it. `test/VerificationGlue.Tests.Specs/SkipSpecs.cs` checks each path against `test/VerificationGlue.Tests.Fixture/SkipTests.cs`. 
- [x] `[Skip]`, `[SkipWhen<T>]`, `[SkipWhen<Not<T>>]`, `ISkipCondition`, `IAsyncSkipCondition`, `Skip.When<T>` and `Skip.Unless<T>` with their async forms, the shipped conditions `OnWindows`, `OnLinux`, `OnMacOS`, `NativeAot` and `EnvironmentVariableCondition`, and VGT0013 (ipjohnson/VerificationGlue#182). `test/VerificationGlue.Tests.Generator.Specs/SkipConditionSpecs.cs` checks each shape and each VGT0013 reason, and `test/VerificationGlue.Tests.Specs/SkipWhenSpecs.cs` checks the runner against `test/VerificationGlue.Tests.Fixture/SkipWhenTests.cs`.
- [x] Skip conditions that take services from the test's container, asked at `SkipConditionLevel.Services` (ipjohnson/VerificationGlue#182). `test/VerificationGlue.Tests.Generator.Specs/SkipConditionServiceSpecs.cs` checks each shape, the level, the kept container, disposal and the VGT0013 reasons, and `SkipWhenSpecs.cs` checks `ServiceConditionTests` and `ClassServiceConditionTests` in the fixture.
- [x] Gate data-row UID filtering and fresh-process retry support on cases for inserted/reordered literal rows, reordered keyed runtime sources, reordered sources of primitive values, throwing and empty sources, duplicate runtime keys, and explicit deterministic index replay; each retry must execute the intended row and invalid sources must fail rather than select different data. `test/VerificationGlue.Tests.Specs/RowSourceSpecs.cs` runs them with `Microsoft.Testing.Extensions.Retry`, and `test/VerificationGlue.Tests.Generator.Specs/RowSpecs.cs` and `RowSourceSpecs.cs` check the IDs.
- [x] Pages: the guides "Data rows", "Scheduling groups and resources" and "CI setup with TRX and retries", `docs/diagnostics/VGT0002.md`, `VGT0003.md` and `VGT0005.md`, the sections of `docs/guide/extending.md` for data sources, name formatters and schedulers, the migration guide from xunit (`docs/guide/migrate-from-xunit.md`, with `samples/MigrateFromXunit`), and `llms.txt` (`src/VerificationGlue.Tests/llms.txt`, which the root `llms.txt` links).
- [x] The `.Specs` projects run on `VerificationGlue.Tests`, except `test/VerificationGlue.Tests.Specs`, which stays on xunit v3. `test/Directory.Build.props` picks the runner. CI runs the conformance suites `VerificationGlue.Specs`, `VerificationGlue.Generator.Specs`, `VerificationGlue.Mocks.Specs`, `VerificationGlue.Mocks.Generator.Specs`, `NSubstituteComparison.Specs` and `FluentAssertionsComparison.Specs` a second time on xunit v3, through `test/XunitShim.cs`.

### Phase 4: DependencyModules

When done, a DependencyModules user moves a test from `[ModuleTest]` on xunit to `[VerifyTest]` by changing the attribute and the packages. The test keeps its module attributes, its `[Mock]` parameters and its DependencyModules.Testing attributes, and needs no `[ServiceCollection]`.

Needs: Phase 2 and `mocks.md` Phase 1. "DependencyModules modules" under "Containers" describes the design. The Runtime mode needs only DependencyModules.Runtime. The Testing mode needs `ModuleTestComposition` from DependencyModules.Testing 1.8.0, which steps 1 to 4 of `docs/design/verificationglue.md` in ipjohnson/DependencyModules added.

- [x] `VerificationGlue.Tests.DependencyInjection` with `[ServiceCollection]` and `[ServiceCollection<T>]`.
- [x] The Tests generator writes an attribute that another generator produces from its syntax, so a module declared in the test project reaches the container.
- [x] A module attribute on the assembly, a class or a method adds the module's services, from a referenced project and from the test project. `[ServiceCollection<T>]` names a module, and a `[Mock]` parameter reaches the module's services. `samples/TestsDependencyModules` runs each case, and `samples/ModulesConsumer` runs them under Native AOT.
- [x] Pages: `docs/guide/service-collection.md` and `docs/diagnostics/VGD0001.md`.
- [x] A module attribute alone gives a test a module container, with its `[Mock]` parameters and the environment of the narrowest `IModuleEnvironmentProvider`. `[Container<T>]` names a module. `[ServiceCollection]` builds the same container. VGT0009 and VGT0010 (ipjohnson/VerificationGlue#206).
- [x] DependencyModules.Testing's `[Mock]` is a VerificationGlue mock (ipjohnson/VerificationGlue#206).
- [x] The alias for CS0104 on `[Mock]` (ipjohnson/VerificationGlue#196).
- [x] The Testing mode: DependencyModules.Testing attributes such as `[TestExport]` through `ModuleTestComposition`, shared module scopes with `[Shared]`, `CurrentTest`, and VGT0011 (ipjohnson/VerificationGlue#195).
- [x] Pages: `docs/guide/dependency-modules.md`, the migration guide from `DependencyModules.xUnit` (`docs/guide/migrate-from-dependencymodules-xunit.md`, with `samples/MigrateFromDependencyModulesXunit`), and `docs/diagnostics/VGT0009.md`, `VGT0010.md` and `VGT0011.md` (ipjohnson/VerificationGlue#207).

### Phase 5: compact registration

When done, a test project compiles one `case` and one object creation for each test and each row in place of a descriptor with five lambdas, and every test keeps its ID, display name, settings and outcome. "Compact registration" describes the design.

Needs: Phases 1 to 4.

- [x] `TestClassInfo`, `TestMethodInfo`, `TestParameterInfo`, `TestSettings`, `TestSchedule`, `TestAttempts`, `TestRowInfo`, `TestClassRowInfo`, `TestClassHooks` and `TestRegistry.AddClass`, with the runtime that builds each `TestDescriptor` from them. The old shape keeps working. `test/VerificationGlue.Tests.Generator.Specs/CompactRegistrationSpecs.cs` registers classes by hand. The internal attempt rules moved from `TestAttempts` to `AttemptResults` to free the name.
- [x] The compact emitter behind `VerificationGlueRegistration=Compact`, and the spec that compares every descriptor field and every outcome with the old shape. This step covers tests without rows and the settings of `TestSettings`, `TestSchedule` and `TestAttempts`. Until the data sources step, `TestEmitter.CanEmitCompact` sent a class with any feature of a later step to the old shape. Class and method attributes use the `ClassAttributes` and `MethodAttributes` hooks already, because every test has `[VerifyTest]`. `test/VerificationGlue.Tests.Generator.Specs/CompactEmitterSpecs.cs` compares the shapes on its own test classes.
- [x] `test/VerificationGlue.Tests.Generator.Specs/ShapeComparisonSpecs.cs`, the spec that "How the change is checked" describes. It compiles the test sources of each sample and fixture project in `ShapeProject.All` against the assemblies the project's build references, and loads each shape in a load context of its own. The spec fails when the compact shape writes any class as descriptors. Until the data sources step, its `KnownDifferences` listed each class that the compact shape still wrote as descriptors, and each step removed the entries of its features. `ShapeProject.Excluded` leaves out two projects with a reason each. `test/VerificationGlue.Tests.AspNetCore.SharedMock` builds with VGT0008 on purpose. `test/ColdBuild` is a benchmark whose `[VerifyTest]` methods are in the text of the projects it writes. `Compares_every_sample_and_fixture_project` fails when a project in samples or test, other than a .Specs project in test, has `[VerifyTest]` methods and is neither compared nor excluded. A project in the folder of an excluded project, such as a suite folder in `test/ColdBuild/Suites`, is excluded with it.
- [x] Rows, `[Values]`, class rows, generic methods and inherited tests. Each row and class row is a `TestRowInfo` or `TestClassRowInfo` with its ID segment, display name, skip reason and traits, and its values are C# in a `row switch` of `RowValues` or `ClassRowValues`. Each closed form of a generic method is a `TestMethodInfo` with its own `Invoke` case. An inherited test is called through the type that declares it. A method whose rows are all invalid, and every method of a class whose class rows are all invalid, is left out of `methods`, because the runtime registers a method without rows once.
- [x] Mocks, fakes, constructed parameters, user attributes, name formatters and method lookups. `CreateMock`, `CreateFake` and `Construct` have one arm for each parameter in a `(method, position) switch`, and a constructor parameter uses `TestClassHooks.Constructor`. `Construct` passes `context.Parameters[position]` or `context.ConstructorParameters[position]` to `TestRuntime.Dependency`, which is the parameter that the runner resolves. `ParameterAttributes`, `FormatName` and `Method` are written only for a class that needs them. Discovery writes a method lookup only with a container, so a class with a lookup is written compact once containers are.
- [x] Containers and skip conditions. The container binding, `takesNoContainer` and the skip conditions are in the shared `TestSettings`, so the methods of a class with the same container and conditions share one field. The settings key leaves out where a skip condition is reported. `CompactEmitterSpecs` compares the shapes for bootstrap containers, an explicit bootstrap, a class scope, each `SkipConditionLevel`, `Not<T>`, an invalid condition, a row skip, and the DependencyModules tests of `DependencyModulesSpecs` and `DependencyModulesTestingSpecs` in the Testing and Runtime modes.
- [x] Data sources, `WriteState`, and the copied using directives for types that another generator writes. A method with `[RowSource]` or an `ITestDataSource` attribute has `hasDataSources: true` and an arm in the `DataSources` switch, which calls `TestDataSources.With` as the old shape's lambda did. A method whose row sources are all invalid and that has no other source or valid row is left out of `methods`. A class that is not partial and has state sets `writesState: true`, and its `WriteState` calls the class's `ClassState_` helper. A class with a parameter type that another generator writes copies the extern aliases, using directives and namespace declarations of the file, as the old shape does, and writes `new Hooks()` because the file-local `Hooks` is then in the test file's namespace. The compact shape now writes every class, so `TestEmitter.CanEmitCompact` is removed and `ShapeComparisonSpecs` has no known differences. `CompactEmitterSpecs` compares the IDs, rows, outcomes and written state of row sources of each kind, keyed and failing data sources, a source under class rows, and the generated-type inputs of `GeneratedTypeParameterSpecs` with an extern alias, the global namespace and a user type named `Hooks`.
- [x] The shape sweep. `test/VerificationGlue.Tests.Generator.Specs/ShapeSweepSpecs.cs` compiles 32 classes with 800 test methods with each shape, and writes one line for each combination it tried. Each combination compiles with no warning under the compact shape, with its `#pragma warning disable` removed and the analyzers of the test generator run, and registers and runs its tests as the descriptor shape does. The sweep found that a null attribute argument of a reference type was written `(string)null`, which is CS8600 under nullable references, and `AttributeMaterializer` now writes `(string?)null`. [tests-shape-sweep.md](tests-shape-sweep.md) gives the combinations and the results.
- [x] The `test/ColdBuild` configuration. `--registration` builds the default run's tests with `[VerifyTest]` from the package, with registration off and with each value of `VerificationGlueRegistration`, and times `--list-tests` on each build. It fails when a build does not call the `TestRegistry` method of its shape or does not list every test, and when a build or a discovery runs over its time limit. `docs/research/verify-build-cost.md` section 6 has its figures, and CI does not run it. `test/ColdBuild.Specs/RegistrationSpecs.cs` checks the report, the checks and the time limit.
- [x] The budget for the CPU time that registration adds. On 2026-12-08 the owner set it at 8 CPU seconds for a `test/ColdBuild --registration` assembly of 3,334 tests. The compact shape added 5.3 in the run of that day, so it meets the budget. CI does not run `--registration`, so the budget is checked by hand against its report.
- [x] `Compact` as the default. A build without `VerificationGlueRegistration`, or with any value other than `Descriptors`, writes the compact shape. `docs/guide/generated/test-registrations.md`, the snapshots of `GeneratedCodeSpecs` and "Generated code" above show it. `CompactEmitterSpecs` compares the compact shape with `VerificationGlueRegistration=Descriptors`, and `Writes_the_compact_shape_without_the_property` checks the default.
- [x] The old emitter, the property and the public constructors are removed. The generator writes only the compact shape, and `TestEmitter.EmitCompact` is now `TestEmitter.Emit`. `VerificationGlue.Tests.props` no longer makes `VerificationGlueRegistration` visible to the compiler. The constructors of `TestDescriptor` and `TestParameter` are internal, and `TestRegistry.Add`, which only the old shape called, is removed. `ShapeComparisonSpecs` is now `ProjectRegistrationSpecs`, which compiles each project in `ShapeProject.All` and reads every field of each descriptor, and its `Compares_every_sample_and_fixture_project` is now `Compiles_every_sample_and_fixture_project`. `CompactEmitterSpecs` checks the IDs, settings and outcomes of the compact shape with the values it expects. `ShapeSweepSpecs` checks that each combination compiles with no warning, registers its tests, and that each test writes its display name, its attributes and its arguments. `test/ColdBuild --registration` builds without and with the registration generator.

## Risks and open questions

- MTP has shipped a breaking major about once a year. The narrow surface and the release branches limit the cost.
- IDE support for a new MTP framework is untested. Phase 0 answers this.
- `[RowSource]` returning `object[]` and containers that use reflection limit what Native AOT can do. Generic test methods and classes run under Native AOT only in the closed forms the build can see: a method closed by its `[Row]` values, and a class closed by a derived class. Microsoft.Extensions.DependencyInjection works under AOT but is not reflection-free.
- F# and VB get no generator, so they cannot use `VerificationGlue.Tests`.
- Attribute constructors can have side effects or throw. Materialise them lazily inside their owning test or scope failure boundary and retain those failures in the result; never run user attribute constructors in module registration.
- The budget for the CPU time that compact registration adds to a `test/ColdBuild` assembly of 3,334 tests is 8 CPU seconds, which the owner set on 2026-12-08. On that day, registration added 11.9 CPU seconds in the descriptors shape and 5.3 in the compact shape, to a build of 33.9 without it. `docs/research/verify-build-cost.md` section 6 has the figures. The runs of each build spread over about 3 seconds, and CI does not run `--registration`, so a change to the compact shape can go over the budget without a failing check.
- Compact registration moves work from the build to discovery, which now creates each descriptor from the data. The compact shape must not be slower. On 2026-12-08, `--list-tests` on 10,000 tests took a median of 1.17 seconds with the compact shape and 4.18 with the descriptors shape.
