# Track flaky tests and quarantine a test

By the end of this page, your CI job keeps the result of each test across runs, tells you how often a flaky test was flaky, and runs a known failure without failing the build while someone fixes it.

A test is flaky when it passed and an earlier attempt of it in the same run failed. [Flaky tests](test-lifecycle.md#flaky-tests) says how each report shows one. This page adds three run options:

| Option | What it does |
| --- | --- |
| `--vg-history <directory>` | Adds the result of each test to a history file in the directory when the run ends |
| `--vg-quarantine <file>` | Runs each test that the file lists, and reports it as skipped when it fails, so the run passes |
| `--vg-fail-on-flaky` | Fails a flaky test that is not on the quarantine list |

## The tests

`samples/TestsFlaky` calls a sandbox service. While the sandbox is down, it drops the first rate request of each process and declines every card:

<!-- snippet: tests-flaky-tests -->
<a id='snippet-tests-flaky-tests'></a>
```cs
public partial class RateTests
{
    [VerifyTest]
    [Retry(2)]
    public async Task Reads_the_sandbox_rate() => (await Sandbox.RateAsync("GBP")).Should().BeGreaterThan(0m);
}

public partial class CheckoutTests
{
    [VerifyTest]
    public async Task Pays_with_the_sandbox_card() => (await Sandbox.PayAsync(10m)).Should().BeTrue();
}

public partial class OrderTests
{
    [VerifyTest]
    public void Adds_a_line() => new Order().Add("tea").Lines.Should().Equal(["tea"]);
}
```
<sup><a href='/samples/TestsFlaky/SandboxTests.cs#L6-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-flaky-tests' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Reads_the_sandbox_rate` fails its first attempt and passes its second, so it is flaky. `Pays_with_the_sandbox_card` fails. `Adds_a_line` passes.

## The workflow

<!-- snippet: tests-flaky-workflow -->
<a id='snippet-tests-flaky-workflow'></a>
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
      - name: Restore the test history
        uses: actions/cache@v4
        with:
          path: test-history
          key: test-history-${{ runner.os }}-${{ github.run_id }}
          restore-keys: test-history-${{ runner.os }}-
      - name: Test
        run: dotnet test --project tests/Shop.Tests -c Release --vg-history=test-history --vg-quarantine tests/quarantine.txt --vg-fail-on-flaky
```
<sup><a href='/samples/TestsFlaky/ci.yml#L4-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-flaky-workflow' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The cache keeps `test-history` between runs. Each run saves the cache under a new key, and the next run restores the latest key that starts with the prefix. A relative path in the command is resolved from the directory where `dotnet test` runs, as `--results-directory` is.

Write `--vg-history=test-history` with `=` under `dotnet test`. .NET SDK 10.0.403 does not know the option, so it reads a value after a space as a project directory. When the directory exists, as it does after the cache restored it, the SDK stops with `Specifying a directory for 'dotnet test' should be via '--project' or '--solution'.` A direct run of the test app takes either form.

## Keep a history

`--vg-history test-history` writes `test-history/<assembly>.<framework>.json`, such as `test-history/TestsFlaky.net10.0.json`. Each test assembly and target framework has its own file, so the test apps of one `dotnet test` run do not wait for each other.

After two runs of the workflow with the sandbox down, the file of the sample holds:

```json
{
  "format": 1,
  "assembly": "TestsFlaky",
  "framework": "net10.0",
  "runs": [
    { "start": "2026-12-07T08:30:02Z", "commit": "cf4c82c", "selected": "all" },
    { "start": "2026-12-07T09:12:44Z", "commit": "0718862", "selected": "all" }
  ],
  "tests": {
    "TestsFlaky.CheckoutTests.Pays_with_the_sandbox_card()": { "results": "FF", "checks": 1, "ms": 18 },
    "TestsFlaky.OrderTests.Adds_a_line()": { "results": "..", "checks": 1, "ms": 13 },
    "TestsFlaky.RateTests.Reads_the_sandbox_rate()": { "results": "ff", "checks": 1, "ms": 2 }
  }
}
```

`runs` lists the runs, oldest first:

- `start` is the UTC time the run started.
- `commit` comes from `GITHUB_SHA`, `BUILD_SOURCEVERSION` or `CI_COMMIT_SHA`, the first that is set. It is left out when none is set.
- `selected` is `filter` when `--filter-uid`, `--filter` or `--vg-filter` chose the tests, and `all` otherwise.
- `processes` is the number of processes that `--retry-failed-tests` ran. It is left out when it is 1.

`tests` has one entry for each test ID. `results` has one character for each run in `runs`, in the same order:

| Character | The test in that run |
| --- | --- |
| `.` | passed |
| `f` | flaky |
| `F` | failed, timed out or ended with an error |
| `s` | skipped |
| `-` | did not run |

`checks` is the number of checks that the last attempt of the test ran in the latest run that ran it, and `ms` is that attempt's duration in milliseconds.

The file keeps the last 100 runs. When a run is added to a full file, the oldest run goes, and so does each test that ran in none of the runs left.

A process of `--retry-failed-tests` after the first changes the latest run instead of adding one. A test that failed in the first process and passed in a later one turns from `F` into `f`, and `processes` goes up by one.

The runner writes the file once, when the run ends. It holds a lock on `<file>.lock` while it reads and replaces the file, and leaves that empty file beside it. These cases write a warning and leave the file as it is, and the run's result does not change:

- Another run holds the lock for 10 seconds.
- The file does not parse. The warning says why. Delete the file to start a new history.

Discovery with `--list-tests` writes no history, and neither does a run that an IDE starts.

### The flaky rate

When the file has an entry for a flaky test, the runner says how often the test was flaky, counting this run and each earlier run that ran it. The output for a coding agent prints:

```text
FLAKY   Reads_the_sandbox_rate  passed on attempt 2 of 3, flaky in 2 of 2 runs
```

The warning that `dotnet test` gets for a flaky test carries the same rate. `--vg-fail-on-flaky` does not read the history, so one run gives the same result on every machine.

`test/VerificationGlue.Tests.Specs/HistorySpecs.cs` checks each rule of this section, and `test/VerificationGlue.Tests.Specs/FlakySampleSpecs.cs` runs the workflow command on the sample.

## Quarantine a test

`--vg-quarantine tests/quarantine.txt` names a list of tests whose failure does not fail the run. Commit the file and review a change to it like code.

<!-- snippet: tests-flaky-quarantine -->
<a id='snippet-tests-flaky-quarantine'></a>
```txt
# The sandbox drops the first request of each process. ipjohnson/Shop#12
TestsFlaky.RateTests.Reads_the_sandbox_rate

# The sandbox declines every card while it is down. ipjohnson/Shop#15
TestsFlaky.CheckoutTests.*
```
<sup><a href='/samples/TestsFlaky/quarantine.txt#L2-L10' title='Snippet source file'>snippet source</a> | <a href='#snippet-tests-flaky-quarantine' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Each line holds one pattern. Whitespace at either end is trimmed, an empty line is skipped, and a line that starts with `#` is a comment.
- `*` matches any run of characters and `?` matches one character. Every other character matches itself, case-sensitively, and a pattern matches the whole name.
- A pattern matches a test when it matches the test's ID, such as `TestsFlaky.RateTests.Reads_the_sandbox_rate()`, or its namespace, class and method, such as `TestsFlaky.RateTests.Reads_the_sandbox_rate`. The ID of a row quarantines that row. The method name quarantines each row of the method.
- The comment lines directly above a group of patterns, with no empty line between, are the reason of each pattern in the group.

A test on the list runs as usual, with each of its attempts:

- When it passes or is flaky, its result is what it would be without the list. `--vg-fail-on-flaky` does not fail it.
- When it fails, it is reported as skipped with the reason `Quarantined by quarantine.txt line 8: The sandbox declines every card while it is down. ipjohnson/Shop#15. It failed: VerifyException: ...`. The TRX report writes the result as `NotExecuted` with that reason. The result keeps its output, and the failure file keeps each failed attempt.
- The run's exit code is 0 unless another test failed. `--retry-failed-tests` does not run a quarantined failure again, because the result is skipped.
- The history records what happened, such as `F`, because the list is a decision about the build and the history is a record of the code.

At the end of a run, the runner writes a warning for each quarantined test that failed:

```text
CheckoutTests.Pays_with_the_sandbox_card failed and is quarantined by quarantine.txt line 8, so it does not fail the run.
```

With `--vg-history`, it also names each quarantined test that passed in each of its last 20 runs, so you can take it off the list:

```text
RateTests.Reads_the_sandbox_rate passed in each of its last 20 runs and is quarantined by quarantine.txt line 5. Take it off the list.
```

The output for a coding agent prints `QUARANTINED Pays_with_the_sandbox_card  failed and is on the quarantine list` in place of the failure, and its `SUMMARY` line ends with `, 1 quarantined`. It prints neither warning. `dotnet test` on .NET SDK 10.0.403 does not print either warning, because it drops the messages of the test app.

A quarantine list that does not exist fails the run with exit code 5 before any test runs.

The format is the one that the Azure DevOps report extension reads for `--report-azdo-quarantine-file`, so one file serves both. Keep each reason on its own line above its pattern, because that extension reads a comment after a pattern as part of the pattern.

`test/VerificationGlue.Tests.Specs/QuarantineSpecs.cs` checks each rule of this section against `test/VerificationGlue.Tests.Fixture`.

## Fail the build on a new flaky test

The workflow passes `--vg-fail-on-flaky`. A flaky test that is not on the list fails with `FlakyTestException`, so a new flaky test fails the build. A flaky test on the list passes. Without the list, two tests of the sample fail: `Reads_the_sandbox_rate` with `Passed on attempt 2 of 3. --vg-fail-on-flaky fails a test that passed only after a failed attempt.`, and `Pays_with_the_sandbox_card` with its failed check.

Do not combine `--vg-fail-on-flaky` with `--retry-failed-tests`. [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md#retry-one-test-in-process) says why.

## Next

- [Test lifecycle](test-lifecycle.md#flaky-tests)
- [CI setup with TRX and retries](ci-setup-with-trx-and-retries.md)
- [Empty and flaky tests](../design/empty-and-flaky-tests.md), the design behind these options
