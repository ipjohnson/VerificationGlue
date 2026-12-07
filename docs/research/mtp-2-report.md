# VerificationGlue on Microsoft.Testing.Platform 2.5.3

Research for the "A stable release" proposal, which would ship 1.0.0 on MTP 2.5 and 2.0.0 on MTP 3. The proposal is in `docs/next-star.md`, from ipjohnson/VerificationGlue#347. Date: 2026-12-02. The patch and the scripts are under `spikes/mtp2`.

The proposal shipped on 2026-12-07. ipjohnson/VerificationGlue#427 pinned MTP 2.5.3 and removed the `test-tools` feed, and the docs this report lists now name MTP 2.5.3 as the stack.

## Result

The product builds on MTP 2.5.3 with no source change. The version change causes no compile error and no warning, in Release, for net10.0 and net8.0. On MTP 2.5.3 the solution run passes all 16 spec projects and all 35 samples it runs, with exit code 0: 2,309 tests, 2,294 passed and 14 skipped. Its summary also counts 1 failure, which is the planned first attempt of a `[Retry]` test in `samples/TestsTimeLimits`. That test passes on its second attempt, and the preview counts it the same way. Every other test step of CI passes too: the xunit v3 conformance run (965 of 965), `eng/pack-and-consume.sh` with its Native AOT samples, the hardening cases (148 of 148), Stryker (14 of 14 mutants killed), the build job with TRX, and the net8 job (982 tests, 967 passed, 14 skipped, and the same superseded attempt).

