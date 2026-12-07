# Plain library

The suite with no test framework, the baseline of each ratio.

- `Project.csproj` is the project of `dotnet new classlib` in the .NET 10.0.403 SDK, described in [.NET default templates for dotnet new](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-new-sdk-templates).
- A test method has no attribute, and a check is an `if` statement that throws `InvalidOperationException`.
- `Project.Aot.csproj` sets `IsAotCompatible`, which adds the trim and AOT analyzers that `PublishAot` adds to a test project's build. A library is not published, so it has no publish figure.
- The library has no runner. `--check` calls each method of each test class and counts the ones that throw.
