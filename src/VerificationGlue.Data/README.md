![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue.Data

Generated data for .NET tests. A seed replays the same values on Linux, macOS and Windows, and a generator writes the plan for each type at build time, so the data works under Native AOT.

`GenerateSource` draws numbers, decimals, strings, dates and GUIDs from a seed with `Int`, `Long`, `Decimal`, `Double`, `Bool`, `Pick`, `Count`, `String`, `DateTime` and `Guid`. Every draw is built from whole numbers that the source records in `Choices`, and `GenerateSource.Replay(choices)` gives the same values again. The random number generator is SplitMix64, written into the package, so a seed gives the same values on every .NET version, operating system and processor.

`Generate.Scope(seed)` fixes the seed of a test, and `Generate.CurrentSeed` reads it. With no scope, the seed is the value of the environment variable `VG_DATA_SEED`, or a random number chosen once for the process.

`Generate.A<T>()` and the `[Generate]` parameter are not built yet. [Generated data](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/design/generated-data.md) is the design, and its Delivery section lists the steps that add them.

## Install

```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Data" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```

The package references no other VerificationGlue package. It works in xunit, NUnit, MSTest, TUnit and plain application code.
