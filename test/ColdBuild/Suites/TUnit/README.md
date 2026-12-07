# TUnit

- `Project.csproj` is what `dotnet new TUnit` writes with the TUnit.Templates 1.90.6 package. The template references `TUnit` at `1.9*`, and the suite pins 1.90.6, the latest stable release. [Installing TUnit](https://tunit.dev/docs/getting-started/installation) describes it.
- A test is a `[Test]` method that returns `Task`, and a check is an awaited `Assert.That`, as [Assertions](https://tunit.dev/docs/assertions/getting-started) shows.
- A test with an empty body returns `void`, because it has nothing to await.
