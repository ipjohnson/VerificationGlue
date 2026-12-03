# Getting started with mocks

At the end of this page you can create a mock with `Mock.Of<T>()`, set up its members and check its calls in xunit, NUnit, MSTest or TUnit. You can also pass mocks to test parameters marked `[Mock]` in each of those frameworks.

The mocks are generated at build time, so they work under Native AOT and trimming. The package is a preview, released as 0.x.

## Install

The package supports projects that target `net10.0` or `net8.0`. Build either one with the .NET 10 SDK, version 10.0.403 or a later patch. A `net8.0` project then runs on the .NET 8 runtime and compiles with C# 12. The .NET 8 SDK cannot build it, because the package's generator needs the Roslyn 4.14 compiler.

Add the `VerificationGlue.Mocks` package to the test project:

<!-- snippet: install-verificationglue-mocks -->
<a id='snippet-install-verificationglue-mocks'></a>
```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Mocks" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```
<sup><a href='/samples/MocksAot/MocksAot.csproj#L16-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-install-verificationglue-mocks' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The sample sets `VerificationGlueVersion` to the version it tests. A project writes the version number there.

The package adds a source generator and needs no other setup. Its `buildTransitive/VerificationGlue.Mocks.props` adds `VerificationGlue.Mocks.Generated` to `InterceptorsNamespaces`, which the generated code needs.

## Create a mock and set it up

`Mock.Of<T>()` returns a mock of the interface `T`. It also mocks a class, as [Mock a class](mock-a-class.md) shows, and a delegate, as [Mock a delegate](mock-a-delegate.md) shows. The generator writes the mock class when it sees the call, so there is nothing to register. Set up a member by calling it and then `Returns`, and check a call with `Received`:

<!-- snippet: mocks-in-xunit -->
<a id='snippet-mocks-in-xunit'></a>
```cs
[Fact]
public void Quote_adds_the_prices()
{
    var prices = Mock.Of<IPriceList>();
    prices.PriceOf("apple").Returns(3);
    prices.PriceOf("pear").Returns(4);

    var total = new Quote(prices).Total("apple", "pear");

    Assert.Equal(7, total);
    prices.Received(2).PriceOf(Arg.Any<string>());
}
```
<sup><a href='/samples/MocksInXunit/InvoiceTests.cs#L9-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An unconfigured member returns an empty string for `string`, a completed task for `Task` and `ValueTask`, and a mock for an interface outside the `System` namespaces, up to the [recursion depth](recursive-mocks.md). It returns `default` for the rest.

An unconfigured member that returns an array, a collection or an `IAsyncEnumerable<T>` returns an empty one, so code that loops over the result runs with no setup. This covers one-dimensional arrays, `IEnumerable<T>`, `IReadOnlyCollection<T>`, `IReadOnlyList<T>`, `ICollection<T>`, `IList<T>`, `List<T>`, `ISet<T>`, `IReadOnlySet<T>`, `HashSet<T>`, `IDictionary<TKey, TValue>`, `IReadOnlyDictionary<TKey, TValue>`, `Dictionary<TKey, TValue>` and `IAsyncEnumerable<T>`. A `Task<T>` or `ValueTask<T>` of one of these types holds an empty one. The same arguments return the same collection, so an item the code under test adds stays there. A member that returns by reference, and a multidimensional array, return `default`.

The setup above is the NSubstitute style. The package also generates a typed `Setup()` and `Calls()` surface for each mocked interface. [Choose a setup style](choose-a-setup-style.md) compares the two.

## Host frameworks

