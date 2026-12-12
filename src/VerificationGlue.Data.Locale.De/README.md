![VerificationGlue](https://raw.githubusercontent.com/ipjohnson/VerificationGlue/main/assets/logo/lockup-card.png)

# VerificationGlue.Data.Locale.De

The German language pack of VerificationGlue.Data. A value made under a `de` culture, such as `[Culture("de-DE")]` on VerificationGlue.Tests or `Generate.Scope(seed, culture: "de-AT")`, gets German data. Without the pack, or under the machine's culture alone, the data stays English.

`GermanData` derives from `EnglishData` and is marked `[LanguagePack("de")]`. The VerificationGlue.Data generator registers it in `Locales` when a project references the package, so no code is needed. It gives these lists and rules:

- First names from the first given names of babies registered in Cologne from 2019 to 2023, and 100 common last names, such as `Müller` and `Schmidt`, each weighted.
- Cities that join a last name or a place word to a suffix, `-dorf`, `-hausen`, `-heim`, `-berg`, `-feld`, `-bach`, `-stadt` or `-ingen`, with the linking `s` after a name, such as `Müllersdorf`, `Lindenberg` and `Lindingen`. A prefix such as `Bad` or a river such as `am Main` sometimes goes with it, and one city in five is one of the 30 largest German cities.
- Streets with the type after the name and the house number last, such as `Lindenstraße 12` and `Müllerstr. 7`.
- The 16 states, five-digit postal codes, and an address on one line in the German order, such as `Lindenstraße 12, 10115 Müllersdorf`. `Address` gives a `PostalAddress` in `Deutschland` whose city and state agree.
- Phone numbers in the blocks that the Bundesnetzagentur reserves for films and drama, such as `030 23125###`.
- Emails and usernames that write `ä`, `ö`, `ü` and `ß` as `ae`, `oe`, `ue` and `ss`, so `Jürgen Weiß` gives `juergen.weiss@example.com`.
- The legal forms of German companies, such as `GmbH`, and the `Landkreis` of a district.

The other lists, such as countries, currencies and job titles, stay English. The list files are in `de/`, one file for each list, and [Generated data](../../docs/design/generated-data.md#sources-and-licences) names the source and licence of each.

## Install

```csproj
<ItemGroup>
  <PackageReference Include="VerificationGlue.Data.Locale.De" Version="$(VerificationGlueVersion)" />
</ItemGroup>
```

The package depends on VerificationGlue.Data at the same version. VerificationGlue.Tests references VerificationGlue.Data, so a test project on the runner adds only this package. [Generate test data](../../docs/guide/generate-test-data.md#data-in-another-language) shows a test under `[Culture("de-DE")]`.
