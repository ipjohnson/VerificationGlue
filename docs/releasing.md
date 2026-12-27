# Releasing

`.github/workflows/release.yml` publishes `VerificationGlue`, `VerificationGlue.Mocks`, `VerificationGlue.Data`, `VerificationGlue.Data.Locale.De`, `VerificationGlue.Tests`, `VerificationGlue.Tests.AspNetCore`, `VerificationGlue.Tests.DependencyInjection`, `VerificationGlue.Tests.Playwright`, `VerificationGlue.Tests.Benchmarks`, `VerificationGlue.Generators.Testing` and `VerificationGlue.Migrate` to nuget.org. All eleven have one version. A stable version is `VersionPrefix` in `Directory.Build.props`, such as `1.0.0`. A preview is `VersionPrefix` with a prerelease label, such as `1.1.0-preview.1`. A release candidate takes the label `rc` and a number, such as `1.0.0-rc.1`, which NuGet sorts after every `preview` label of the same prefix and before the stable version. `VerificationGlue.Tests` depends on Microsoft.Testing.Platform 2.5.3 from nuget.org. [The north star](north-star.md#decisions-taken) records that 1.0.0 ships on MTP 2.5 and 2.0.0 ships when MTP 3 is stable.

## Once per repository

The workflow pushes with nuget.org trusted publishing, so no API key is stored in the repository.

1. On nuget.org, open your account menu, choose Trusted Publishing, and add a GitHub Actions policy. Set Repository Owner to `ipjohnson`, Repository to `VerificationGlue` and Workflow File to `release.yml`. Leave Environment empty.
2. Store your nuget.org profile name, not your email address, as a repository secret:

   ```sh
   gh secret set NUGET_USER --repo ipjohnson/VerificationGlue
   ```

A new policy is active for 7 days. The first successful push makes it permanent. Restart the 7 days on nuget.org if no release runs in that time.

## Each release

1. Check that CI passes on `main`.
2. Check that `VersionPrefix` in `Directory.Build.props` is the version to release. Change it in a pull request if not.
3. Tag the commit on `main` with `v` and the version, and push the tag. A stable version's tag has no label:

   ```sh
   git tag v1.0.0 origin/main
   git push origin v1.0.0
   ```

   A preview's tag has the label after a hyphen:

   ```sh
   git tag v1.1.0-preview.1 origin/main
   git push origin v1.1.0-preview.1
   ```

The workflow fails when the tag without its label differs from `VersionPrefix`. It first runs the release candidate matrix in `.github/workflows/release-candidate.yml`, which builds the solution, runs the specs and runs `eng/pack-and-consume.sh` on the JIT on macOS arm64 and Windows x64. It then runs `eng/pack-and-consume.sh` on Linux x64 with the label as `VersionSuffix`, or with an empty `VersionSuffix` for a stable version. It pushes the eleven packages and their `.snupkg` symbol packages to nuget.org only if the matrix and the script pass. The symbol packages hold the PDBs with Source Link, so a debugger steps into the source at the released commit. It then creates a GitHub release for the tag, with the packages attached. A stable version's release is marked as the latest release, and a preview's release is marked as a prerelease. Its notes list the titles of the pull requests merged since the last release.

4. Add the entries under [Notes for the next release](#notes-for-the-next-release) to the top of the GitHub release's notes. Then remove them from this page in a pull request.
5. In the same pull request, move each package's `PublicAPI.Unshipped.txt` into its `PublicAPI.Shipped.txt`, as [Public API baselines](#public-api-baselines) describes.

To release without a tag, run the workflow from the Actions tab. Enter the label, such as `preview.2`, for a preview, or leave it empty for a stable version. The workflow then creates the tag with the GitHub release.

A version on nuget.org cannot be deleted or replaced. A bad preview is unlisted on nuget.org and followed by the next label. A bad stable version is unlisted and followed by the next patch version, such as `1.0.1`. A label with a number, such as `preview.1`, keeps later labels in order. The push skips a package whose version is already on nuget.org, so a failed run can be run again. When only the comparison jobs fail after the push, run `.github/workflows/comparison.yml` from the Actions tab with the version, such as `1.0.0-rc.1`. It attaches its result to the release.

## A preview after a stable release

NuGet sorts a preview before the stable version with the same prefix, so `1.0.0-preview.1` is older than `1.0.0`. A preview after a stable release therefore takes the next version prefix.

1. Set `VersionPrefix` to the next version, such as `1.1.0`, in a pull request.
2. Tag `v1.1.0-preview.1` and push it. Each later preview takes the next number, such as `preview.2`.
3. When the previews are done, tag `v1.1.0` with no label. `VersionPrefix` stays `1.1.0`.

`dotnet add package` without `--prerelease` takes the latest stable version. A preview reaches only a user who passes `--prerelease` or names its version.

## Before a release

- Packing locally shows what the workflow will push. An empty `VersionSuffix` packs the stable version, and a label packs a preview:

  ```sh
  eng/pack-and-consume.sh -p:VersionSuffix=
  eng/pack-and-consume.sh -p:VersionSuffix=preview.1
  ```

  The packages are in `artifacts/pack-and-consume/feed`. Another project can use that folder as a package source to try them before the release.

## Public API baselines

Each of the eleven package projects has a `PublicAPI.Shipped.txt` and a `PublicAPI.Unshipped.txt` next to its `.csproj`. Microsoft.CodeAnalysis.PublicApiAnalyzers compares the package's public surface with the two files when it builds. `PublicAPI.Shipped.txt` lists the surface of the last release. `PublicAPI.Unshipped.txt` lists what changed since then.

A public type or member that neither file lists fails the build with RS0016. An entry in `PublicAPI.Shipped.txt` that the code no longer has fails it with RS0017, unless `PublicAPI.Unshipped.txt` lists the entry with the prefix `*REMOVED*`. An entry that the code no longer has in `PublicAPI.Unshipped.txt` also fails with RS0017. The pull request that changes the surface updates `PublicAPI.Unshipped.txt`, so the change shows in its diff. The RS0016 code fix in an IDE writes a missing entry. From the command line, this writes the missing entries of one package:

```sh
dotnet format analyzers src/VerificationGlue/VerificationGlue.csproj --diagnostics RS0016 --severity info
```

A `*REMOVED*` line is a breaking change, and so is a changed signature, which shows as a `*REMOVED*` line and a new line. Such a pull request also adds an entry under [Notes for the next release](#notes-for-the-next-release).

After a release, a pull request moves the entries of each package:

1. Delete from `PublicAPI.Shipped.txt` each line that a `*REMOVED*` line of `PublicAPI.Unshipped.txt` names.
2. Add the other lines of `PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt`, and sort the lines below `#nullable enable` in ordinal order.
3. Leave only `#nullable enable` in `PublicAPI.Unshipped.txt`.

The build passes after each move, because the surface has not changed.

## Notes for the next release

A pull request with a breaking change adds an entry here. The next release copies the entries into its GitHub release notes.

### 1.0.0

- All eleven packages are stable. `dotnet add package` installs them without `--prerelease`.
- `VerificationGlue.Migrate` is new. It holds the Shouldly analyzer and code fix, which `VerificationGlue` shipped from 0.9.0-preview.1 to 1.0.0-rc.1. Their diagnostic is now VGX0001, so rename a `dotnet_diagnostic` entry for the old ID in `.editorconfig`. The `VerificationGlue` package ships no code fix.
- `VerificationGlue.Data` and `VerificationGlue.Data.Locale.De` are new. 1.0.0-rc.1 is their first release. [Generate test data](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/guide/generate-test-data.md) is the guide.
- `VerificationGlue.Tests.Benchmarks` is new. 1.0.0-rc.3 is its first release. It runs a BenchmarkDotNet benchmark in a `[BenchmarkTest<T>]` test and checks the result. [Benchmark tests](https://github.com/ipjohnson/VerificationGlue/blob/main/docs/guide/benchmark-tests.md) is the guide.
- `VerificationGlue.Tests` depends on `VerificationGlue.Data` at the same version, so a test project on `VerificationGlue.Tests` gets `[Generate]` parameters with no other package. 1.0.0-preview.1 had no such dependency.
- The assemblies of all eleven packages are strong-named with `eng/VerificationGlue.snk`, from 1.0.0-rc.4. Each assembly's identity now has a public key token. A strong-named test project can reference them without warning CS8002.
- `VerificationGlue.Tests` builds against Microsoft.Testing.Platform 2.5.3 from nuget.org, as 0.10.0-preview.1 did. The previews before 0.10.0 built against the MTP 3 previews.
- No package needs a preview feed. A test project restores from nuget.org alone. Remove the `test-tools` feed from the project's `NuGet.config` if an earlier preview added it.
- 2.0.0 follows MTP 3. When MTP 3 is stable, 2.0.0 of all eleven packages builds against it. 2.0.0 removes nothing from the public surface of `VerificationGlue` or `VerificationGlue.Mocks`. 1.x stays on a release branch that receives fixes.
