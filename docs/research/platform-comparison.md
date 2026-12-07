# What other platforms offer

Status: research, 2026-12-02. Parent: [`docs/next-star.md`](../next-star.md).

This report compares VerificationGlue with test tooling on .NET and on other platforms. It answers two questions for the next star: what do we lack, and where are we ahead.

## Result

- No .NET test framework has checks that search for a failing input built in. Go is the only platform whose default test command ships fuzzing, fake time and a race detector.
- The accepted standard for a searching check is the same on every platform that has one. The tool reduces the failing input without user code, stores it, runs it first on the next run, and prints a handle that replays it.
- Mutation results on the changed lines of a pull request are the strongest published evidence that a suite checks behaviour. Google shows them in code review. Arcmutate sells the same for Java. Stryker.NET has `since` and `baseline` and an `mtp` runner in preview.
- No .NET test framework runs a sweep of real third-party code on its changes. The mock shape sweep in this repository is the closest thing found.
- TUnit is the only test tool found, on any platform, that publishes build time beside run time. No tool found runs its comparison on every change.
- Microsoft.Testing.Platform 3 has no release date. All four other .NET frameworks ship on MTP 2.
- A container built for each test, an app started for each test, and mocks as test parameters are rare on every platform.
- Our cold-build cost is the largest measured weakness. On one CI runner, 10,000 tests with 10 checks each took 3.45 times as long to build as a plain library under VerificationGlue, and 1.51 to 2.08 times as long under xunit v3, NUnit and MSTest. [What generating code for each Verify call costs](verify-build-cost.md) has the breakdown of the per-call design that was removed.

## How to read this

Each fact about another tool was read on its linked page on 2026-12-02, through research agents that fetched the page. A fact marked **(not confirmed)** comes from memory or from a secondary source. A fact marked **(inference)** is a conclusion of this report. Facts about VerificationGlue name the file they come from.

## 1. The .NET frameworks today

| Framework | Version | Platform | Native AOT | Limits stated for AOT |
|---|---|---|---|---|
| xunit v3 | 4.0.3, 2026-11-09 | MTP 2 by default | Since 4.0.0, through source generators and separate `.aot` packages | No generic test methods, no `Assert.Equivalent`, .NET 9 at least, C# only. A failure prints `{ ··· }` for the members of an object. |
| MSTest | 4.5.3, 2026-11-11 | MTP 2.5.3 | Since 4.4, through a source generator that `PublishAot` turns on | No generic test methods, no `ref`, `out` or `in` parameters, some reflective fallbacks |
| NUnit | 5.0.0, 2026-09-27 | MTP 2 through NUnit3TestAdapter 6.0.0 | None | An open issue proposes an AOT test suite |
| TUnit | 1.90.2, 2026-12-01 | MTP 2.5.3 | Source generation is the default mode | F# and VB run in reflection mode |
| VerificationGlue | 0.8.0-dev | MTP 3 preview | Every package, checked in CI by `eng/pack-and-consume.sh` | No generator for F# and VB (`docs/design/tests.md`) |

