# VerificationGlue next star

Status: proposal, 2026-12-02. Nothing here is decided until the owner decides it. [Open decisions](#open-decisions) lists what needs a decision and records what the owner has decided.

The [north star](north-star.md) says what the packages do. This page says what must be true before we call VerificationGlue the most robust testing framework we can build, and how a reader checks that claim. The comparison behind it is in [What other platforms offer](research/platform-comparison.md). The measurements behind its first goal are in [What generating code for each Verify call costs](research/verify-build-cost.md).

When it is done, a developer can do the following.

- Write a check and pay no build time for it. The build of a test project costs about what the same code costs with no test framework, plus the registration of its tests.
- Read one record for each failed test: the check with both of its values, the objects the test tracked, the state of the test class, the parameters, what each mock received, and the line that runs the test again.
- Hand that record to a coding agent as data, in the same order and the same words every time.
- State a rule about the code, such as "a total is never negative", and get the smallest input that breaks it.
- Run the same failing input again from a line printed in the failure. The input is stored in the repository and runs first on every later run.
- Describe a stateful service as a set of commands and get the shortest sequence of calls that breaks it.
- Take the clock, the random numbers and the outbound calls of an app from the test, so that a test cannot fail from the time of day or from the order of two timers.
- Open a pull request and read which changed lines no check would notice if they were wrong.
- Run only the tests that a change can affect, and trust that a full run happens when the answer is not certain.
- See which tests passed only on a second attempt, and how often, over the last runs.
- Read one public page that compares VerificationGlue with xunit v3, NUnit, MSTest and TUnit from a fresh clone to a test result, build time included, with the measures where we lose.
- Install a stable version from nuget.org.

## The claim and its scope

The claim is for C# on .NET. The comparison is with every platform, because a claim that only looks at .NET would miss most of what a test tool can do. Go, Python, Rust and the JVM each have something we lack.

Three rules keep the claim honest:

1. Every statement that we are ahead names the tool we compared with and the evidence, and a reader can run the evidence.
2. The public comparison shows the measures where we lose beside the ones where we win.
3. "Robust" means measured. A contract has executable evidence, a gap is listed as a gap, and a defect found once has a case that runs from then on.

## Where we stand

The full tables are in [section 7 of the comparison](research/platform-comparison.md#7-where-verificationglue-lacks-and-where-it-excels).

Ahead:

- A container built and disposed for each test, an app started for each test, and mocks as test parameters. These are rare on every platform.
- Sub-expression values in a failure with no reflection, under Native AOT. This is standard on Python and Swift and missing in the other .NET frameworks. It is also what costs us the build time below.
- An inventory of 166 contracts with executable evidence for each, and a sweep of mocks over 1,452 real interfaces on every pull request.
- Guides in which every code block comes from a compiled sample.

Behind:

- Every check is an example a person wrote. Nothing searches for a failing input.
- Nothing measures whether a suite would notice a wrong change. Mutation testing is a guide for an outside tool.
- A cold build of 10,000 tests with 10 checks each took 3.45 times as long as a plain library under VerificationGlue, and 1.51 to 2.08 times as long under xunit v3, NUnit and MSTest. That is CI run 47817495450 at `16d980b`, after tier 3 was removed. Without the generators VerificationGlue took 2.00 times as long, so the generators add most of the gap. `docs/design/verification-glue.md`, Performance, has the figures.
- No published comparison, no stable release, C# only, and IDE results for Rider only.

## Why the checks change

The owner asked for this direction on 2026-12-02, after the measurements in [the build-cost report](research/verify-build-cost.md). The details below are a proposal.

The north star's first promise was `Verify(order.Total == 20)` with the values of its sub-expressions in the failure. A C# source generator can only add code, so we got those values by writing a second copy of each test method and wiring it in with interceptors. pytest, Swift Testing and Kotlin do the same job inside the compiler, in one compile.

What that costs, for one benchmark assembly of 3,334 tests:

| Build | CPU seconds over a plain build of 26 |
|---|---:|
| Tier 3, with our analyzers | about 125 |
| Tier 3 after every fix that keeps the design | about 70 |
| Test registration for `[VerifyTest]` | about 13 |
| Fluent checks with `Track`, no generated code for a check | about 6 |

The generator's cache does not help. Its models are equatable and an unrelated edit rebuilds no output, but 97% of its time is in work that Roslyn repeats for every call after any change.

So this star stops generating code for each check. Generated code is written for each test, each class or each type, and never for each call. The value of the product moves from the syntax of a check to the record of a failure.

## Goal 1: failures an agent can act on

Most tests are now written and fixed by coding agents. An agent can read code. It cannot read what happened at run time, and every attempt costs it a build and a run. This goal gives it a fast build and a complete record.

Two design pages hold the details. [The failure record](design/failure-record.md) gives the record's sections and their order, the size limits, `Track`, `CaptureValue` and `DiffValue`, the JSON writers and the class state. [Fluent checks](design/fluent-checks.md) gives the first set of calls, how each reports both values, what `Verify(condition)` keeps, `Eventually` and custom checks. Each page states the added cold-build seconds of each part.

### What the user gets

The sketch uses the names of FluentAssertions, which the owner chose on 2026-12-03 (open decision 2). `Track` is a placeholder name.

```csharp
public class OrderTests
{
    private Cart _cart = new();

    [VerifyTest]
    public void A_refund_restores_the_total(OrderService orders, [Mock] IClock clock)
    {
        var order = orders.Create(_cart);
        Track(order);

        order.Total.Should().Be(30);
    }
}
```

```text
FAILED  Shop.OrderTests.A_refund_restores_the_total
  check     order.Total.Should().Be(30)
  at        tests/Shop.Tests/OrderTests.cs:11
  actual    order.Total = 40
  expected  30
  tracked   order (line 9) = { "Id": 7, "Total": 40, "Lines": [ { "Sku": "A-1", "Quantity": 2 } ] }
  class     _cart = { "Items": 2, "Discount": 0.1 }
  params    orders = OrderService (under test)    project src/Shop
            clock = mock of IClock
  mocks     clock  IClock.Now  1 call
              1  returned "2026-11-17T09:00:00Z"
  rerun     dotnet run --project tests/Shop.Tests -- --filter-uid "<id>"
```

### The parts

Each part is one thing a user or an agent can do.

1. **File, line and text from the compiler.** A check gets its source text from `[CallerArgumentExpression]`, as today, and its file and line from `[CallerFilePath]` and `[CallerLineNumber]`. No code is generated for a check, and the location is there under Native AOT, where a stack trace has no line.
2. **Fluent checks that hold both sides.** A check such as `order.Total.Should().Be(30)` has the actual value, the expected value and the source text of each. The failure shows both with no generator. The surface is small and typed, so a comparison of an `int` with a `string` is a build error.
3. **No plain form.** A condition that has no fluent method takes `Should().BeTrue()`, which shows the condition's text, its value, the file and the line. The lambda forms `Verify(() => ...)` and `Check(() => ...)` were removed by the owner's decision of 2026-12-03, because their values came from an interceptor on each call. `Verify(bool)` and `Check(bool)` were removed with tier 3 by the owner's decision of 2026-12-04 (open decision 3). A fluent check inside a `VerifyScope` records its failure and the test goes on, so it replaces `Check(bool)` as the soft form (open decision 11).
4. **`Track` for a local.** `Track(order)` records the object and its source text in the test's `TestContext`. When the test passes it costs one list entry. When a check fails, the record shows the object as it is at that moment. `Track` ships in `VerificationGlue.Tests`, because only the runner can start and end the context. Open decision 5 holds what it does with no test running.
5. **`CaptureValue` and `DiffValue` for history.** `CaptureValue(order)` writes the object at the call and keeps it in the test's `TestContext`. `DiffValue(order)` writes it again and returns each path whose value changed since the capture, with both values as JSON. A failure shows each changed path with its value at the capture and at each `DiffValue`. A key, as in `CaptureValue(order, "before")`, keeps two captures of one type apart. Each call costs one write, and a check costs nothing.
6. **The state of the test class, with no annotation.** The registration generator writes one method for each test class that writes its private fields as JSON. A `partial` class gets it as an interface implementation. A class that is not `partial` gets it through `[UnsafeAccessor]`. A value that a test keeps in a field appears in every failure of that test.
7. **What the runner already holds.** The record shows the test's parameters, the class under test, each mock with the calls it received, and the services that a mock or a fake replaced. For an app test it shows the requests the test's `HttpClient` sent, the responses, and the app's log lines.
8. **A JSON writer for each type.** The generator writes one writer for each tracked type, each field type of a test class and each parameter type. It writes to a `Utf8JsonWriter`, with no reflection. It only writes. Members come out in declaration order, so the same state gives the same text.
9. **One record, built for an agent.** Every failure has the same sections in the same order, with no timestamp or address. Each section has a size limit and says how much it cut. The console gets the short record. A JSON file gets the full one, and a command prints one failure in full by its ID. A run that detects a coding agent prints only the failures.
10. **Other assertion libraries work in our runner.** A suite can move to `VerificationGlue.Tests` and keep xunit `Assert`, FluentAssertions or Shouldly. Its failures get the tracked objects, the class state, the parameters and the mock calls around the other library's message.

### What each combination gets

| | `VerificationGlue.Tests` | Another runner |
|---|---|---|
| **Our checks** | The whole record | The check, both values, the file and the line, in the exception message |
| **Other checks** | Their message, with tracked objects, the history of captured values, class state, parameters and mock calls. No line under Native AOT. | Nothing from us |

### Rules for the JSON writers

1. Stop at the edge of the user's code. A primitive, a string, a date or a collection is written directly. Any other framework type is written as its type name and its `ToString()`.
2. Limit depth and size, and say what was cut.
3. Use the run-time type when a writer for it exists, and the declared type when none does.
4. A getter that throws writes a marker, and the writer goes on. An attribute leaves a member out, for a property that loads data when it is read.
5. Write a reference for an object that was already written, so a cycle ends.
6. Leave out a field that is null or default, and mark a static field as shared.
7. An attribute redacts a member, because a record ends up in CI logs.

### What this retires

These went when the fluent checks and the record replaced them. The owner decided the timing on 2026-12-04, as open decision 3 records.

- The tier 2 interceptor for each call, and the tier 3 copy of each method with its redirects.
- `Verify(bool)`, its interpolated message form, `Check(bool)`, and `VerifyResult` with `Because` and `WithMessage`.
- `[Verify]`, `[VerifyRewrite]` and the `VerificationGlueRewrite` property.
- The rule that a class must be `partial` to get values, and the table of which host gets which tier.
- `__Verified` in stack frames, and the IDE debugging checks that tier 3 needed.
- Most of `src/VerificationGlue.Generator` and the analyzers that repeat its rewrite: VG0001 to VG0006, VG0008 and VG0013. The comparers for `VerifyEquivalent` and the `[VerifyHelper]` interceptors stay, because they are written for each type or each helper call.

### What it gives up

- The first promise of the README, "write the C# condition you expect to be true", as the way to get values.
- The value of a sub-expression that nobody named. `order.Total.Should().Be(30)` shows 40 and 30. It shows `order` only when a test tracks it or keeps it in a field.
- The record outside our runner. Under xunit, NUnit or MSTest a failed check shows its own values and nothing more.

### Acceptance

- The benchmark suite written with fluent checks and `Track` builds within a stated ratio of the same suite with no test framework, and CI holds that ratio as it holds the cold-build budget today.
- Each message of `docs/guide/messages.md` has a counterpart in the new record, or the page says why it has none.
- A Native AOT sample prints a full record, with class state and tracked objects, and has no trim or AOT warning.
- The fluent checks run the same cases as the library whose names they take, in a comparison suite like `test/NSubstituteComparison.Specs`, and every difference is recorded.
- A fixed set of failing tests with seeded defects goes to a coding agent with the record and with only the exception text. The agent fixes more of them, in fewer steps, with the record. The set and its results are kept for each release, as the north star's fresh-reader test is.

## Goal 2: checks that search for failures

### What the user gets

The sketch below shows the shape. `[Generate]` is the name the owner chose on 2026-12-09. The rest of the output is a sketch. [Generated data](design/generated-data.md) designs the generation layer of parts 1 to 4 and 8.

```csharp
public class OrderTests
{
    [VerifyTest]
    public void A_total_is_never_negative([Generate] Order order)
    {
        order.Total.Should().BeGreaterThanOrEqualTo(0);
    }
}
```

```text
FAILED  OrderTests.A_total_is_never_negative
  check     order.Total.Should().BeGreaterThanOrEqualTo(0)
  at        tests/Shop.Tests/OrderTests.cs:6
  actual    order.Total = -5
  params    order = { "Lines": [ { "Quantity": 1, "Price": -5 } ] }
  found     on case 212, reduced in 37 steps
  saved     OrderTests.A_total_is_never_negative/3f9a
  rerun     dotnet run --project tests/Shop.Tests -- --filter-uid 'OrderTests.A_total_is_never_negative(Order)#key("3f9a")'
```

The generated input is a test parameter, so the failure record of Goal 1 shows it with no extra work.

### The parts

Each part below is one thing a user can do. The order is the proposed order of delivery.

1. **Generated inputs for a parameter.** A test parameter marked for generation gets many values. The generator writes the code that builds a value of the parameter's type at build time, as it writes a mock today. No reflection runs, so it works under Native AOT.
2. **Reduction with no user code.** A failing input is reduced to the smallest one that still fails. The user writes no shrinker, and a reduced value still meets the rules of its generator. Hypothesis calls this integrated shrinking.
3. **Replay.** Every failure prints the line that runs that exact case again. A seed alone is not enough, because a seed stops working when a generator changes.
4. **Stored cases.** A failing case is written to a file in the test project. The developer commits it. It runs first on every later run, on every machine. A stored case has a test ID under the rule of `docs/design/test-data.md`, so a filter or a retry can name it.
5. **A case becomes a row.** A code fix turns a stored case into a `[Row]` on the test. The found failure is then an ordinary regression test that a reader sees in the source.
6. **Health checks.** A test whose generator rejects most values, or runs too slowly to search, fails with a message that says so. A property that never ran a real case must not pass.
7. **Command tests.** The user lists the commands of a stateful service, with a precondition and an expected result for each. The runner searches for a failing sequence and reduces it. The failure prints the sequence as C# that compiles.
8. **A world the test controls.** `[Fake<TimeProvider>]` already gives a test a `FakeTimeProvider` that its container and its app share (`docs/guide/control-time-in-a-test.md`). Two things remain. A random source reaches the test and the code under test by the same route. The build finds code under test that reads `DateTime.UtcNow` or calls `Task.Delay` without the `TimeProvider`, which the fake does not reach. With the outbound HTTP control of the App tests plan, an app test then owns time, randomness and the network edge.
9. **A second engine.** The same test runs under coverage guidance for a time budget, outside the normal run. A failure it finds becomes a stored case.
10. **Schedules.** A test of concurrent code runs under many task orders, and a failure prints a schedule that replays. This part is research first. The honest limit is known: a source generator rewrites the test project, not the code under test. Coyote rewrites binaries to do this.

### What we have that helps

- The per-test container already hands one instance to the test and to the code under test. `[Fake<TService>]` does this for a clock today, and a random source is one more service.
- The mock generator already writes an implementation of a type at build time and refuses a shape it cannot handle with a diagnostic. Input generation needs the same model.
- `test/Hardening.Specs` already has seeds, replay commands and reduction for expressions and for mock call sequences. It is our own first user.
- Test identity is ours, so a stored case can be a test with an ID.

### Build or adopt

The surface is ours either way: the attributes, the parameters, the failure message, the stored cases and the test IDs. The engine under it is a choice. CsCheck has no reflection and is compatible with AOT. Hegel has a C# frontend over the Hypothesis engine and is in beta. `FakeTimeProvider` exists. Coyote is active again. A spike compares each with our own code before the design is written, and its criteria are written before it runs, as the north star did for tier 3.

The north star says `VerificationGlue` depends on nothing. The generation layer therefore ships in its own package, `VerificationGlue.Data`, by the owner's decision on open decision 7. An engine we adopt lives in that package, or its source is compiled in as CSharpAuthor's is.

### Acceptance

- The hardening harnesses in `test/Hardening.Specs` run on the shipped feature and find every defect they found before.
- A Native AOT sample runs a generated-input test with no trim or AOT warnings.
- A catalog of seeded defects, each with the kind of search that should find it, is found within a stated budget in CI.
- A stored case from an older version still replays, or the run says that it cannot and why.

## Goal 3: proof that a suite is good

A passing suite says the code does what the tests ask. It does not say the tests ask enough.

1. **Checks that observe nothing.** A test with no check and no call check on a mock gets a warning at build time. Our checks also tell the runner each time one runs, so a test that ran none is marked in its result. Both are cheap and need no new engine. [Empty and flaky tests](design/empty-and-flaky-tests.md#part-1-checks-that-observe-nothing) designs this part.
2. **Mutants on the changed lines.** On a pull request, a job changes each changed line of the code under test in small ways and runs the tests that reach it. The summary lists each change that no test noticed, with its line. Google shows the same in code review and reports that developers who see it write more tests. The first version is Stryker.NET with `since` and its `mtp` runner, wrapped in one documented command. Our part is the speed and the report.
3. **Which tests reach which code.** The runner records the code each test runs. Mutation runs use it to pick tests, and a report answers "which tests would notice a change here".
4. **Test selection.** A run takes a base commit and runs only the tests that the change can reach. When the answer is uncertain, as after a change to a project file or a generator, the whole suite runs and the output says so. MTP has an experimental extension for this that needs MTP 3. A build-time dependency list from our generator is the other candidate.
5. **Flaky as an outcome.** A test that fails and then passes under `[Retry]` is reported as flaky, not as passed. A run can be told to fail on it. A history file records it across runs, and a quarantine list lets a team keep a known flaky test running without failing the build. The MTP report extensions keep a history for Azure DevOps and GitHub Actions, and our results feed the GitHub Actions one. Neither keeps a known flaky test from failing the build, and the GitHub Actions one runs only on GitHub Actions. [Empty and flaky tests](design/empty-and-flaky-tests.md#part-5-flaky-as-an-outcome) designs this part and finds the cause of ipjohnson/VerificationGlue#362.
6. **A suite report.** One command prints, for a test project: tests with no check, mutants not noticed on changed lines, flaky tests, and the slowest tests.

Acceptance: `samples/MutationShop` gains a pull request in which one changed line has no test. The job names that line. The same job run on this repository's own `src` is green or lists reviewed exceptions.

## Goal 4: evidence

### Wider hardening

`docs/design/hardening-completion.md` lists what is not verified today. The next star closes each item or keeps it as a stated exclusion.

| Today | Next |
|---|---|
| 6 targeted mutations, all detected | A mutation run over `src/VerificationGlue`, `src/VerificationGlue.Mocks` and `src/VerificationGlue.Tests`, with every surviving mutant killed or explained |
| 18 of the 30 selected combinations run in CI | All 30 run, or the 12 are removed from the claim |
| Native AOT is verified on Linux x64 only | Native AOT on macOS arm64 and Windows x64 |
| The larger seeded runs happen each week | A failure there opens an issue with a stored case that a pull request can replay |
| Rider is the only IDE with results | Visual Studio and VS Code results in `docs/research/ide-report.md` |
| The shape sweep calls the emitter directly | The sweep runs the public generator |
| Features merged after the baseline commit are outside the inventory | The inventory covers every shipped feature, and a feature without an entry fails `test/Inventory.Specs` |

Two additions have no entry today. A long run executes a large generated suite for hours and watches memory and handle counts, because a runner that leaks fails only on big suites. A fault run kills the test host, fills the disk and cancels at random points, and checks that every result written so far is still reported.

### A published comparison

One page on the documentation site, regenerated by CI, with the harness in this repository so a reader can run it. [The published comparison](design/comparison.md) gives the suites, how each measure is timed, the pinned versions and hardware, where results are stored, how the page is regenerated and how another framework's authors change their suite.

What it measures, for xunit v3, NUnit, MSTest, TUnit and VerificationGlue:

| Measure | JIT | Native AOT |
|---|---|---|
| Restore and cold build | Yes | Yes |
| Build after an edit to one test | Yes | Yes |
| Publish | Not applicable | Yes |
| Size of the output | Yes | Yes |
| Discovery | Yes | Yes |
| Run of the whole suite | Yes | Yes |
| Run of one test by ID | Yes | Yes |
| Fresh clone to first result, the sum of the steps a CI job runs | Yes | Yes |

Rules for the page:

- **Build time is on it.** Native AOT moves cost from run time to build time, and a comparison that shows only the run hides that cost. The headline figure is fresh clone to first result.
- **The suites match.** Each framework runs the same tests with the same number of checks, written the way its own docs recommend. An empty test body flatters a framework that does its work at build time for each check, so the suites have real checks in them.
- **It shows where we lose.** The independent benchmark in the comparison has the other frameworks building 10,000 tests in about half a second on another machine. `test/ColdBuild` with `--frameworks` builds the same 10,000 tests on one CI runner. With 10 checks per test, CI run 47817495450 at `16d980b` took 17.5 s for a plain library, 26.4 s under MSTest, 32.7 s under xunit v3, 36.4 s under NUnit and 60.5 s under VerificationGlue. The page states the gap in these matched terms, before and after Goal 1.
- **It shows what a failure looks like.** A second table holds the failure output of the same failing test in each framework, under the JIT and under Native AOT. The record is what we offer in place of build time, so the page shows both.
- **Versions and hardware are pinned** and printed, and the page is regenerated on a schedule and for each release.
- **Other authors can correct it.** A framework's authors can send a pull request that changes how their suite is written.

The cold-build budget in `test/ColdBuild/budgets.json` stays the gate on our own changes. The comparison adds a second question: what the same suite costs elsewhere.

### A sweep of real suites

Rust, Scala, TypeScript and mypy each run a set of real projects against a change before it ships. No .NET test framework was found that does. We already do it for mocks.

| Sweep | Input | A regression is |
|---|---|---|
| Mocks, exists | 1,452 public interfaces of the BCL and the top 100 packages | An outcome that differs from `test/MockSweep/classifications.tsv` |
| Checks | Open-source test projects that use xunit `Assert`, moved with our code fix | A project that stops building, or a test whose result differs from its result before the move |
| Fluent checks | Projects that use the library whose names we take, moved by changing the `using` | A call we do not cover, or a test whose result differs |
| Runner | The same projects moved to `VerificationGlue.Tests` with the migration guide's steps | A test that is lost, or whose result differs under our runner |
| Mocks in use | Projects that use NSubstitute, moved with the migration guide's steps | A test whose result differs |

Each sweep pins its projects at a commit, keeps a classification file, runs on a schedule and on request for a pull request, and reports a difference from the file. A project we cannot move is classified with its reason, and that list is the migration backlog in order of how often each reason occurs.

The sweep also answers a question the benchmark cannot: how much of a real suite moves without a hand edit. Its count of which fluent calls real projects use decides which ones we cover.

### A stable release

MTP 3 has no date. No 3.0 version is on nuget.org, and the milestone has no due date. xunit v3, NUnit, MSTest and TUnit all ship on MTP 2.

The north star ties 1.0.0 to MTP 3. That decision made sense when MTP 3 looked close. It now holds every package at preview for a reason outside our control, and `VerificationGlue` and `VerificationGlue.Mocks` do not depend on MTP at all.

The owner decided on 2026-12-07 to ship 1.0.0 on MTP 2.5 and ship 2.0.0 when MTP 3 is stable, as open decision 1 records. The north star already says that each MTP major gets a VerificationGlue major and that such a major removes nothing from the public surface of `VerificationGlue` or `VerificationGlue.Mocks`. This applies that rule one major earlier.

What is known and what is not:

- The spike adapter needed no source change between MTP 2.5.3 and the MTP 3 preview (`docs/research/ide-report.md`).
- The product builds on MTP 2.5.3 with no source change, and its specs and samples pass ([the MTP 2.5.3 report](research/mtp-2-report.md)). The report lists what a 1.0.0 on MTP 2.5 still needs, and it did not run CI on Linux or Windows.
- MTP 2 has dedicated net8.0 assets, so the net8.0 target gets simpler.
- A project on MTP 2 needs no preview feed in `NuGet.config`.
- TUnit's draft for MTP 3 notes that MTP 2 extensions may not load with MTP 3. A user's move from our 1.x to 2.x then also moves their extensions.

[Open decisions](#open-decisions) holds the choice.

## Principles added

These continue the seven principles of the north star.

8. **Every failure replays.** A failure that came from a generated input, a seed or a schedule prints the line that runs it again.
9. **A failure found once is kept.** It becomes a stored case or a row, and it runs from then on.
10. **Build time is a cost in every design, and no code is generated for each call.** Generated code is written for each test, each class or each type. Each feature states its added cold-build seconds at the scale of principle 6, and a searching check costs nothing in a project that does not use one.
11. **A claim ships with its evidence.** A statement that we are better than another tool has a harness a reader can run, and the page shows our losses.
12. **We are our own first user.** Each feature here runs first on this repository's specs, as `VerificationGlue.Tests` did.
13. **A failure is data first.** The record has fixed sections, stable text and a size limit, and the console output is one view of it.

## What this changes in the north star

The owner's decision of 2026-12-04 on open decision 3 changed these parts of the north star:

- The first line of what a developer can do. It was `Verify(order.Total == 20)` with captured sub-expression values, and is now a fluent check that shows both values.
- The table of hosts and tiers, and the rule that value capture needs a `partial` type chain. The table now gives what a fluent check shows on each host.
- "Tier 3 is on by default", which the owner decided on 2026-12-02 before these measurements.
- The feature set and the acceptance checks of `VerificationGlue` in the release table.

Problem 9, "assertion messages are poor or hand-written", stays as written. Its answer becomes the failure record and not a rewritten condition.

## Not in this star

- Values of a sub-expression that nobody named, tracked or kept in a field.
- F# and VB.
- Proof tools such as Dafny or Kani.
- A simulation of a whole distributed system, as FoundationDB, TigerBeetle and Antithesis do. Part 8 of Goal 2 stops at one app.
- App kinds beyond ASP.NET Core over HTTP.
- Platforms beyond the supported matrix of `docs/design/hardening.md`.

## Order of work

Each step says what a user or a reader can do when it ends.

1. **A stable version.** The product builds on MTP 2.5.3, and a developer installs 1.0.0 with no preview feed.
2. **The comparison harness.** A reader runs one script and gets the table of "A published comparison" for the five frameworks. It comes early because it sets the build-time baseline that every later feature is measured against.
3. **The record from what the runner already holds.** A failed test shows its parameters, the calls its mocks received and the state of its class, and a check gets its file and line from the compiler. This needs no new way to write a check.
4. **JSON writers and `Track`.** A test names a local, and the record shows it as data.
5. **Fluent checks.** A check shows both of its values with no generated code, and the comparison suite runs against the library whose names it takes.
6. **The record for an agent.** The JSON file, the size limits, the command that prints one failure, and the output for a detected agent.
7. **Per-call generation retired.** Open decision 3 settles it: tier 3 goes with `Verify(bool)` and `Check(bool)`, and each of them becomes a fluent check.
8. **Checks that observe nothing, and flaky as an outcome.** Both are small and need no new engine.
9. **The engine spike and the design for Goal 2.** A design under `docs/design` with the spike's results, before any code under `src`.
10. **Generated inputs, reduction, replay, stored cases and rows.** Parts 1 to 6 of Goal 2.
11. **The world the test controls.** Part 8 of Goal 2.
12. **Mutants on changed lines, and which tests reach which code.**
13. **The sweeps of checks and of the runner.**
14. **Command tests, the second engine and test selection.**
15. **Schedules,** if the research finds a way that holds under Native AOT.

Wider hardening runs beside every step. A step is done when its entries are in the inventory with evidence.

Goal 1 overlaps the open Verify plan. Its phases for comparisons, for the migration off FluentAssertions and Shouldly, and for new kinds of checks were written for `Verify(condition)` with captured values, which is removed. They need a review against this page before more of them run. This page changes no plan. The work for `[VerifyFormatter]`, `Eventually` and `VerifyOutcome` in Phase 3 of [verification-glue.md](design/verification-glue.md) was cancelled on 2026-12-03, because it bound to each call site. The design pages of Goal 1 replace it.

## Open decisions

1. **Ship 1.0.0 on MTP 2.5, and 2.0.0 on MTP 3?** Decided by the owner on 2026-12-07: yes. The product builds and passes on MTP 2.5.3 with no source change. The choices that were not taken were to wait for MTP 3, or to give `VerificationGlue` and `VerificationGlue.Mocks` their own version and release them alone.
2. **Whose names do the fluent checks take?** Decided by the owner on 2026-12-03: FluentAssertions' names, `Should()` and its calls. It is the fluent style with the most downloads, 834 million against 147 million for Shouldly on 2026-12-02, and agents already write it. The mocks took NSubstitute's syntax for the same reason. The checks match names only and copy no FluentAssertions code or documentation, as [Names, not code](design/fluent-checks.md#names-not-code) sets out. On the same day the owner removed `Verify(() => ...)` and `Check(() => ...)`.
3. **When does per-call generation go?** The owner decided the tier 2 part on 2026-12-03: tier 2 is replaced by caller-info attributes, and the generator writes no interceptor for each check. The owner decided the rest on 2026-12-04: tier 3 is removed, and `Verify(bool)` and `Check(bool)` are removed with it. Without tier 3, `Verify(bool)` showed only the condition's text, which `Should().BeTrue()` on the condition shows too, with its value. So each becomes a fluent check, and nothing in the product generates code for a check. `VerifyResult` with `Because` and `WithMessage`, `[Verify]`, `[VerifyRewrite]`, `VerificationGlueRewrite` and the analyzers of tier 3 go with them. The [release notes of 0.9.0-preview.1](https://github.com/ipjohnson/VerificationGlue/releases/tag/v0.9.0-preview.1) give the fluent check for each form. The choices that were not taken were to return tier 3 to opt-in until the next major version, or to keep it as an opt-in feature for good.
4. **Does a condition ever get the values of its parts again?** Recommended: not in this star. `Verify(bool)` is removed, so the question is about `Should().BeTrue()` on a condition. Two ways exist if users ask. Rewriting the compiled assembly cost 1.5 CPU seconds in a probe and is not source generation. Copies written only for failed tests, on a second build, would bring back the tier 3 code that was removed and lose a failure that does not repeat.
5. **What does `Track` do with no test running?** Recommended: throw, with a message that says so. A call that does nothing hides a missing value until the failure where it was wanted.
6. **Build the search engine or adopt one?** Recommended: decide after the spike of step 9, with the surface ours in either case.
7. **Where do searching checks ship?** Decided by the owner on 2026-12-09: a new package, `VerificationGlue.Data`, with its own generator. `VerificationGlue.Tests` references it, as it references `VerificationGlue.Mocks`, so a project on our runner installs nothing more. `VerificationGlue` keeps no dependency, and a project that references neither pays nothing. The choices that were not taken were to put it in `VerificationGlue`, or to decide after the spike of step 9. The same day the owner decided that it is the generation layer of Goal 2 from its first version, with every draw recorded, and not a fixture library first. [Generated data](design/generated-data.md) has the design.
8. **What is the build-time budget?** Recommended: set it after step 2 gives matched numbers, as a ratio to the same suite with no test framework. The measurements suggest that a ratio near 1.5 is reachable with registration as it is today. [The ratio of open decision 8](design/comparison.md#the-ratio-of-open-decision-8) says how the ratio is computed and where CI holds it.
9. **Which projects go in the sweeps?** Recommended: start with 20 open-source test projects picked by use of xunit `Assert`, FluentAssertions and NSubstitute, pinned by commit, and grow the list when the classification file is stable.
10. **Does the comparison page name the other frameworks' numbers under our name?** Recommended: yes, with the harness public and a standing offer to their authors to correct their suite.
11. **What is the soft form of a check?** Decided by the owner on 2026-12-04: a fluent check inside a `VerifyScope`. A failed fluent check records its failure and the test goes on, and the scope fails the test with every failure when it ends, as `AssertionScope` does in FluentAssertions. With no scope, a fluent check throws as before. The scope that `VerificationGlue.Tests` opens for each test attempt does not count, by the owner's decision of 2026-12-07, so a fluent check in our runner throws unless the test opened a scope. `Check(bool)` is removed, because it was the soft form only while a fluent check threw inside a scope. [Soft checks in a scope](design/fluent-checks.md#soft-checks-in-a-scope) gives the rules.
