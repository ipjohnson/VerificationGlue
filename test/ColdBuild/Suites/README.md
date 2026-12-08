# The comparison suites

Each folder here holds one framework's text of the suite that [the published comparison](../../../docs/design/comparison.md) times. `ComparisonSuites` writes every suite from these files:

```sh
dotnet run --project test/ColdBuild -c Release -- --suites --packages <folder> --output artifacts/comparison
```

`<folder>` holds the packed `VerificationGlue`, `VerificationGlue.Mocks` and `VerificationGlue.Tests` packages, which `dotnet pack` of each project in `src` writes. `--tests` sets the number of tests, 10,000 by default, and `--assemblies` the number of projects they spread over, 3 by default. `--check` then restores, builds and runs every project it wrote. Each suite must pass with the number of tests it was written with, the failing test must fail, and each break test must fail.

The work folder `artifacts/comparison/work` gets one folder for each suite with these projects:

| Project | Holds |
|---|---|
| `Checks0` to `Checks2` | The tests, each with the setup of `Shared/Setup.txt` and the 10 checks of the suite's `Checks.txt` |
| `Empty0` to `Empty2` | The same tests with empty bodies |
| `Failing` | The one failing test of the suite's `Failing.cs`, with the setup of `Shared/Failing.txt` |
| `Breaks` | One test for each check, with the setup of the same line of `Shared/Breaks.txt` and only that check |

`artifacts/comparison/suites.json` lists each project and the line of the failing check in `Failing.cs`.

## Timing the suites

`eng/compare-frameworks.sh` packs the VerificationGlue packages into `artifacts/comparison/feed` and runs the comparison under the JIT and under Native AOT:

```sh
dotnet run --project test/ColdBuild -c Release -- --compare --packages <folder> --output artifacts/comparison
```

`--compare` writes the suites as `--suites` does and checks the `Failing` and `Breaks` projects of each. Then it times the measures of the `Checks` projects of each suite under the JIT, and again under Native AOT, in this order. `--jit` or `--aot` runs one of the two. Each measure runs its runs in turn, the order of the suites turns one place from one run to the next, and a step that exits with a code other than 0 fails the run.

| Measure | Runs | What is timed |
|---|---:|---|
| Restore | 3 | `dotnet restore --disable-build-servers` of each project after its `obj` folder is deleted, with the packages already in `artifacts/comparison/packages`, summed |
| Cold build | 3 | `dotnet build -c Release --no-restore --no-incremental --disable-build-servers` of each project, summed |
| Build after an edit to one test | 5 | `dotnet build -c Release --no-restore` of `Checks0` with build servers on, after the `"x"` of check 3 in a different test changes. An untimed edit and build of each suite starts the build servers first |
| Publish | 3 | Under Native AOT only, `dotnet publish -c Release --no-build --disable-build-servers` of each project after the cold build, summed. The native code in `obj` and the publish folder are deleted before each run, so that each run compiles. A publish over 30 minutes stops, is not repeated, and shows as "over 30 min" |
| Size of the output | 1 | The bytes of `bin/Release/net10.0` under the JIT, or of the publish folder under Native AOT, of each project without `.pdb` and `.dbg` files and `.dSYM` folders, summed |
| Discovery | 10 | The test executable with the arguments of `ListTests.txt`, for each project, summed |
| Run of the whole suite | 10 | The test executable with no arguments, for each project in turn, summed |
| Run of one test by ID | 10 | The test executable with the arguments of `OneTest.txt` for the middle test of `Checks0` |

The test executable is the app host in `bin` under the JIT, and the published binary under Native AOT. The plain library has no executable, so it has no figure for discovery and the runs, and under Native AOT none for publish and size. Before the timed runs of a measure, an untimed run checks the counts: each listing gives the number of tests of its project, each project runs all its tests with none failed, and `OneTest.txt` runs exactly one test. `--repeat` sets the runs of every measure, and `--tests` and `--assemblies` set the size as for `--suites`.

