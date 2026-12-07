# NUnit

- `Project.csproj` is what `dotnet new nunit --test-runner Microsoft.Testing.Platform` writes in the .NET 11.0.100-preview.7 SDK, with NUnit 5.0.0, NUnit.Analyzers 4.15.0 and NUnit3TestAdapter 6.4.0, the latest stable releases. The template of the .NET 10.0.403 SDK has no Microsoft Testing Platform option. [NUnit and Microsoft Testing Platform](https://docs.nunit.org/articles/vs-test-adapter/NUnit-And-Microsoft-Test-Platform.html) describes `EnableNUnitRunner`.
- `ListTests.txt` holds `--list-tests` of the Microsoft Testing Platform. `OneTest.txt` holds `--filter-uid` with the full name of the method, which the NUnit runner gives a test as its ID.
- `NoNativeAot.md` gives the reason the suite has no figures under Native AOT.
- A test is a `[Test]` method, and a check uses the constraint model, `Assert.That`, which [Constraint Model](https://docs.nunit.org/articles/nunit/writing-tests/assertions/assertion-models/constraint.html) recommends.
