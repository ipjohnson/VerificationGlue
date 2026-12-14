# What generating code for each Verify call costs

Status: research, 2026-12-02. Parent: [`docs/next-star.md`](../next-star.md), "Goal 1: failures an agent can act on".

This report measures where a build spends its time when the Verify generator runs, what the generator's cache saves, and what other ways of getting values into a failure would cost.

## Result

- Tier 3 adds about 125 CPU seconds to a build that costs 26 without the generator, for one assembly of 3,334 tests. Test registration for `[VerifyTest]` adds about 12 in the descriptors shape and about 5 in the compact shape. The compact shape discovers 10,000 tests in 1.2 seconds, and the descriptors shape in 4.2.
- About two thirds of the added time is the compiler compiling generated code. About one third is the generator and our analyzers.
- The cost follows the number of `Verify` calls. Tier 2 writes one interceptor method for each call. Tier 3 writes a second copy of each test method.
- The generator's models are equatable, and an unrelated edit rebuilds no output. The cache still saves little, because 97% of the generator's time is in semantic transforms that Roslyn runs again for every call after any change.
- The five fixes that keep today's design would remove about 55 of the 125 seconds. The rest is the price of compiling each test body twice with captures in it.
- A fluent check with `Track` adds about 6 CPU seconds for the same tests and needs no generated code for the checks.
- Rewriting the compiled assembly after the compiler adds about 1.5 CPU seconds in a probe.

## How to read this

Every figure is for one assembly of the `test/ColdBuild` benchmark: 3,334 tests, 37,342 calls, of which 33,674 are `Verify` and 3,668 are `VerifyEquivalent`. The machine is macOS 27.0.1 on Arm64 with 11 logical processors and .NET SDK 10.0.403. The source is main at `c6f2a1a`.

The machine ran other builds during every measurement, with a load average between 15 and 80. Wall-clock time was not reliable, so the compile figures are user CPU seconds from `/usr/bin/time`. CPU time still varied by about 6 seconds between runs of the same build. Each figure is the mean of the runs listed.

A claim is marked **(verified)** when a run showed it and **(inference)** when it comes from reading code or from knowledge of Roslyn. The spike code is not in the repository. Each section says what the spike did, so that it can be written again.

## 1. The published ratios

`docs/design/verification-glue.md` gives 7.08 for tier 3 and 8.67 for tier 2 alone. Those are from the development Mac on 2026-11-17, for 10,000 tests in three assemblies.

The `cold-build` job of CI on main at `c6f2a1a` ran on a 4-core Ubuntu runner **(verified)**:

| Build | Median seconds | Ratio to generator off |
|---|---:|---:|
| Generator off | 45.5 | 1.00 |
| Tier 2 alone | 202.4 | 4.45 |
| Tier 3 with redirects | 159.0 | 3.49 |

The ratio is worse on the machine with more cores. The generator runs on one thread, and the build without it uses the other cores **(inference)**.

## 2. Generator time and compile time

One build of each configuration with `-p:ReportAnalyzer=true`. These are the compiler's own wall-clock figures on the loaded machine **(verified)**.

| Build | `Csc` task | `VerificationGlueGenerator` | Our analyzers, summed |
|---|---:|---:|---:|
| Generator off | 13.3 s | none | none |
| Tier 2 alone | 55.6 s | 21.6 s | 7.1 s |
| Tier 3 | 57.1 s | 20.5 s | 9.7 s |
| Tier 3's generated code compiled as plain source, generator off | 43.4 s | none | none |

The last row compiles the files that `EmitCompilerGeneratedFiles` wrote, as ordinary source, with the generator and its analyzers removed.

What the generator writes **(verified)**:

| | Size | Lines | Files |
|---|---:|---:|---:|
| The user's source | 3.1 MB | 71,715 | 336 |
| Tier 2 adds | 19.8 MB | 365,884 | 335 |
| Tier 3 adds | 25.3 MB | 645,970 | 4,337 |

The analyzers, in seconds as the compiler reports them:

| Analyzer | Tier 2 | Tier 3 |
|---|---:|---:|
| `RewriteAnalyzer` | 0.4 | 5.6 |
| `EquivalenceAnalyzer` | 1.9 | 2.8 |
| `LambdaAnalyzer` | 4.5 | 0.8 |
| `VerifyAnalyzer` | 0.3 | 0.5 |

