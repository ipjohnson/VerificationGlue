# Run a test under a culture

At the end of this page you can run a test, a class or a whole test assembly under a culture such as `de-DE`, and know what the runner sets and restores.

`[Culture(name)]` sets `CultureInfo.CurrentCulture` and `CultureInfo.CurrentUICulture` for the tests it applies to. Without it, a test runs under the culture of the machine, so a test that formats a number or a date can pass on one machine and fail on another.

The code on this page is in `samples/TestsCulture`, which `dotnet test` runs with the solution.

## Set the culture of one test

Put `[Culture]` on the test method:

<!-- snippet: culture-on-a-method -->
<a id='snippet-culture-on-a-method'></a>
```cs
public partial class ReceiptTests
{
    [VerifyTest]
    public void Formats_in_the_assembly_culture() =>
        Receipt.Line("Tea", 1234.5m).Should().Be("Tea: 1,234.50");

    [VerifyTest]
    [Culture("de-DE")]
    public void Formats_in_german() =>
        Receipt.Line("Tee", 1234.5m).Should().Be("Tee: 1.234,50");
}
```
<sup><a href='/samples/TestsCulture/ReceiptTests.cs#L18-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-culture-on-a-method' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Formats_in_german` runs under `de-DE`. `Formats_in_the_assembly_culture` has no `[Culture]` of its own, so it runs under the assembly's culture from the next section.

## Set the culture of a class or an assembly

On a class, `[Culture]` applies to each test of the class. `UICulture` sets `CultureInfo.CurrentUICulture` to another culture, so the tests format numbers in German and read English resources:

<!-- snippet: culture-on-a-class -->
<a id='snippet-culture-on-a-class'></a>
```cs
[Culture("de-DE", UICulture = "en-US")]
public partial class GermanReceiptTests
{
    [VerifyTest]
    public void Parses_a_decimal_comma() =>
        Receipt.ParseAmount("12,5").Should().Be(12.5m);

    [VerifyTest]
    public void Keeps_english_resources() =>
        CultureInfo.CurrentUICulture.Name.Should().Be("en-US");
}
```
<sup><a href='/samples/TestsCulture/ReceiptTests.cs#L32-L44' title='Snippet source file'>snippet source</a> | <a href='#snippet-culture-on-a-class' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Without `UICulture`, both cultures are the one that `name` gives.

On the assembly, `[Culture]` applies to every test of the project. It makes the project's results the same on every machine:

<!-- snippet: culture-on-the-assembly -->
<a id='snippet-culture-on-the-assembly'></a>
```cs
[assembly: Culture("en-US")]
```
<sup><a href='/samples/TestsCulture/ReceiptTests.cs#L5-L7' title='Snippet source file'>snippet source</a> | <a href='#snippet-culture-on-the-assembly' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The narrowest attribute wins. A method's `[Culture]` beats its class's, and a class's beats the assembly's. An empty name, `[Culture("")]`, gives the invariant culture.

## What the runner sets and restores

The runner builds each culture with `new CultureInfo(name, useUserOverride: false)`, so changes a user made to the machine's regional settings do not reach the test. It sets the culture before the first middleware runs. Middleware, the test class's constructor, `IAsyncInitializer.InitializeAsync`, the test method and the disposal of the test's instance run under it. The test's container is built before that, and its scope listeners run outside it.

After the test, the runner sets both cultures back to the values they had before. It does this when the test passes and when it fails.

The culture is set on the test's async flow only. Tests run in parallel, and a test that runs at the same time keeps its own culture. The test's code after an `await` still runs under the test's culture.

The culture is also the language of the data that `[Generate]` parameters and `Generate` calls make. With a language pack for the culture referenced, such as `VerificationGlue.Data.Locale.De` for `de`, the data comes from the pack, and without one it is English. [Generate test data](generate-test-data.md#data-in-another-language) shows a test that gets a German address. The machine's culture never changes the data. [Generated data](../design/generated-data.md#languages) describes the packs.

A name that .NET does not know, such as `[Culture("not a culture!")]`, fails the test with a `CultureNotFoundException`. The other tests run.

`test/VerificationGlue.Tests.Generator.Specs/CultureSpecs.cs` and `test/VerificationGlue.Tests.Specs/CultureSpecs.cs` check each rule on this page.

## Next

- [Test lifecycle](test-lifecycle.md)
- [Extending VerificationGlue.Tests](extending.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
