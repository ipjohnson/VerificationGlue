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

## Diagnostics

| ID | What it reports |
| --- | --- |
| [VGX0001](../../docs/diagnostics/VGX0001.md) | A Shouldly call has a fluent check |
| [VGX0002](../../docs/diagnostics/VGX0002.md) | An xunit Assert call has a VerificationGlue check |
