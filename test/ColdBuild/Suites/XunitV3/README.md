# xunit v3

- `Project.csproj` and `Files/xunit.runner.json` are what `dotnet new xunit3` writes with the xunit.v3.templates 4.0.4 package and its defaults. The default test runner is `mtp-v2`, which references `xunit.v3.mtp-v2`. [Getting started with xUnit.net v3](https://xunit.net/docs/getting-started/v3/getting-started) and [Microsoft Testing Platform support in xUnit.net v3](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform) describe them.
- A test is a `[Fact]` method, and a check is an `Assert` method, as the getting-started page shows.
- The executable that the template builds runs the xunit v3 command line, and it runs the Microsoft Testing Platform only with `--server`. So `ListTests.txt` holds `-list tests` and `OneTest.txt` holds `-method` with the full name of the method, as the command line's `-?` describes. The command line has no option that selects a test by its ID.
