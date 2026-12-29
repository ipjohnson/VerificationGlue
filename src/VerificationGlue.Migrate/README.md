# VerificationGlue.Migrate

Move a test project to VerificationGlue with code fixes. Add the package for the move, run its fixes, and remove it, so the project does not load the migration analyzers after the move.

The package holds analyzers and code fixes and nothing else. It is a development dependency, so `dotnet add package` gives the reference `PrivateAssets="all"` and it never flows to another project. It does not depend on VerificationGlue. Its analyzers report only in a project that references VerificationGlue.

## Move from Shouldly

Run the commands in the directory of a test project that references Shouldly and VerificationGlue:

```shell
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGX0001 --severity info
dotnet remove package VerificationGlue.Migrate
```

`dotnet format analyzers` rewrites each Shouldly call that a VerificationGlue check can replace, such as `total.ShouldBe(40)` as `total.Should().Be(40)`. Fix all in the IDE does the same while the package is referenced.

[Migrate from Shouldly](../../docs/guide/migrate-from-shouldly.md) shows each rewrite and the calls to write by hand.

## Move from xunit Assert

Run the commands in the directory of a test project that references xunit and VerificationGlue:

```shell
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGX0002 --severity info
dotnet remove package VerificationGlue.Migrate
```

`dotnet format analyzers` rewrites each `Assert` call that a VerificationGlue check can replace, such as `Assert.Equal(40, total)` as `total.Should().Be(40)`.

[Migrate from xunit Assert](../../docs/guide/migrate-from-xunit-assert.md) shows the form of each call, and [VGX0002](../../docs/diagnostics/VGX0002.md) lists the calls the fix leaves alone.

## Move from xunit

Swap `xunit.v3` for `VerificationGlue.Tests` and reference `xunit.v3.extensibility.core` while you convert, so the xunit attributes still build. Then run:

```shell
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGT0023 --severity info
```

The fix for [VGT0023](../../docs/diagnostics/VGT0023.md) writes `[Fact]` as `[VerifyTest]` and `[Theory]` with `[InlineData]` as `[VerifyTest]` with `[Row]`. A test with an attribute it cannot rewrite, such as `[MemberData]`, keeps its attributes and its warning. Write those tests by hand and [replace `Record.Exception` and `Record.ExceptionAsync`](../../docs/guide/migrate-from-xunit.md#replace-recordexception), which `xunit.v3.extensibility.core` holds. Then remove `xunit.v3.extensibility.core` and `VerificationGlue.Migrate`.

[Migrate from xunit](../../docs/guide/migrate-from-xunit.md#move-with-verificationgluemigrate) shows each command and each rewrite.

## Move from NUnit

Add `VerificationGlue.Tests` and remove the NUnit runner, `NUnit3TestAdapter`. Keep the `NUnit` package while you convert, so the NUnit attributes and `Assert` still build. It does not depend on Microsoft.Testing.Platform. Then run:

```shell
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGT0023 --severity info
```

The fix for [VGT0023](../../docs/diagnostics/VGT0023.md) writes `[Test]` as `[VerifyTest]` and `[TestCase]` as `[Row]`, and removes `[TestFixture]`. A test with an attribute it cannot rewrite, such as `[TestCaseSource]`, or a class with a `[SetUp]` method, keeps its attributes and its warning. Write those tests by hand, then remove `VerificationGlue.Migrate`. Keep `NUnit` while the tests call its `Assert`.

[Migrate from NUnit](../../docs/guide/migrate-from-nunit.md#move-with-verificationgluemigrate) shows each command and each rewrite. [VGT0023](../../docs/diagnostics/VGT0023.md#nunit) lists each attribute the fix leaves.

## Move from MSTest

Swap `MSTest` for `VerificationGlue.Tests` and reference `MSTest.TestFramework` while you convert, so the MSTest attributes and `Assert` still build. Then run:

```shell
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGT0023 --severity info
```

The fix for [VGT0023](../../docs/diagnostics/VGT0023.md#mstest-tests) writes `[TestMethod]` as `[VerifyTest]` and `[DataRow]` as `[Row]`, and removes `[TestClass]`. A test with an attribute it cannot rewrite, such as `[DynamicData]`, keeps its attributes and its warning. So does each test of a class with `[TestInitialize]` or another setup method, or with a `TestContext` property. Write those tests by hand, then remove `VerificationGlue.Migrate`. Remove `MSTest.TestFramework` too once no test calls `Assert`.

[Migrate from MSTest](../../docs/guide/migrate-from-mstest.md#move-with-verificationgluemigrate) shows each command and each rewrite, and how to move setup methods and `TestContext`.

## Move from TUnit

Swap `TUnit` for `VerificationGlue.Tests` and reference `TUnit.Core` and `TUnit.Assertions` while you convert, so the TUnit attributes and `Assert.That` still build. Neither depends on Microsoft.Testing.Platform. Then run:

```shell
dotnet add package VerificationGlue.Migrate
dotnet format analyzers --diagnostics VGT0023 --severity info
```

The fix for [VGT0023](../../docs/diagnostics/VGT0023.md#tunit-tests) writes `[Test]` as `[VerifyTest]`, `[Arguments]` as `[Row]`, `[MethodDataSource]` as `[RowSource]` when the member's rows fit, and `[Skip]` as the `[Skip]` of VerificationGlue.Tests. It leaves `await Assert.That(...)` calls as they are. A test with an attribute it cannot rewrite, such as `[ClassDataSource]` or a `[MethodDataSource]` of `Func<T>` rows, keeps its attributes and its warning. So does each test of a class with a `[Before]` or `[After]` method or a TUnit attribute. Write those tests by hand, then remove `TUnit.Core` and `VerificationGlue.Migrate`. Keep `TUnit.Assertions` while the tests call `Assert.That`.

While `TUnit.Core` is referenced, TUnit's analyzer reports TUnit0014 on each public method without `[Test]` in a class with TUnit tests, which includes each method the fix writes as `[VerifyTest]`. The package suppresses TUnit0014 on a method with `[VerifyTest]` or another VerificationGlue.Tests test attribute, with [VGX0003](../../docs/diagnostics/VGX0003.md). TUnit0014 still reports any other public method. With an older package that does not have VGX0003, turn TUnit0014 off in the project file while you convert, and remove the line when you remove `TUnit.Core`:

```xml
<NoWarn>$(NoWarn);TUnit0014</NoWarn>
```

[Migrate from TUnit](../../docs/guide/migrate-from-tunit.md#move-with-verificationgluemigrate) shows each command and each rewrite, and how to move hooks and data sources. [VGT0023](../../docs/diagnostics/VGT0023.md#tunit-tests) lists each rewrite and each attribute the fix leaves.

## Diagnostics

| ID | What it reports |
| --- | --- |
| [VGX0001](../../docs/diagnostics/VGX0001.md) | A Shouldly call has a fluent check |
| [VGX0002](../../docs/diagnostics/VGX0002.md) | An xunit Assert call has a VerificationGlue check |
| [VGX0003](../../docs/diagnostics/VGX0003.md) | A suppression of TUnit's TUnit0014 on a VerificationGlue.Tests test |

The package also fixes [VGT0023](../../docs/diagnostics/VGT0023.md), which VerificationGlue.Tests reports for a test of another framework.
