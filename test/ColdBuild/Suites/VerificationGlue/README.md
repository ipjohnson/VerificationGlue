# VerificationGlue

- `Project.csproj` references the `VerificationGlue.Tests` package, as [Getting started with VerificationGlue.Tests](../../../../docs/guide/getting-started-tests.md) shows. The version is the commit under measure, packed into the folder that `--packages` names.
- Under Native AOT the harness sets `PublishAot` in `Project.csproj` and nothing else, as [Run tests under Native AOT](../../../../docs/guide/run-tests-under-native-aot.md) shows.
- A test is a `[VerifyTest]` method, and a check is a fluent check, as [Fluent checks](../../../../docs/guide/fluent-checks.md) shows.
- `ListTests.txt` holds `--list-tests` of the Microsoft Testing Platform. `OneTest.txt` holds `--filter-uid` with the ID VerificationGlue.Tests gives a test, the full name of the method followed by `()`.
