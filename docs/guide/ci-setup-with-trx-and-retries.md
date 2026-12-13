# CI setup with TRX and retries

At the end of this page your CI job writes a TRX report, runs a failed test again in a fresh process or in the same one, and selects tests by name, trait or schedule group with `--vg-filter`. You can also tell a skipped test from a passed one in the TRX report. You can also select tests with `--filter` and the VSTest filter syntax that xunit, NUnit and MSTest projects take, and split the tests across the jobs of a matrix with `--partition`.

## Add the extensions

TRX reports and retries come from two Microsoft.Testing.Platform extensions. Add them to the test project:

<!-- snippet: tests-ci-packages -->
<a id='snippet-tests-ci-packages'></a>
```csproj
<ItemGroup>
  <PackageReference Include="Microsoft.Testing.Extensions.TrxReport" Version="2.5.3" />
  <PackageReference Include="Microsoft.Testing.Extensions.Retry" Version="2.5.3" />
</ItemGroup>
```
<sup><a href='/samples/TestsCi/TestsCi.csproj#L19-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-ci-packages' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Each package registers itself with the entry point that the build generates, so the project needs no code for them.

## The workflow

This GitHub Actions workflow runs the tests of `tests/Shop.Tests`, retries each failed test up to two times, leaves out the tests with the trait `Category=Manual`, and uploads the TRX reports:

