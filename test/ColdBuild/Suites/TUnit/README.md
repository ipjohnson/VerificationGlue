# TUnit

- `Project.csproj` is what `dotnet new TUnit` writes with the TUnit.Templates 1.90.6 package. The template references `TUnit` at `1.9*`, and the suite pins 1.90.6, the latest stable release. [Installing TUnit](https://tunit.dev/docs/getting-started/installation) describes it.
- A test is a `[Test]` method that returns `Task`, and a check is an awaited `Assert.That`, as [Assertions](https://tunit.dev/docs/assertions/getting-started) shows.
- Under Native AOT the harness sets `PublishAot` in `Project.csproj` and nothing else. Source generation is TUnit's default mode, as [Engine modes](https://tunit.dev/docs/execution/engine-modes) describes.
- A test with an empty body returns `void`, because it has nothing to await.
- `ListTests.txt` holds `--list-tests` of the Microsoft Testing Platform. `OneTest.txt` holds `--filter-uid` with the ID TUnit gives a test with no data source, such as `Checks0.OrderTests0.1.1.Test5.1.1.0`. TUnit 1.90.6 writes it as `tunit.test.node_uid` in the JSON report of a run.
