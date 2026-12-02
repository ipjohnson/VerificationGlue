# VerificationGlue next star

Status: proposal, 2026-12-02. Nothing here is decided until the owner decides it. [Open decisions](#open-decisions) lists what needs a decision.

The [north star](north-star.md) says what the packages do. This page says what must be true before we call VerificationGlue the most robust testing framework we can build, and how a reader checks that claim. The comparison behind it is in [What other platforms offer](research/platform-comparison.md).

When it is done, a developer can do the following.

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
- Sub-expression values in a failure with no reflection, under Native AOT. This is standard on Python and Swift and missing in the other .NET frameworks.
- An inventory of 166 contracts with executable evidence for each, and a sweep of mocks over 1,452 real interfaces on every pull request.
- Guides in which every code block comes from a compiled sample.

Behind:

- Every check is an example a person wrote. Nothing searches for a failing input.
- Nothing measures whether a suite would notice a wrong change. Mutation testing is a guide for an outside tool.
- A cold build with tier 3, the default, takes 7.08 times as long as the same build with the generator off. With tier 2 alone it takes 8.67 times as long. The other frameworks pay far less at build time.
- No published comparison, no stable release, C# only, and IDE results for Rider only.

## Goal 1: checks that search for failures

### What the user gets

The sketch below shows the shape. The names are placeholders, not a decided API.

```csharp
public partial class OrderTests
{
    [VerifyTest]
    public void A_total_is_never_negative([Any] Order order)
    {
        Verify(order.Total >= 0);
    }
}
```

```text
Verify failed: order.Total >= 0
  order.Total → -5
  order       → Order { Lines = [ { Quantity = 1, Price = -5 } ] }
  found on case 212 and reduced in 37 steps
  saved as OrderTests.A_total_is_never_negative/3f9a
  at OrderTests.cs:8
```

The failure message is the same tier 2 or tier 3 message a `Verify` gives today, with the generated input as one more captured value.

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

The north star says `VerificationGlue` depends on nothing. An engine we adopt therefore lives in a new package, or its source is compiled in as CSharpAuthor's is.

### Acceptance

- The hardening harnesses in `test/Hardening.Specs` run on the shipped feature and find every defect they found before.
- A Native AOT sample runs a generated-input test with no trim or AOT warnings.
- A catalog of seeded defects, each with the kind of search that should find it, is found within a stated budget in CI.
- A stored case from an older version still replays, or the run says that it cannot and why.

## Goal 2: proof that a suite is good

A passing suite says the code does what the tests ask. It does not say the tests ask enough.

1. **Checks that observe nothing.** A test with no `Verify`, `Check`, `Throws` or call check on a mock gets a warning at build time. This is the cheapest signal and needs no new engine.
2. **Mutants on the changed lines.** On a pull request, a job changes each changed line of the code under test in small ways and runs the tests that reach it. The summary lists each change that no test noticed, with its line. Google shows the same in code review and reports that developers who see it write more tests. The first version is Stryker.NET with `since` and its `mtp` runner, wrapped in one documented command. Our part is the speed and the report.
3. **Which tests reach which code.** The runner records the code each test runs. Mutation runs use it to pick tests, and a report answers "which tests would notice a change here".
4. **Test selection.** A run takes a base commit and runs only the tests that the change can reach. When the answer is uncertain, as after a change to a project file or a generator, the whole suite runs and the output says so. MTP has an experimental extension for this that needs MTP 3. A build-time dependency list from our generator is the other candidate.
5. **Flaky as an outcome.** A test that fails and then passes under `[Retry]` is reported as flaky, not as passed. A run can be told to fail on it. A history file records it across runs, and a quarantine list lets a team keep a known flaky test running without failing the build. The MTP report extensions already keep a history for Azure DevOps and GitHub Actions, so the first step is to check that our results feed them.
6. **A suite report.** One command prints, for a test project: tests with no check, mutants not noticed on changed lines, flaky tests, and the slowest tests.

Acceptance: `samples/MutationShop` gains a pull request in which one changed line has no test. The job names that line. The same job run on this repository's own `src` is green or lists reviewed exceptions.

## Goal 3: evidence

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

One page on the documentation site, regenerated by CI, with the harness in this repository so a reader can run it.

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
- **It shows where we lose.** The independent benchmark in the comparison has the other frameworks building 10,000 tests in about half a second. Our own benchmark builds 10,000 tests with checks in 50 to 62 seconds. The page states that gap in matched terms.
- **It shows what a failure looks like.** A second table holds the failure output of the same failing check in each framework, under the JIT and under Native AOT. Build cost buys those messages, so the page shows both.
- **Versions and hardware are pinned** and printed, and the page is regenerated on a schedule and for each release.
- **Other authors can correct it.** A framework's authors can send a pull request that changes how their suite is written.

The cold-build budget in `test/ColdBuild/budgets.json` stays the gate on our own changes. The comparison adds a second question: what the same suite costs elsewhere.

### A sweep of real suites

Rust, Scala, TypeScript and mypy each run a set of real projects against a change before it ships. No .NET test framework was found that does. We already do it for mocks.

| Sweep | Input | A regression is |
|---|---|---|
| Mocks, exists | 1,452 public interfaces of the BCL and the top 100 packages | An outcome that differs from `test/MockSweep/classifications.tsv` |
| Checks | Open-source test projects that use xunit `Assert`, moved with our code fix | A project that stops building, or a test whose result differs from its result before the move |
| Runner | The same projects moved to `VerificationGlue.Tests` with the migration guide's steps | A test that is lost, or whose result differs under our runner |
| Mocks in use | Projects that use NSubstitute, moved with the migration guide's steps | A test whose result differs |

Each sweep pins its projects at a commit, keeps a classification file, runs on a schedule and on request for a pull request, and reports a difference from the file. A project we cannot move is classified with its reason, and that list is the migration backlog in order of how often each reason occurs.

The sweep also answers a question the benchmark cannot: how much of a real suite moves without a hand edit.

### A stable release

MTP 3 has no date. No 3.0 version is on nuget.org, and the milestone has no due date. xunit v3, NUnit, MSTest and TUnit all ship on MTP 2.

The north star ties 1.0.0 to MTP 3. That decision made sense when MTP 3 looked close. It now holds every package at preview for a reason outside our control, and `VerificationGlue` and `VerificationGlue.Mocks` do not depend on MTP at all.

The proposal is to ship 1.0.0 on MTP 2.5 and ship 2.0.0 when MTP 3 is stable. The north star already says that each MTP major gets a VerificationGlue major and that such a major removes nothing from the public surface of `VerificationGlue` or `VerificationGlue.Mocks`. This applies that rule one major earlier.

What is known and what is not:

- The spike adapter needed no source change between MTP 2.5.3 and the MTP 3 preview (`docs/research/ide-report.md`).
- The product has never been built against MTP 2.5.3. That build is the first step, and it decides whether the proposal stands.
- MTP 2 has dedicated net8.0 assets, so the net8.0 target gets simpler.
- A project on MTP 2 needs no preview feed in `NuGet.config`.
- TUnit's draft for MTP 3 notes that MTP 2 extensions may not load with MTP 3. A user's move from our 1.x to 2.x then also moves their extensions.

[Open decisions](#open-decisions) holds the choice.

## Principles added

These continue the seven principles of the north star.

8. **Every failure replays.** A failure that came from a generated input, a seed or a schedule prints the line that runs it again.
9. **A failure found once is kept.** It becomes a stored case or a row, and it runs from then on.
10. **Build time is a cost in every design.** Each feature states its added cold-build seconds at the scale of principle 6, and a searching check costs nothing in a project that does not use one.
11. **A claim ships with its evidence.** A statement that we are better than another tool has a harness a reader can run, and the page shows our losses.
12. **We are our own first user.** Each feature here runs first on this repository's specs, as `VerificationGlue.Tests` did.

## Not in this star

- F# and VB.
- Proof tools such as Dafny or Kani.
- A simulation of a whole distributed system, as FoundationDB, TigerBeetle and Antithesis do. Part 8 of Goal 1 stops at one app.
- App kinds beyond ASP.NET Core over HTTP.
- Platforms beyond the supported matrix of `docs/design/hardening.md`.

## Order of work

Each step says what a user or a reader can do when it ends.

1. **A stable version.** Build the product on MTP 2.5.3 and record what differs. If the proposal is accepted, a developer installs 1.0.0 with no preview feed.
2. **The comparison harness.** A reader runs one script and gets the table of "A published comparison" for the five frameworks. It comes early because it sets the build-time baseline that every later feature is measured against.
3. **Checks that observe nothing, and flaky as an outcome.** Both are small and need no new engine.
4. **The engine spike and the design for Goal 1.** A design under `docs/design` with the spike's results, before any code under `src`.
5. **Generated inputs, reduction, replay, stored cases and rows.** Parts 1 to 6 of Goal 1.
6. **The world the test controls.** Part 8 of Goal 1.
7. **Mutants on changed lines, and which tests reach which code.**
8. **The sweeps of checks and of the runner.** They need the code fixes of the Verify plan and the migration steps of the Runner plan.
9. **Command tests, the second engine and test selection.**
10. **Schedules,** if the research finds a way that holds under Native AOT.

Wider hardening runs beside every step. A step is done when its entries are in the inventory with evidence.

The plans that are open today do not change. Steps 1 to 3 touch the files those plans own, so they queue behind them or join them.

## Open decisions

1. **Ship 1.0.0 on MTP 2.5, and 2.0.0 on MTP 3?** Recommended: yes, if the product builds and passes on MTP 2.5.3. The other choices are to wait for MTP 3, or to give `VerificationGlue` and `VerificationGlue.Mocks` their own version and release them alone.
2. **Build the search engine or adopt one?** Recommended: decide after the spike of step 4, with the surface ours in either case.
3. **Where do searching checks ship?** Recommended: a new package, so `VerificationGlue` keeps no dependency and a project that does not use them pays nothing.
4. **What is the build-time budget for the public comparison?** Tier 3 is on by default by the owner's decision of 2026-12-02, and no cold-build budget for that default has approval. The comparison needs a stated target for fresh clone to first result against the other frameworks. Recommended: set it after step 2 gives matched numbers.
5. **Which projects go in the sweeps?** Recommended: start with 20 open-source test projects picked by use of xunit `Assert` and NSubstitute, pinned by commit, and grow the list when the classification file is stable.
6. **Does the comparison page name the other frameworks' numbers under our name?** Recommended: yes, with the harness public and a standing offer to their authors to correct their suite.
