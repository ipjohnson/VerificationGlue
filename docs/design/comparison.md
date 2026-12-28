# The published comparison

Status: design, 2026-12-07. Parent: [A published comparison in the next star](../next-star.md#a-published-comparison). Evidence: [Matched comparison with other frameworks](verification-glue.md#matched-comparison-with-other-frameworks), the cold-build mode that this page extends, and [Published comparisons](../research/platform-comparison.md#5-published-comparisons) in the research.

One page on the documentation site compares xunit v3, NUnit, MSTest, TUnit and VerificationGlue from a fresh clone to a test result. Each framework runs the same 10,000 tests with 10 checks each, written as its own docs recommend. The page has eight measures under the JIT and under Native AOT, and the failure output of one failing test in each framework. The numbers come from one CI job on a pinned runner. Each run keeps its results as JSON outside the repository, and the site build writes the page from those files. A framework's authors change how their suite is written with a pull request that touches one folder.

The same harness gives the build-time ratio of [open decision 8](../next-star.md#open-decisions): the median cold-build seconds of the VerificationGlue suite over those of the same suite with no test framework. [The ratio of open decision 8](#the-ratio-of-open-decision-8) gives the rule.

## What the reader gets

```sh
eng/compare-frameworks.sh
```

The script runs the whole comparison on the reader's machine and writes `artifacts/comparison/results.json` and `artifacts/comparison/comparison.md`. The page is the same page the site shows, with the reader's machine in its header. `--tests 1000` runs a smaller suite in a few minutes. `--jit` or `--aot` runs one half. When the machine does not have the SDK that `comparison.json` pins, the suites build with the SDK that `dotnet` picks, and the page says so.

The published page, `docs/comparison.md`, has these parts in this order:

1. The headline: fresh clone to first result for each framework, under the JIT and under Native AOT, in seconds and as a ratio to the fastest.
2. Where VerificationGlue is slower and where it is faster: each measure beside the lowest figure of the other frameworks. It states that the build measures compare the same work only under Native AOT, as [Generated code under each mode](#generated-code-under-each-mode) explains.
3. The measures table: every measure of [The measures](#the-measures) for each framework and each mode.
4. The cold build with empty bodies, the shape that other published benchmarks use.
5. What a failure shows: the table and the output of [The failing test](#the-failing-test).
6. History: the headline figures and the ratio of open decision 8 for each stored run, with the baseline run marked.
7. Versions, machine and commit of the run, and how to correct a suite.

## The suites

Each framework gets one suite. A suite is 10,000 tests in three assemblies of 3,334, 3,333 and 3,333 tests, with 10 test methods in each class, so 1,002 classes in all. This is the scale of principle 6 of the [north star](../north-star.md#principles) and of `test/ColdBuild` today. A plain class library with the same methods and no test framework is the baseline.

### The checks in each test

Each test builds one object and checks it 10 times. The setup is the same text in every suite:

```csharp
var order = new Order(id, "order" + n, new[] { 1, 2, 3 });
var count = order.Lines.Count;
```

`id` and `n` are literals that differ in each test. The 10 checks test these conditions, in this order:

1. `order` is not null.
2. `order.Id` equals the test's `id`.
3. `order.Name` does not equal `"x"`.
4. `count` is greater than 0.
5. `count <= 3 && order.Id >= 1` is true.
6. `order.Name` equals the test's name.
7. `order.Name` starts with `"order"`.
8. `order.Name` is not null or empty.
9. `order.Lines[0] == 1 || order.Lines[1] == 2` is true.
10. `order.Lines.Count + count` equals 6.

These are the conditions of `FrameworkSources.Checks` and `TestSources.Shapes` in `test/ColdBuild` today, so the first published run continues the figures of run 47817495450. A condition that combines two comparisons with `&&` or `||` stays one boolean check in every framework, because no framework has a single call for it.

An empty test body flatters a framework that does its work at build time for each check. So the headline and every measure use the checks bodies. The empty bodies appear only in part 3 of the page. The `jit` job times their cold build 3 times, as the measure `EmptyColdBuild`, and the `aot` job does not time them.

### Written as each framework's docs recommend

Each framework writes the checks in the style its own documentation shows for new code:

| Suite | Test attribute | Check style | Example, check 2 |
|---|---|---|---|
| Plain library | None | `if` and `throw` | `if (order.Id != 1) throw new InvalidOperationException();` |
| xunit v3 | `[Fact]` | `Assert` methods | `Assert.Equal(1, order.Id);` |
| NUnit | `[Test]` | The constraint model, `Assert.That` | `Assert.That(order.Id, Is.EqualTo(1));` |
| MSTest | `[TestClass]` and `[TestMethod]` | The most specific `Assert` method | `Assert.AreEqual(1, order.Id);` |
| TUnit | `[Test]` | Awaited `Assert.That` | `await Assert.That(order.Id).IsEqualTo(1);` |
| VerificationGlue | `[VerifyTest]` | Fluent checks | `order.Id.Should().Be(1);` |

A TUnit test method is `async Task`, because its checks are awaited. That is how TUnit tests are written, so the suite keeps it.

Each project file holds the package set of the framework's own `dotnet new` template for the Microsoft Testing Platform, analyzers included, because a user's build pays for them. Packages that collect coverage are left out, because no measure runs coverage. The VerificationGlue project references the `VerificationGlue.Tests` package, as a user's project does. Today's `--frameworks` mode references the assemblies by path and imports their props and targets. A package reference runs the same generators and analyzers through the same props, and leaves nothing for a reader to question.

### The suite folders

The text of each suite moves out of C# into files, so that a framework's authors change their suite without reading the harness. Each suite has a folder under `test/ColdBuild/Suites`: `Plain`, `XunitV3`, `NUnit`, `MSTest`, `TUnit` and `VerificationGlue`.

| File | Holds |
|---|---|
| `Project.csproj` | The project file under the JIT, with the pinned version of every package |
| `Project.Aot.csproj` | The project file under Native AOT, when it differs by more than `PublishAot` |
| `NoNativeAot.md` | Why the framework cannot publish with Native AOT, when it cannot. The page prints it in place of the suite's figures |
| `Class.cs` | One test class, with `$Namespace$`, `$Class$` and `$Tests$` |
| `Test.cs` | One test method, with `$Test$`, `$Setup$` and `$Checks$`. `$Id$` and `$Name$` in the setup and the checks become the test's literals |
| `EmptyTest.cs` | One test method with an empty body |
| `Checks.txt` | The 10 checks, one line each, in the order above |
| `Failing.cs` | The failing test of [The failing test](#the-failing-test), with `$Setup$` for the shared setup |
| `Files` | Files the framework's `dotnet new` template adds, such as `MSTestSettings.cs`, copied into each project |
| `ListTests.txt` | The arguments of the test executable that list its tests, one to a line |
| `OneTest.txt` | The arguments of the test executable that run one test, one to a line, with `$Namespace$`, `$Class$` and `$Test$` |
| `README.md` | The documentation page each choice comes from |

`Suites/Shared` holds `Order.cs`, `Setup.txt` with the setup lines of the checks, and `Failing.txt` with the setup of the failing test. A suite folder cannot change them. `dotnet run --project test/ColdBuild -- --suites` writes every suite, and [`Suites/README.md`](../../test/ColdBuild/Suites/README.md) lists the projects it writes.

The harness checks each suite before it times anything. For each of the 10 conditions, `Suites/Shared/Breaks.txt` holds a setup that breaks that condition. The harness builds a test for each of them, with that setup and only that check, and each of the 10 tests must fail. A check that tests nothing fails this, so no suite gets faster by checking less. The harness also checks that each test executable lists the number of tests it was written with, and that the full suite passes.

## The measures

Every measure runs on the same machine, in the same job, for every suite. Each process is timed with a `Stopwatch` from its start to its exit, as `Program.Build` does today. A step that exits with a code other than 0 fails the run. A figure is the median over its runs, and the order of the suites rotates between runs, so that drift in machine load spreads across them.

| Measure | JIT | Native AOT | Command, and what is timed | Runs |
|---|---|---|---|---:|
| Restore | Yes | Yes | `dotnet restore --disable-build-servers` of the three projects with no `obj` folders, and a package folder that an untimed restore filled | 3 |
| Cold build | Yes | Yes | `dotnet build -c Release --no-restore --no-incremental --disable-build-servers` of the three projects, summed | 3 |
| Build after an edit to one test | Yes | Yes | One literal in one test changes, then `dotnet build -c Release --no-restore` of that project with build servers on | 5 |
| Publish | No | Yes | `dotnet publish -c Release -r linux-x64 --no-build` of the three projects, summed | 3 |
| Size of the output | Yes | Yes | Bytes of the folder a run needs, without symbol files | 1 |
| Discovery | Yes | Yes | The test executable with the arguments of `ListTests.txt`, for each assembly, summed | 10 |
| Run of the whole suite | Yes | Yes | The test executable with no options, for each assembly in turn, summed | 10 |
| Run of one test by ID | Yes | Yes | The test executable with the arguments of `OneTest.txt` for one test | 10 |
| Fresh clone to first result | Yes | Yes | Restore, cold build, publish under Native AOT, and the run of the whole suite, summed from their medians | |

The rules behind each row:

- **Restore** is timed with the packages already on the machine, as a CI job with a package cache has them. A download times the network and not the framework. Before each timed restore the harness deletes the `obj` folder of each project, as a fresh clone has none. Without that, `project.assets.json` and the `nuget.g.*` files would still be there, and the restore would only check that they are current. The restore runs with build servers off, so that no MSBuild node from an earlier step serves it. The page gives the bytes of the packages that a restore with an empty package folder downloads, beside the seconds.
- **Cold build** is the measure of today's `--frameworks` mode. The Native AOT build sets `PublishAot` and the runtime identifier, which adds the trim and AOT analyzers to the build. The plain library under Native AOT sets `IsAotCompatible`, which adds the same analyzers.
- **Build after an edit** starts after an untimed edit and build that leaves the build servers running, because a developer's machine has them. A build with no edit would not start the compiler server. Each run changes the `"x"` of check 3 in a different test to another string that no name equals, so the edited file compiles and the test still passes. Only the edited project is timed. This is the measure where an incremental generator's cache counts.
- **Publish** runs after the cold build, so the two add up without counting the build twice. It applies only under Native AOT. A publish with `--no-build` skips the native compile when its output is current, so the harness deletes `obj/Release/net10.0/<runtime>/native` and the publish folder before each run. The publish runs with build servers off, as the cold build does. A step that takes longer than 30 minutes stops, is not repeated, and shows as "over 30 min". The research recorded a Native AOT publish of 84 minutes for MSTest. In the `aot` jobs of 2026-12-14 and 2026-12-21 the MSTest publish took about 35 s for each assembly, because the cost is in the build with `PublishAot` set, which [Native AOT figures from the runs that stopped](#native-aot-figures-from-the-runs-that-stopped) gives. A suite whose publish stopped has no binary, so its size, discovery and runs show "no binary".
- **Size** under the JIT is `bin/Release/net10.0` of each project. Under Native AOT it is the publish folder. Files ending in `.pdb` or `.dbg` are left out, and so are the `.dSYM` folders of symbols that Native AOT writes on macOS.
- **Discovery** and the runs call the test executable directly, not `dotnet test` or `dotnet run`. Those two add a build check and a process of their own, the same for every suite on the Microsoft Testing Platform. Under the JIT the executable is the app host in `bin`. Under Native AOT it is the published binary. The plain library has no executable, so it has no figure for these rows. The executable of the xunit v3 template runs the xunit v3 command line, and runs the Microsoft Testing Platform only with `--server`, so its suite lists tests with `-list tests`. Each suite's `ListTests.txt` holds its arguments. An untimed listing first checks that each executable lists the tests of its project.
- **The runs** have one untimed run first. The harness checks the total and the failed count in the summary that the executable prints, because the xunit v3 command line writes no TRX report of the platform. The timed runs write no report.
- **Each framework runs with its own default parallelism.** That is what a new project gets, and the page states each framework's default beside the figure.
- **Run of one test** names the middle test of the first assembly. It uses `--filter-uid` where the framework supports it, and otherwise the framework's own option for one method. Each suite's `OneTest.txt` holds the arguments, and the page names them. xunit v3 uses `-method`, and the other test frameworks use `--filter-uid`. The untimed run checks that exactly one test ran.
- **Fresh clone to first result** is the headline. It leaves out the clone and the SDK install, which are the same for every suite.

### Generated code under each mode

Under the JIT, xunit v3, NUnit and MSTest generate no code for their tests. Their test executables find the tests by reflection when they start, so a build compiles only the user's code. TUnit generates the code that registers and calls each test by default, and VerificationGlue always does, because `docs/design/tests.md` requires a test project that publishes with Native AOT and runs with no reflection. Under Native AOT, xunit v3 generates that code through its `.aot` packages and MSTest through `MSTest.SourceGeneration`. So the cold build and the build after an edit compare the same work only under Native AOT. Under the JIT they compare VerificationGlue with TUnit on the same terms, and with the other three frameworks they include work that those frameworks leave to the run. The page says so above its table of slower and faster measures.

Under Native AOT a suite that its framework cannot publish shows "not supported" in each row and no figure, and the page prints the reason from its `NoNativeAot.md`. The research of 2026-12-02 found no Native AOT support in NUnit, so `Suites/NUnit` holds that file. xunit v3 publishes with its `.aot` packages, and MSTest with the `MSTest.SourceGeneration` package that `MSTest.Sdk` adds under `PublishAot`. Each of the two has a `Project.Aot.csproj`.

## The failing test

A second suite in each framework has one test that fails. Its setup and condition are in `Suites/Shared/Failing.txt`, as the setup and conditions of the checks are:

```csharp
var order = new Order(1, "order0", new[] { 10, 30 });
var total = order.Lines[0] + order.Lines[1];
```

The condition is that `total` equals 30, and `total` is 40. A suite's `Failing.cs` holds the test method around that setup and one line: the framework's own equality check, such as `Assert.Equal(30, total);` in xunit v3 or `total.Should().Be(30);` in VerificationGlue. So every framework fails the same test on the same values, and only the check differs. The harness runs it under the JIT and under Native AOT and keeps the output of the test executable.

Before it stores the output, the harness replaces the work folder with `<work>`, each duration with `<time>`, a random seed with `<seed>` and a hash of 32 or more hex digits with `<hash>`, and drops colour codes, so that two runs of the same versions give the same text. The page shows the output of each framework in each mode. Above it a table answers four questions for each, from the text itself:

| Column | Yes when the output holds |
|---|---|
| Source text | The text of the check as written in `Failing.cs` |
| Both values | `40` and `30` |
| File and line under the JIT | `Failing.cs` and the line of the check |
| File and line under Native AOT | The same, from the published binary |

The record of the failure is what VerificationGlue offers for the build time it costs. So the failure output sits on the same page as the build figures.

## Versions and hardware

The page prints every version and the machine of its run. Nothing is taken from "latest" at the time of a run.

- **Packages** are pinned in each suite's `Project.csproj`. Each suite uses its framework's latest stable release on nuget.org on the day of the change, and never a prerelease. The research of 2026-12-02 read these as the latest stable releases: xunit.v3 4.0.3, NUnit 5.0.0 with NUnit3TestAdapter 6.0.0, MSTest 4.5.3 and TUnit 1.90.2. The suites, written on 2026-12-07, pin xunit.v3.mtp-v2 4.0.4, NUnit 5.0.0 with NUnit.Analyzers 4.15.0 and NUnit3TestAdapter 6.4.0, MSTest 4.5.3 and TUnit 1.90.6. Today's `--frameworks` mode takes NUnit 4.6.1 from `Directory.Packages.props`, so the first published run moves to the releases above. The suites no longer read `Directory.Packages.props`, so an update of the repository's own packages does not change the comparison.
- **The Microsoft Testing Platform** comes in through each framework's own dependency. The page prints the resolved version of each suite from its `project.assets.json`.
- **VerificationGlue** is the commit under measure, packed into a local package folder. A run for a release uses the released version from nuget.org.
- **The .NET SDK** is pinned exactly in `test/ColdBuild/comparison.json`, which the harness writes into a `global.json` with `rollForward` set to `disable` in the work folder. The repository's `global.json` rolls forward to the latest patch, which is why run 47817495450 used 10.0.404 and not 10.0.403.
- **The runner** is a GitHub-hosted Linux x64 runner with a versioned label, not `ubuntu-latest`. The label is in `comparison.json`. Native AOT publishes for `linux-x64`.
- **The machine** is printed from the run: the OS, the runner image version, the CPU model, the logical processors, the memory and the SDK.

A GitHub-hosted runner is a shared virtual machine, and its CPU model can change between runs. So the seconds of two runs do not compare. The ratios between suites of one run do, because every suite runs on the same machine in rotating order. The history part of the page compares ratios. It compares seconds only between runs with the same CPU model, and it says so.

A change to `comparison.json` starts a new series in the history, and the page marks the break.

## Where results are stored

Each run stores one file, `<yyyy-MM-dd>-<commit>.json`, where the commit is the first 7 characters of the commit under measure. The file holds:

- The schema version, the date, the commit, and the reason for the run: schedule, release or by hand.
- The settings: the number of tests, assemblies and checks, and the runs of each measure.
- The machine and the SDK of each mode, because the two modes run in two jobs, and the runner label and the pinned SDK of `comparison.json`.
- For each suite, the resolved version of each package, and the last commit that changed its folder.
- For each suite, mode and measure, the value of each run, the median, and whether a step stopped at its time limit.
- The failure output of each suite in each mode, after the replacements above.

The files are not committed. A release run attaches its file to the version's GitHub release, where it stays. Every run keeps its file as the `comparison-result` artifact, which GitHub removes after 90 days. So the history of the page holds every release and the weekly runs of the last 90 days. The owner chose this on 2026-12-08 so that no secret or token is needed to publish the page. `comparison.json` names the baseline run, the last run before Goal 1 changes the build. The page shows the gap at the baseline and at the latest run, as the next star asks.

## How the page is regenerated

The page is written from the result files by the harness, and nothing edits it by hand.

```sh
dotnet run --project test/ColdBuild -c Release -- --compare --output artifacts/comparison
dotnet run --project test/ColdBuild -c Release -- --page artifacts/comparison/results --write docs/comparison.md
```

`--compare` runs the suites and writes `results.json` and a page from that one result. `--page` writes the page from every file in the folder. `eng/compare-frameworks.sh` runs both into `artifacts/comparison` for a reader.

`.github/workflows/docs-pages.yml` writes the page when it builds the site. It downloads the file of each GitHub release and the `comparison-result` artifact of each run that GitHub still keeps into one folder, and runs `--page` on it. The committed `docs/comparison.md` is the page with no stored run. `test/ColdBuild.Specs` fails when it differs from that page, so a pull request that changes the page by hand, or the page writer without the page, fails. CI checks the expanded snippets against their samples in the same way.

The workflow `.github/workflows/comparison.yml` replaces `cold-build-frameworks.yml`. It runs:

- **Each week**, on Monday.
- **For each release**, called by `release.yml` after the packages are on nuget.org.
- **By hand**, from the Actions tab.

It has two timed jobs, `jit` and `aot`, on the runner label of `comparison.json`. Each job times the plain library too, so the ratios of each mode come from one machine. A GitHub-hosted job stops after 6 hours, and two jobs keep each one under that limit. A third job joins the two results into one file and keeps it, as [Where results are stored](#where-results-are-stored) says. It then starts `docs-pages.yml`, which publishes the site with the page written from every kept result. Both use the workflow's own `GITHUB_TOKEN`, so the repository needs no secret for the page. The job summary of each run has the page from that run as well, and a run by hand can leave the site as it is with its `publish` input.

```sh
dotnet run --project test/ColdBuild -c Release -- --join jit/results.json --join aot/results.json --store artifacts/comparison/results
```

`--join` joins the two halves into one result file named for its date and commit. The halves must come from the same commit and size.

The site's navigation gets a link to the page beside the diagnostic catalog.

## How another framework's authors change their suite

A framework's authors open a pull request that changes only `test/ColdBuild/Suites/<Framework>`. The page ends with this offer and a link to the folder.

The pull request runs the suite checks of [The suite folders](#the-suite-folders) for that suite, and a comparison of 1,000 tests under the JIT whose page goes in the job summary. So the authors see the effect of the change before it merges.

A maintainer merges the change when the checks pass and it keeps these rules:

1. The setup, the 10 conditions and the failing test's setup and condition stay as `Suites/Shared` gives them.
2. Each check is written as the framework's documentation shows for new code, and `README.md` links that page.
3. A project setting is allowed when the framework's `dotnet new` template or its getting-started page sets it. A setting that turns off work a user's build does, such as its analyzers, is not.
4. Versions are stable releases on nuget.org.

Within these rules the authors' choice replaces ours. The next scheduled run uses the change. The result file records the last commit of each suite folder, so the page shows when each suite last changed. An author who does not want to write the change opens an issue instead, and a maintainer makes it under the same rules.

The page names the numbers of the other frameworks under our name. That is the recommendation of [open decision 10](../next-star.md#open-decisions), which the owner has not decided. This design assumes it, and the offer above is the standing offer the recommendation names.

## The ratio of open decision 8

Open decision 8 sets the build-time budget as a ratio to the same suite with no test framework. The harness computes it from the cold-build row of the `jit` job:

```text
ratio = median cold-build seconds of VerificationGlue, checks bodies
      / median cold-build seconds of the plain library, checks bodies
```

- Both medians come from the same job, over 3 runs in rotating order.
- Each run's seconds are the sum of the three assemblies' cold builds.
- Each median is taken on its own, as `FrameworksReport` does today. The ratio is not a median of ratios of paired runs.
- The ratio is rounded to two decimals.
- The JIT build is the one the budget holds, because every user pays for it. The Native AOT build gets the same ratio on the page and no budget.
- The same ratio is computed for xunit v3, NUnit, MSTest and TUnit, so the page shows where the budget sits among them.

Run 47817495450 gives the inputs as they are before Goal 1. With checks bodies the plain library took 17.5 s and VerificationGlue 60.5 s, a ratio of 3.45. xunit v3, NUnit and MSTest took 1.51 to 2.08 times the plain library, and VerificationGlue with its generators off took 2.00 times. The next star suggests that a ratio near 1.5 is reachable.

The `jit` job of `comparison.yml` on main at `fc1d898`, on 2026-12-21, gave a ratio of 3.72, with 17.53 s for the plain library and 65.24 s for VerificationGlue. After #595 changed which calls the generators bind, the job on main at `ec0ad74`, on 2026-12-27, gave 2.56, with 17.61 s and 45.03 s. The two runs had the same CPU model and SDK. xunit v3, NUnit, MSTest and TUnit took 1.49 to 3.48 times the plain library in the second run. Neither run was published, because each run's `aot` job stopped at its time limit. [Binding only what the generators need](verification-glue.md#binding-only-what-the-generators-need) has the other measures of both runs.

### Native AOT figures from the runs that stopped

The `aot` job writes no results file when it stops, but its log prints each timed run. [Run 50813635392](https://github.com/ipjohnson/VerificationGlue/actions/runs/50813635392) on main at `fc1d898`, on 2026-12-21, timed these medians before it stopped during the second round of publishes. Each figure is the sum of the three assemblies. The VerificationGlue figures are from before #595.

| Measure under Native AOT | VerificationGlue | MSTest | xunit v3 | TUnit | Plain library |
|---|---:|---:|---:|---:|---:|
| Cold build, seconds | 85.1 | 3,655.2 | 78.6 | 107.3 | 33.6 |
| Build after an edit to one test, seconds | 12.97 | 1,276.45 | 7.80 | 9.73 | 3.28 |
| Publish, seconds, 2 of 3 runs | 70.5 | 106.1 | 118.3 | 339.4 | |

Each MSTest build took about 20 minutes for an assembly of 3,334 tests. Its 3 cold builds and 5 builds after an edit took about 4.8 of the job's 5.8 hours, so the job stops before discovery, the runs and the third publish. [Run 49422395686](https://github.com/ipjohnson/VerificationGlue/actions/runs/49422395686), on 2026-12-14, gave about 1,500 s for each MSTest assembly in a cold build and 1,600 s for a build after an edit, and stopped in the same place. The cause of the MSTest build time was not measured.

The same run under the JIT gave VerificationGlue 65.24 s for a cold build and 12.43 s for a build after an edit. Under Native AOT the cold build of VerificationGlue took 20 s longer than under the JIT, xunit v3's 34 s longer and TUnit's 47 s longer. VerificationGlue's build after an edit took about the same time in both modes, because its generators took most of it. #595 cut that time under the JIT to 5.56 s and the cold build to 45.03 s. No run has measured VerificationGlue under Native AOT since #595.

The owner sets the limit from the first published run, as open decision 8 recommends. This design does not pick it. The limit then goes in `test/ColdBuild/budgets.json` as `MaxRatioToPlain`. The `cold-build` job of `ci.yml` runs the plain library and VerificationGlue suites under the JIT on each pull request, with the project files of the comparison, and fails when the ratio is over the limit. The job reports the ratio before a limit is set. It does not run the other frameworks, so it adds about four minutes at today's figures. The budgets that `budgets.json` holds today stay.

## The generator budget after an edit

The `--edit-budget` mode of `test/ColdBuild` fails a pull request when the VerificationGlue generators get slower in a build after an edit. The weekly comparison times that build but fails nothing.

- **What it builds.** It writes `Checks0` of the VerificationGlue suite, 3,334 tests with the 10 checks of `Checks.txt`. The project references the assemblies and the four generators as the package does, like the cold-build benchmark. It makes the edit of [Build after an edit](#the-measures): one untimed edit and build, then 5 timed ones.
- **What it reads.** It reads the seconds of `VerificationGlueGenerator`, `TestGenerator`, `MockGenerator` and `PlanGenerator` from the compiler's `/reportanalyzer` output, which `-p:ReportAnalyzer=true` turns on, and sums them. The sum is the measure, because one generator alone looks cheap when another one binds the test bodies first. It reads the compiler's own figures because an in-process `GeneratorDriver` on the same sources gave figures that do not match `csc` (#594).
- **Its line.** It fails when the median of the 5 sums is over `MaxGeneratorSecondsAfterAnEdit` in `budgets.json`. The `cold-build` job of `ci.yml` runs it on each pull request.
- **How the line was set.** The line is 4 s. The CI runner, Ubuntu with 4 logical processors and SDK 10.0.405, gave 3.03, 1.93, 1.84, 1.84 and 1.90 s after #592 and #593, a median of 1.90 s, and the line is about twice that. On macOS arm64 the median was 3.96 s after those changes and 20.86 s before them. The figure before them was not measured on the CI runner.

## What changes in test/ColdBuild

- The `--frameworks` mode becomes the cold-build part of `--compare`. The build with the generators off stays in the harness's own report and is not on the page, because no user builds that way.
- The suite text moves from `FrameworkSources` and `TestSources` into `Suites`. `TestSources` keeps the default mode's suite, which still needs `VerifyEquivalent`.
- TUnit is added.
- The VerificationGlue suite references the package instead of the assemblies.
- The measures other than cold build are added, and Native AOT is added.

## Delivery

Each step leaves a page that a reader can regenerate.

1. **Suites as files.** The six suite folders, TUnit, the package reference, the suite checks, and the cold-build measure under the JIT. The page has one measure. The pull request check for suite folders runs.
2. **The JIT measures.** Restore, build after an edit, size, discovery, the runs, fresh clone to first result, and the failing test under the JIT.
3. **Native AOT.** The `aot` job, publish, and the failure output from the published binaries.
4. **Stored results and the page.** The result files, `--page`, the page spec, `comparison.yml` with its schedule and its release call, and the link on the site. `cold-build-frameworks.yml` is removed.
5. **The budget.** `MaxRatioToPlain` in `budgets.json` and the pull request check, after the owner sets the limit.

## Open questions

- **Open decision 10.** If the owner decides against naming the other frameworks' numbers, the page shows VerificationGlue against the plain library only, and the harness stays public.
- **`dotnet test`.** Most CI jobs run `dotnet test`, which builds and then runs. The page times the steps one at a time. A row for `dotnet test` from a clean checkout would match a CI job more closely, and it would count the build twice if it were added to the headline.
- **A second machine.** The published figures come from Linux x64 only. A run on macOS arm64 or Windows x64 would show whether the order of the frameworks holds on other machines.