Each of the five analyzers registers its own action on every invocation. `RewriteAnalyzer` runs `ConditionRewriter` on each rewritten check to report VG0006, which repeats the generator's rewrite. `EquivalenceAnalyzer` walks the compared types again **(verified by reading the code)**.

## 3. What tier 3's added compile time is made of

Each row compiles a variant of the tier 3 output as plain source with the generator off. A script wrote the variants from the generated files **(verified)**.

| Variant | CPU seconds, each run | Mean |
|---|---|---:|
| The user's code only | 26.1, 25.0, 27.2, 29.7, 25.0, 24.6 | 26 |
| A verbatim duplicate of every test class added | 47.1, 47.6 | 47 |
| Copies with plain `Verify` calls, no redirects or interceptors | 48.4, 47.1 | 48 |
| The same copies with the redirect and interceptor files | 67.7, 79.4, 73.9, 64.6 | 71 |
| Tier 3 output with one `Fail` call in place of the `.Value(...)` chain | 95.3, 100.2 | 98 |
| Tier 3 output, one file per class | 109.2, 112.7, 107.0, 107.2, 104.3 | 108 |
| Tier 3 output as generated, one file per test | 111.2, 117.2, 120.8 | 116 |

Read as steps from the bottom of the table to the top:

| Part of tier 3 | CPU seconds |
|---|---:|
| One file for each test and not for each class | 8 |
| The chain of `.Value(...)` calls on the failure path | 10 |
| The capture locals and the rewritten conditions | 27 |
| The redirect and helper interceptors: 4,002 methods in 1.6 MB | 23 |
| Compiling each test body a second time | 22 |

Three things follow.

- A copy costs what a duplicate costs. The `#line` directives and the attributes on a copy cost nothing that these runs can show.
- Interceptors are expensive for the compiler. 1.6 MB of them costs as much as compiling every test body again.
- The benchmark's 3,334 redirects are in the original bodies of tests whose copy the runner always calls. `Verify` calls in those bodies get no interceptor for that reason, through `CallModel.InRunnerCopy`. `Redirect` has no such rule **(verified by reading the code)**. Whether the original body of a `[VerifyTest]` can ever run was not checked in the runner.

## 4. What the generator's cache saves

A spike ran `VerificationGlueGenerator` in process on the benchmark sources with the SDK's Roslyn and kept the driver between runs. It counted the reasons of the tracked steps and measured the CPU time of each run **(verified)**.

| Run | `Calls` | `Methods` | `Redirects` | Outputs | Generator CPU |
|---|---|---|---|---|---:|
| Cold | 37,342 new | 3,668 new | 3,334 new | 4,337 new | 25 s |
| One check edited in one test file | 112 modified | 10 modified | 10 modified | 12 modified | 9 s |
| One unrelated file added | all cached | all cached | all cached | all cached | 8 to 10 s |
| The same compilation again | all cached | all cached | all cached | all cached | 0.08 s |

The models compare by value, so the output step is cached as designed. The time does not fall with it.

A sampling profile of the cold run, as shares of the generator's time **(verified, from thread-time samples)**:

| Where | Share |
|---|---:|
| The syntax-provider transforms: `ToCall`, `ToMethod` and `ToRedirect` | 97% |
| `ToCall` | 62% |
| `ToMethod`, which is `CopyBuilder.Build` | 26% |
| Binding a method body with nullable analysis, reached through `GetSymbolInfo` | 51% |
| `EquivalenceBuilder.Build` | 16% |

The shares overlap, because binding happens inside the transforms.

