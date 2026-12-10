![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue.Data

Generated data for .NET tests. A seed replays the same values on Linux, macOS and Windows, and a generator writes the plan for each type at build time, so the data works under Native AOT.

`GenerateSource` draws numbers, decimals, strings, dates and GUIDs from a seed with `Int`, `Long`, `Decimal`, `Double`, `Bool`, `Pick`, `Count`, `String`, `DateTime` and `Guid`. Every draw is built from whole numbers that the source records in `Choices`, and `GenerateSource.Replay(choices)` gives the same values again. The random number generator is SplitMix64, written into the package, so a seed gives the same values on every .NET version, operating system and processor.

`Generate.Scope(seed)` fixes the seed of a test, and `Generate.CurrentSeed` reads it. With no scope, the seed is the value of the environment variable `VG_DATA_SEED`, or a random number chosen once for the process.

`Generate.A<T>()`, `Generate.Many<T>(count)` and `Generate.Populate(instance)` make and fill values from the plan for `T` in `Plans<T>`. A plan is a `GeneratePlan<T>`, and it reads where each value goes from a `GenerateContext` and a `GenerateMember`. The generator writes a plan for each type that a call or `[assembly: GenerateType(typeof(T))]` names, and for each type those plans reach. It passes the constructor with the most parameters, fills the `required`, `init` and settable members and the public fields, and never makes a member null unless it is nullable. A call in a generic method names no type, so a call for a type that only such a call makes throws an exception that names the type and `[assembly: GenerateType(typeof(T))]`. Arrays, lists, sets and dictionaries get 1 to 5 items, an enum gets its declared values, and an interface or abstract member gets a type that its `[JsonDerivedType]` attributes list or that implements it. A member whose type is an ancestor of the value points back to it, as `OrderLine.Order` does. `[assembly: GenerateAs<IShape, Circle>]` pins the type of an interface, and `[DoNotGenerate]` or `[assembly: DoNotGenerate<User>(nameof(User.Orders))]` leaves a member alone. Each other value gets a pattern that the generator guesses from the member's name, its `[JsonPropertyName]`, the type that holds it, its own type and its attributes, so `Email` gets an email at `example.com` and `Name` on `Customer` a full name. A string whose name picks no pattern gets lorem words that fit its length attributes. A comment table above each plan in the generated file gives each member's pattern and the reason. The `[Generate]` parameter is not built yet. [Generated data](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/design/generated-data.md) is the design, and its Delivery section lists the steps that add the rest.

`EnglishData` holds the English lists that realistic values will be built from: first names, last names, place words, place suffixes and prefixes, real cities, street types, US states, ISO 3166 countries, ISO 4217 currencies, company, job and product words, lorem words, the phone, postal code, address and email templates, and the tokens that name guessing reads. Each list is a `Dataset`, and `Pick(source)` draws an entry in proportion to its weight, so common names come up more often. A draw of 0 gives the first entry, which is the plainest. `Template` fills a pattern such as `(###) 555-01##` with digits. The lists are compiled into the package as one Brotli blob and expanded once, on first use.

`EnglishData` also builds values from the lists, with each part its own draw: `FullName`, `City`, `Street`, `SecondaryAddress`, `PostalCode`, `Company`, `ProductName`, `Sku`, `JobTitle`, `Email`, `Username` and `PhoneNumber`. One city in five is a real one, and the others join a last name or a place word to a suffix, such as `Smithton`. An email is at a domain reserved for examples, and a phone number is in 555-0100 to 555-0199. `Computed` makes values that need no list: IP addresses in the ranges reserved for documentation, card numbers with a test prefix and a Luhn digit, IBANs, ISBN-13, EAN-13, version 7 UUIDs and passwords. `Dates` gives past, future and birth dates relative to `Dates.Reference`, 2026-01-01 00:00 UTC, so a seed gives the same dates on any day. The plans do not use these values yet.

An analyzer reads each call and `[assembly: GenerateType]` at build time. It fails the build when a type that the plan must make has no constructor the plan can call ([VGD0003](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/VGD0003.md)), when the plan must pass a value that no plan makes ([VGD0004](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/VGD0004.md)), or when it reaches a cycle that no member can stop ([VGD0005](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/diagnostics/VGD0005.md)). A member that no plan makes and that the plan leaves as the constructor set it is a VGD0004 warning.

## Install

```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Data" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```

The package references no other VerificationGlue package. It works in xunit, NUnit, MSTest, TUnit and plain application code.
