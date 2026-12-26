# Start with the piece you need

Choose a package, follow its guide, and run an example in your test project. The packages come in three groups: checks and mocks, the test runner and its add-ons, and tools.

## Keep your test framework

`VerificationGlue` and `VerificationGlue.Mocks` work with xunit, NUnit, MSTest, and TUnit.

<!-- packages: Checks and mocks -->

To collect every failure of a test before it stops, read [See every failure of a test at once](/docs/guide/fluent-checks.md#see-every-failure-of-a-test-at-once) and [Soft checks in a VerifyScope](/docs/guide/check.md).

## Run tests with VerificationGlue.Tests

`VerificationGlue.Tests` registers `[VerifyTest]` methods at build time and runs them on Microsoft.Testing.Platform. It includes `VerificationGlue`, `VerificationGlue.Mocks` and `VerificationGlue.Data`.

The package builds against Microsoft.Testing.Platform 2.5.3 from nuget.org. `dotnet test` needs the runner setting in the `global.json` next to the solution:

```json
{
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

Without it, `dotnet test` fails with [VGT1001](/docs/diagnostics/VGT1001.md). [Run your first test](/docs/guide/getting-started-tests.md) sets up a project from the start.

Add an add-on when a test needs an app, a container, a browser page or a benchmark:

<!-- packages: Test runner, add-ons -->

## Use the tools

<!-- packages: Tools -->

## Bring your existing tests

<!-- readme: Bring your existing tests -->

## Understand what runs

Read the [generated interceptors](/docs/guide/generated/interceptors.md), [generated mocks](/docs/guide/generated/mocks.md), and [test registrations](/docs/guide/generated/test-registrations.md). Then [publish tests with Native AOT](/docs/guide/run-tests-under-native-aot.md).