Roslyn runs the transform of `CreateSyntaxProvider` again for every node whenever the compilation changes, because the transform may read the semantic model. Only the steps after it are skipped when a model is equal **(inference from Roslyn's design, consistent with the table)**. The 16 seconds between the cold run and a later run are one-time costs of the process, such as JIT compilation and loading the references **(inference)**.

Two more facts about the command line:

- The SDK's `Microsoft.CodeAnalysis.dll` holds a switch named `enable-generator-cache` **(verified)**. A default `dotnet build` therefore appears to keep no generator state between builds **(inference)**. A build with the switch on was not tried.
- After an edit to one test file, the `Csc` task of a tier 3 build took 57 and 66 seconds with no build server, the same as a cold build. With the generator off it took 6.7 seconds. With the build server on it took 117, 182 and 250 seconds, but other sessions shared that server, so those three figures say nothing certain **(verified, wall clock)**.

`VerificationGlueGenerator` has no spec of its step reasons and no benchmark of a run after an edit. The mock and entry generators have both.

## 5. What the fixes inside today's design would save

| Fix | CPU seconds | Basis |
|---|---:|---|
| No redirect inside a method whose copy the runner calls | 23 | Measured, section 3 |
| One generated file for each class | 8 | Measured, section 3 |
| One call on the failure path | 10 | Measured, section 3 |
| One analyzer pass that does not repeat the rewrite | 5 to 8 | Estimate from section 2 |
| A semantic model without nullable analysis, comparers built once for each type, a narrower `redirects` predicate | about 8 | Estimate from section 4 |

That is about 55 of the 125 seconds. The ratio of CPU time to a build without the generator would fall from about 5.8 to about 3.7. What remains is the second compile of each body, the generator's own bind of it, and the captures.

Tier 2 has a separate fix. Its interceptor carries only a line number and a message for the shape of the condition. `[CallerFilePath]` and `[CallerLineNumber]` give the file and line with no generated code, and the message can be built from the condition text when a check fails. That was not measured, because a build with no generated code is the "generator off" row.

## 6. What the rest of a test project costs

A spike ran `TestGenerator` from `VerificationGlue.Tests.Generator` in process on the same 3,334 tests, with `[VerifyTest]` from the package in place of the benchmark's stand-in **(verified)**.

| Measure | Value |
|---|---:|
| Generator CPU, cold | 0.9 s |
| Generator CPU after an edit to one test file | 1.3 to 1.6 s |
| Generated source | 3.9 MB in 335 files |
| Compile without the registrations | 23.8, 24.1 CPU s |
| Compile with the registrations as plain source | 36.8, 34.8 CPU s |

Registration adds about 13 CPU seconds, half of a plain build. It writes five lambdas for each test, one of them `async`. The figure is not from a full build with the package.

The default run of `test/ColdBuild` uses a stand-in for `[VerifyTest]`, so its figure leaves out this cost. Its `--frameworks` run uses the package's `[VerifyTest]` and registration generator. `docs/design/verification-glue.md`, Performance, has its figures.

### Registration in a full build, with each shape

`test/ColdBuild` with `--registration` builds the tests of the default run with `[VerifyTest]` from VerificationGlue.Tests in place of the stand-in. Each project references VerificationGlue.Tests, VerificationGlue and VerificationGlue.Mocks, imports their props and targets, and runs the VerificationGlue and VerificationGlue.Mocks generators, as a project that references the package does. The registration-off build runs no registration generator. The Descriptors and Compact builds run it with `VerificationGlueRegistration` set to that value. The run fails when a build does not call the `TestRegistry` method of its shape in every assembly, or when `--list-tests` does not list every test.

The figures are from one run on 2026-12-08 with `dotnet run --project test/ColdBuild -c Release -- --registration --tests 10000 --assemblies 3 --repeat 5`. The source is this change at `7a2be6c`, on main at `25b64f9`. The machine is the one of "How to read this". The Verify generator now writes only the `VerifyEquivalent` comparers, so these builds cost less than the builds of sections 1 to 5. CPU seconds are the user CPU time of `dotnet build` and every process it waited for, the compiler included, read with `getrusage`. On one small build that figure was 2.2 seconds and `/usr/bin/time` gave 2.4. Each figure is the median of 5 runs of the summed CPU time of the three assemblies, divided by three **(verified)**.

| Build | CPU seconds per assembly | Added by registration | Range of the 5 runs, per assembly |
|---|---:|---:|---|
| Registration off | 33.9 | 0 | 32.0 to 35.4 |
| Descriptors | 45.8 | 11.9 | 45.0 to 47.6 |
| Compact | 39.2 | 5.3 | 38.5 to 41.9 |

The descriptors shape adds 35% to the build. This matches the 13 seconds of the spike above. The compact shape adds 16%, which is 45% of what the descriptors shape adds. The runs of each build spread over about 3 seconds per assembly, so the added figures are good to about 3 seconds. Wall-clock time was between 0.7 and 3.3 times the CPU time, because the machine ran other builds, so this report gives no wall-clock figure for the build.

### Discovery of 10,000 tests, with each shape

The same run starts each built assembly with `dotnet <assembly> --list-tests` 10 times, in rotating order, after the builds. Each figure is the median of the 10 runs of the summed time of the three assemblies. The registration-off build lists no test, so its figure is the start and stop of three test applications **(verified)**.

| Build | Tests listed | Wall seconds | Over registration off | User CPU seconds | Over registration off |
|---|---:|---:|---:|---:|---:|
| Registration off | 0 | 0.61 | 0 | 0.47 | 0 |
| Descriptors | 10,000 | 4.18 | 3.57 | 2.87 | 2.40 |
| Compact | 10,000 | 1.17 | 0.56 | 0.92 | 0.44 |

The compact shape discovers 10,000 tests in about a quarter of the time that the descriptors shape takes. Over the start and stop of the applications, it takes about a sixth. So "Risks and open questions" in `docs/design/tests.md` holds: the compact shape is not slower. Every compact run took between 0.78 and 1.42 wall seconds, and every descriptors run between 2.03 and 4.65. The figure is the time of the whole process, because the descriptors shape creates its descriptors in the module initializers. Microsoft.Testing.Platform's own `duration` line starts after them, so it would leave out the descriptors shape's cost **(inference from the order of start-up)**.

What these figures leave out:

- Any machine without other load, and the Ubuntu runner of CI. `--registration` reads CPU time with `getrusage` and does not run on Windows.
- A check of the budget. On 2026-12-08 the owner set the budget for the CPU time that compact registration adds at 8 CPU seconds per assembly of 3,334 tests, and the 5.3 above meets it. CI does not run `--registration`, so nothing checks the budget on each change.
- Tests with rows, containers, mocks or data sources. The benchmark's tests take no parameter and have no setting.
- An earlier run of this mode, on 2026-12-08, stopped with the first Descriptors build at 2 seconds of CPU and no compiler process for three hours. Its folder was in the session's temporary directory, which was removed while it ran. That removal is the likely cause and was not proved. Each build and each `--list-tests` now has a time limit, of 15 and 2 minutes, after which the run stops the process tree and fails with the last lines of its output.

Mocks were not measured. They generate code for each mocked type and not for each call, and the benchmark tests in `test/Generator.Budgets` hold their budgets.

## 7. Alternatives that were probed

### Fluent checks and `Track`

A script rewrote the benchmark's ten condition shapes as fluent calls, such as `That(order.Id).Is(1)`, and added one `Track(order)` call to each test. A stand-in class of about 40 lines supplied the methods, with `[CallerArgumentExpression]`, `[CallerFilePath]` and `[CallerLineNumber]` on them. No generator ran **(verified)**.

| Build | CPU seconds |
|---|---|
| Plain `Verify(condition)`, generator off | 25.0, 24.6 |
| 37,008 fluent checks and 3,334 `Track` calls | 30.9, 30.9 |

The stand-in has no real messages and no runner behind it.

### Rewriting the compiled assembly

A probe read the generator-off assembly and its PDB with Mono.Cecil. At each `Verify` or `Check` call it walked back over the instructions of the statement and stored each value a local, a field or a call produced in a new local. It wrote the assembly and the PDB back **(verified)**.

| Measure | Value |
|---|---:|
| Calls rewritten | 33,674 |
| Captures added | 34,008 |
| CPU time, three runs | 1.53, 1.58, 1.50 s |

Decompiled with ILSpy, the output has the shape the generator writes today, such as `Verify((id = order.Id) == 1, ...)`. The probe stores values that nothing reads. It has no failure path and no labels, it captures nothing across a branch, and its output was not run.

### Private fields as JSON without reflection

A hand-written probe in the shape a generator would write read the private fields of two test classes into a `Utf8JsonWriter`. One class was `partial` and got an explicit interface implementation. The other was not, and its fields were read through `[UnsafeAccessor]`. Both printed the same JSON on the JIT and as a Native AOT binary for osx-arm64 on net10.0, with no trim or AOT warning **(verified)**.

### Not probed

- Copies written only for the tests that failed, on a second build.
- `Verify(() => condition)`. The benchmark has no call of that form.
- A rewrite of the source before the compiler runs.

## What was not checked

- Any machine without other load, and any figure as a median of more than five runs.
- A second benchmark shape. This one has ten checks in each test, little other code, and a helper call in every test, which makes redirects weigh more than they would in most suites.
- Any of the fixes of section 5 as a change to the generator.
- A build with `enable-generator-cache`.
- Whether Stryker, coverage or Hot Reload work on a rewritten assembly.
