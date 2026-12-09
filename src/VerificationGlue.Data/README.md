![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue.Data

Generated data for .NET tests. A seed replays the same values on Linux, macOS and Windows, and a generator writes the plan for each type at build time, so the data works under Native AOT.

The package has no public API yet. [Generated data](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/design/generated-data.md) is its design, and its Delivery section lists the steps that add `GenerateSource`, `Generate.Scope` and `Generate.A<T>()`.

## Install

```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Data" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```

The package references no other VerificationGlue package. It works in xunit, NUnit, MSTest, TUnit and plain application code.