`Mock.Of<T>()` works the same in every test framework. A test parameter marked `[Mock]` needs a short hook that asks `MockRegistry.Create(Type)` for each mock. The package does not ship the hooks for xunit, NUnit, MSTest and TUnit. Copy the one for your framework into the test project. DependencyModules.xUnit and DependencyModules.NUnit are the exception. The generator writes their hook, as [DependencyModules.xUnit and DependencyModules.NUnit](#dependencymodulesxunit-and-dependencymodulesnunit) shows.

Each hook also runs the [unused setup check](#unused-setups) when the test ends, with one call to `UnusedSetups.Check`.

Each hook calls `RuntimeHelpers.RunModuleConstructor` first. The generated mocks register themselves in a module initializer, and a framework can ask for data before any code in the test assembly has run.

The hooks read the test method's parameters through reflection. Under Native AOT, use `Mock.Of<T>()` instead.

### xunit

The test in [Create a mock and set it up](#create-a-mock-and-set-it-up) is an xunit v3 test. The hook is a `DataAttribute`. It is also an `IBeforeAfterTestAttribute`, whose `After` runs the check:

<!-- snippet: mocks-hook-xunit -->
<a id='snippet-mocks-hook-xunit'></a>
```cs
/// <summary>Passes a generated mock to each parameter marked [Mock], and fails the test when one of their setups went unused.</summary>
public sealed class MockDataAttribute : DataAttribute, IBeforeAfterTestAttribute
{
    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(MethodInfo testMethod, DisposalTracker disposalTracker)
    {
        RuntimeHelpers.RunModuleConstructor(testMethod.Module.ModuleHandle);
        var arguments = testMethod.GetParameters()
            .Select(parameter => parameter.IsDefined(typeof(MockAttribute)) ? MockRegistry.Create(parameter.ParameterType) : null)
            .ToArray();
        return new([new TheoryDataRow(arguments)]);
    }

    public override bool SupportsDiscoveryEnumeration() => false;

    public void Before(MethodInfo methodUnderTest, IXunitTest test)
    {
    }

    public void After(MethodInfo methodUnderTest, IXunitTest test) =>
        UnusedSetups.Check(methodUnderTest, test.TestMethodArguments);
}
```
<sup><a href='/samples/MocksInXunit/MockDataAttribute.cs#L10-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-hook-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: mocks-parameter-in-xunit -->
<a id='snippet-mocks-parameter-in-xunit'></a>
```cs
[Theory, MockData]
public void Bill_with_mock_parameters([Mock] IPriceList prices, [Mock] IReceipts receipts)
{
    prices.Setup().PriceOf(Arg<string>.Any()).Returns(5);

    var total = new Invoice(prices, receipts).Bill("ana", "apple", "pear");

    Assert.Equal(10, total);
    Assert.True(receipts.Calls().Send("ana", 10) == 1);
}
```
<sup><a href='/samples/MocksInXunit/InvoiceTests.cs#L24-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-parameter-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### NUnit

<!-- snippet: mocks-in-nunit -->
<a id='snippet-mocks-in-nunit'></a>
```cs
[Test]
public void Quote_adds_the_prices()
{
    var prices = Mock.Of<IPriceList>();
    prices.PriceOf("apple").Returns(3);
    prices.PriceOf("pear").Returns(4);

    var total = new Quote(prices).Total("apple", "pear");

    Assert.That(total, Is.EqualTo(7));
    prices.Received(2).PriceOf(Arg.Any<string>());
}
```
<sup><a href='/samples/MocksInNUnit/InvoiceTests.cs#L9-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-nunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

NUnit asks each parameter attribute for its values, so the hook is the project's own `[Mock]` attribute. A parameter attribute cannot run code after the test, so the check is an `ITestAction` that the assembly applies:

<!-- snippet: mocks-hook-nunit -->
<a id='snippet-mocks-hook-nunit'></a>
```cs
[assembly: MocksInNUnit.UnusedSetupCheck]

namespace MocksInNUnit;

/// <summary>Passes a generated mock to the parameter it marks.</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class MockAttribute : Attribute, IParameterDataSource
{
    public IEnumerable GetData(IParameterInfo parameter)
    {
        RuntimeHelpers.RunModuleConstructor(parameter.ParameterInfo.Member.Module.ModuleHandle);
        yield return MockRegistry.Create(parameter.ParameterType);
    }
}

/// <summary>Fails a test that passed when a setup on one of its mock parameters went unused.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class UnusedSetupCheckAttribute : Attribute, ITestAction
{
    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test)
    {
    }

    public void AfterTest(ITest test)
    {
        if (test.Method is { } method && TestContext.CurrentContext.Result.Outcome.Status != TestStatus.Failed)
        {
            UnusedSetups.Check(method.MethodInfo, test.Arguments);
        }
    }
}
```
<sup><a href='/samples/MocksInNUnit/MockAttribute.cs#L7-L41' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-hook-nunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The generator makes mocks for the parameters that `VerificationGlue.Mocks.MockAttribute` marks. Add the full name of the hook's attribute to the `VerificationGlueMockAttribute` item, so the generator makes mocks for its parameters too:

<!-- snippet: mocks-hook-nunit-item -->
<a id='snippet-mocks-hook-nunit-item'></a>
```csproj
<ItemGroup>
  <VerificationGlueMockAttribute Include="MocksInNUnit.MockAttribute" />
</ItemGroup>
```
<sup><a href='/samples/MocksInNUnit/MocksInNUnit.csproj#L12-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-hook-nunit-item' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

DependencyModules.Testing's `[Mock]` needs no item. The generator always reads `DependencyModules.Testing.Attributes.MockAttribute`.

<!-- snippet: mocks-parameter-in-nunit -->
<a id='snippet-mocks-parameter-in-nunit'></a>
```cs
[Test]
public void Bill_with_mock_parameters([Mock] IPriceList prices, [Mock] IReceipts receipts)
{
    prices.Setup().PriceOf(Arg<string>.Any()).Returns(5);

    var total = new Invoice(prices, receipts).Bill("ana", "apple", "pear");

    Assert.That(total, Is.EqualTo(10));
    Assert.That(receipts.Calls().Send("ana", 10) == 1);
}
```
<sup><a href='/samples/MocksInNUnit/InvoiceTests.cs#L24-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-parameter-in-nunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### MSTest

<!-- snippet: mocks-in-mstest -->
<a id='snippet-mocks-in-mstest'></a>
```cs
[TestMethod]
public void Quote_adds_the_prices()
{
    var prices = Mock.Of<IPriceList>();
    prices.PriceOf("apple").Returns(3);
    prices.PriceOf("pear").Returns(4);

    var total = new Quote(prices).Total("apple", "pear");

    Assert.AreEqual(7, total);
    prices.Received(2).PriceOf(Arg.Any<string>());
}
```
<sup><a href='/samples/MocksInMSTest/InvoiceTests.cs#L10-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-mstest' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The hook is an `ITestDataSource`. A data source cannot run code after the test, so the check is in `[MockTestMethod]`, a `[TestMethod]` that a test with `[Mock]` parameters uses instead:

<!-- snippet: mocks-hook-mstest -->
<a id='snippet-mocks-hook-mstest'></a>
```cs
/// <summary>Passes a generated mock to each parameter marked [Mock].</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MockDataAttribute : Attribute, ITestDataSource
{
    public IEnumerable<object?[]> GetData(MethodInfo methodInfo)
    {
        RuntimeHelpers.RunModuleConstructor(methodInfo.Module.ModuleHandle);
        yield return methodInfo.GetParameters()
            .Select(parameter => parameter.IsDefined(typeof(MockAttribute)) ? MockRegistry.Create(parameter.ParameterType) : null)
            .ToArray();
    }

    public string? GetDisplayName(MethodInfo methodInfo, object?[]? data) => methodInfo.Name;
}

/// <summary>A [TestMethod] that fails a passing test when a setup on one of its mock parameters went unused.</summary>
public sealed class MockTestMethodAttribute([CallerFilePath] string callerFilePath = "", [CallerLineNumber] int callerLineNumber = -1)
    : TestMethodAttribute(callerFilePath, callerLineNumber)
{
    public override async Task<TestResult[]> ExecuteAsync(ITestMethod testMethod)
    {
        var results = await base.ExecuteAsync(testMethod);
        foreach (var result in results.Where(result => result.Outcome == UnitTestOutcome.Passed))
        {
            try
            {
                UnusedSetups.Check(testMethod.MethodInfo, testMethod.Arguments);
            }
            catch (UnusedSetupException failure)
            {
                result.Outcome = UnitTestOutcome.Failed;
                result.TestFailureException = failure;
            }
        }

        return results;
    }
}
```
<sup><a href='/samples/MocksInMSTest/MockDataAttribute.cs#L8-L47' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-hook-mstest' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: mocks-parameter-in-mstest -->
<a id='snippet-mocks-parameter-in-mstest'></a>
```cs
[MockTestMethod, MockData]
public void Bill_with_mock_parameters([Mock] IPriceList prices, [Mock] IReceipts receipts)
{
    prices.Setup().PriceOf(Arg<string>.Any()).Returns(5);

    var total = new Invoice(prices, receipts).Bill("ana", "apple", "pear");

    Assert.AreEqual(10, total);
    Assert.IsTrue(receipts.Calls().Send("ana", 10) == 1);
}
```
<sup><a href='/samples/MocksInMSTest/InvoiceTests.cs#L25-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-parameter-in-mstest' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### TUnit

<!-- snippet: mocks-in-tunit -->
<a id='snippet-mocks-in-tunit'></a>
```cs
[Test]
public async Task Quote_adds_the_prices()
{
    var prices = Mock.Of<IPriceList>();
    prices.PriceOf("apple").Returns(3);
    prices.PriceOf("pear").Returns(4);

    var total = new Quote(prices).Total("apple", "pear");

    await Assert.That(total).IsEqualTo(7);
    prices.Received(2).PriceOf(Arg.Any<string>());
}
```
<sup><a href='/samples/MocksInTUnit/InvoiceTests.cs#L8-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-tunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The hook is an `UntypedDataSourceGeneratorAttribute`. It passes a mock to every parameter of the test. It is also an `ITestEndEventReceiver`, whose `OnTestEnd` runs the check:

<!-- snippet: mocks-hook-tunit -->
<a id='snippet-mocks-hook-tunit'></a>
```cs
/// <summary>Passes a generated mock to each parameter of the test, and fails the test when one of their setups went unused.</summary>
public sealed class MockDataAttribute : UntypedDataSourceGeneratorAttribute, ITestEndEventReceiver
{
    protected override IEnumerable<Func<object?[]?>> GenerateDataSources(DataGeneratorMetadata dataGeneratorMetadata)
    {
        yield return () => dataGeneratorMetadata.MembersToGenerate
            .OfType<ParameterMetadata>()
            .Select(parameter => (object?)MockRegistry.Create(parameter.Type))
            .ToArray();
    }

    public ValueTask OnTestEnd(TestContext context)
    {
        var test = context.Metadata.TestDetails;
        if (context.Execution.Result?.State == TestState.Passed)
        {
            var parameterTypes = test.MethodMetadata.Parameters.Select(parameter => parameter.Type).ToArray();
            UnusedSetups.Check(test.MethodMetadata.Type.GetMethod(test.MethodName, parameterTypes)!, test.TestMethodArguments);
        }

        return default;
    }
}
```
<sup><a href='/samples/MocksInTUnit/MockDataAttribute.cs#L6-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-hook-tunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: mocks-parameter-in-tunit -->
<a id='snippet-mocks-parameter-in-tunit'></a>
```cs
[Test, MockData]
public async Task Bill_with_mock_parameters([Mock] IPriceList prices, [Mock] IReceipts receipts)
{
    prices.Setup().PriceOf(Arg<string>.Any()).Returns(5);

    var total = new Invoice(prices, receipts).Bill("ana", "apple", "pear");

    await Assert.That(total).IsEqualTo(10);
    await Assert.That(receipts.Calls().Send("ana", 10) == 1).IsTrue();
}
```
<sup><a href='/samples/MocksInTUnit/InvoiceTests.cs#L23-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-parameter-in-tunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### DependencyModules.xUnit and DependencyModules.NUnit

DependencyModules' runners build each test's container themselves. A `[Mock]` parameter from DependencyModules.Testing gets its mock from the `IMockSupportAttribute` in scope, such as DependencyModules.NSubstitute's `[NSubstituteSupport]`. When the project references DependencyModules.Testing, the VerificationGlue.Mocks generator writes `VerificationGlueMockSupportAttribute`, an `IMockSupportAttribute` over `MockRegistry.Create(Type)`. The project then needs no hook of its own. Besides VerificationGlue.Mocks, the sample references these packages:

<!-- snippet: mocks-in-dependency-modules-xunit-project -->
<a id='snippet-mocks-in-dependency-modules-xunit-project'></a>
```csproj
<ItemGroup>
  <PackageReference Include="xunit.v3" />
  <PackageReference Include="DependencyModules.xUnit4" />
</ItemGroup>
```
<sup><a href='/samples/MocksInDependencyModulesXunit/MocksInDependencyModulesXunit.csproj#L11-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-dependency-modules-xunit-project' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Apply the attribute to the assembly, a class or a method:

<!-- snippet: mocks-support-dependency-modules -->
<a id='snippet-mocks-support-dependency-modules'></a>
```cs
[assembly: VerificationGlueMockSupport]
```
<sup><a href='/samples/MocksInDependencyModulesXunit/OrderServiceTests.cs#L7-L9' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-support-dependency-modules' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `[Mock]` parameter then gets a generated mock, and the services of the module receive it:

<!-- snippet: mocks-in-dependency-modules-xunit -->
<a id='snippet-mocks-in-dependency-modules-xunit'></a>
```cs
[ModuleTest(typeof(SutModule))]
public void Create_stamps_the_order_with_the_clock([Mock] IClock clock, OrderService sut)
{
    clock.Now.Returns(new DateTime(2026, 11, 30));

    Assert.Equal(new DateTime(2026, 11, 30), sut.Create(quantity: 1, price: 1).Created);
}
```
<sup><a href='/samples/MocksInDependencyModulesXunit/OrderServiceTests.cs#L15-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-mocks-in-dependency-modules-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`VerificationGlue.Mocks` and `DependencyModules.Testing.Attributes` both declare `MockAttribute`, so the sample binds `[Mock]` with `using MockAttribute = DependencyModules.Testing.Attributes.MockAttribute;`.

The generator writes a mock for each type named in a `[Mock]` parameter, in `Mock.Of<T>()` or in `[assembly: GenerateMock(typeof(T))]`. Add `[assembly: GenerateMock]` only for a type that the attribute is asked for and that none of these names. `MockRegistry.Create` fails with a message that names `[assembly: GenerateMock]` when no mock of the type was generated. The attribute is internal. A project that sees the attribute of a referenced project through `InternalsVisibleTo` uses that one, and the generator writes none.

### VerificationGlue.Tests

`VerificationGlue.Tests` supports `[Mock]` parameters without a hook. The runner creates each one with `Mock.Of<T>()` and registers it in the test's container, so the system under test receives the same mock. [Containers and scopes](containers-and-scopes.md) shows it. The runner runs the [unused setup check](#unused-setups) on those mocks when the test ends.

## Unused setups

When a test ends, a setup on one of its `[Mock]` parameters that no call matched fails the test. A setup is a `Returns`, `Throws`, `ThrowsAsync`, `When(...).Do`, an `Arg.Do` call, or a typed `Setup()` member with `Returns`, `Throws` or `Does`. Only a call made after the setup counts, and a `Received` check is not a call. A setup on a recursive mock that a `[Mock]` parameter returned is checked too. A mock from `Mock.Of<T>()` is not checked. The failure is an `UnusedSetupException` that lists each unused setup with its file and line:

```text
1 setup on the test's mocks matched no call:
  Billing_IPriceList_Mock.PriceOf(pear) at /src/Tests/InvoiceTests.cs:15
Remove the setup, call AllowUnused() on it, or add [AllowUnusedSetups] to the test, its class or its assembly.
```

The file and line come from the stack when the setup is made. They need the test assembly's symbols, which a test project has by default. In an optimized build the line can be one away from the setup. A test that already failed is not checked, so its own failure is the one it reports. The xunit hook is the exception, because `After` cannot tell whether the test failed.

To let one setup go unused, call `AllowUnused()` on it:

```cs
prices.PriceOf("pear").Returns(4).AllowUnused();
prices.Setup().PriceOf("kiwi").AllowUnused().Returns(1);
```

To turn the check off for a test, a class or an assembly, add `[AllowUnusedSetups]`. The attribute nearest the test wins, so `[AllowUnusedSetups(false)]` on a class turns the check back on below an assembly that turned it off:

```cs
[assembly: AllowUnusedSetups]

[AllowUnusedSetups(false)]
public class InvoiceTests
{
    [Test, MockData, AllowUnusedSetups]
    public void Bill_with_a_spare_price([Mock] IPriceList prices) => prices.PriceOf("pear").Returns(4);
}
```

A hook for another framework runs the check with `UnusedSetups.Check(testMethod, arguments)`. It ignores each argument that is not a generated mock. The overload that takes the attributes of the test's assembly, class and method, in that order, serves a framework that gives attributes instead of a `MethodInfo`.

## Native AOT

`samples/MocksAot` uses each part of the NSubstitute-style setup, the class mocks of [Mock a class](mock-a-class.md) and the delegate mocks of [Mock a delegate](mock-a-delegate.md) in a console program. `eng/pack-and-consume.sh` publishes it with Native AOT and warnings as errors against the packed package, and runs it. It then builds the same program for the JIT and runs it again.

## Next

- [Choose a setup style](choose-a-setup-style.md)
- [Arguments and matchers](arguments-and-matchers.md)
- [Mock async members](mock-async-members.md)
- [Recursive mocks](recursive-mocks.md)
- [Check the order of calls across mocks](check-the-order-of-calls.md)
- [Mock a class](mock-a-class.md)
- [Mock a delegate](mock-a-delegate.md)
- [Mock a type from a generic helper](mock-a-type-from-a-generic-helper.md)
- [Migrate from NSubstitute](migrate-from-nsubstitute.md) and [Known differences from NSubstitute](nsubstitute-differences.md)
- [Generated mocks](generated/mocks.md)
- Diagnostics: [VGM0001](../diagnostics/VGM0001.md), [VGM0002](../diagnostics/VGM0002.md), [VGM0003](../diagnostics/VGM0003.md), [VGM0004](../diagnostics/VGM0004.md), [VGM0005](../diagnostics/VGM0005.md) and [VGM0007](../diagnostics/VGM0007.md)
