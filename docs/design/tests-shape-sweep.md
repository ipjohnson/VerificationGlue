# Registration shape sweep

Status: the shape sweep step of Phase 5 in [tests.md](tests.md#phase-5-compact-registration), done. The sweep writes 32 test classes with 800 test methods, which register 2,160 tests. Each of the 800 combinations compiles with no warning, registers its tests, and runs each test with its display name, attributes and arguments. Until the descriptor shape was removed, the sweep also compared each test with that shape, and every combination matched.

## What runs

[`ShapeSweepSpecs`](../../test/VerificationGlue.Tests.Generator.Specs/ShapeSweepSpecs.cs) runs with the other specs of `test/VerificationGlue.Tests.Generator.Specs`, as [mocks-shape-sweep.md](mocks-shape-sweep.md) runs `ShapeSpecs` for mocks. It needs no package restore, because [`ShapeSweep`](../../test/VerificationGlue.Tests.Generator.Specs/ShapeSweep.cs) writes every class.

1. `ShapeSweep` writes one file for each test class, and a shared file with the mocked interface, the fake, the container, the skip conditions, the user attribute and the row source.
2. The spec compiles all the files once, with the test generator and the mock generator.
3. Each file of the test generator is compiled without its `#pragma warning disable`, and the analyzers of the test generator, `TestAnalyzer` and `NoCheckAnalyzer`, run. Every error and warning is assigned to the method or the class whose file holds it.
4. It reads every field of each descriptor with `DescriptorFields.Of`, and a field that throws fails the combination. It counts the tests each combination registers.
5. It runs each test. Each test writes its display name, the user attributes of the test and of each parameter, and the value of each argument. `ShapeSweep.Lines` gives what the tests of each combination must write after the display name. A test that fails, or whose line does not start with the display name of its descriptor, fails the combination.
6. It writes one line for each combination to the test's output: the class features, the method features, the number of tests it registers and the result. CI keeps the output in the TRX report of the `Run specs` step, which the `run-report-build` artifact holds.

Run it locally from the repository root:

```sh
dotnet build test/VerificationGlue.Tests.Generator.Specs -c Release
dotnet test --project test/VerificationGlue.Tests.Generator.Specs -c Release --no-build --vg-filter "name:*ShapeSweepSpecs*"
```

## Combinations

Each class has one set of these features. The 32 sets give 32 classes.

| Class feature | What the class has |
|---|---|
| Class rows | `[Row("a")]` and `[Row("b")]` and a primary constructor that takes the row value |
| Inherited | The tests are declared in an abstract base class, and the class registers them |
| Container | `[Container<Boot>]`, a bootstrap container that resolves the clock |
| Skip condition | `[SkipWhen<Never>]`, asked at the `None` level. With a container, `[SkipWhen<Offline>]`, which takes a service and is asked at the `Services` level. Neither skips, so each test runs |
| Class attribute | A user attribute on the class |

Each class has one method for each pair of these return types and data kinds, so 25 methods.

| Return type | Data kind |
|---|---|
| `void`, `Task`, `Task<int>`, `ValueTask`, `ValueTask<int>` | None, two `[Row]`, `[Values]` with two values, `[RowSource]` with two rows, a generic method closed by a `[Row]` of `int` and one of `string` |

Each method also has one of three service parameters and one of two attribute forms, so 6 forms. The service parameter is none, a `[Mock]` of an interface, or a `[Fake<T>]`. The attribute form is none, or a user attribute on the method and on each parameter. The form turns with the class and with the pair. Each class has all 6 forms, each of the 150 method combinations of return type, data kind, parameter and attribute form appears in some class, and each class meets each return type and data kind. `Combines_each_class_feature_with_each_return_type_data_kind_parameter_and_attribute` checks these counts.

## Results

| Classes | Methods | Tests | Compiles with no warning | Registers its tests | Writes what it should |
|---|---|---|---|---|---|
| 32 | 800 | 2,160 | 800 | 800 | 800 |

The compilation and the 2,160 runs take about 13 seconds on one machine.

## Triage

| Problem | Shown by | Outcome |
|---|---|---|
| A null attribute argument of a reference type was written `(string)null`, which is CS8600 in the registration file. The file enables nullable references, and `#pragma warning disable` hid the warning. `[SkipWhen<T>]` without a reason has a null argument, so every class with a skip condition had it | The 16 classes with a skip condition, 400 combinations | Fixed. `AttributeMaterializer` writes a null of a reference type as `(string?)null`. The descriptor shape writes the same text, so both shapes change |