<!-- snippet: tests-ci-workflow -->
<a id='snippet-tests-ci-workflow'></a>
```yml
name: tests
on: [push, pull_request]

jobs:
  test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          global-json-file: global.json
      - name: Test
        run: dotnet test --project tests/Shop.Tests -c Release --report-trx --results-directory TestResults --retry-failed-tests 2 --vg-filter "!trait:Category=Manual"
      - name: Upload the TRX reports
        if: ${{ !cancelled() }}
        uses: actions/upload-artifact@v4
        with:
          name: test-results
          path: TestResults/**/*.trx
```
<sup><a href='/samples/TestsCi/ci.yml#L4-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-ci-workflow' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`--report-trx` writes a TRX report to the folder that `--results-directory` names. `--retry-failed-tests 2` runs the tests that failed again, at most two more times. `--vg-filter` selects the tests, as [Select tests with --vg-filter](#select-tests-with---vg-filter) shows. The repository's `global.json` must set the test runner to Microsoft.Testing.Platform, as [Getting started with VerificationGlue.Tests](getting-started-tests.md#install) shows.

The job passes when every test passes in its last attempt. The run summary counts the tests that ran again, such as `total: 3 (+1 retried)`.

## Split the tests across jobs

`--partition <index>/<count>` runs one of `count` fixed parts of the tests. This workflow runs the tests in four jobs, one for each partition:

<!-- snippet: tests-ci-matrix -->
<a id='snippet-tests-ci-matrix'></a>
```yml
name: tests
on: [push, pull_request]

jobs:
  test:
    runs-on: ubuntu-latest
    strategy:
      fail-fast: false
      matrix:
        partition: [1, 2, 3, 4]
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          global-json-file: global.json
      - name: Test
        run: dotnet test --project tests/Shop.Tests -c Release --report-trx --results-directory TestResults --retry-failed-tests 2 --partition ${{ matrix.partition }}/4
      - name: Upload the TRX reports
        if: ${{ !cancelled() }}
        uses: actions/upload-artifact@v4
        with:
          name: test-results-${{ matrix.partition }}
          path: TestResults/**/*.trx
```
<sup><a href='/samples/TestsPartitions/ci.yml#L4-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-ci-matrix' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The jobs with `1/4` to `4/4` together run each test once. Each job builds the project and runs its part, and the jobs share nothing else. Under Native AOT each job runs the published test executable with the same option.

The partition of a test does not depend on the order of discovery, on filters or on data rows, so every job computes the same split:

- The runner assigns whole classes. Every test of a class is in one partition, and so is every data row of its methods.
- Classes that share a `[Resource]` key, a schedule group with a `MaxParallel` limit or a `[RunAfter]` group stay in one partition, as [Scheduling groups and resources](scheduling-groups-and-resources.md#partitions-keep-linked-classes-together) describes. Such a set of classes is a unit.
- The partition of a unit comes from a SHA-256 hash of its assembly name and the full names of its classes. Adding a class to a unit can move the whole unit.
- `--vg-filter`, `--filter` and `--filter-uid` apply after the partition is chosen, so they narrow it.
- The runner reads the rows of a `[RowSource]` or an `ITestDataSource` only in the partition that holds its class.

The split does not balance the number of tests. A large unit, or a count close to the number of units, gives uneven partitions. A partition with no tests fails with exit code 8 and `Zero tests ran`, as any run that selects no test does, so keep the count well below the number of units.

A value that does not parse, such as `0/4` or `5/4`, fails the run with exit code 5 before any test runs:

```text
Option '--partition' has invalid arguments: The --partition value '5/4' is not valid: it must be <index>/<count>, two whole numbers with 1 <= index <= count, such as 2/4.
```

### What each job reports

Before the first test starts, the test executable writes how much of the run its partition holds:

```text
Partition 3/4 runs 4 of 8 units with 5 of 9 tests. The largest unit has 2 classes and 2 tests.
```

The counts are before filters. A method with a `[RowSource]` or an `ITestDataSource` counts as one test, because only its own partition reads its rows. `--list-tests --partition 3/4` lists the tests of that partition without running them.

Each job writes its own TRX report. Nothing merges them, so the workflow uploads each job's reports under a name of its own.

### Retries in a partition

`--retry-failed-tests` starts the test executable again with the same command line and `--filter-uid`. The new process keeps `--partition`, computes the same split from every test of the assembly, and runs each failed test in its own partition. `[Retry]` and `[Repeat]` run again in the same process, so they stay in the partition too.

### Scopes and pools in a partition

Each partition is a process of its own:

- A class is in one partition, so its class scope and a `Scope = Class` container are built once.
- An assembly scope, a `Scope = Assembly` container and an assembly fixture are built once in each partition that runs a test that uses them.
- Each partition has its own pools. With four partitions on one machine, `[Pool<T>(Size = 4)]` can start sixteen instances.
- `--vg-max-parallel` and `Exclusive` apply inside each partition.
- A custom `ITestScheduler` receives only the tests of its partition.

### --shard-count

MTP's `--shard-count`, which starts the partitions as child processes of one run, is not supported yet. A run that passes it fails with exit code 5 as an unknown option. To run several partitions on one machine, start one process for each.

`test/VerificationGlue.Tests.Specs/CiSampleSpecs.cs` runs the command of each job on `samples/TestsPartitions` and checks that the four jobs run each test once. `test/VerificationGlue.Tests.Specs/PartitionSpecs.cs` checks the split, the linked classes and the retries against `test/VerificationGlue.Tests.Fixture`.

## Where the TRX reports go

The report in the results directory holds the results of the last attempt. When a run has retries, the report of each earlier attempt is in `Retries/<id>/<attempt>/` under the results directory. Upload `TestResults/**/*.trx`, as the workflow does, to keep every attempt.

In a run where `Converts(code: "GBP")` fails once and then passes, the first attempt's report has three results with the GBP row failed. The report in the results directory has one result, the GBP row passed.

## How a retry selects tests

Each retry starts a fresh process with the original command line and `--filter-uid` set to the IDs of the tests that failed. VerificationGlue.Tests runs a test only when it matches `--filter-uid` and each of `--vg-filter` and `--filter` that the command line has, so a retry stays inside the filtered selection.

A test ID does not change between processes. The ID of a test without rows is the full name of its class, the method name and the parameter types. These rows have IDs that come from their values:

<!-- snippet: tests-ci-rows -->
<a id='snippet-tests-ci-rows'></a>
```cs
public partial class CurrencyTests
{
    [VerifyTest]
    [Row("EUR")]
    [Row("GBP")]
    public async Task Converts(string code) => (await RateFeed.RateAsync(code)).Should().BeGreaterThan(0m);
}
```
<sup><a href='/samples/TestsCi/CheckoutTests.cs#L19-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-ci-rows' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

When the GBP row fails, the retry runs `TestsCi.CurrencyTests.Converts(System.String)#row(System.String:"GBP")` and not the EUR row. Adding, removing or moving rows between attempts does not change which row the retry runs.

A row from `[RowSource]` or an `ITestDataSource` is read again in the retry's process. Its ID comes from its key, its values or its position, as [Test IDs of runtime rows](data-rows.md#test-ids-of-runtime-rows) describes. When the source fails in the retry's process, the test fails with the reason and no row runs, as [A source that fails](data-rows.md#a-source-that-fails) describes.

## Retry one test in process

`[Retry(count)]` on a test, a class or the assembly runs a failed test again in the same process, and `[Repeat(count)]` runs a test a set number of times. [Retry or repeat a test in process](test-lifecycle.md#retry-or-repeat-a-test-in-process) shows both and says what each attempt gets.

The attribute and the Retry extension work at different levels:

| | `[Retry]` | `--retry-failed-tests` |
| --- | --- | --- |
| Runs again | One test, in the same process | Every test whose last attempt failed, in a new process |
| Keeps | The class and assembly scopes, their containers and static state | Nothing. Each process starts empty |
| Costs | One more run of the test | A new process, and the assembly and class setup of each failed test |

Use `[Retry]` for a test known to be flaky, such as one that calls a sandbox service. The other tests do not run again, and the test does not pay for a new process.

Use the Retry extension for a whole run, for a crash or a hang that ends the process, and for flakiness that comes from static or shared state. `[Retry]` keeps that state between attempts, so it cannot clear it.

Use `[Repeat]` on a branch to find out whether a test is flaky. With the extension on, a test that fails one of its repeats runs again in a new process, with all its repeats.

The two compose. The extension reads only the last in-process attempt of each test, so a test that passes on an in-process retry does not run again in a new process. A test that fails each in-process attempt runs again in a new process, and that process runs each of its attempts again. So `[Retry(2)]` with `--retry-failed-tests 1` can run a test up to six times. The job passes when a test's last attempt in its last process passes.

The TRX report has one result for each test. The result is the last attempt, and its `Output/StdOut` starts with a line such as `Passed on attempt 2 of 3.`, followed by the earlier attempts' failures and each attempt's output. The earlier attempts are not counted in the `Counters` element. The terminal prints each failed attempt with `(try n)` and lists a test that failed and then passed under `Flaky tests`. A test that passed in a later process of the extension starts its `Output/StdOut` with `Passed when --retry-failed-tests ran it again, in process 2.`

`dotnet test` in .NET SDK 10.0.403 prints a test that passed on a `[Retry]` attempt as `failed` and says `Test run summary: Failed!`, because it counts the superseded attempt. The job still passes, because the exit code comes from the test app and is 0. The TRX report and the GitHub Actions and Azure DevOps report extensions read the mark and show the test as passed and flaky. [Flaky tests](test-lifecycle.md#flaky-tests) has the details. To fail the job on a flaky test, add `--vg-fail-on-flaky` and leave out `--retry-failed-tests`, because the option fails the test again in each new process. [Track flaky tests and quarantine a test](track-flaky-tests.md) keeps a history of flaky tests across jobs and lists the known ones that may fail.

A test that runs past its [time limit](test-lifecycle.md#time-limits) has the outcome `Failed` in the TRX report. The report counts it in the `timeout` attribute of `Counters`, not in `failed` or `executed`. A job that reads `executed` must add `timeout`.

## Select tests with --vg-filter

`--vg-filter` takes one expression. Each term starts with what it matches:

| Term | Selects a test when |
| --- | --- |
| `name:<pattern>` | The method name, the full name `Namespace.Class.Method` or the display name matches. |
| `trait:<name>=<pattern>` | The test has a `[Trait]` with that name and a value that matches. |
| `trait:<name>` | The test has a `[Trait]` with that name. |
| `group:<pattern>` | The name of the test's [schedule group](scheduling-groups-and-resources.md) matches. |

In a pattern, `*` matches any run of characters. Matching is case-sensitive. `!` in front of a term selects the tests that the term does not match. `&` joins terms that must all match, and `|` joins alternatives. `&` applies before `|`, and the expression has no parentheses.

`[Trait(name, value)]` goes on a class or a method. A test has the traits of its class and of its method. `[Category(name)]` is the trait `[Trait("Category", name)]`, so `--vg-filter "trait:Category=Checkout"` and `--filter "Category=Checkout"` select a test with `[Category("Checkout")]`:

<!-- snippet: tests-ci-traits -->
<a id='snippet-tests-ci-traits'></a>
```cs
[Category("Checkout")]
public partial class CheckoutTests
{
    [VerifyTest]
    public void Adds_tax() => Prices.WithTax(100m).Should().Be(120m);

    [VerifyTest]
    [Category("Manual")]
    public void Prints_a_receipt() => ReceiptPrinter.Print("order 1").Should().BeTrue();
}
```
<sup><a href='/samples/TestsCi/CheckoutTests.cs#L6-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-ci-traits' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With these tests, each expression below selects:

| Expression | Tests |
| --- | --- |
| `trait:Category=Checkout` | `Adds_tax`, `Prints_a_receipt` |
| `!trait:Category=Manual` | Every test but `Prints_a_receipt` |
| `name:Converts(code: "GBP")` | The GBP row |
| `name:TestsCi.CheckoutTests.* & !trait:Category=Manual` | `Adds_tax` |
| `name:Adds_* \| name:Converts*` | `Adds_tax` and both rows of `Converts` |
| `group:default & trait:Category` | `Adds_tax`, `Prints_a_receipt` |

Each test node also carries its traits as a `TestMetadataProperty`.

An expression that matches no test runs nothing, and the run fails with exit code 8 and `Zero tests ran`. An expression that does not parse fails the run with exit code 5 before any test runs, and the message says which term is wrong:

```text
Option '--vg-filter' has invalid arguments: The --vg-filter value 'colour:red' is not valid: the term 'colour:red' does not start with name:, trait: or group:.
```

`--vg-filter` is an option of VerificationGlue.Tests. The experimental MTP filter `--treenode-filter` is not supported.

## Select tests with --filter

`--filter` takes an expression in the VSTest filter syntax, as `dotnet test --filter` does for xunit.v3, NUnit and MSTest projects. A solution that mixes those projects with VerificationGlue.Tests projects can pass one `--filter` to all of them.

A condition is a property, an operator and a value, such as `Category=Manual`. The properties are:

| Property | Its value |
| --- | --- |
| `FullyQualifiedName` | The full name of the class, a dot and the method name, such as `TestsCi.CheckoutTests.Adds_tax`. Each row of a method has the method's full name. |
| `Name` | The method name, such as `Adds_tax`. |
| `DisplayName` | The name that `--list-tests` prints, such as `Converts(code: "GBP")`. |
| Any other name | The values of the test's `[Trait]` attributes with that name. `Category` also takes the names of its `[Category]` attributes. |

The operators are:

| Operator | Selects a test when |
| --- | --- |
| `=` | A value equals the text. |
| `!=` | No value equals the text. |
| `~` | A value contains the text. |
| `!~` | No value contains the text. |

A test without the trait has no value, so it matches `!=` and `!~` and does not match `=` or `~`. A value alone, such as `Converts`, means `FullyQualifiedName~Converts`. `&` joins conditions that must all match, and `|` joins alternatives. `&` applies before `|`, and parentheses group conditions. Property names and values are compared without case. Spaces around a property or a value are ignored. A backslash in front of one of `\ ( ) & | = ! ~` makes it part of the value.

With the tests above, each expression below selects:

| Expression | Tests |
| --- | --- |
| `FullyQualifiedName~CheckoutTests` | `Adds_tax`, `Prints_a_receipt` |
| `FullyQualifiedName=TestsCi.CurrencyTests.Converts` | Both rows of `Converts` |
| `Name=Adds_tax` | `Adds_tax` |
| `Converts` | Both rows of `Converts` |
| `DisplayName=Converts\(code: "GBP"\)` | The GBP row |
| `Category=Manual` | `Prints_a_receipt` |
| `category!=manual` | `Adds_tax` and both rows of `Converts` |
| `(Category=Checkout \| Name=Converts) & DisplayName!~GBP` | `Adds_tax`, `Prints_a_receipt` and the EUR row |

An expression that selects no test runs nothing, and the run fails with exit code 8 and `Zero tests ran`, as an xunit.v3 project does. An expression that does not parse fails the run with exit code 5 before any test runs. The message says what is wrong, such as `Option '--filter' has invalid arguments: The --filter value '(Category=Manual' is not valid: a '(' has no matching ')'.`

### What --filter does not support

- A schedule group. Select one with `--vg-filter "group:<pattern>"`.
- Wildcards. `*` is a character of the value. Use `~` to match part of a name.
- A `[Trait]` named `FullyQualifiedName`, `Name` or `DisplayName`. Those properties read the test's names. Select such a trait with `--vg-filter "trait:Name=<pattern>"`.
- The meaning that another framework gives a property, such as `ClassName`, `TestCategory` or `Priority` in MSTest. VerificationGlue.Tests reads each of them as the name of a trait, as xunit.v3 does.

### --filter and --vg-filter together

A command line can have both. A test runs only when it matches both, so `--filter "Category=Checkout" --vg-filter "!trait:Category=Manual"` runs `Adds_tax`. A retry stays inside both, as [How a retry selects tests](#how-a-retry-selects-tests) describes.

### How --filter differs from xunit.v3

xunit.v3 reads `--filter` with the same operators and precedence. It also compares without case and reads an unknown property as a trait. These are the differences, measured against xunit.v3.mtp-v2 4.0.3:

- xunit.v3 has no `Name` property. It reads `Name` as a trait, so `Name=Adds_tax` selects no test in an xunit.v3 project.
- An xunit.v3 display name starts with the full name of the class, such as `TestsCi.CheckoutTests.Adds_tax`. A VerificationGlue.Tests display name comes from the test's [name formatter](extending.md#name-formatters) and does not have the class name by default.
- An expression that does not parse runs no test in an xunit.v3 project. That run exits with code 8 and prints no message. VerificationGlue.Tests exits with code 5 and says what is wrong.

### Filter a solution that mixes runners

`dotnet test --solution Shop.slnx --filter "FullyQualifiedName~Checkout"` passes the filter to each test project in the solution. A project in which the filter selects no test exits with code 8, so the solution run fails. Each runner does this, so a filter that selects tests in only some of the projects fails the run. Add `--ignore-exit-code 8` to pass such a run. With it, a run in which no project selects a test passes too.

## Explicit tests

`[Explicit]` on a test method or a class keeps the test out of a run that has no filter. Use it for a test that a person starts by hand, in place of a `Manual` trait and `--vg-filter "!trait:Category=Manual"` on every run:

```cs
public partial class MaintenanceTests
{
    [VerifyTest]
    [Explicit]
    public void Rebuilds_the_search_index() => SearchIndex.Rebuild().Should().BeGreaterThan(0);
}
```

A run with no filter does not run the test and does not report it. Discovery with no filter lists it, so an IDE shows it. The test runs when a filter names it:

| Filter | Names the test |
| --- | --- |
| `--filter-uid` with the test's ID | Yes. An IDE sends this when it runs the test. |
| `--vg-filter` `name:` term without `*` that matches it, such as `name:Rebuilds_the_search_index` | Yes |
| `--vg-filter` `trait:` term with a value and without `*`, such as `trait:Category=Maintenance` | Yes |
| `--filter` condition with `=` that matches it, such as `Name=Rebuilds_the_search_index` or `Category=Maintenance` | Yes |
| A term with `*`, a `--filter` condition with `~`, `!=` or `!~`, or a negated `--vg-filter` term | No |

So `--vg-filter "name:Shop.MaintenanceTests.*"` and `--filter "FullyQualifiedName~Maintenance"` leave the test out, although they match its class. Every filter on the command line must still match the test, as for any other test. With `--filter` and `--vg-filter` together, one of them must name it. `test/VerificationGlue.Tests.Specs/ExplicitSpecs.cs` checks each case.

## Skipped tests

A test that calls `Skip`, or that a custom scheduler does not run, is reported as skipped with its reason. The console prints the reason under the test's name. In the TRX file the result has the outcome `NotExecuted`, and its `Output/ErrorInfo/Message` element holds the reason. The `notExecuted` attribute of the TRX `Counters` element counts the skipped tests. A skipped test keeps the output it wrote before the skip, in `Output/StdOut`.

The retry extension does not run a skipped test again, because a skip is not a failure.

A run in which every test is skipped passes with exit code 0. A CI job that must notice it can pass `--minimum-expected-tests` with the number of tests that should run. It counts only the tests that ran, so a run in which every test skips fails it with exit code 9. The job can also read the `executed` and `notExecuted` counters of the TRX file.

`test/VerificationGlue.Tests.Specs/SkipSpecs.cs` checks the TRX content, the retry and both exit codes. [Skip a test](test-lifecycle.md#skip-a-test) describes when a test is skipped.

## Next

- [Track flaky tests and quarantine a test](track-flaky-tests.md)
- [Data rows](data-rows.md)
- [Scheduling groups and resources](scheduling-groups-and-resources.md)
- [Run tests under Native AOT](run-tests-under-native-aot.md)
