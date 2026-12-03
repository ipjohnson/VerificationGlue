# VerificationGlue.Mocks: source-generated mocks

Status: design. Parent: `docs/north-star.md`. Research: `docs/research/mocking-report.md`.

## What the user gets

- `var calc = Mock.Of<ICalculator>();` creates a mock in any test framework, or in no framework at all. It works under Native AOT and trimming with no warnings.
- Setup and verification read like NSubstitute: `calc.Add(1, 2).Returns(3)`, `Arg.Any<int>()`, `calc.Received().Add(1, 2)`.
- `calc.Add(0, Arg.Any<int>())` binds the matcher to the second argument. NSubstitute binds it to the first.
- `[Mock] ICalculator calc` as a test parameter works in `VerificationGlue.Tests` and in DependencyModules, and the system under test receives the same instance. This ships with `tests.md` Phase 2 and the DependencyModules modules of `tests.md` Phase 4, not with the first mock release.
- A mock is regenerated when its interface changes, whether the interface lives in the same project, another project or a package.
- A type or member that cannot be mocked is a build error or warning with a location, never a run-time surprise.

The spike behind this design passed 28 of 28 checks in a Native AOT publish of 1.9 MB with no trim or AOT warnings.

## Package

`VerificationGlue.Mocks` is one package with no dependencies. It contains:

- `lib/net10.0` and `lib/net8.0`: the runtime. `MockAdapter`, `IMock`, `Mock`, `MockOptions`, `MockRegistry`, `MockFactory<T>`, `ClassMock`, `Arg`, `Raise`, the `Returns`, `Throws`, `When`, `Received`, `DidNotReceive` and `ClearReceivedCalls` extensions, `Received.InOrder`, `[Mock]`, and the unused setup check: `UnusedSetups.Check`, `[AllowUnusedSetups]` and `AllowUnused()`.
- `analyzers/dotnet/cs`: the generator and analyzers.
- `buildTransitive/VerificationGlue.Mocks.props`: adds `VerificationGlue.Mocks.Generated` to `InterceptorsNamespaces`. Without it, `Arg` interceptors fail with CS9137. Props in `build/` do not reach a project that gets this package through `VerificationGlue.Tests`, so this file is in `buildTransitive/`.

The runtime and generator ship together because generated code calls `MockAdapter` directly. Rocks, Mockolate, Imposter and TUnit.Mocks all ship a single package for the same reason.

Framework hooks for `[Mock]` parameters in xunit, NUnit, MSTest and TUnit are 9 to 13 lines each. They ship as documented snippets in the first release, taken from the test projects `samples/MocksInXunit`, `samples/MocksInNUnit`, `samples/MocksInMSTest` and `samples/MocksInTUnit`. They become packages only if users ask.

## Surface

```csharp
var calc = Mock.Of<ICalculator>();

calc.Add(1, 2).Returns(3);
calc.Add(Arg.Any<int>(), Arg.Is<int>(x => x > 10)).Returns(-1);
calc.Divide(Arg.Any<int>(), 0).Throws(new DivideByZeroException());
calc.Mode.Returns(Mode.Scientific);
calc.TryParse("7", out Arg.Any<int>()).Returns(x => { x[1] = 7; return true; });
calc.When(c => c.Reset()).Do(_ => resets++);
calc.ComputeAsync(5).Returns(25);                          // Task<int> wrapped for you
calc.Changed += Raise.Event<EventHandler<int>>(calc, 5);

calc.Received().Add(1, 2);
calc.Received(2).Reset();
calc.DidNotReceive().Divide(Arg.Any<int>(), Arg.Any<int>());
```

Unconfigured members return auto-values: `default`, a completed `Task` or `ValueTask`, an empty string for `string`, an empty collection for array and common collection interfaces, and a recursive mock for other interfaces up to the configured depth.

## How it works

### Discovery

The generator generates a mock for a type `T` when it finds any of these:

1. A `[Mock]` attribute on a parameter, property or field typed `T`.
2. A call to `Mock.Of<T>()` with `T` closed at the call site.
3. `[assembly: GenerateMock(typeof(T))]`, for helpers where `T` is still a type parameter at the call site. A call inside a generic helper cannot be resolved at compile time. Analyzer VGM0004 reports a `Mock.Of<T>()` whose `T` is never discovered anywhere.

The generator recognizes `[Mock]` by metadata name. That is how `VerificationGlue.Tests` gets mocks for `[Mock]` parameters without seeing this generator's output.

It also treats every attribute metadata name listed in the `VerificationGlueMockAttribute` MSBuild item like `[Mock]`. A host with its own mock attribute adds its name there. The DependencyModules support package adds `DependencyModules.Testing.Attributes.MockAttribute` from `buildTransitive`, and the NUnit snippet adds its own attribute. The spike needed the same list, hard-coded.

### The generated class

One sealed class per mocked type, holding its own adapter:

```csharp
internal sealed class Contracts_ICalculator_Mock : ICalculator, IMock
{
    private readonly MockAdapter _adapter = new("Contracts_ICalculator_Mock");
    MockAdapter IMock.Adapter => _adapter;

    int ICalculator.Add(int a, int b)
        => _adapter.Call<int>(0, "Add", null, new object?[] { a, b });

    bool ICalculator.TryParse(string text, out int value)
    {
        var args = new object?[] { text, default(int) };
        var result = _adapter.Call<bool>(5, "TryParse", null, args);
        value = (int)args[1]!;
        return result;
    }
}
```

