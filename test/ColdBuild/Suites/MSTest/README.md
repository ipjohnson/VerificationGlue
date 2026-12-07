# MSTest

- `Project.csproj` and `Files/MSTestSettings.cs` are what `dotnet new mstest --test-runner Microsoft.Testing.Platform` writes in the .NET 10.0.403 SDK, with MSTest 4.5.3, the latest stable release. `MSTestSettings.cs` runs the tests in parallel by method, which every new project gets. [Run tests with MSTest](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-running-tests) describes `EnableMSTestRunner`.
- `ListTests.txt` holds `--list-tests` of the Microsoft Testing Platform. `OneTest.txt` holds `--filter-uid` with the full name of the method, which MSTest gives a test as its ID.
- A test is a `[TestMethod]` in a `[TestClass]`, and a check is the most specific `Assert` method, as [MSTest assertions](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-writing-tests-assertions) shows.