Under Native AOT the harness writes the suites again under `artifacts/comparison/work/aot`, with the project file of [a suite folder](#a-suite-folder) for Native AOT, and every `dotnet` step gets `-r` with the runtime identifier of the machine. A suite whose folder holds `NoNativeAot.md` is not written or timed. Each of its figures shows "not supported", and the page prints the reason from that file.

Under the JIT the run also times the cold build of the `Empty` projects, 3 runs by default. In each mode it runs the `Failing` project of each suite with a test executable, the published binary under Native AOT, and keeps its output with the work folder, each duration, a random seed and each hash of 32 or more hex digits replaced, and with no colour codes.

The run writes `artifacts/comparison/results.json`, with the settings, the machine of each mode, the runtime identifier, and for each suite and mode the resolved packages, the bytes of the output, the seconds of each run and the output of the failing test. It also writes `artifacts/comparison/comparison.md`, the page of [`docs/comparison.md`](../../../docs/comparison.md) from this one run. `--reason` records why the run ran: `schedule`, `release` or `manual`, the default.

## The stored results and the page

[`.github/workflows/comparison.yml`](../../../.github/workflows/comparison.yml) runs the two modes in two jobs and joins their results into one file. It keeps the file as the `comparison-result` artifact of the run for 90 days, and a release run also attaches it to the version's GitHub release. It then starts [`.github/workflows/docs-pages.yml`](../../../.github/workflows/docs-pages.yml), which downloads every kept result into one folder and writes the page from every file there before it builds the site:

```sh
dotnet run --project test/ColdBuild -c Release -- --join jit/results.json --join aot/results.json --store artifacts/comparison/results
dotnet run --project test/ColdBuild -c Release -- --page artifacts/comparison/results --write docs/comparison.md
```

[`comparison.json`](../comparison.json) pins the .NET SDK, which the harness writes into a `global.json` of the work folder, and the runner label of the workflow. It names the baseline run of the history by its file name without `.json`. The committed `docs/comparison.md` is the page with no stored run, and `ComparisonPageSpecs` fails when it is not.

## A suite folder

| File | Holds |
|---|---|
| `Project.csproj` | The project file, with the pinned version of every package |
| `Project.Aot.csproj` | The project file under Native AOT, when it differs by more than `PublishAot`. Without it, the harness adds `<PublishAot>true</PublishAot>` to the first property group of `Project.csproj` |
| `NoNativeAot.md` | Why the framework cannot publish with Native AOT, in one paragraph, when it cannot |
| `Class.cs` | One test class, with `$Namespace$`, `$Class$` and `$Tests$` |
| `Test.cs` | One test method, with `$Test$`, `$Setup$` and `$Checks$` |
| `EmptyTest.cs` | One test method with an empty body, with `$Test$` |
| `Checks.txt` | The 10 checks, one line each, in the order of the design |
| `Failing.cs` | The failing test method, with `$Setup$` |
| `Files` | Files the framework's `dotnet new` template adds, copied into each project as they are |
| `ListTests.txt` | The arguments of the test executable that list its tests, one to a line |
| `OneTest.txt` | The arguments of the test executable that run one test, one to a line, with `$Namespace$`, `$Class$` and `$Test$` |
| `README.md` | The documentation page each choice comes from |

The plain library has no executable, so its folder has no `ListTests.txt` and no `OneTest.txt`.

`$Id$` and `$Name$` in the setup and the checks become the id and the name of each test. `$VerificationGlueVersion$` in `Project.csproj` becomes the version of the packed packages.

`Shared` holds the text that no suite changes: `Order.cs`, the setup of the checks in `Setup.txt`, the setup of the failing test in `Failing.txt`, and in `Breaks.txt` one setup for each check that breaks it.

To change how a framework's suite is written, change only its folder. The design gives [the rules a change keeps](../../../docs/design/comparison.md#how-another-frameworks-authors-change-their-suite).