- Each member passes a member ID, its name, the generic type arguments as `Type[]`, and the arguments.
- The adapter method is chosen from the return type: `Call<T>`, `CallVoid`, `CallTask`, `CallTask<T>`, `CallValueTask<T>`, and `CallMock<T>` for a return type that gets a recursive mock. Auto-values need no reflection as a result.
- A member that returns a one-dimensional array, a collection type from `System.Collections.Generic` or `IAsyncEnumerable<T>`, directly or in a `Task<T>` or `ValueTask<T>`, passes a factory for its empty value to the `Call<T>`, `CallTask<T>` or `CallValueTask<T>` overload that takes one. The generator writes `Array.Empty<T>()` for an array and the read-only sequence interfaces, a new `List<T>`, `HashSet<T>` or `Dictionary<TKey, TValue>` for the mutable ones, and `MockAdapter.EmptyAsyncEnumerable<T>()` for an async sequence. The adapter keeps the value for the arguments of the call, as it keeps a recursive mock, so an item added to it stays. A by-ref return, a multidimensional array and a collection of a ref struct keep `default`.
- `ref` and `out` values are written back from the argument array.
- A `Span<T>` or `ReadOnlySpan<T>` argument goes into the argument array as a copy in a `T[]`. After the call, `MockAdapter.CopyBack` copies the items of a `Span<T>` argument's array back into the caller's span, and a `ref` or `out` span parameter takes the array. A member that returns a span calls `Call<T[]>`, and the array converts to the span. See [Span members](#span-members).
- Events use a typed delegate field and the generated accessors.
- Members are implemented explicitly, so name collisions between inherited interfaces do not matter.

### Registry

A module initializer registers every generated class:

```csharp
[ModuleInitializer]
internal static void Register()
{
    MockRegistry.Register<ICalculator>(static () => new Contracts_ICalculator_Mock());
}
```

`Mock.Of<T>()` reads `MockFactory<T>.Create`, a static generic field. `MockRegistry.Create(Type)` serves hooks that only have a `Type`, such as framework data attributes and DependencyModules. Neither uses reflection. Both were verified under Native AOT.

### The adapter and the last call

Each mock owns one `MockAdapter` instance. Recorded calls, responses and callbacks belong to that instance. Two mocks of one interface share nothing.

Setup syntax needs to link `.Returns(3)` back to the call before it. A `MockContext` does that. It is an immutable value held in an `AsyncLocal` and replaced on every change, so it flows across `await` and a child task's changes do not reach its parent. The next operation that uses each part consumes it:

1. The generated member calls its own `_adapter`.
2. The adapter records the call and stores `(adapter, call record, call spec)` as the last call in `MockContext`.
3. `Returns<T>(this T, T value)` consumes the last call, removes the setup call from the recorded calls, and adds the response to that adapter.
4. `Received()` stores a pending check for that adapter in `MockContext`. The next call on that adapter in the same flow consumes it and is checked against the recorded calls instead of being recorded. A call from another flow, such as one the system under test makes in the background, is recorded as usual.
5. `Arg.Any<T>()` and `Arg.Is<T>(...)` add a matcher to the queue in `MockContext`. The next mock call consumes the queue.

The spike used a thread-static context and ran 200 setups in parallel on one mock, and every one bound to the right call. None of those setups awaited. In a model of `calc.Add(1, 2).Returns(await LoadAsync())` run 200 times in parallel, the thread-static context bound 199 setups to the wrong call or none, because the continuation resumed on another thread. The async-local context bound all 200. Behaviour cases cover `Returns(await ...)`, a background caller during `Received()`, a child task that inherits the context, and an abandoned matcher.

### Legal orderings across awaits, child tasks and parallel calls

This section settles contract decision `CD-04` of the [hardening exercise](hardening.md#contract-decisions). The step 3 harness generates cases from these orderings only.

A statement is one setup, check or call written as one C# statement, such as `calc.Add(Arg.Any<int>(), 2).Returns(3)` or `calc.Received(2).Add(1, 2)`. While its arguments are evaluated, it queues matchers and holds a pending check. Then it makes the mock call. Then a setup runs `Returns` or `Throws`. A flow is the async flow a statement runs in.

These orderings are legal, and their observations are part of the contract:

1. Statements in one flow, one after another. Every rule above applies in program order.
2. An await inside a statement, in an argument of the mock call or in the argument of `Returns`. The queued matchers, the pending check and the last call flow across the await, whichever thread the statement resumes on.
3. A whole statement of another flow, run at any point of a statement in this flow. That point can be before the mock call while matchers or a pending check wait, or between the mock call and `Returns`. Neither statement sees the other's matchers, pending check or last call. A call from the other flow is recorded and answered by the setups in effect when it runs. A setup takes effect when its `Returns` or `Throws` runs.
4. A child task started between statements, or between the mock call and `Returns`. The child starts with its parent's state, so it can finish the parent's setup: `var call = calc.Add(1, 2); await Task.Run(() => call.Returns(3));`. Matchers, checks and calls that the child starts stay in the child. A matcher the child queues and abandons does not reach the parent.
5. Parallel flows that each run whole statements, joined before a statement that depends on them. Each pair of flows follows rule 3. Every call is recorded. Calls that match one response sequence take its values in the order the calls run, so each value is given once before the last one repeats, whichever call gets it.

These orderings are unsupported, and a test must not rely on what they give:

- A child task started while the parent's matchers or pending check wait. The child starts with a copy of them, so a call in each flow can consume them.
- A check or a `Calls()` count in one flow that matches the call of a setup statement in another flow between its mock call and `Returns`. The setup call counts as received until `Returns` removes it.
- Setups in parallel flows that match the same call. The one that runs last wins, and that depends on timing.
- Matchers, a pending check or a last call that one flow leaves behind. The step 3 misuse set states what the next operation in that flow does, and a [misuse failure](#throwing-predicates-and-misuse-failures) clears them.

### Order of calls across mocks

`Received.InOrder(() => { orders.Save(order); notifier.Notify(7); })` checks that the mocks received the block's calls in the block's order.

How it works:

- Each `CallRecord` has an internal `Sequence`. The adapter takes it from one process-wide counter with `Interlocked.Increment` while it holds its lock to add the call, before callbacks and responses run.
- `Received.InOrder` puts an `InOrderCalls` list in `MockContext` and runs the block. A mock call in the block adds its adapter and `CallSpec` to the list and is not recorded. A getter call in the block is answered from the setups, is not recorded and is not added, so `notifier.Notify(orders.Count)` expects the configured count and `calc.History.Find(1)` reaches the recursive mock the code under test received.
- The check reads the received calls of each adapter in the list, keeps the calls that are not getters and that match a spec of the same adapter, and sorts them by `Sequence`. It passes when the kept calls and the list have the same length and each kept call matches the spec at its position. This is NSubstitute's rule, and `test/NSubstituteComparison/Cases/CallOrder.cs` compares the two.
- A failure throws `ReceivedCallsException` with the expected calls and the kept calls, each numbered and prefixed with the mock class name. Two mocks of one class get `#1` and `#2` in the order the block first uses them.

The ordering rule follows from where the counter is read:

1. Calls that one flow makes one after another keep that order, whichever threads its awaits resume on.
2. A call that a callback makes comes after the call that ran the callback.
3. A call that starts after another flow's call returned, through an await or a join, comes after it, because `Interlocked.Increment` is linearizable.
4. Calls from flows that run at the same time without waiting for each other get the order in which they took the counter. A test must not rely on that order.

A check reads only the adapters in its block, so tests that run in parallel with their own mocks do not see each other's calls. The counter is shared, but only the relative order of the kept calls matters. `Behaviour/InOrder.cs` checks each rule, with 200 parallel flows on shared mocks and 200 independent checks in parallel.

### Matcher positions

NSubstitute gives a queued matcher to the first argument that holds a default value. For `calc.Add(0, Arg.Any<int>())` both arguments are `0`, so the matcher lands on the wrong one. The generator fixes this with one interceptor per `Arg` call site that passes the parameter ordinal read from the syntax. A matcher stored in a local has no syntax position. Analyzer VGM0002 reports it, and at run time it falls back to the NSubstitute rule.

### Typed setup surface

The generator also emits a typed setup and call-count surface for each mocked type. It uses no `MockContext` and no interceptors, as in Rocks, Mockolate and Imposter. Both styles drive the same `MockAdapter`, so a test can mix them.

```csharp
var calc = Mock.Of<ICalculator>();

calc.Setup().Add(1, Arg<int>.Any()).Returns(3);
calc.Setup().Divide(Arg<int>.Any(), 0).Throws(new DivideByZeroException());
calc.Setup().Mode.Returns(Mode.Scientific);

Verify(calc.Calls().Add(1, 2) == 1);
Verify(calc.Calls().Reset() == 0);
```

How it works:

- `Setup()` and `Calls()` are generated extension methods on the mocked type, for example `ICalculator`, in the `VerificationGlue.Mocks` namespace. They return classes named after the mock class, such as `Contracts_ICalculator_Setup` and `Contracts_ICalculator_Calls`, generated in the mock's file.
- Each member on those types takes `Arg<T>` for each parameter. `Arg<T>` is a struct with an implicit conversion from `T`, so `1` becomes an exact match and `Arg<int>.Any()` becomes a wildcard. Each matcher arrives as its own argument, so its position is known with no interceptor. C# applies no user-defined conversion from an interface type, so an exact match on an interface-typed parameter is written `Arg<IClock>.Is(clock)`. A `Span<T>` or `ReadOnlySpan<T>` parameter takes `SpanArg<T>` instead, and a member that returns a span gets `MockSetup<T[]>`.
- The surface has a member for each method, and for each property and indexer with a getter. It leaves out events, members that throw (VGM0003), members with a pointer type, and a member whose C# signature an earlier one already has, such as `M(int)` after `M(out int)`. For a class mock it has the protected members too, because it reaches each member through the adapter and does not call it. It leaves out a member whose signature has a type the test assembly cannot name, such as a protected nested type.
- `Setup()` members return a typed builder, `MockSetup<int>` for `Add`, with `Returns`, `Throws` and `Does`. A `void` member returns `MockSetup`, with `Throws` and `Does`. The value type is checked at compile time, and `Returns(25)` on a `Task<int>` member wraps the value.
- `Calls()` members return `CallCount`, the number of matching recorded calls, which compares with `int` through `==`, `!=`, `<`, `<=`, `>` and `>=`, so verification is a plain `Verify`. Its `ToString` lists up to 10 recorded calls to that member, such as `0 (Add received 2 calls: Add(3, 4), Add(5, 6))`, so a failed tier 3 `Verify` shows what the mock did receive. The failure text is checked through `samples/Messages` before the type is frozen in `PublicAPI.Shipped.txt`.
- The typed matchers are static members of the `Arg<T>` struct: `Arg<int>.Any()`, `Arg<int>.Is(x => x > 10)` and `Arg<int>.Is(5)`. They return `Arg<T>` and queue nothing. `Arg.Any<T>()` cannot serve both styles, because C# does not overload on return type, and two `Any<T>()` methods that differ only in return type fail with CS0111.
- An NSubstitute-style `Arg.Any<int>()` passed to a `Setup()` or `Calls()` parameter still compiles through the implicit conversion. It becomes an exact match on `0` and leaves a matcher queued, so VGM0002 reports it as an error. The diagnostics layer has a case through `Setup()` and one through `Calls()`.

The typed surface is the recommended style for new code and for libraries. The NSubstitute style stays for teams moving from NSubstitute.

### Setup precedence

This section settles contract decision `CD-02` of the [hardening exercise](hardening.md#contract-decisions).

`Returns` and `Throws` in both styles add a setup to one list on the adapter. A call gets the response of the last setup in that list whose matchers all match it. The style does not matter, and neither does whether a matcher is an exact value, `Any` or a predicate. A later setup with a narrower matcher wins only for the values it matches, and the earlier setup still answers the others. A callback from `When(...).Do(...)` or `Does(...)` is not a setup. Every matching callback runs, in the order the test added them.

`Setup.The_last_matching_setup_wins_whatever_its_style` and `Setup.The_last_of_overlapping_matchers_wins_for_the_values_it_matches` in `test/VerificationGlue.Mocks.Specs/Behaviour` check it, and `Precedence.Overlapping_predicates` shows that NSubstitute agrees.

### Throwing predicates and misuse failures

This section settles contract decision `CD-09` of the [hardening exercise](hardening.md#contract-decisions).

An `Arg.Is` or `Arg<T>.Is` predicate that throws does not match. Its exception does not leave the mock call. The call is recorded, the other setups answer it, and the flow's last call is set as usual. A `Received`, `DidNotReceive` or `Calls()` check does not count the call for that matcher. NSubstitute also treats a throwing predicate as no match, and `Matching.Predicate_that_throws` in the comparison checks that.

A misuse failure clears the flow's queued matchers, last call, pending check or capture, and pending `Raise.Event` arguments. The next operation in that flow starts with none of them. These are the misuse failures:

- `MockSetupException` from `Returns`, `Throws` or `When` with no mock call.
- `AmbiguousArgumentsException` from queued matchers that fit no argument of the next call.
- `ArgumentOutOfRangeException` from `Received` with a negative count.
- `ArgumentException` from `Received`, `DidNotReceive`, `When` or `ClearReceivedCalls` on a value that is not a mock.

`test/Hardening.Specs/Mocks/MockMisuseSpecs.cs` checks the next operation after each one. A failed check, `ReceivedCallsException`, is not misuse. A setup whose mock call throws because of an earlier `Throws` is not misuse either. Its call stays recorded and stays the flow's last call.

### Recursive mocks

An unconfigured member whose return type can be mocked returns a mock, created on the first call and returned again for the same arguments. `calc.History.Last.Returns(5)` then works without setting up `History`.

- The generator generates mocks for those return types too, following interface-typed returns of every mocked type. Class-typed returns join in phase 3 with class mocks. A `Task<T>` or `ValueTask<T>` return keeps its auto-value.
- The walk stops at a depth set by `VerificationGlueMocksRecursionDepth`, default 2, and never enters `System` namespaces. A member whose return type is beyond the depth returns `default` and reports VGM0007 as information.
- The shape sweep measures how much code the walk adds across the BCL and popular packages, and sets the default depth from that. The rule and the figures are in [mocks-shape-sweep.md](mocks-shape-sweep.md#recursion-depth).

How it works:

- The model of each member records a return type that a recursive mock can stand for: a closed interface outside `System` namespaces that the project can see. The model holds its documentation reference ID and assembly name instead of a symbol, so the model stays cached.
- After discovery, one pipeline step combines the discovered models with the depth property and the compilation. It walks breadth first from every discovered type at level 0, resolves each recorded return type by its reference ID and builds its model. A mock class has one level, the lowest any walk reaches it at, so a type also named in `Mock.Of<T>()` starts a walk of its own.
- A member of a class below the depth calls `MockAdapter.CallMock<T>`. When no setup matches, the adapter creates the mock through `MockFactory<T>` and keeps it for those arguments. A call that `Received()` checks returns `null` and creates nothing.
- `MockAnalyzer` runs the same walk at the end of the compilation and reports VGM0007 for each member of a class at the depth, at the places that name the type whose walk reached it. Generator and analyzer share `RecursiveMocks`, so they agree on every member.

These rules settle contract decision `CD-03` of the [hardening exercise](hardening.md#contract-decisions):

- The arguments decide which mock a call gets, with the equality that exact matching uses. `CallMock<T>` compares the arguments the caller passed through `StructuralComparisons.StructuralEqualityComparer`. Equal strings, and arrays with equal elements, get the same mock even when they are different objects.
- A setup on the member, in either style, replaces the recursive mock, as any setup replaces an auto-value. That holds after the test has read the recursive mock too. The mock returned before keeps its own setups.
- A member at the depth limit returns `default`, null for an interface. With the depth set to 0, every such member returns null. A `Task<T>` or `ValueTask<T>` member returns a completed task holding `default`, and a member that returns an interface in a `System` namespace returns null. Tests may rely on these values.

### Class mocks

A class mock calls the base member for every virtual member that has not been set up. A setup replaces the base call for matching arguments. `Received()` and `Calls()` count calls whichever path ran. An abstract member has no base and returns an auto-value. `Mock.Of<T>(MockOptions.NoBase)` turns the base calls off for one mock.

- `Mock.Of<T>(params object?[] constructorArguments)` and `Mock.Of<T>(MockOptions options, params object?[] constructorArguments)` create a class mock through the constructor that takes the arguments. The mock repeats each constructor it can call, and its static `Construct` picks the one whose parameters fit with `ClassMock.Fits<T>`: an instance of the type, or null for a type that takes null. No match, or more than one, throws `ArgumentException` that lists the constructors. VGM0008 reports at build time arguments that no constructor could take.
- `MockRegistry.Register<T>(Func<MockOptions, object?[], T>)` registers `Construct`. `MockFactory<T>.Create`, which `[Mock]` and recursive mocks use, calls it with no arguments.
- The adapter is a field initializer, `MockAdapter.ForClass`, so it exists before the base constructor makes virtual calls. `Construct` holds the options in a thread-static field while it calls `new`, and `ForClass` takes them, so `NoBase` applies during the base constructor too.
- Each override of a member with a base calls `MockAdapter.CallBase` first. It returns true, after recording the call and running its callbacks, when the mock calls base members, no setup answers the call, and the call is not part of a setup with `Arg` matchers, a check, a `When` capture, a raised event or a `Received.InOrder` block. The override then calls the base member. Otherwise the override makes the same adapter call an interface member makes.
- An NSubstitute-style setup with plain arguments, such as `taxes.TaxOn(100m).Returns(5m)`, runs the base member once, because the setup statement calls the member. NSubstitute's `ForPartsOf` does the same. The typed `Setup()` does not call the member.
- The mock overrides each abstract, virtual or non-sealed override member that the test project can override, including protected ones. A test sets up and counts a protected member through `Setup()` and `Calls()`, because it cannot call one. It leaves out members of `object` and their overrides, so a mock keeps its own equality and text. An abstract member the project cannot override, a record, and a class with no callable constructor are VGM0001.

### Span members

Decision: a `Span<T>` or `ReadOnlySpan<T>` travels through the uniform `MockAdapter.Call` path as a copy in a `T[]`. There is no second, typed path.

A `ref struct` cannot be boxed into the argument array. ipjohnson/VerificationGlue#246 proposed a typed path beside it, with a matcher and a handler delegate per member, as Rocks and Mockolate do. `spikes/mock-span` showed that shape works. A copy gives the same behaviour with no second path through the adapter. `Received`, `When`, `Received.InOrder`, unused-setup checks, class mocks, delegate mocks and mocks of several interfaces work for span members with no change:

- The generated member puts `span.ToArray()` in the argument array. Setups, callbacks and the call record see that array.
- After the call, `MockAdapter.CopyBack` copies the array's items into a `Span<T>` argument. A response can write to the array or replace it. Items past the end of the caller's span are dropped. A `ref` or `out` span parameter takes the array.
- A member that returns a span calls `Call<T[]>`. The setup holds the array, so writes to the returned span reach it. An unconfigured member returns an empty span.
- The typed surface takes `SpanArg<T>`, which matches by items or by a `SpanPredicate<T>`. The spike's `Func<ReadOnlySpan<T>, bool>` does not compile on .NET 8, where `Func` has no `allows ref struct`, so the predicate is a delegate of its own.
- The NSubstitute style matches a span argument by its items. `Returns`, `ReturnsForAnyArgs` and `Throws` have overloads for a call that returns a span. `Arg.Any<T>()` returns `ref T`, so it has no span form, and a span matcher is in the typed surface only.

The call record holds the same array a response wrote to, so a check of a `Span<T>` argument matches the written items.

Other `ref struct` types stay unsupported with VGM0003, because the mock cannot copy them. A span returned by reference and a method type parameter with `allows ref struct` stay unsupported too.

The shape sweep found 8 `ref struct` members in 7 of 1,452 interfaces in the BCL and the top 100 packages. The 3 span members, in `ISpanFormattable`, `IUtf8SpanFormattable` and `IBufferWriter<T>`, now compile without VGM0003. The other 5 take `Utf8JsonReader` or a protobuf context by `ref`.

### Supported shapes

| Shape | First release |
|---|---|
| Interfaces, including generic and closed generic interfaces | Yes |
| Generic methods | Yes. Type arguments travel as `typeof(T)`. |
| `ref`, `out` and `in` parameters | Yes |
| `Task`, `Task<T>`, `ValueTask`, `ValueTask<T>` | Yes, for setup and auto-values |
| Properties, indexers and events | Yes |
| Default interface members | Yes. The default body does not run. |
| Recursive mocks | Yes, to the configured depth |
| Classes with virtual or abstract members | Yes, in Phase 3, calling the base by default, with constructor arguments. See [Class mocks](#class-mocks). |
| Static abstract members, sealed types, structs | No. Error VGM0001. |
| `Span<T>` and `ReadOnlySpan<T>` parameters, return values, properties and event arguments | Yes, as copies in arrays. See [Span members](#span-members). |
| Other `ref struct` types, and a span returned by reference | No. Warning VGM0003 and the member throws. |
| Pointer members | No. Warning VGM0003 and the member throws. A project without `AllowUnsafeBlocks` gets error VGM0001 for the type. |
| A type nested in a generic type whose type arguments come from an extern-aliased assembly | No. Error VGM0001 for the mocked type, whether it is that type or names it in a member. This settles `CD-10` of the [hardening exercise](hardening.md#contract-decisions). |
| `ReturnsForAnyArgs`, `ReceivedWithAnyArgs`, `DidNotReceiveWithAnyArgs`, `ThrowsAsync` | Yes |
| `ClearReceivedCalls` | Yes. It keeps every setup. |
| `Received.InOrder` | Yes, in Phase 3 |
| Delegate types, such as `Func<int, string>`, `Action<string>` and a declared delegate | Yes. The mock is a delegate bound to a generated `Invoke` method. See [Mock a delegate](../guide/mock-a-delegate.md). |
| One mock of several interfaces, `Mock.Of<T1, T2>()` and `Mock.Of<T1, T2, T3>()` | Yes. One class implements each interface, and a member of a shared base interface once. The `Setup()` and `Calls()` surface of each interface keeps its own member IDs, and the adapter maps them. A class or delegate among the types is error VGM0001. See [Migrate from NSubstitute](../guide/migrate-from-nsubstitute.md#mock-several-interfaces). |
| Strict mode | Later |

## Use from other frameworks

| Framework | `Mock.Of<T>()` | `[Mock]` parameter |
|---|---|---|
| `VerificationGlue.Tests` | Works | Built in |
| DependencyModules.xUnit, DependencyModules.NUnit or a call to `TestParameterResolver` | Works | The generated `[VerificationGlueMockSupport]`, an `IMockSupportAttribute` whose `ProvideMock(Type)` returns `MockRegistry.Create(type)`. The generator reads DependencyModules.Testing's `[Mock]` without a `VerificationGlueMockAttribute` item. |
| xunit v3 | Works | A `DataAttribute` |
| NUnit | Works | An `IParameterDataSource` on the parameter attribute, and that attribute's name in the `VerificationGlueMockAttribute` item |
| MSTest | Works | An `ITestDataSource` |
| TUnit | Works | An `UntypedDataSourceGeneratorAttribute` |

All eight combinations passed in the spike on the JIT, and the `samples/MocksIn*` test projects run them in CI. Each hook calls `RuntimeHelpers.RunModuleConstructor` on the test module first, because a framework can ask for data before the generated module initializer has run. Native AOT inside xunit, NUnit, MSTest and TUnit was not tested. Their hooks read `ParameterInfo` through reflection, so `Mock.Of<T>()` is the recommended form in those frameworks.

The generator writes the DependencyModules hook, `VerificationGlueMockSupportAttribute`, only when `DependencyModules.Testing.Attributes.Interfaces.IMockSupportAttribute` resolves in the compilation. DependencyModules is named only in the generated code, so no VerificationGlue package references it. DependencyModules.Testing finds the attribute at run time through reflection on the method, the class and the assembly, and DependencyModules.SourceGenerator does not read it. The attribute is internal. The generator writes none when a referenced assembly gives the compilation an attribute of that name, as one does through `InternalsVisibleTo`, so the project has no duplicate type.

`buildTransitive/VerificationGlue.Mocks.targets` joins the `VerificationGlueMockAttribute` items into the `VerificationGlueMockAttributes` property before the build writes its editorconfig, because items are not known when properties are evaluated. The generator and `MockAnalyzer` read that property. The generator resolves each attribute on a parameter, property or field to find the ones named there.

## Interface changes

A mock must be regenerated when its type changes, and only then. The spike verified every row of this table with generator driver step reasons and real `dotnet build` runs.

| Change | Mock regenerated | `Arg` interceptors regenerated |
|---|---|---|
| Edit an unrelated file | No | No |
| Edit the test file above an `Arg` call | No | Yes |
| Add or change a member of the interface, same project | Yes | No |
| Referenced project adds a member | Yes | No |
| Referenced project changes a method body only | No. The test project is not even recompiled. | No |
| Referenced DLL replaced with a new member | Yes | No |

Rules that make this hold:

- Roslyn reruns the semantic transform when the compilation changes, including metadata references. The transform rebuilds `MockModel` from the symbol. The source output runs only when the model's value changed.
- `MockModel` holds everything the emitter reads, as strings, enums, CSharpAuthor `ITypeDefinition` values and `EquatableArray<T>`. It holds no `ISymbol`, `SyntaxNode`, `Location` or `Compilation`.
- A model that compares too little produces a stale mock and CS0535, only in a long-lived IDE process. The spike reproduced this with a name-only comparison. The generator driver harness stays in the test suite as a regression test.
- Interceptor locations live in a separate pipeline and output. They change on every edit to a calling file, and keeping them out of `MockModel` leaves the mock cached.

## Code generation

- One file per mocked type, and one file per source file for `Arg` interceptors.
- `KnownTypes` holds `static readonly` definitions for `MockAdapter`, `IMock`, `MockRegistry`, `MockFactory<T>`, `Task<T>`, `ValueTask<T>` and the attributes.
- Shared `Ex` nodes for `_adapter`, the `Call*` method names and the argument array.
- The member list of a model is an `EquatableArray<MockMemberModel>`. Each member model carries its ID, name, return kind, `ITypeDefinition` parameter types with ref kinds, and type parameters as `TypeParameterDefinition` with constraints.
- Diagnostics travel in the model as an `EquatableArray<DiagnosticModel>` with an ID and arguments, and no location. `MockAnalyzer` reports them at each place that names the type: the `Mock.Of<T>()` call, the `[Mock]` attribute or the `[assembly: GenerateMock]` attribute. A location in `MockModel` would change on every edit above a `Mock.Of` call and regenerate the mock, against the table above. The spike reported them without a location, which this fixes.

## Performance

Spike figures, single runs on one machine:

| Input | Generator time | Generated source | Added IL |
|---|---|---|---|
| 1 interface, 20 members | 2 ms | 183 lines | 4 KB |
| 1 interface, 500 members | 40 ms | 3,543 lines | 76 KB |
| 500 interfaces, 20 members | 797 ms | 77,528 lines | 1,689 KB |

Compiling the generated code costs more than generating it. After an unrelated edit the 500-interface case still took 278 ms, because every transform reruns and rebuilds its model. The phase 1 benchmark sets a budget for both.

Phase 1 figures, the median of 5 runs on an Apple silicon Mac, for 500 interfaces of 20 members with a `Mock.Of` call and an `Arg` matcher for each:

| Scenario | Median | Budget |
|---|---|---|
| Cold generator run | 380 to 672 ms | 2,500 ms |
| Generator run after an unrelated edit | 210 to 250 ms | 1,000 ms |
| Compile of the input and the generated code | 941 to 1,238 ms | 4,500 ms |

The budgets are about four times the local figures, because CI runners are slower. On CI the compile median before Preview B was 2,629 ms.

The typed surface of Preview B adds about a third to the compile time. In alternating runs on the same Mac, the compile median was 1,170 to 1,445 ms without it and 1,715 to 1,764 ms with it. The generator run times did not change beyond the noise. The `Check generator budgets` step in CI runs `test/Generator.Benchmarks` with `budget test/Generator.Benchmarks/mock-budgets.json` and fails when a median is over its budget. `MockGeneratorBenchmarks` gives the same scenarios through BenchmarkDotNet.

Every mock call allocates an argument array and boxes value types. That is acceptable for tests. A typed fast path for calls with no matchers can come later if the benchmark shows a need.

## Conformance suite

The suite records the problems other mocking libraries hit over the years, so this library does not repeat them. Every case names the library and issue it came from. Every case runs on the JIT and under Native AOT.

### Sources

1. **Issue trackers.** Closed bugs in NSubstitute, Moq, FakeItEasy, Castle.Core (DynamicProxy), Rocks, Mockolate, Imposter and TUnit.Mocks. Each bug becomes one case with a link.
2. **Existing test suites.** Rocks (about 1,400 tests), Mockolate (about 3,800) and Imposter (about 2,200) are MIT licensed. They are used as a checklist. Scenarios are ported, code is not copied.
3. **Real assemblies.** A sweep generates a mock for every interface in the BCL and in the most-downloaded NuGet packages and checks that the output compiles. Rocks does the same in `Rocks.CodeGenerationTest`.

### Layers

| Layer | Question | Cases come from |
|---|---|---|
| Shape | Does the generated mock compile for this type? | The automated sweep, plus hand-written files for known hard shapes |
| Behaviour | Do setup, matching and verification act correctly? | Ported scenarios and mined issues |
| Diagnostics | Does misuse fail at build time with the right ID and location? | One source snippet and expected diagnostic per case |
| Pipeline | Is generation incremental and deterministic? | The generator driver harness, with step reasons per change and stable output order |

Hand-written shape files cover explicit interface collisions and diamond inheritance; generic constraints including `default`, `notnull` and `allows ref struct`; `in`, `ref readonly`, `params` and optional parameters; keyword identifiers, `init` accessors and member hiding with `new`; nullable annotations and tuple names; internal types, nested generics and extern aliases.

Behaviour groups follow the failure classes the trackers show: argument matching (default values, `null`, `params`, collections); last-call hazards; setup precedence and sequences; async auto-values and faulted tasks; threading and parallel tests; events and properties; recursive mocks; failure message text.

### Expectations, not skips

Each case states one outcome: it passes, it reports a named diagnostic, or it is documented as unsupported. A static abstract interface is a passing case that expects VGM0001.

### Comparison against NSubstitute

The setup syntax mirrors NSubstitute, so one behaviour file can compile against either library with a `using` switch. NSubstitute on the JIT gives the expected answer. Every difference is either a bug or a recorded decision, such as the matcher position fix.

The cases are in `test/NSubstituteComparison/Cases`. `NSubstituteComparison.Glue` and `NSubstituteComparison.NSubstitute` compile them, and differ only in their global usings and a `Mock.Of<T>()` that calls `Substitute.For<T>()`. Each case records labelled observations, and `test/NSubstituteComparison.Specs` fails when the two runs differ and the case has no `[Difference]` with its reason, or when a recorded difference no longer differs. It also writes `docs/guide/nsubstitute-differences.md` from the run and fails when the committed page differs. Each case runs on a new thread, because NSubstitute keeps its last call per thread and a reused thread would carry one case's last call into the next.

The first run against NSubstitute 6.2.0 found two bugs, both fixed: an unconfigured `string` returned null instead of an empty string, and a `params` argument did not match a later call with the same values. It recorded 8 differences in 48 cases, from the matcher positions, the async-local `MockContext`, array arguments and exception types. A review then found that the empty-string fix also replaced a configured `Returns(null)` with an empty string. A configured response now wins even when it is null, and a case covers it.

A bounded comparison is a first-release gate: it covers argument matching, setup precedence, response sequences, async results, last-call hazards and parallel use, including `Returns(await ...)` and a background caller during `Received()`. Each difference must be fixed or recorded as an intentional decision; a known NSubstitute defect is not the required behavior. The run generates the "Known differences from NSubstitute" page before the first release. Broad issue mining and exhaustive compatibility work remain in phase 2.

### Case format

Each case file starts with a header:

```csharp
// case: mocks-behaviour-0142
// layer: behaviour
// origin: NSubstitute issue <number> (<issue URL>)
// expect: pass
```

## Analyzers

| ID | Severity | Reports |
|---|---|---|
| VGM0001 | Error | A type that cannot be mocked: sealed or static, a struct, a record, a class with no constructor the project can call, with static abstract members, with an abstract member the project cannot see or override, with pointer members in a project without `AllowUnsafeBlocks`, or naming a type nested in a generic type whose type arguments come from an extern-aliased assembly |
| VGM0002 | Warning or Error | As a warning, an `Arg` matcher outside a mock call, or stored in a local. As an error, an NSubstitute-style `Arg` call passed to a `Setup()` or `Calls()` parameter |
| VGM0003 | Warning | A member that cannot be mocked, such as one with a pointer parameter or a `ref struct` parameter other than a span |
| VGM0004 | Warning | `Mock.Of<T>()` for a `T` that is not discovered anywhere |
| VGM0005 | Error | `Returns`, `ReturnsForAnyArgs`, `Throws` or `ThrowsAsync` on an expression that is not a mock call, such as `"abc".Length.Returns(3)`, and a `Received` or `DidNotReceive` check, with or without `WithAnyArgs`, that no mock call follows directly |
| VGM0006 | Error | A setup or check on a member a class mock does not override: not virtual or abstract, sealed, or a member of `object`, on a class that is not sealed |
| VGM0007 | Info | A return type beyond the recursion depth, so that member returns `default` |
| VGM0008 | Error | Constructor arguments that no constructor of a class mock could take, `Mock.Of<T>()` or `[Mock]` on a class with no parameterless constructor, and arguments for an interface |

VGM0005 catches the one hazard NSubstitute's design cannot catch at run time. After a mock call, `"abc".Length.Returns(3)` rebinds the earlier call without an error. The spike reproduced it.

## Documentation

This package owns these pages. The rules for producing and checking them are in the north star.

- README and `docs/guide/getting-started-mocks.md`, showing both the NSubstitute style and the typed style, with a section per host framework.
- One tested snippet per host framework for `[Mock]` parameters: xunit v3, NUnit, MSTest and TUnit.
- Guides: "Choose a setup style", "Mock async members", "Arguments and matchers", "Recursive mocks", "Check the order of calls across mocks", "Mock a class", "Mock a type from a generic helper".
- Migration guides from NSubstitute and Moq, as paired samples that both compile. The NSubstitute guide ships with the first release. The Moq guide ships with Phase 3, which delivers class mocks and `Received.InOrder`, and it lists the Moq features that are still unsupported.
- A "Known differences from NSubstitute" page generated from the comparison run, so each recorded difference has its case.
- `docs/diagnostics/VGM0001.md` to `VGM0007.md`.
- A generated-code page showing a mock class, its registry entry and its typed setup surface.

## Delivery

Phase 1 ships as three previews and ends in the first public release, as 0.x. Phases 2 and 3 follow it. The release map for all three packages is in the north star.

### Phase 0: shape sweep

When done, we know which shapes the generator gets wrong before any user does.

Needs: the mock spike committed under `spikes/` and the generator driver harness, both from "Repository foundation" in the north star. The sweep runs on CSharpAuthor 2.0.0. Nothing from the other packages.

- [x] Class emitter for interfaces, built on CSharpAuthor, starting from the spike's 887-line generator. The sweep runs it, so it is built here and not in Phase 1.
- [x] Sweep harness that generates and compiles a mock for every public interface in the BCL and the top 100 NuGet packages.
- [x] Hand-written shape files from the list above.
- [x] Results triaged into fixed, diagnostic, or documented as unsupported.

The results and the triage are in [mocks-shape-sweep.md](mocks-shape-sweep.md).

### Phase 1: first release

When done, a user in any framework writes `Mock.Of<T>()` with either the NSubstitute-style setup or the typed `Setup()` and `Calls()` surface, gets recursive mocks for unconfigured members, and it runs under Native AOT.

Needs: Phase 0. Nothing from the other packages for the release. Values for `Verify(calc.Calls()...)` in a `[VerifyTest]` need the tier 3 rewrite from `verification-glue.md` Phase 2. `tests.md` Phase 2 and Phase 4 need this phase for `[Mock]` parameters.

The phase is built in this order, and each preview ships when its items are done:

1. Preview A: NSubstitute-style setup.
   - [x] Runtime and generator for interfaces, on the Phase 0 emitter.
   - [x] Registry, `Mock.Of<T>()`, `MockRegistry.Create(Type)` and `[assembly: GenerateMock]`.
   - [x] `Returns`, `Throws`, `When`/`Do`, `Received`, `DidNotReceive`, `Arg.Any`, `Arg.Is`, `Raise.Event`.
   - [x] The async-local `MockContext`, with its behaviour cases.
   - [x] `Arg` interceptors with ordinals.
   - [x] Analyzers VGM0001 to VGM0005, each with locations.
   - [x] Pipeline layer of the conformance suite, including the stale-model regression test.
   - [x] Generator time and compile time budgets set from a benchmark and enforced in CI.

   The behaviour cases are in `test/VerificationGlue.Mocks.Specs/Behaviour`, the diagnostics and pipeline layers in `test/VerificationGlue.Mocks.Generator.Specs`, and `samples/MocksAot` runs each feature under Native AOT in `eng/pack-and-consume.sh`. The first release added the `VerificationGlueMockAttribute` MSBuild item and the auto-value for `string`. A later change added the empty auto-values for arrays, collections and `IAsyncEnumerable<T>`, with behaviour cases in `Behaviour/AutoValues.cs`.
2. Preview B: typed surface.
   - [x] The typed `Setup()` and `Calls()` surface, with `Arg<T>.Any()`, `Arg<T>.Is(...)` and the call-count type.

   The behaviour cases are in `test/VerificationGlue.Mocks.Specs/Behaviour/TypedSurface.cs`, including a tier 3 `Verify` failure, and the VGM0002 error cases in `MockAnalyzerSpecs`. Not yet done: the `CallCount` case in `samples/Messages`, which is needed before `CallCount` is frozen.
3. Preview C: recursive mocks.
   - [x] Recursive mocks with `VerificationGlueMocksRecursionDepth`, its default set from the Phase 0 sweep, and analyzer VGM0007.

   The behaviour cases are in `test/VerificationGlue.Mocks.Specs/Behaviour/RecursiveMocks.cs`, the generator cases in `RecursiveMockSpecs`, and the VGM0007 cases in `MockAnalyzerSpecs`. The sweep compiles every swept mock with its recursive members and writes the depth table to its report.
4. First release.
   - [x] Framework hook snippets in the README, each tested in CI.
   - [x] Bounded NSubstitute behavior comparison covering matching, precedence, sequences, async results, last-call hazards and parallel use; all differences fixed or recorded, and the generated "Known differences from NSubstitute" page checked in CI before the first release.
   - [x] Pages: README, `docs/guide/getting-started-mocks.md` with a section per host framework, the guides "Choose a setup style", "Mock async members", "Arguments and matchers", "Recursive mocks" and "Mock a type from a generic helper", the migration guide from NSubstitute, the "Known differences from NSubstitute" page, `docs/diagnostics/VGM0001.md` to `VGM0005.md` and `VGM0007.md`, and the generated-code page.

   The hooks are in `samples/MocksIn*`, and `src/VerificationGlue.Mocks/README.md` and `getting-started-mocks.md` take them as snippets. The comparison is described under "Comparison against NSubstitute" above. The guides take their code from `samples/MocksGuide` and the migration guide from `samples/MigrateFromNSubstitute`. `docs/guide/generated/mocks.md` shows the snapshots of `GeneratedCodeSpecs` in `test/VerificationGlue.Mocks.Generator.Specs`.

### Phase 2: comparison and mining

When done, every behaviour NSubstitute users rely on is either matched or documented as a deliberate difference.

Needs: Phase 1. Nothing from the other packages.

- [ ] Expand the first-release NSubstitute comparison toward exhaustive compatibility, keeping the generated known-differences page current.
- [ ] Issue mining, one pass per library, queued as separate pieces of work.
- [ ] Ported scenarios from Rocks, Mockolate and Imposter.
- [ ] Pages: the "Known differences from NSubstitute" page regenerated from the expanded comparison.

### Phase 3: wider shapes

When done, users can mock classes and use the remaining NSubstitute features.

Needs: Phase 1, and the issue mining from Phase 2 for the `ref struct` decision. Nothing from the other packages.

- [x] Classes with virtual members, calling the base by default, and VGM0006. Constructor arguments and VGM0008 came with them. The behaviour cases are in `test/VerificationGlue.Mocks.Specs/Behaviour/ClassMocks.cs`, and the shapes in `test/VerificationGlue.Mocks.Generator.Specs/Shapes/Classes.cs` and `ClassRefusals.cs`. `samples/MocksAot` runs class mocks under Native AOT and on the JIT in `eng/pack-and-consume.sh`.
- [x] `ReturnsForAnyArgs`, `ReceivedWithAnyArgs`, `DidNotReceiveWithAnyArgs` and `ThrowsAsync`.
- [x] `Received.InOrder`, as [Order of calls across mocks](#order-of-calls-across-mocks) describes. The behaviour cases are in `test/VerificationGlue.Mocks.Specs/Behaviour/InOrder.cs`, the comparison cases in `test/NSubstituteComparison/Cases/CallOrder.cs`, and the guide is [Check the order of calls across mocks](../guide/check-the-order-of-calls.md).
- [x] The `ref struct` decision. [Span members](#span-members) records it. The behaviour cases are in `test/VerificationGlue.Mocks.Specs/Behaviour/Spans.cs`, the shapes in `test/VerificationGlue.Mocks.Generator.Specs/Shapes/RefStruct.cs`, and the guide is [Span arguments](../guide/arguments-and-matchers.md#span-arguments). `samples/MocksAot` runs the span members of `ISpanFormattable`, `IUtf8SpanFormattable` and `IBufferWriter<T>` under Native AOT.
- [x] Pages: the guide [Mock a class](../guide/mock-a-class.md), `docs/diagnostics/VGM0006.md`, `docs/diagnostics/VGM0008.md`, and the class mock part of the generated-code page.
- [ ] Pages: the migration guide from Moq.
- [ ] Class-typed return types get recursive class mocks.

## Risks and open questions

- An unused matcher stays queued until the next mock call in the same async flow. VGM0002 catches most cases. Because `MockContext` is async-local, a leftover matcher stays in the flow of the test that left it.
- `GetInterceptableLocation` needs a newer Roslyn than the 4.10 DependencyModules references. The generator targets the Roslyn that ships with the .NET 10 SDK.
- The `Arg` interceptor file is regenerated on each edit to a test file that uses `Arg`. The IDE cost on large files is unknown.
- GitHub code search was denied to the research session, so mining may need a credential or plain web reads.

- Recursive generation can multiply the generated code for types with deep interface graphs. The depth limit and the shape sweep bound it.
- Each call copies each span argument, as [Span members](#span-members) describes. A test that passes large spans pays for that copy.