Sources: [xunit v3 Native AOT](https://xunit.net/docs/getting-started/v3/native-aot), [MSTest source generation](https://devblogs.microsoft.com/dotnet/mstest-source-generation/), [NUnit release notes](https://docs.nunit.org/articles/nunit/release-notes/framework.html), [TUnit engine modes](https://tunit.dev/docs/execution/engine-modes).

### Microsoft.Testing.Platform 3

- The latest stable version is 2.5.3, published 2026-11-11. No 3.0 version is on nuget.org.
- The previews ship on the dnceng `test-tools` feed. The `main` branch of microsoft/testfx pins `3.0.0-preview.26580.3`.
- No roadmap or target date was found. The milestone "MSTest 5.0 / MTP 3.0" has no due date.
- The unreleased changelog lists the breaking changes. They include the removal of `CancelledTestNodeStateProperty`, the removal of the dedicated net8.0 and net9.0 assets, and renamed command-line options.
- TUnit has a draft pull request for MTP 3 that is on hold until MTP 3 ships to nuget.org. It notes that MTP 2 extensions may not load with MTP 3.
- No MTP 3 plan was found for NUnit.

Sources: [MTP changelog](https://github.com/microsoft/testfx/blob/main/docs/Changelog-Platform.md), [testfx milestones](https://github.com/microsoft/testfx/milestones), [TUnit pull request 7858](https://github.com/thomhurst/TUnit/pull/7858).

`docs/research/ide-report.md` records that the spike adapter needed no source change between MTP 2.5.3 and the MTP 3 preview for the APIs it uses. The product has not been built against MTP 2.5.3.

### Published benchmarks

TUnit publishes benchmarks that GitHub Actions regenerates each week with BenchmarkDotNet. Run time and build time are separate tables. The clean build of one project on 2026-11-29 took 2.253 s for TUnit, 1.981 s for MSTest, 1.896 s for NUnit and 1.869 s for xunit v3. The fastest run-time rows are the Native AOT builds of TUnit and xunit v3.

An independent benchmark on Meziantou's blog measured 10,000 tests on an Apple M5 Pro with .NET SDK 10.0.400:

| Measure | xunit v3 | NUnit | MSTest | TUnit |
|---|---:|---:|---:|---:|
| Run on the JIT | 743 ms | 1,100 ms | 311 ms | 575 ms |
| Run under Native AOT | 249 ms | none | 144 ms | 211 ms |
| Native AOT publish | 43.3 s | none | 84 min | 23.2 s |
| Cold build | 542 ms | 510 ms | 606 ms | 1,200 ms |

The author attributes the MSTest publish time to an analyzer defect that .NET 11 fixes. A run of one test took 146 to 204 ms on the JIT and 24 to 28 ms under Native AOT.

Sources: [TUnit benchmarks](https://tunit.dev/docs/benchmarks), [TUnit build time](https://tunit.dev/docs/benchmarks/engine/BuildTime), [Meziantou's benchmark](https://www.meziantou.net/benchmarking-dotnet-test-frameworks-xunit-v3-nunit-mstest-and-tunit.htm).

Our matched figures are in `docs/design/verification-glue.md`, Performance. `test/ColdBuild` with `--frameworks` builds the same 10,000 tests in three assemblies as a plain library, under xunit v3, NUnit and MSTest, and under VerificationGlue with the real `[VerifyTest]`, in one job. Each body is empty or holds 10 checks written in each framework's own style. [Run 47817495450](https://github.com/ipjohnson/VerificationGlue/actions/runs/47817495450) at `16d980b`, on a 4-core Ubuntu CI runner, took these median seconds:

| Build | Empty bodies | Ratio to plain | 10 checks per test | Ratio to plain |
|---|---:|---:|---:|---:|
| Plain library | 5.3 | 1.00 | 17.5 | 1.00 |
| xunit v3 | 7.8 | 1.47 | 32.7 | 1.86 |
| NUnit | 6.7 | 1.25 | 36.4 | 2.08 |
| MSTest | 9.8 | 1.84 | 26.4 | 1.51 |
| VerificationGlue | 26.0 | 4.88 | 60.5 | 3.45 |
| VerificationGlue, generators off | 6.7 | 1.26 | 35.1 | 2.00 |

These seconds do not compare with the table above. That benchmark ran on another machine, and it does not say what its test bodies hold. The ratios to the plain library compare builds on the same runner.

### Other .NET tools

| Need | Tool | State |
|---|---|---|
| Property-based tests | FsCheck 3.6.0 | Packages for xunit and NUnit. Model-based testing is in `FsCheck.Experimental`. |
| Property-based tests | CsCheck 5.0.2 | No reflection and compatible with AOT. Random shrinking with no shrinker code. `SampleModelBased`, `SampleMetamorphic` and `SampleParallel`, which checks a parallel result against the possible sequential orders. Called inside any test method. |
| Property-based tests | Hedgehog 2.0.4 | Integrated shrinking. Packages for xunit v3 and NUnit. |
| Property-based tests | Hegel | A beta from Antithesis with a C# and F# frontend over an engine that comes from Hypothesis. |
| Fuzzing | SharpFuzz 2.3.0 | Supports AFL and libFuzzer. dotnet/runtime uses it for its own libraries. No test framework has fuzzing built in. |
| Schedule exploration | Microsoft Coyote | 1.7.11 from 2024-03-18 is the latest on nuget.org. The repository has a commit for a 1.8.0 release dated 2026-11-26. No maintained alternative was found. |
| Controlled time | `Microsoft.Extensions.TimeProvider.Testing` 11.0.1 | `FakeTimeProvider`. No framework was found that gives it to a test by default **(not confirmed as a full negative)**. |
| Mutation testing | Stryker.NET 5.2.0 | The `mtp` runner is documented as a preview. `since` limits a run to changed code, and `baseline` reuses a stored report. |
| Test selection | `Microsoft.Testing.Extensions.AffectedTests` | Experimental. It records a map from source to tests and selects from it. The testfx setup needs an MTP 3 preview. |
| Flaky history | MTP report extensions | `--report-azdo-flaky-history` and `--report-gh-history` keep a history. No framework has a quarantine attribute. |
| Coverage | `Microsoft.Testing.Extensions.CodeCoverage`, `coverlet.MTP` | Coverage under Native AOT needs a publish property and is shown for MSTest. |

Sources: [FsCheck](https://fscheck.github.io/FsCheck/RunningTests.html), [CsCheck](https://github.com/AnthonyLloyd/CsCheck), [Hegel](https://github.com/hegeldev/hegel), [SharpFuzz](https://www.nuget.org/packages/SharpFuzz), [Coyote commits](https://github.com/microsoft/coyote/commits/main), [Stryker.NET configuration](https://stryker-mutator.io/docs/stryker-net/configuration/), [affected test selection](https://github.com/microsoft/testfx/blob/main/docs/affected-test-selection.md), [MTP test reports](https://learn.microsoft.com/en-us/dotnet/core/testing/microsoft-testing-platform-test-reports), [MTP code coverage](https://learn.microsoft.com/en-us/dotnet/core/testing/microsoft-testing-platform-code-coverage).

## 2. Checks that search for failures

Only Go ships these checks in its default test command. Every other tool below is a separate install.

### Property-based tests

| Tool | What the user writes | What comes back |
|---|---|---|
| Hypothesis, Python | A test over strategies, or a `RuleBasedStateMachine` with rules, preconditions and invariants | The smallest failing input. A stateful failure prints a program of steps that runs as written. |
| QuickCheck, Haskell | A property over `Arbitrary` types, with a `shrink` function written for each type | A counterexample and a seed. The seed is not stable across versions. |
| PropEr, Erlang | State machine callbacks: `command`, `precondition`, `next_state`, `postcondition` | The smallest command sequence. `parallel_commands` checks results against a serial order. |
| fast-check, JavaScript | A property, or commands with `check` and `run`, and a scheduler that orders promise resolution | Seed, path, counterexample and shrink count. Seed and path replay the run. |
| jqwik, Java | `@Property` with `@ForAll` parameters | Original sample, reduced sample and seed. The project is in maintenance mode. |
| proptest, Rust | Strategy values | Failures saved under `proptest-regressions/` to commit. It sees passive maintenance. |
| Kotest, Kotlin | `checkAll` and `forAll` | The failed seed is saved and used again until the test passes. |

Hypothesis sets the standard:

- Shrinking is integrated. The generator controls it, the user writes no shrinker, and a reduced value keeps the invariants of its generator.
- A database under `.hypothesis/examples` stores each failure and replays it first on later runs.
- A failure prints `@reproduce_failure` with a blob. `@seed` and `--hypothesis-seed` set the seed.
- Health checks fail a test whose generator is too slow or filters too much.
- `target()` steers the search to maximise a number.
- The ghostwriter writes test source for round trips and equivalent functions.
- HypoFuzz runs the same tests under coverage guidance. The CrossHair backend generates inputs with a solver. That setting is experimental.

Sources: [Hypothesis stateful tests](https://hypothesis.readthedocs.io/en/latest/stateful.html), [replaying failures](https://hypothesis.readthedocs.io/en/latest/tutorial/replaying-failures.html), [integrated shrinking](https://hypothesis.works/articles/integrated-shrinking/), [fast-check race conditions](https://fast-check.dev/docs/advanced/race-conditions/), [PropEr state machines](https://proper-testing.github.io/apidocs/proper_statem.html), [jqwik](https://github.com/jqwik-team/jqwik), [proptest](https://github.com/proptest-rs/proptest), [Kotest seeds](https://kotest.io/docs/proptest/property-test-seeds.html).

### Fuzzing in the test workflow

- **Go.** A `FuzzXxx` function with seed inputs runs as a unit test under `go test`. `go test -fuzz` searches. A failure is reduced and written to `testdata/fuzz/FuzzXxx/`, and it then runs in every `go test`. Arguments are limited to primitives, strings and byte slices.
- **Jazzer, Java.** `@FuzzTest` on JUnit replays a directory of inputs by default and fuzzes when `JAZZER_FUZZ=1` is set.
- **bolero, Rust.** One harness runs under libFuzzer, AFL, Honggfuzz or the Kani model checker. `cargo test` replays the corpus.
- **OSS-Fuzz.** A service that runs a project's fuzz targets with several engines and reports bugs in private.

Sources: [Go fuzzing](https://go.dev/doc/security/fuzz/), [Jazzer](https://github.com/CodeIntelligenceTesting/jazzer), [bolero](https://camshaft.github.io/bolero/features/unified-interface.html), [OSS-Fuzz](https://google.github.io/oss-fuzz/).

### Time, schedules and simulation

- **Go `testing/synctest`.** In the standard library since Go 1.25. A test runs in a bubble with a fake clock. Time moves only when every goroutine in the bubble is blocked. It does not explore schedules.
- **loom, Rust.** Runs a closure under every execution up to a preemption bound.
- **shuttle, Rust.** Random and PCT scheduling. A failure prints a schedule string that replays it.
- **Lincheck, Kotlin.** Checks that concurrent operations are linearizable. It returns the smallest scenario and the interleaving of each thread.
- **Fray, JVM.** A JUnit extension with PCT and POS scheduling and replay.
- **turmoil and madsim, Rust.** One thread, virtual time and a simulated network with partitions.
- **FoundationDB and TigerBeetle.** Each runs its whole cluster in one deterministic process with injected faults. A seed and a commit replay a run. Both are internal to their project.
- **Antithesis.** A commercial service. The user gives container images, a workload and SDK assertions. A deterministic hypervisor injects faults and returns exact reproductions. It has a .NET SDK.
- **Jepsen.** Runs a test against real nodes and checks the history. It is not deterministic.

Sources: [testing/synctest](https://pkg.go.dev/testing/synctest), [loom](https://docs.rs/loom/latest/loom/), [shuttle](https://docs.rs/shuttle/latest/shuttle/), [Lincheck releases](https://github.com/JetBrains/lincheck/releases), [Fray](https://github.com/cmu-pasta/fray), [turmoil](https://docs.rs/turmoil/latest/turmoil/), [FoundationDB testing](https://apple.github.io/foundationdb/testing.html), [TigerBeetle VOPR](https://github.com/tigerbeetle/tigerbeetle/blob/main/docs/internals/vopr.md), [Antithesis docs](https://antithesis.com/docs/).

### Proof and run-time checkers

- **Kani, Rust.** A `#[kani::proof]` harness. `cargo kani` returns a proof or a counterexample, and it can write the counterexample as a `#[test]`.
- **P.** State machines and monitors. The checker explores message and failure orders and returns a trace. It is used at AWS.
- **Go race detector.** `go test -race` reports both stacks of a data race on an executed path.
- **Miri, Rust.** `cargo miri test` finds undefined behaviour and data races, one execution for each seed.

Sources: [Kani](https://model-checking.github.io/kani/usage.html), [P](https://p-org.github.io/P/), [Go race detector](https://go.dev/doc/articles/race_detector), [Miri](https://github.com/rust-lang/miri).

### What recurs

1. Integrated shrinking with no shrinker written by the user.
2. The failing input is stored and replayed first on the next run.
3. A failure prints a handle to copy: a seed, a path, a blob, a schedule string or a command.
4. Model tests from commands with preconditions and postconditions, reduced to the shortest sequence that runs.
5. A controlled scheduler with schedules that replay.
6. Fake time and a simulated network in one thread.
7. One harness under several engines: random, coverage-guided and solver.
8. A counterexample turned into an ordinary regression test.

## 3. Proof that a suite is good

### Mutation testing

- **PIT, Java.** It records line coverage for each test and runs only the tests that reach a mutant. Its incremental mode is marked experimental.
- **Arcmutate.** A commercial add-on to PIT. It analyses only the mutants on the changed lines of a pull request.
- **StrykerJS.** `--incremental` reuses a mutant's result when its killing test did not change. A dashboard hosts the report and a badge.
- **cargo-mutants, Rust.** It needs no change to the source tree. `--in-diff` limits a run to changed code.
- **mutmut, Python.** It records which tests reach which functions and resumes a stopped run.
- **Google.** Mutants are shown in code review. The 2021 paper reports more than 24,000 developers and more than 1,000 projects. A later paper finds that developers who see mutants write more tests.
- **Meta.** In 2025 a language model wrote mutants for a described concern and then tests that kill them. Engineers accepted 73% of the tests.

Sources: [PIT](https://pitest.org/faq/), [Arcmutate git integration](https://docs.arcmutate.com/docs/git-integration.html), [StrykerJS incremental](https://stryker-mutator.io/docs/stryker-js/incremental/), [cargo-mutants](https://mutants.rs/pr-diff.html), [mutmut](https://mutmut.readthedocs.io/en/latest/), [Practical Mutation Testing at Scale](https://arxiv.org/abs/2102.11378), [Does mutation testing improve testing practices?](https://arxiv.org/abs/2103.07189), [Meta ACH](https://arxiv.org/abs/2501.12862).

### Test selection

| Tool | Built in | Selects from |
|---|---|---|
| Bazel | Yes | The dependency graph. A test runs again only when it or a dependency changed. |
| Go | Yes | A cache keyed by the test binary and the files and environment variables the test read |
| Jest and Vitest | Yes | Git and the static module graph. Dynamic imports are missed. |
| pytest-testmon | No | Coverage data from earlier runs |
| Develocity Predictive Test Selection | No, commercial | A model trained on changes and outcomes |
| Datadog Test Impact Analysis | No, commercial | Coverage for each test against the changed files |

Sources: [Bazel user manual](https://bazel.build/docs/user-manual), [the go command](https://pkg.go.dev/cmd/go), [Jest CLI](https://jestjs.io/docs/cli), [Vitest CLI](https://vitest.dev/guide/cli), [pytest-testmon](https://testmon.org/), [Predictive Test Selection](https://docs.develocity.ai/predictive-test-selection/).

### Flaky tests

- Bazel, cargo-nextest and Playwright each report a test that fails and then passes as flaky, a third outcome beside passed and failed.
- cargo-nextest can make a flaky result fail the run.
- Datadog runs a new test up to ten times before it trusts it. It has the states active, quarantined, disabled and fixed.
- The Gradle retry plugin says that retries alone do not handle flaky tests.
- Google reported that about 1.5% of test runs gave a flaky result and that almost 16% of tests had some flakiness.

Sources: [nextest retries](https://nexte.st/docs/features/retries/), [Playwright retries](https://playwright.dev/docs/test-retries), [Gradle test-retry plugin](https://github.com/gradle/test-retry-gradle-plugin), [Flaky tests at Google](https://testing.googleblog.com/2016/05/flaky-tests-at-google-and-how-we.html).

### Coverage

Go has `-cover` in its default tool. Coverage for each test exists in coverage.py through dynamic contexts. PIT, StrykerJS and testmon collect it for their own use and do not show it to the user.

Sources: [Go coverage](https://go.dev/doc/build-cover), [coverage.py contexts](https://coverage.readthedocs.io/en/latest/contexts.html).

## 4. Sweeps of real code

| Project | Size | When it runs | A regression is |
|---|---|---|---|
| Rust crater | Crates from crates.io and some repositories | On request for a pull request. A build-and-test run takes 5 to 6 days. | A difference between two toolchains |
| Scala 3 Open Community Build | Up to 1,000 projects for each job | Each week, and on demand | A project that stops building or passing |
| TypeScript top repositories | The top N repositories by stars | On request for a pull request, in about 30 minutes | An error that only the new version reports |
| mypy_primer | 149 projects in its example | On each mypy pull request, in 6 shards | A difference in output from the merge base |
| Ruff ecosystem check | 58 projects by default | On each pull request | A difference in linter or formatter output |
| vite-ecosystem-ci | 37 suites | Three days a week, and on request | A suite that fails |
| F# compiler | One library listed | On each pull request | A build that fails |

No sweep of this kind was found in dotnet/runtime, Roslyn or a .NET test framework.

`docs/design/mocks-shape-sweep.md` describes our one sweep. The `mock-sweep` job generates a mock for 1,452 public interfaces of the BCL and the top 100 NuGet packages on each pull request. It compares each outcome with `test/MockSweep/classifications.tsv`.

Sources: [crater](https://rustc-dev-guide.rust-lang.org/tests/crater.html), [Scala 3 community build](https://github.com/VirtusLab/community-build3), [TypeScript bot](https://github.com/microsoft/TypeScript/wiki/Triggering-TypeScript-Bot), [mypy_primer](https://github.com/hauntsaninja/mypy_primer), [Ruff contributing](https://docs.astral.sh/ruff/contributing/), [vite-ecosystem-ci](https://github.com/vitejs/vite-ecosystem-ci), [F# regression testing](https://fsharp.github.io/fsharp-compiler-docs/regression-testing-pipeline.html).

## 5. Published comparisons

| Tool | Compares with | Build time included | Reproducible | Runs |
|---|---|---|---|---|
| cargo-nextest | `cargo test`, on nine pinned projects | No, and the page says so | Hardware, commands and method are given | Once, on Rust 1.66.0 |
| Bun | Jest and Vitest, on one suite | Not applicable | A harness is in the repository | Not stated |
| Vitest | Jest | No numbers on the comparison page | No | No |
| TUnit | xunit v3, NUnit, MSTest | Yes, as its own table | BenchmarkDotNet in the repository | Each week |

No tool found runs its comparison on every change. No official benchmark of Swift Testing against XCTest was found.

Sources: [nextest benchmarks](https://nexte.st/docs/benchmarks/), [Bun test harness](https://github.com/oven-sh/bun/tree/main/bench/test), [Vitest comparisons](https://vitest.dev/guide/comparisons).

## 6. The features we already have, on other platforms

### Sub-expression values from a plain condition

| Tool | How | Limit |
|---|---|---|
| pytest | An import hook rewrites `assert` in test modules | A helper module must be registered |
| Swift Testing | The `#expect` and `#require` macros | Not on Embedded Swift |
| Kotlin power-assert | A compiler plugin | Still experimental in Kotlin 2.5.0 |
| Spock | Every condition in a `then:` block | A value changed by a side effect prints its later state |
| Catch2 | Overloaded operators | A condition with `&&` or `\|\|` does not compile |
| Rust | `assert!` prints only the text. The `assert2` crate prints values. | The original source text needs a nightly feature |
| Go | No assertions in the standard library, by design | None |

This is standard on Python and Swift and missing in .NET outside VerificationGlue **(inference)**. xunit v3 under Native AOT prints `{ ··· }` for the members of an object.

Sources: [pytest assert](https://docs.pytest.org/en/stable/how-to/assert.html), [Swift Testing vision](https://github.com/swiftlang/swift-evolution/blob/main/visions/swift-testing.md), [Kotlin power-assert](https://kotlinlang.org/docs/power-assert.html), [Catch2 assertions](https://github.com/catchorg/Catch2/blob/devel/docs/assertions.md).

### Fixtures and containers

- pytest fixtures are named by parameter, have five scopes and tear down in reverse order.
- Playwright fixtures are created when a test asks for them. A test-scoped fixture is isolated, and a worker-scoped one is shared by a process.
- Spring caches and shares its application context between tests. A distinct set of `@MockitoBean` mocks builds another context. Isolation for one test needs `@DirtiesContext`.
- JUnit 6 resolves parameters through `ParameterResolver` extensions at run time.
- Go has no injection. A server for one test is written by hand.

Sources: [pytest fixtures](https://docs.pytest.org/en/stable/how-to/fixtures.html), [Playwright fixtures](https://playwright.dev/docs/test-fixtures), [Spring context caching](https://docs.spring.io/spring-framework/reference/testing/testcontext-framework/ctx-management/caching.html).

### Mocks written at build time

Rust mockall, Go mockgen, Swift Mockable, Kotlin Mokkery and gMock all write source or use macros. None needs a proxy made at run time **(inference)**. Each has a list of shapes it cannot mock.

### Runners

- **cargo-nextest.** One process for each test. It marks a test slow after 60 s and reports a test that leaves a child process holding its output. An archive is built once and split across machines.
- **Playwright Test.** A trace viewer with a snapshot for each action, shards, and reports merged from shards.
- **Vitest and Jest.** Watch mode that runs only related tests, and snapshots written back into the source.
- **Go.** Cached results, a shuffle seed, benchmarks and fuzzing in one command.
- **Deno.** Permissions for each test, and sanitizers for leaked resources.

Sources: [nextest process model](https://nexte.st/docs/design/why-process-per-test/), [Playwright trace viewer](https://playwright.dev/docs/trace-viewer-intro), [Vitest features](https://vitest.dev/guide/features), [Deno testing](https://docs.deno.com/runtime/fundamentals/testing/).

### Snapshots, compiled docs and agents

- **Snapshots.** Rust insta has a review command that accepts or rejects each change. Jest, Vitest and Python inline-snapshot write an inline snapshot back into the test source.
- **Compiled docs.** Rust compiles and runs the code blocks of doc comments. Go compiles `Example` functions and checks their output. Neither covers a whole set of guides by rule.
- **Agents.** Vitest picks a reporter that prints only failures when it detects a coding agent. Bun does the same from an environment variable. Playwright ships an MCP server and agent definitions. No such support was found in pytest, JUnit, cargo-nextest or Go.

Sources: [insta](https://insta.rs/docs/quickstart/), [Rust documentation tests](https://doc.rust-lang.org/rustdoc/write-documentation/documentation-tests.html), [Go examples](https://go.dev/blog/examples), [Vitest reporters](https://vitest.dev/guide/reporters), [Playwright test agents](https://playwright.dev/docs/test-agents).

### The cost of build-time features

- Swift macros needed a build of swift-syntax that users reported at five minutes or more. SwiftPM answered with prebuilt binaries in Swift 6.2.
- The 2025 Rust compiler survey found slow incremental builds to be the top complaint.
- No build-time figures were found for the Kotlin compiler plugins.

Sources: [swift-syntax prebuilts](https://forums.swift.org/t/preview-swift-syntax-prebuilts-for-macros/80202), [Rust compiler performance survey](https://blog.rust-lang.org/2025/09/10/rust-compiler-performance-survey-2025-results/).

## 7. Where VerificationGlue lacks and where it excels

### Where we are ahead

| Capability | Evidence in this repository | Elsewhere |
|---|---|---|
| A container built and disposed for each test | `docs/guide/containers-and-scopes.md` | Rare. Spring shares cached contexts. Playwright's test-scoped fixtures come closest. |
| An app started for each test, with the test's mocks in it | `docs/guide/getting-started-aspnetcore.md` | Not built into any tool found |
| Mocks as test parameters, shared with the code under test | `docs/guide/test-parameters.md` | Spring's `@MockitoBean`, at the cost of a new context |
| Sub-expression values with no reflection, under Native AOT | `docs/guide/messages.md` | Standard on Python and Swift. Missing in the other .NET frameworks. |
| Checks, mocks and runner from one repository at one version | `docs/north-star.md` | TUnit has its own mocks and assertions too |
| Every code block in the guides comes from a compiled sample | `eng/check-docs.sh` | Rust and Go cover API docs and examples |
| A page for each diagnostic, checked by a spec | `test/Docs.Specs` | Not surveyed |
| An inventory of contracts with executable evidence for each | `docs/design/hardening-completion.md` | Not found in any test framework **(not confirmed as a full negative)** |
| A sweep of mocks over 1,452 real interfaces on each pull request | `docs/design/mocks-shape-sweep.md` | No sweep found in a .NET test framework |

### Where we are behind

| Capability | Best elsewhere | In .NET today | VerificationGlue today |
|---|---|---|---|
| Properties with integrated shrinking | Hypothesis | CsCheck, Hedgehog, FsCheck, Hegel in beta | Only inside `test/Hardening.Specs`, not shipped |
| Stored failing inputs, replayed first | Hypothesis, Go, proptest | None built into a framework | None |
| Model tests of stateful code | Hypothesis, PropEr | CsCheck, FsCheck experimental | A reference model for mocks in `test/Hardening.Specs`, not shipped |
| Fuzzing in the test command | Go | SharpFuzz, apart from the test command | None |
| Fake time given to the test | Go `testing/synctest` | `FakeTimeProvider`, wired by hand | `[Fake<TimeProvider>] FakeTimeProvider` as a test parameter that the app shares. It does not reach code that reads `DateTime.UtcNow` (`docs/guide/control-time-in-a-test.md`). |
| Schedule exploration | loom, Lincheck, shuttle | Coyote | None |
| Mutants on the changed lines of a pull request | Google, Arcmutate | Stryker.NET `since` | A guide and a CI job for Stryker on one sample |
| Test selection | Bazel, Go, Vitest | An experimental MTP extension | None |
| Flaky as an outcome, with history | cargo-nextest, Datadog | MTP report extensions | `[Retry]`, with no history |
| Watch mode | Vitest, Jest | `dotnet watch test` **(not confirmed)** | Hot Reload limits are recorded in `docs/research/ide-report.md` |
| Output for coding agents | Vitest, Bun, Playwright | None found | `llms.txt` |
| Cold build | Go | xunit v3, NUnit and MSTest take 1.51 to 2.08 times as long as a plain library to build 10,000 tests with 10 checks each, in our matched CI run | 3.45 times the plain library in the same run, and 4.88 times with empty test bodies |
| A published comparison with build time | TUnit | TUnit | None |
| A stable release | All | All four on MTP 2 | 0.8.0-dev, previews on the MTP 3 preview |
| Languages | Not applicable | TUnit runs F# and VB in reflection mode | C# only |
| IDE results | Not applicable | All four | Rider only |

## Not found

- A sweep of third-party code in dotnet/runtime, Roslyn or a .NET test framework.
- A roadmap or a date for MTP 3, and any MTP 3 plan for NUnit.
- Whether Stryker.NET mutates code that a source generator wrote.
- Whether `coverlet.MTP` works under Native AOT.
- The licence of HypoFuzz, and whether Hegel still needs Python.
- Whether the Hegel C# frontend works under Native AOT.
- Build-time figures for Kotlin compiler plugins.
- A stateful or parallel mode in the F# port of Hedgehog.