A 1.0.0 on MTP 2.5 would need the change in `spikes/mtp2/mtp2.patch`, which sets eight version pins to 2.5.3 and removes the `test-tools` feed from two `NuGet.config` files. It would also need the doc changes listed in [What a 1.0.0 on MTP 2.5 needs](#what-a-100-on-mtp-25-needs), and a CI run on Linux and Windows, which this check did not do. No source file changes.

A user sees few differences, and none of them in the behaviour of VerificationGlue.Tests. Discovery, UID filters, TRX content with test output, the Retry extension, `[Retry]`, timeouts, cancellation, exit codes, VGT1001 and server mode behave the same. MTP 2.5.3 needs no preview feed and gives net8.0 a dedicated asset with no Native AOT warnings. It loses three command-line options of the preview that VerificationGlue does not use. [Differences](#differences) has the table.

The same machine on the MTP 3 preview gave 2,293 passed, 14 skipped and 1 real failure. The failure was `ExternAliasSpecs`, which unloaded an `AssemblyLoadContext` while a type initializer still loaded from it. It passed on MTP 2.5.3 and on main's CI at the same commit, so it is a race in the spec harness and not an MTP difference **(inference)**.

Each claim below is marked **(verified)** when a run showed it, or **(inference)** when it comes from reading code, packages or documentation.

## Pinned versions

| Component | Version | Where it is pinned |
|---|---|---|
| .NET SDK | 10.0.403, osx-arm64 | `global.json` |
| .NET 8 runtime | 8.0.31 | Installed on the machine |
| Microsoft.Testing.Platform | 2.5.3 | `Directory.Packages.props`, after the patch |
| Microsoft.Testing.Platform.MSBuild | 2.5.3 | `Directory.Packages.props`, after the patch |
| Microsoft.Testing.Extensions.TrxReport | 2.5.3 | `Directory.Packages.props`, `samples/TestsCi/TestsCi.csproj` and `samples/PackageConsumer/PackageConsumer.csproj`, after the patch |
| Microsoft.Testing.Extensions.TrxReport.Abstractions | 2.5.3 | `Directory.Packages.props`, after the patch |
| Microsoft.Testing.Extensions.Retry | 2.5.3 | `Directory.Packages.props` and `samples/TestsCi/TestsCi.csproj`, after the patch |
| The same five packages, for comparison | 3.0.0-preview.26566.9 | `Directory.Packages.props` at commit 978a937 |

Each of the five packages has a 2.5.3 on nuget.org, so no extension needed another 2.5.x. The restore used nuget.org alone **(verified)**.

## Findings

### Build

`dotnet build VerificationGlue.slnx -c Release --no-incremental` reports 0 warnings and 0 errors on MTP 2.5.3, as it does on the preview **(verified)**. The `src` projects build net10.0 and net8.0 in that build. The samples and the specs the net8 job runs build for net8.0 with `VerificationGlueTargetFramework=net8.0`, also with no error **(verified)**.

The APIs the adapter uses all exist in 2.5.3 with the same signatures **(verified by the build)**. Two of them were not in the spike of `docs/research/ide-report.md`: `RetryAttemptProperty`, which `[Retry]` and `[Repeat]` publish, and `TimeoutTestNodeStateProperty`, which a `[TimeLimit]` timeout publishes. Neither is marked `TPEXP` in 2.5.3 **(verified)**. The repository does not suppress TPEXP, and the build has no TPEXP diagnostic.

The packed `VerificationGlue.Tests` depends on MTP 2.5.3 for both net10.0 and net8.0 **(verified from the nuspec)**.

### Specs and samples

The MTP 2.5.3 column ran on this machine with `spikes/mtp2/ci-steps.sh`. The preview column ran on the same machine for the solution run, and comes from main's CI run 46876674126 at commit 978a937, on Linux, for the other steps.

| CI step | MTP 2.5.3 | MTP 3.0.0-preview.26566.9 |
|---|---|---|
| `dotnet test --solution VerificationGlue.slnx -c Release --no-build` | Exit 0. 16 spec projects and 35 samples. 2,309 tests, 2,294 passed, 14 skipped, 1 superseded `[Retry]` attempt. | Exit 2. 2,309 tests, 2,293 passed, 14 skipped, 1 superseded `[Retry]` attempt, 1 failed in `ExternAliasSpecs`, as above. |
| The xunit v3 conformance run of the five suites | 965 of 965 pass | Passes on CI |
| `eng/pack-and-consume.sh --no-build` | Passes, with every Native AOT publish and run on net10.0 and net8.0 | Passes on CI |
| The hardening job's step 2 to 5 cases | 148 of 148 pass. The budget checks were not run. | Passes on CI |
| `eng/run-stryker.sh` on `samples/TestsMutation` | 12 tests, 14 of 14 mutants killed | Passes on CI |
| The build job: build with `VerificationGlueReportTrx`, run the specs with `--report-trx`, then the NUnit projects | Exit 0 for each | Passes on CI |
| The net8 job | Exit 0. 33 samples and 4 spec projects, 982 tests, 967 passed, 14 skipped, 1 superseded `[Retry]` attempt | Passes on CI |

All rows of the MTP 2.5.3 column are **(verified)**.

The `dotnet test` summary lists `samples/TestsTimeLimits` as "failed with 1 error" and counts 1 failure, on both versions **(verified)**. The failure is the first attempt of `Reads_the_sandbox_rate`, which has `[Retry(2)]` and fails its first attempt on purpose. The project still exits 0, and so does the solution run on MTP 2.5.3. This is how SDK 10.0.403's `dotnet test` counts a superseded attempt, and it is not an MTP 2 difference.

The two failures in the pack-and-consume log are `Generated_source_matches_the_snapshot` on net10.0 and net8.0. The script changes the verified file to make them fail, and checks that they do.

### Behaviour a user sees

`spikes/mtp2/compare.sh` ran the same commands on both versions, on `samples/TestsGettingStarted`, `samples/TestsCi` and `spikes/mtp2/MtpProbe`. A diff of the outputs with times and paths taken out shows only the differences in the table below **(verified)**. These checks showed no difference:

| Check | Both versions |
|---|---|
| `--list-tests` | 2 tests in `TestsGettingStarted`, 4 in `TestsCi`, 7 in `MtpProbe` |
| `--filter-uid` with one UID | 1 test runs and passes, exit 0 |
| `--filter-uid` with a UID that does not exist | Exit 8 |
| `--minimum-expected-tests 3` on 2 tests | Exit 9 |
| `--report-trx` without the TRX extension | Exit 5 |
| A run with a failure | Exit 2 |
| TRX | The same rows and outcomes. Standard output and standard error appear once each, in `StdOut` and `StdErr`. A skip shows its reason. A `[TimeLimit]` timeout is `Failed` with the counter `timeout="1"`. |
| The Retry extension, `--retry-failed-tests 2` | The first attempt's TRX shows the failure, the second shows the pass, exit 0 |
| `dotnet test --project samples/TestsCi` with the CI guide's arguments | Exit 0, with a TRX file for each attempt |
| `[Retry(2)]` | The terminal shows the test as flaky, failed then passed. The TRX has one `Passed` row, with the attempt history in its output. |
| SIGINT during a test | Exit 3. The console shows the test's `TaskCanceledException` with "The test run summary does not count this failure". The TRX has no result. |
| VGT1001, `dotnet test` from a folder whose `global.json` has no runner setting | Fails with VGT1001, exit 1 |
| Server mode, with `spikes/ide/tools/server_probe.py` on `TestsGettingStarted` | 2 nodes with file, line, type and method. Running one UID runs only that test. The server reports itself as `test-anywhere 2.5.3`. The preview result is in `docs/research/ide-report.md`. |

The two places where the product works around the preview behave the same on MTP 2.5.3:

- A cancelled test is reported as an error. MTP 2.5.3 still has `CancelledTestNodeStateProperty`, but marks it obsolete with "Test frameworks should throw OperationCanceledException using the cancellation token passed by Microsoft.Testing.Platform instead of using this state." The preview removed it. So neither version gives the product a cancelled state to use **(verified from the 2.5.3 assembly)**.
- Output reaches TRX through `TrxMessagesProperty`. On MTP 2.5.3 the output appears once, not twice **(verified)**. Whether MTP 2.5.3's TRX extension would read `StandardOutputProperty` alone was not checked.

### Differences

| Difference | MTP 3.0.0-preview.26566.9 | MTP 2.5.3 | Cost | Evidence |
|---|---|---|---|---|
| Package feed | `VerificationGlue.Tests` needs the dnceng `test-tools` feed, and a restore from nuget.org alone fails with NU1102 | nuget.org alone | None. A user drops the feed from `NuGet.config`. | **(verified)**: pack-and-consume restored `samples/PackageConsumer` with a `NuGet.config` that has no `test-tools` source |
| MTP asset on net8.0 | `lib/netstandard2.0` | `lib/net8.0` | None | **(verified)** from `project.assets.json` |
| Native AOT warnings on net8.0 | `samples/AppTestsAot` on net8.0 gets three IL3000 and one IL2104 from `Microsoft.Testing.Platform`, which pack-and-consume allows | None | None. The allowance in pack-and-consume could go. | **(verified)** on MTP 2.5.3 on macOS. The preview warnings are from main's CI log, on Linux. |
| MTP asset on net10.0 | `lib/net10.0` | `lib/net9.0` | None | **(verified)** from `project.assets.json` |
| First line of every run | No banner | `Microsoft.Testing.Platform v2.5.3+0b1d8b5f7b (UTC 11/11/2026) [osx-arm64 - net10.0]` | None | **(verified)** |
| `--coverage-threshold-branch` and `--coverage-threshold-line` | Built into the platform | Absent | Lost feature. VerificationGlue does not use them. | **(verified)** from `--help` and `--info` |
| `--trx-mode` | In the TRX extension | Absent | Lost feature. VerificationGlue does not use it. | **(verified)** from `--help` |
| `--no-ansi` and `--no-progress` | Absent | Present, marked deprecated | None | **(verified)** from `--help` |
| `--show-stdout` and `--show-stderr` default | `Failed` | `All`, or `Failed` when MTP detects an AI agent | None seen. With and without the agent variables, and with `--output Detailed`, a passing test's output did not show on MTP 2.5.3. | **(verified)** on MTP 2.5.3 |
| One MTP version in a mixed solution | A `VerificationGlue.Tests` project brings MTP 3. MSTest 4.5.3 and TUnit depend on MTP 2.5.3, and xunit.v3 4.0.3 on 2.5.2. | All on MTP 2 | Unknown. `Directory.Build.targets` keeps the 3.x TRX extension away from NUnit and TUnit projects because it breaks them. On 2.5.3 that rule may no longer be needed. Not run. | **(inference)** from the nuspecs and `Directory.Build.targets` |
| A later move from 1.x on MTP 2 to 2.x on MTP 3 | Not applicable | Users move their MTP extensions with it | Unknown. `docs/next-star.md` cites TUnit's draft, which says MTP 2 extensions may not load on MTP 3. | **(inference)** |

### One source tree for both MTP majors

One source tree can serve both majors with no conditional compile symbol **(verified for the APIs the product uses today)**. The same `src` builds and passes on both versions. Only the package pins differ. A build could pick the pins from an MSBuild property in `Directory.Packages.props`, such as a `VerificationGlueMtpMajor` of 2 or 3, and pack each major from the same commit with a different version number **(inference, not built)**. `CiSampleSpecs` and pack-and-consume read the MTP version from `Directory.Packages.props`, and both passed with the 2.5.3 pins **(verified)**. The two pinned samples, the two `NuGet.config` files and the guide snippets would need the same switch. A conditional compile symbol becomes necessary only when an API exists in one major and not the other, such as `CancelledTestNodeStateProperty`, which the product does not use.

### net8.0

The net8.0 target uses MTP 2's dedicated `lib/net8.0` asset for `Microsoft.Testing.Platform`, `Microsoft.Testing.Platform.MSBuild` and `Microsoft.Testing.Extensions.TrxReport.Abstractions` with no project change **(verified)**. `docs/north-star.md` and `docs/design/tests.md` say that net8.0 uses the `netstandard2.0` asset of MTP 3. That stays true only on MTP 3.

### What a 1.0.0 on MTP 2.5 needs

- The change in `spikes/mtp2/mtp2.patch`: the five pins in `Directory.Packages.props`, the extension pins in `samples/TestsCi/TestsCi.csproj` and `samples/PackageConsumer/PackageConsumer.csproj`, and the `test-tools` source and its mapping removed from `NuGet.config` and `samples/PackageConsumer/NuGet.config` **(verified)**.
- Doc changes. These files name the MTP 3 preview or the `test-tools` feed as the current stack **(verified by search)**: `README.md`, `docs/north-star.md`, `docs/releasing.md`, `docs/design/tests.md`, `docs/design/hardening.md`, `docs/design/processes.md`, `docs/design/time-limits-and-attempts.md`, `docs/design/verification-glue.md`, `docs/guide/getting-started-tests.md`, `docs/guide/getting-started-aspnetcore.md`, `docs/guide/ci-setup-with-trx-and-retries.md`, `docs/guide/migrate-from-xunit.md`, `docs/guide/migrate-from-webapplicationfactory.md`, `src/VerificationGlue.Tests/README.md` and `src/VerificationGlue.Tests/llms.txt`. The getting-started guide's `NuGet.config` section and its NU1102 note go away.
- Comment changes in eight sample projects, three generator spec harnesses, `test/VerificationGlue.Tests.Specs/VerificationGlue.Tests.Specs.csproj` and `TestFramework.cs`, which say the specs or samples run on the MTP 3 preview. The harnesses avoid loading the preview in xunit specs. On MTP 2.5.3 that is no longer necessary, but it does no harm **(inference)**.
- A CI run of the patch on Linux, and the release-candidate workflow on macOS and Windows.
- The owner's decision to change the north star's rule that 1.0.0 ships only after MTP 3 is stable.

## Not checked

- Linux and Windows. Every MTP 2.5.3 run was on macOS arm64.
- The preview's results for the steps other than the solution run on this machine. The comparison uses main's CI run on Linux for those.
- The budget checks of the hardening job, the run reports and the completion gate, the cold-build job and the mock sweep. The last two run no tests on MTP.
- Visual Studio, Rider and VS Code with the product on MTP 2.5.3. Only the server-mode probe ran.
- Whether NUnit3TestAdapter 5.2.0 and TUnit start with the 2.5.3 TRX extension, which would let `Directory.Build.targets` drop its exclusions.
- Whether MTP 2.5.3's TRX extension reads `StandardOutputProperty`, which would make `TrxMessagesProperty` unnecessary on MTP 2.
- MTP 2.5.0 to 2.5.2 as a lower bound, and later 2.x releases.
- Reporting cancellation by throwing `OperationCanceledException`, as MTP 2.5.3's obsolete message suggests.
