# VerificationGlue: Verify syntax and generator

Status: design. Parent: `docs/north-star.md`. Research: `docs/research/design-report.md`, sections 3 and 4.

The next star replaces parts of this page. [The failure record](failure-record.md) replaces `[VerifyFormatter]` and the formatting of values. [Fluent checks](fluent-checks.md) replaces `Eventually` and `VerifyOutcome`, and removes `Verify(() => ...)` and `Check(() => ...)` by the owner's decision of 2026-12-03. The Phase 3 work for those three parts was cancelled on 2026-12-03, because each of them bound to a call site.

On 2026-12-04 the owner removed `Verify(bool)`, `Check(bool)` and tier 3, as [open decision 3 of the next star](../next-star.md#open-decisions) records. `VerifyResult` with `Because` and `WithMessage`, `[Verify]`, `[VerifyRewrite]`, `VerificationGlueRewrite`, `VerificationGlueTierSeverity`, and the analyzers VG0001 to VG0006, VG0008 and VG0013 went with them. Each of the removed calls becomes a fluent check. So "What the user gets", "Surface", the tier 3 rows of "Analyzers", the benchmark history in "Performance" and Phases 0 to 2 below describe a design that no longer ships. They stay as the record of what was built and measured. The call sites that got tier 3, the rules for tier 3 copies and redirects, the contract with `VerificationGlue.Tests` that they needed, and their risks are no longer on this page. This page at commit `6f3bf69` still has them. [Fluent checks](fluent-checks.md) and [How a failure gets its values](../guide/failure-values.md) describe what ships. `VerifyEquivalent`, `CheckEquivalent`, `Throws`, `Single`, `Is`, `NotNull`, `Fail`, `VerifyScope`, `[VerifyHelper]` and the comparers that the generator writes stay as this page describes them.

## What the user gets

- `Verify(list.Count > 3)` fails with a message that names the expression, the file and the line. The compiler passes the file and line through `[CallerFilePath]` and `[CallerLineNumber]`, so the message has them with the generator off too. Nobody writes the message by hand.
- The message is the same under Native AOT, where stack traces carry no file or line.
- `Check(cond)` records a failure and lets the test continue. The test then fails with every recorded failure listed.
- The package works in xunit, NUnit, MSTest, TUnit and plain application code. `VerificationGlue.Tests` adds nothing the user has to learn.
- Misuse is a build error with a clear message.

## Surface

```csharp
using static VerificationGlue.VerifySyntax;

Verify(order.Total == 40);                               // throws at once
Verify(order.Total == 40, $"order {order.Id}");          // message holes evaluate only on failure
Check(order.Lines.Count == 2);                           // recorded, test continues
var ex = Throws<InvalidOperationException>(() => cart.Checkout());
var ex2 = await ThrowsAsync<TimeoutException>(() => client.GetAsync(url));
Verify(actual == Approx(3.14, 0.001));
await Eventually(() => queue.Count == 3, TimeSpan.FromSeconds(2));
Verify(await repo.CountAsync() == 3);                    // await works inside Verify
```

| Member | Behaviour |
|---|---|
| `Verify(bool, string? message = null, [CallerArgumentExpression] string? expression = null, [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)` | Every check takes the two caller-info parameters last. A call that passes its own file or line reports what it passed. Marked `[DoesNotReturnIf(false)]`, so nullable flow analysis knows the condition after the call. Throws `VerifyException` on failure. A plain string as the second argument is the message. The message comes before the expression so that the string never binds to the expression and replaces the condition's text. |
| `Verify(bool, ref VerifyMessageHandler)` | Interpolated message. `[InterpolatedStringHandlerArgument]` makes the holes run only on failure. Verified in the spike. A hole whose value throws while it is formatted shows `<ToString threw FormatException>`, naming the exception's type, and the `VerifyException` still surfaces (`CD-01`). A hole expression that throws, such as `{Load()}`, runs at the call site as C# evaluates it, so its own exception surfaces in every tier. |
| `Check(bool, string? message = null, ...)` | Adds a failure to the current `VerifyScope`. With no scope it throws like `Verify`, so a failure is never lost. |
| `Throws<T>(Action)`, `ThrowsAsync<T>(Func<Task>)` | Return the exception. A different exception type fails with that exception's type and message. `ThrowsAsync` treats an exception the action throws before it returns a task like one the task throws. A cancelled task throws `TaskCanceledException`, which passes for `T` of `OperationCanceledException` and fails otherwise. |
| `Approx(double expected, double tolerance)` | A value whose `==` uses the tolerance. The explanation reports the difference. |
| `Eventually(Func<bool>, TimeSpan)` | Polls until true or timeout. On timeout it fails with the condition's source text. Neither tier captures values inside the lambda, so it reports no values. Replaced by [`Eventually` in fluent-checks.md](fluent-checks.md#polling-eventually). |
| `VerifyScope.Begin()` | Opens a scope for `Check` outside `VerificationGlue.Tests`, which opens one per test. Disposing the scope throws one `VerifyException` listing every failure. The scope keeps every failure from child tasks and threads that run in parallel in its async context. Their order is not part of the contract (`CD-07`). When the scope ends because code in it threw, that exception is the `InnerException` of the scope's exception (`CD-06`). The scope records the newest exception thrown in its async context, and `Dispose` uses it only when `Marshal.GetExceptionPointers` shows an exception is passing through. Native AOT does not support that call, so there the scope's exception has no `InnerException`. |

`Verify.Throws<T>` is not offered. A type named `Verify` cannot coexist with a `using static` method named `Verify` (CS0119, seen in the spike).

## Tiers

Only tier 1 is left. The owner removed tier 2 on 2026-12-03 and tier 3 on 2026-12-04. Every call reports the source text, the file name and the line that the compiler passes through `[CallerArgumentExpression]`, `[CallerFilePath]` and `[CallerLineNumber]`, with or without the generator. The fluent checks add values, as [How a failure gets its values](../guide/failure-values.md) describes. `VerificationGlueRewrite` no longer changes what the generator writes.

### No interceptor for each call

Tier 2 was one interceptor for each `Verify`, `Check`, `Throws`, `Single`, `Is`, `NotNull` and `Fail` call, which added a line for the shape of the condition, such as `x can not be null`, and the path from the project directory. The owner replaced it with caller info on 2026-12-03. One interceptor per call was the largest cost of a cold build with tier 3 off, as [Performance](#performance) shows. The generator now writes none for these calls. The library method runs and reports the text, the file name and the line that the compiler passes it. [The messages page](../guide/messages.md#what-replaced-the-tier-2-shapes) gives the message that replaced each shape.

A `VerifyEquivalent` or `CheckEquivalent` call gets no interceptor either. The library method finds a comparer by the types of its two values:

- The generator writes one comparer for each pair of types that a call compares, in `VerificationGlue.EquivalenceRegistrations.g.cs`. The file names no call and holds no location, so moving a call does not change it.
- A `[ModuleInitializer]` in that file registers each comparer with `EquivalenceComparers.Register`. When a pair already has a comparer, the first one stays.
- The library method looks up the comparer of its pair of types in `EquivalenceComparers`. A call whose two values have one type looks up the pair of that type with itself.
- The options of the call apply at run time. The options lambda runs once before the comparison. Each option reads the member that its lambda names from the source text of the lambda, which the compiler passes, so the member lambdas never run. The comparer gets the options and finds each one by member path as it walks.
- When the pair has no comparer, the method compares with `Equals` and the options have no effect. A call with one type uses `EqualityComparer<T>.Default`, and a call with two types uses `object.Equals`. This happens without the generator, and for a call whose type is or contains a type parameter, which [VG0016](../diagnostics/VG0016.md) reports, unless another call compares the closed type.
- The message has the file and line that the compiler passes, or that the call passes itself. A call that passes its own file or line finds its comparer like any other call.

Until 2026-12-06 each call had an interceptor that sent it to a comparer written for the options of that call. The cold-build benchmark measured the change in [No equivalence interceptors](#no-equivalence-interceptors).

The generator still writes an interceptor for one kind of call, with `[InterceptsLocation(1, data)]`, where `data` comes from `SemanticModel.GetInterceptableLocation`: a call of a `[VerifyHelper]` method, which the interceptor wraps in `VerifyHelperCall.Enter` with the call's path and line. A failure inside the helper then names each line that called it. This is one interceptor for each call of a helper, not for each check. The design that needs none is the helper that takes `[CallerFilePath]` and `[CallerLineNumber]` and calls `VerifyHelperCall.Enter` itself, as [fluent-checks.md](fluent-checks.md#custom-checks) describes. That asks each helper author to change the helper's signature, so the interceptor stays until the fluent checks ship.

The package's `buildTransitive/VerificationGlue.props` adds `VerificationGlue.Generated` to `InterceptorsNamespaces`. Without it the build fails with CS9137. Props in `build/` do not reach a project that gets this package through `VerificationGlue.Tests`, so this file is in `buildTransitive/`.

### Explanations by shape

The generator knows the static types at each call site, so it picks an explanation without reflection.

| Shape | Extra lines in the message |
|---|---|
| `string == string` | First difference with index and the two characters |
| `a.SequenceEqual(b)` | First differing index and both elements, or the length difference |
| `items.Contains(y)` | `items` (capped) and `y` |
| `dict.ContainsKey(k)` | The key and up to 10 existing keys |
| `x == Approx(...)` | Difference and tolerance |
| `x is { ... }` | Original captured member values and match results, or explicit unavailable/not-evaluated markers |
| A call returning `VerifyOutcome` | The outcome's `Explanation` |

### Formatting values

- Strings are quoted and escaped. Long strings are cut at 200 characters with a marker.
- Collections that implement `ICollection` or `IReadOnlyCollection<T>` show up to 10 items. A lazy `IEnumerable` is not enumerated a second time. It shows its type name.
- Records and types that override `ToString` use it. Other types show their type name, or a member dump the generator emits when the type is in the compilation.
- Values are formatted on the failure path only, once per row, after the condition has run. A `ToString` that throws gives `<ToString threw FormatException>`, naming the exception's type, and the `VerifyException` still surfaces with the original condition (`CD-01`). A `ToString` that changes state runs only on that path, so the condition's captured values are the ones it ran with.
- A static method marked `[VerifyFormatter]` with signature `static string Format(T value)` replaces the default for `T`. The generator binds it by static type at each capture site, so there is no registry. Cancelled on 2026-12-03. [A writer of the user's own](failure-record.md#a-writer-of-the-users-own) replaces it.

### Custom verifiers

Any method returning `bool` already shows its receiver and arguments. A method returning `VerifyOutcome` adds its own text:

```csharp
public static VerifyOutcome IsSorted<T>(IReadOnlyList<T> items) where T : IComparable<T> { ... }

Verify(IsSorted(prices));
```

`VerifyOutcome` converts implicitly to `bool`.

`VerifyOutcome` was cancelled on 2026-12-03. [Custom checks](fluent-checks.md#custom-checks) replace it.

## Analyzers

| ID | Severity | Reports |
|---|---|---|
| VG0001 | Error | `.WithMessage` or `.Because` on the result of `Verify`, whose text never reaches the message |
| VG0002 | Warning | `Verify` on a condition that has only literals, such as `Verify(true)`. A condition that reads a `const`, an enum member, `nameof` or `sizeof` is not reported. |
| VG0003 | Warning | A side effect in the condition, such as `i++` or an assignment |
| VG0004 | Warning | `==` on `float` or `double`. The fix uses `Approx`. |
| VG0005 | Removed | Removed with the tier 3 copies, which the owner removed on 2026-12-04. The ID is not reused for another diagnostic. |
| VG0006 | Removed | Removed with the tier 3 copies. The ID is not reused for another diagnostic. |
| VG0007 | Warning | `Check` in a method that returns before any scope can report, such as a `static` constructor |
| VG0008 | Removed | Removed with the tier 3 copies. The ID is not reused for another diagnostic. |
| VG0009 | Removed | Removed with the lambda form, which the owner removed on 2026-12-03. The ID is not reused for another diagnostic. |
| VG0010 | Error | A `VerifyEquivalent` option that does not name a member the comparer reads |
| VG0011 | Warning | A `VerifyEquivalent` type that the comparer cannot walk and compares with `Equals` |
| VG0012 | Warning | A call of a `[VerifyHelper]` method that does not add its line to failures, such as a method group passed as a delegate |
| VG0013 | Removed | Removed with the tier 3 copies, before it shipped. The ID is not reused for another diagnostic. |
| VG0016 | Warning | A `VerifyEquivalent` call whose type is or contains a type parameter, which compares with `Equals` |

## Pipeline and caching

The generator has two independent pipelines. Neither model holds a Roslyn object. Collections are CSharpAuthor `EquatableArray<T>`, and types are fully qualified names.

| Pipeline | Discovered with | Model | Output |
|---|---|---|---|
| Equivalence calls | `CreateSyntaxProvider` on invocations named `VerifyEquivalent` or `CheckEquivalent`, then a semantic check of the target | `Registration`: the comparer of the call's pair of types, which holds no location. `RegistrationEmitter.Merge` collects the registrations of every call and keeps one for each pair. | `VerificationGlue.EquivalenceRegistrations.g.cs`, with the comparers and the `[ModuleInitializer]` that registers them |
| Helper calls | The names of the `[VerifyHelper]` methods of the project, from `ForAttributeWithMetadataName`, and of each referenced assembly that is `VerificationGlue` or references it. Then a walk of every syntax tree that binds only an invocation written with one of those names, and a semantic check that the target is a `[VerifyHelper]` method | `HelperCall`: the call's file path, line, column and interceptable location data, and the helper's signature | One file per source file holding its interceptors, whose name ends in `.Helpers.g.cs` |

Why it is split this way:

- The equivalence model holds no location, so an edit that moves a call leaves the merged registrations equal, and the registration file is not written again.
- Interceptor location data changes on every edit above a call. One file per source file for helper interceptors keeps an edit to one file from regenerating the others.
- The helper calls step runs from the compilation, so it walks every syntax tree after each edit. It binds only the calls written with a helper's name, because binding every invocation took 5.2 s of a 14 s compile of a project of 3,334 tests (#592).

## Performance

The generator adds 10.6 s to a cold build at 100,000 calls, and the build takes 1.18 times as long as the build with the generator off. The CI job `cold-build` measured this on main at `ec0ad74` on 2026-12-27, the first run on main after #595 changed which calls the generators bind. The job runs on every push and pull request, uploads `report.md`, and fails when the build with the generator on adds more than 72 s at 100,000 calls or has a ratio above 3.2. `test/ColdBuild/budgets.json` holds those limits.

The benchmark is `test/ColdBuild`. It writes 10,000 `[VerifyTest]` methods with 10 fluent checks and one `VerifyEquivalent` call each into three assemblies. That makes 110,000 calls, 10,000 of them `VerifyEquivalent`, and added seconds are scaled to 100,000. It builds two configurations, "Generator off" and "Generator on". Each is a cold rebuild of all three assemblies with build servers off, run three times in rotating order. The report gives the median of the summed build times. The run on main at `ec0ad74`, on Ubuntu 26.04.1 X64 with 4 logical processors and .NET SDK 10.0.405:

| Build | Median seconds | Added seconds at 100,000 calls | Ratio to generator off | Interceptors | Registered comparers |
|---|---:|---:|---:|---:|---:|
| Generator off | 66.6 | 0 | 1.00 | 0 | 0 |
| Generator on | 78.3 | 10.6 | 1.18 | 0 | 15 |

The run on main at `78b9b99`, before #595, added 12.2 s at 100,000 calls with a ratio of 1.20. The three builds with the generator on took 77.3 to 79.6 s after #595 and 78.7 to 79.6 s before it, so this benchmark shows little change. [Binding only what the generators need](#binding-only-what-the-generators-need) gives the figures where #595 counts. The run on main at `6f3bf69`, the first without equivalence interceptors, added 12.7 s with a ratio of 1.22.

The run on main at `b3b6905`, the last with an interceptor for each `VerifyEquivalent` call, added 25.8 s at 100,000 calls with a ratio of 1.90 and 10,000 interceptors. [No equivalence interceptors](#no-equivalence-interceptors) compares the two.

The benchmark above uses a stand-in for `[VerifyTest]`, so it leaves out test registration. [Matched comparison with other frameworks](#matched-comparison-with-other-frameworks) builds the same tests with the real `[VerifyTest]` and under xunit v3, NUnit and MSTest.

The sections below record how the benchmark and its figures changed. Before tier 2 and tier 3 were removed, the benchmark wrote 10 `Verify` calls in each test and one `[Verify]` helper in each test class, which gave tier 3 a call to redirect. That made 112,004 calls, 11,002 of them `VerifyEquivalent`.

From Phase 2 until tier 3 was removed, the benchmark timed the product generator, `src/VerificationGlue.Generator`, with `VerificationGlueRewrite` switching tier 3. The build with tier 3 off, called tier 2 alone until tier 2 was removed, set it to `false`, and the tier 3 build left it unset, as a project that sets nothing does. The benchmark sources declared a `[VerifyRewrite]` attribute named `VerifyTest` in place of the one from `VerificationGlue.Tests`.

Phase 0 timed a stand-in generator, `test/ColdBuild.Generator`, which Phase 2 removed. Its first run, on macOS 27.0.1 Arm64 with 11 logical processors and .NET SDK 10.0.403, on 2026-11-17:

| Build | Median seconds | Added seconds at 100,000 calls | Ratio to generator off | Interceptors | Copies | Redirects |
|---|---:|---:|---:|---:|---:|---:|
| Generator off | 7.1 | 0 | 1.00 | 0 | 0 | 0 |
| Tier 2 alone | 61.5 | 53.9 | 8.67 | 101,002 | 0 | 0 |
| Tier 3 with redirects | 50.2 | 42.7 | 7.08 | 1,002 | 11,002 | 10,000 |

Tier 3 costs less than tier 2 alone. Under tier 3 the 100,000 calls in test bodies get no interceptor, because the runner calls the copies. One interceptor per call is the main cost of tier 2.

The `VerifyEquivalent` calls were added to the benchmark with `CheckEquivalent`. On this Mac, the fastest of five interleaved cold builds of one benchmark assembly took these times. Main had 33,674 `Verify` calls in the assembly, and the branch added 3,668 `VerifyEquivalent` calls to them:

| Build | Main | With `VerifyEquivalent` | Added |
|---|---:|---:|---:|
| Generator off | 2.4 s | 3.1 s | 0.7 s |
| Tier 2 alone | 21.5 s | 28.7 s | 7.2 s |
| Tier 3 with redirects | 16.8 s | 22.5 s | 5.7 s |

After the 0.7 s that the larger source costs without the generator, a `VerifyEquivalent` call adds about 1.8 ms to a cold build at tier 2 and 1.4 ms at tier 3. A `Verify` call adds about 0.57 ms at tier 2. The ratio to generator off grows by about 3% at tier 2 and 4% at tier 3.

The assertion spike measured about 0.7 ms per call with a generator that was not incremental, about 70 s at 100,000 calls. The benchmark replaces that figure.

The same stand-in on the 4-core ubuntu CI runner measured 104.3 s added at 100,000 calls with a ratio of 5.71 for tier 2 alone, and 80.7 s with a ratio of 4.65 for tier 3.

Budgets, with the numbers set by the phase 0 benchmark:

- Each cold-build budget, for tier 2 alone and for tier 3, is stated both as a ratio to the same build with the generators off, measured in the same CI job, and as total added seconds at 100,000 calls.
- An edit to one test file regenerates only that file's outputs.

The approved CI budget is 50% above the stand-in's CI figures: tier 2 alone at most 160 s added at 100,000 calls and a ratio of 8.5, and tier 3 at most 120 s and a ratio of 7.0. `test/ColdBuild/budgets.json` holds the limits, and the CI job `cold-build` fails when a configuration is over one. The budget applies to the CI job only and does not decide the tier 3 default.

### After tier 2

Removing tier 2 left the build with tier 3 off with the 11,002 `VerifyEquivalent` interceptors and no other generated code. The benchmark then called that configuration "Tier 3 off". Its `Tier2` entry in `budgets.json` became `Tier3Off`.

Before the change, the `cold-build` job on main at `afb9cc3` measured 114.6 s added at 100,000 calls with a ratio of 4.76 for tier 2 alone, and 81.9 s with a ratio of 3.68 for tier 3. The wall-clock benchmark on the development Mac was too noisy to compare, because other builds shared the machine. So the change was measured in CPU seconds, user and system, of a cold build of one benchmark assembly, 3,334 tests, with the generator of `afb9cc3` and the generator of this change. Each figure is the median of three interleaved runs:

| Build | Before | After |
|---|---:|---:|
| Generator off | 23.2 | 23.5 |
| Tier 3 off | 117.1 | 42.3 |
| Tier 3 with redirects | 73.1 | 73.2 |

With tier 3 off, the generator now adds 18.8 CPU seconds where it added 93.8, a fifth of the cost. Tier 3 does not change, because its test bodies already had no interceptor. Scaled to the CI figure, that estimated about 23 s at 100,000 calls with a ratio near 1.8.

The first `cold-build` run with this change measured more. Tier 3 off added 47.9 s at 100,000 calls with a ratio of 2.15. In the same run tier 3 added 99.4 s with a ratio of 3.39, against 81.9 s and 3.68 on main, and the build without the generator took 46.6 s. So that runner was slower than the one main ran on, and the ratios moved less than the seconds. The budget for tier 3 off keeps the rule of 50% above the CI figure: at most 72 s added at 100,000 calls and a ratio of 3.2. The tier 3 budget stays at 120 s and 7.0.

On this Mac the product generator's generated code is the same size as the stand-in's for tier 2, 16.5 MB per assembly, and smaller for tier 3, 22.8 MB against 25.0 MB. Its single-assembly timings matched the stand-in's within the run-to-run noise of a shared machine.

The default-enablement gate requires a separately user-approved limit on total added cold-build seconds at 100,000 calls, measured against the same generator-off build in the same job. Report that total and the matched-baseline ratio for tier 2 alone and tier 3. Benchmark results inform the proposed budget, but neither a measured result nor missing approval counts as acceptance.

### After tier 3

The owner removed tier 3 on 2026-12-04. The generator no longer writes copies or redirects, and `VerificationGlueRewrite` no longer changes what it writes. The benchmark now has two configurations, "Generator off" and "Generator on", and `budgets.json` holds one limit for the build with the generator on. The benchmark sources no longer declare `[Verify]` or `[VerifyRewrite]`.

The build with the generator on then wrote what the build with tier 3 off wrote: the 11,002 `VerifyEquivalent` interceptors. It also still binds every invocation to find `[VerifyHelper]` calls. So the change was measured as before, in CPU seconds of a cold build of one benchmark assembly, with the generator of main at `d8627a0` and `VerificationGlueRewrite` set to `false`, and the generator of this change. Each figure is the median of three interleaved runs on a shared Mac:

| Build | CPU seconds |
|---|---:|
| Generator off | 25.3 |
| Main, tier 3 off | 55.1 |
| This change | 61.1 |

The two generators cost the same within the noise of the machine, so the CI figure for tier 3 off, 47.9 s at 100,000 calls with a ratio of 2.15, stands for the build with the generator on. The budget keeps the rule of 50% above that figure: at most 72 s added at 100,000 calls and a ratio of 3.2. The tier 3 limits of 120 s and 7.0 are gone, so 72 s and 3.2 is now the highest limit the job allows.

### No equivalence interceptors

On 2026-12-06 the generator stopped writing an interceptor and a comparer for each `VerifyEquivalent` and `CheckEquivalent` call. It writes one comparer for each pair of compared types and a `[ModuleInitializer]` that registers them. The benchmark now fails when the build with the generator on has an equivalence interceptor, or an assembly without that module initializer and its comparers.

The change was measured with `--tests 2000`, which writes 22,000 calls, 2,000 of them `VerifyEquivalent`, in three assemblies. The generator of main at `b3b6905` and the generator of this change ran one after the other, in two rounds, on a Mac that other builds shared. Each figure is the median of three cold builds:

| Round | Generator | Generator off, seconds | Generator on, seconds | Added seconds at 100,000 calls | Ratio to generator off | Interceptors | Registered comparers |
|---|---|---:|---:|---:|---:|---:|---:|
| 1 | Main | 37.7 | 68.5 | 139.9 | 1.82 | 2,000 | 0 |
| 1 | This change | 24.3 | 64.5 | 182.7 | 2.65 | 0 | 15 |
| 2 | Main | 12.8 | 51.6 | 176.2 | 4.02 | 2,000 | 0 |
| 2 | This change | 13.6 | 29.3 | 71.5 | 2.16 | 0 | 15 |

The build without the generator took from 12.8 s to 37.7 s, so the load of the machine decides most of each figure. In round 2 the two builds without the generator took about the same time, and the generator of this change added 15.7 s where main added 38.8 s. The `cold-build` CI job gives the figure that the budget compares.

The `cold-build` CI job, with the full 110,000 calls, measured the change on main before and after it:

| Run | Generator off, seconds | Generator on, seconds | Added seconds at 100,000 calls | Ratio to generator off | Interceptors | Registered comparers |
|---|---:|---:|---:|---:|---:|---:|
| Main at `b3b6905`, before | 31.5 | 60.0 | 25.8 | 1.90 | 10,000 | 0 |
| Pull request #412 | 43.9 | 60.1 | 14.7 | 1.37 | 0 | 15 |
| Main at `6f3bf69`, after | 64.6 | 78.6 | 12.7 | 1.22 | 0 | 15 |

The build without the generator took from 31.5 s to 64.6 s on the three runners, so the runner decides much of each figure. The two runs with the change added about half the seconds of the run before it, at a lower ratio. Every run is under the budget of 72 s and 3.2.

### Matched comparison with other frameworks

`test/ColdBuild` with `--frameworks` builds the same tests in six ways on one machine in one run. The plain library is a class library with no test framework, and its test methods have no attribute. The xunit v3, NUnit and MSTest builds are test applications with the package set of the repository's own samples: `xunit.v3`, `NUnit` and `NUnit3TestAdapter` with `EnableNUnitRunner`, and `MSTest` with `EnableMSTestRunner`. The VerificationGlue build references VerificationGlue.Tests, VerificationGlue and VerificationGlue.Mocks, imports their props and targets, and runs their three generators, as a project that references the VerificationGlue.Tests package does. Its tests use the real `[VerifyTest]`, so the registration generator writes a module initializer for each test class. The build with the generators off is the same project without the three generators. The benchmark fails when a test framework build is not an executable, or when the registration count of a build is wrong.

Each build has 10,000 tests in 1,002 classes and three assemblies, in two body shapes. An empty body holds nothing, as in the independent benchmark of `docs/research/platform-comparison.md`. A checks body holds the 10 checks of the benchmark above, without `VerifyEquivalent`. The plain library writes them as `if (...) throw`, xunit v3 and MSTest as `Assert.*`, NUnit as `Assert.That` constraints, and VerificationGlue as fluent checks. Each build is a cold rebuild with build servers off, run three times in rotating order, and the figure is the median of the summed seconds of the three assemblies. `--frameworks` runs by hand and has no budget. The workflow `.github/workflows/comparison.yml` times the suites of [the published comparison](comparison.md) each week and for each release, and writes [the comparison page](../comparison.md).

[Run 47817495450](https://github.com/ipjohnson/VerificationGlue/actions/runs/47817495450) measured these figures at `16d980b` on 2026-12-07, on Ubuntu 26.04.1 X64 with 4 logical processors and .NET SDK 10.0.404. That commit is the branch that added the mode, and its product code is the code of main at `ba5c5d9`. The packages were xunit.v3 4.0.3, NUnit 4.6.1, NUnit3TestAdapter 5.2.0, MSTest 4.5.3 and Microsoft.Testing.Platform 3.0.0-preview.26566.9.

| Build | Empty bodies, seconds | Over plain | Ratio to plain | Checks bodies, seconds | Over plain | Ratio to plain |
|---|---:|---:|---:|---:|---:|---:|
| Plain library | 5.3 | 0 | 1.00 | 17.5 | 0 | 1.00 |
| xunit v3 | 7.8 | 2.5 | 1.47 | 32.7 | 15.1 | 1.86 |
| NUnit | 6.7 | 1.3 | 1.25 | 36.4 | 18.9 | 2.08 |
| MSTest | 9.8 | 4.5 | 1.84 | 26.4 | 8.9 | 1.51 |
| VerificationGlue | 26.0 | 20.7 | 4.88 | 60.5 | 43.0 | 3.45 |
| VerificationGlue, generators off | 6.7 | 1.4 | 1.26 | 35.1 | 17.6 | 2.00 |

With checks bodies, VerificationGlue took 3.45 times as long as the plain library, and the other three frameworks took 1.51 to 2.08 times as long. With the generators off it took 2.00 times as long, between MSTest and NUnit. So binding the fluent checks costs about what the asserts of the other frameworks cost. The generators add the rest: 25.4 s with checks bodies and 19.3 s with empty bodies. Most of what they add comes with each test and not with each check. The run does not separate the registration generator from the other two. Section 6 of `docs/research/verify-build-cost.md` puts registration at about 13 CPU seconds per 3,334 tests.

The three runs of each build were within 1.6 s of each other. The independent benchmark measured about half a second for 10,000 empty tests under xunit v3, NUnit and MSTest. It ran on another machine, so its milliseconds do not compare with these seconds.

### Binding only what the generators need

#595 changed two generators on 2026-12-27. `VerificationGlueGenerator` binds only the calls written with the name of a `[VerifyHelper]` method, where it bound every call (#592). `TestGenerator` binds a test body one call at a time with nullable analysis off and stops at the first counted check, where it bound the whole body with nullable analysis to decide `allowNoChecks` (#593).

The `jit` job of `.github/workflows/comparison.yml` measured the change. [Run 50813635392](https://github.com/ipjohnson/VerificationGlue/actions/runs/50813635392) ran on main at `fc1d898` on 2026-12-21, before it. [Run 52166673067](https://github.com/ipjohnson/VerificationGlue/actions/runs/52166673067) ran on main at `ec0ad74` on 2026-12-27, after it. Both ran on Ubuntu 24.04.5 X64 with an Intel Xeon 6975P-C, 4 logical processors, the same runner image and .NET SDK 10.0.403, so their seconds compare. Each suite has 10,000 tests with 10 checks each in three assemblies. [The published comparison](comparison.md#the-measures) defines each measure.

| Measure | VerificationGlue before | VerificationGlue after | Plain library before | Plain library after | MSTest before | MSTest after |
|---|---:|---:|---:|---:|---:|---:|
| Build after an edit to one test, seconds | 12.43 | 5.56 | 1.83 | 1.96 | 2.61 | 2.70 |
| Cold build, seconds | 65.24 | 45.03 | 17.53 | 17.61 | 26.24 | 26.18 |
| Cold build with empty bodies, seconds | 22.21 | 21.79 | 5.31 | 5.49 | 9.93 | 9.85 |
| Fresh clone to first result, seconds | 69.87 | 49.74 | | | 30.65 | 30.69 |
| Cold build, ratio to plain | 3.72 | 2.56 | 1.00 | 1.00 | 1.50 | 1.49 |

A build after an edit to one test now takes 45% of the time it took, and a cold build 69%. The other suites moved by 0.43 s or less in a build after an edit and by 1.3 s or less in a cold build. With checks bodies, VerificationGlue's cold build was the slowest of the five frameworks before the change. After it, only TUnit at 61.20 s is slower, and xunit v3 at 43.30 s is 1.7 s faster. An empty body has no call to bind, and the cold build with empty bodies did not change. Under the JIT a build after an edit takes 2.06 times as long as MSTest's. MSTest generates no code for its tests under the JIT and finds them by reflection when the run starts, so its build does less work than ours. TUnit also generates its test registrations, and took 7.54 s for a build after an edit and 61.20 s for a cold build. Under Native AOT, where MSTest generates code too, its build of each assembly took about 20 minutes on 2026-12-21. [Native AOT figures from the runs that stopped](comparison.md#native-aot-figures-from-the-runs-that-stopped) has those figures, which are from before #595.

Neither run published its page, because the `aot` job of each run stopped at its time limit, and the page job needs both. The second run was started by hand with `publish` off and its `aot` job was cancelled.

## Documentation

This package owns these pages. The rules for producing and checking them are in the north star.

- README and `docs/guide/getting-started-verify.md`, with a section and a sample per host framework.
- `docs/guide/messages.md`, generated from `samples/Messages`, one failing test per explanation shape and per tier.
- Guides: "How tiers work and how to get values", "Soft checks with `Check`", "Write a formatter", "Write a custom verifier with `VerifyOutcome`".
- Migration guides from xunit `Assert`, FluentAssertions and Shouldly. The xunit `Assert` guide ships with the first release. The other two ship with Phase 3, which delivers the explanations they compare against.
- `docs/diagnostics/VG0001.md` to `VG0013.md`.
- `docs/guide/generated/interceptors.md`, the generated-code page, which shows the interceptors for `[VerifyHelper]` calls and the file that registers the `VerifyEquivalent` comparers.

## Delivery

Phase 1 ships as a preview. Phases 1 and 2 together are the first public release. Phase 3 follows it. The release map for all three packages is in the north star.

### Phase 0: spikes that decide the approach

When done, we know whether tier 3 can be the default.

Needs: the assertion spike committed under `spikes/` and the benchmark harness, both from "Repository foundation" in the north star. The spikes run on CSharpAuthor 2.0.0.

The criteria in this list are fixed before the spikes run. A result does not change them.

- [ ] The debugging spike runs on a rewrite that covers a `[Verify]` helper called from a `[VerifyTest]` body, a body that depends on the file's `using` directives, and a line that uses the typed mock surface, `Verify(calc.Calls().Add(1, 2) == 1)`.
- [ ] An IDE that fails is named in `docs/research/ide-report.md` and on the IDE setup page, with the property that switches tier 3 as the documented way to change it there.
- [ ] Debugging spike on pinned .NET 10 SDK, MTP, IDE and IDE-plugin versions: breakpoints bind in the original source and hit the executing copy, and stepping stays in original source without exposing capture scaffolding, in every advertised IDE (Visual Studio, Rider and VS Code). Record Hot Reload separately; its limitations alone do not block the default.
- [ ] Record the combined results in `docs/research/ide-report.md`, alongside the Tests discovery, UID-filtered execution, navigation/debugging and warning-free AOT run on the same pinned stack. Record supported limitations before release promises.
- [x] Cold-build benchmark: 10,000 tests with 10 calls each across three assemblies, measured for tier 2 alone and for tier 3 including the redirect pipeline, with an incremental generator built on CSharpAuthor.
- [x] Keep tier 3 opt-in unless every advertised IDE passes breakpoint binding and stepping and the separately user-approved total added cold-build budget passes at 100,000 calls; report the matched-baseline ratio too. Missing budget approval is not a pass. Record the evidence and resulting default explicitly.

Result: two gates fail, so tier 3 first stayed opt-in.

- No total added cold-build budget for the default has user approval. Phase 2 has an approved budget for the CI job, which does not decide the default. The measured cost is 42.7 s at 100,000 calls with a ratio of 7.08 for tier 3, and 53.9 s with a ratio of 8.67 for tier 2 alone. See [Performance](#performance).
- Rider passes breakpoint binding and stepping. Visual Studio and VS Code have no debugging result, as recorded in `docs/research/ide-report.md`. The owner chose not to run those checks.

Owner's decision, 2026-12-02: tier 3 is on by default. The decision overrides both gates above. In Visual Studio and VS Code, the documented fallback stays: build with `-p:VerificationGlueRewrite=false` to debug a `[Verify]` method there.

### Phase 1: messages from source text and shape

When done, a user on any test framework installs `VerificationGlue` and gets file, line and shape-specific messages, including under Native AOT.

Needs: "Repository foundation" in the north star. Nothing from the other packages.

- [x] `VerifySyntax` with `Verify`, `Throws`, `ThrowsAsync` and the interpolated message form.
- [x] Tier 2 interceptors for every listed shape.
- [x] `buildTransitive/VerificationGlue.props` sets `InterceptorsNamespaces`.
- [x] Analyzers VG0002, VG0003 and VG0004.
- [x] A Native AOT sample in CI with no warnings: `samples/VerifyAot`, published and run by `eng/pack-and-consume.sh`.
- [x] Sample tests in xunit, NUnit, MSTest and TUnit in CI: `samples/VerifyIn*`, run with the specs.
- [x] Pages: README, `docs/guide/getting-started-verify.md` with a section per host framework, `docs/diagnostics/VG0002.md` to `VG0004.md`, and the tier 2 part of the generated-code page, `docs/guide/generated/interceptors.md`.

Tier 2 was removed by the owner's decision of 2026-12-03. [No interceptor for each call](#no-interceptor-for-each-call) gives what replaced it.

### Phase 2: values

When done, a `Verify` in an eligible `[Verify]` method whose copy runs reports original captured values or explicit unavailable markers, preserving evaluation semantics. `Check` collects failures and reports them when its `VerifyScope` ends.

Needs: Phase 1 and the Phase 0 result. Nothing from the other packages. `tests.md` Phase 1 needs this phase for `WillRewrite` and the `__Verified` copies, and `tests.md` Phase 2 needs it for `Check` and `VerifyScope`.

- [x] Tier 3 rewrite for every rule listed above, with tests for each rule: `test/VerificationGlue.Generator.Specs/RewriteSpecs.cs`.
- [x] Before tier 3 ships, conformance cases prove side-effecting property getters are never re-read (including one that throws on a second read), skipped members remain unevaluated, and local/parameter reads separated by mutation retain their distinct values.
- [x] The shared `WillRewrite` function and the contract test, `test/Contract.Specs`. Until `mocks.md` Phase 1 and `tests.md` Phase 1 land, two stand-in generators in that project add `Calls()` and write the runner's calls.
- [x] Analyzers VG0001, VG0005, VG0006 and VG0008, and the code fix for VG0005 in `src/VerificationGlue.CodeFixes`.
- [x] The copy is skipped when the original body has syntax errors, so those errors are not reported twice.
- [x] Rewrite conformance cases for using aliases, extension methods, file-local types and `[CallerMemberName]`.
- [x] `Check`, `VerifyScope` and analyzer VG0007.
- [ ] The cold-build budget met in CI.
- [x] Pages: `docs/guide/messages.md` for tier 2 and tier 3, the guides "How tiers work and how to get values" (`tiers.md`) and "Soft checks with `Check`" (`check.md`), the migration guide from xunit `Assert`, `docs/diagnostics/VG0001.md` and `VG0005.md` to `VG0008.md`, the tier 3 part of the generated-code page (`generated/rewritten-methods.md`), and `llms.txt`.

### Phase 3: explanations

When done, strings, collections and patterns get specific explanations.

Needs: Phase 2.

- [ ] The explanation table above.
- [ ] Value formatting rules and `[VerifyFormatter]`. Cancelled on 2026-12-03, replaced by [the JSON writers](failure-record.md#values-the-json-writers).
- [ ] `VerifyOutcome`, `Approx` and `Eventually`. Cancelled on 2026-12-03, replaced by [custom checks](fluent-checks.md#custom-checks), `BeApproximately` and [`Eventually`](fluent-checks.md#polling-eventually) in fluent-checks.md.
- [ ] Pages: the entries in `docs/guide/messages.md` for each explanation shape, the guides "Write a formatter" and "Write a custom verifier with `VerifyOutcome`", and the migration guides from FluentAssertions and Shouldly.

## Risks and open questions

- A `VerifyEquivalent` or `CheckEquivalent` call whose type is or contains a type parameter finds no comparer, unless another call compares the closed type. It compares with `Equals`, which compares a class by reference. VG0016 warns at the call.
- A comparer exists only for a pair of types that a call compares, in an assembly whose module initializer has run. A value passed through `object` or a base type looks up the pair of that static type, not of the value's own type.
