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

## A suite folder

| File | Holds |
|---|---|
| `Project.csproj` | The project file, with the pinned version of every package |
| `Class.cs` | One test class, with `$Namespace$`, `$Class$` and `$Tests$` |
| `Test.cs` | One test method, with `$Test$`, `$Setup$` and `$Checks$` |
| `EmptyTest.cs` | One test method with an empty body, with `$Test$` |
| `Checks.txt` | The 10 checks, one line each, in the order of the design |
| `Failing.cs` | The failing test method, with `$Setup$` |
| `Files` | Files the framework's `dotnet new` template adds, copied into each project as they are |
| `README.md` | The documentation page each choice comes from |

`$Id$` and `$Name$` in the setup and the checks become the id and the name of each test. `$VerificationGlueVersion$` in `Project.csproj` becomes the version of the packed packages.

`Shared` holds the text that no suite changes: `Order.cs`, the setup of the checks in `Setup.txt`, the setup of the failing test in `Failing.txt`, and in `Breaks.txt` one setup for each check that breaks it.

To change how a framework's suite is written, change only its folder. The design gives [the rules a change keeps](../../../docs/design/comparison.md#how-another-frameworks-authors-change-their-suite).
