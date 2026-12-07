# Releasing

`.github/workflows/release.yml` publishes `VerificationGlue`, `VerificationGlue.Mocks`, `VerificationGlue.Tests`, `VerificationGlue.Tests.AspNetCore`, `VerificationGlue.Tests.DependencyInjection`, `VerificationGlue.Tests.Playwright` and `VerificationGlue.Generators.Testing` to nuget.org. All seven have one version. It is `VersionPrefix` in `Directory.Build.props` with a prerelease label, such as `0.1.0-preview.1`. Each package is a preview, because `VerificationGlue.Tests` depends on the Microsoft.Testing.Platform 3 previews and a stable package cannot depend on a preview.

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
3. Tag the commit on `main` with `v`, the version prefix and the label, and push the tag:

   ```sh
   git tag v0.8.0-preview.1 origin/main
   git push origin v0.8.0-preview.1
   ```

The workflow fails when the tag's version prefix differs from `VersionPrefix`. It first runs the release candidate matrix in `.github/workflows/release-candidate.yml`, which builds the solution, runs the specs and runs `eng/pack-and-consume.sh` on the JIT on macOS arm64 and Windows x64. It then runs `eng/pack-and-consume.sh` on Linux x64 with the label as `VersionSuffix`, and pushes the seven packages and their `.snupkg` symbol packages to nuget.org only if the matrix and the script pass. The symbol packages hold the PDBs with Source Link, so a debugger steps into the source at the released commit. It then creates a GitHub prerelease for the tag, with the packages attached. Its notes list the titles of the pull requests merged since the last release.

4. Add the entries under [Notes for the next release](#notes-for-the-next-release) to the top of the GitHub release's notes. Then remove them from this page in a pull request.

To release without a tag, run the workflow from the Actions tab and enter the label, such as `preview.2`. The workflow then creates the tag with the GitHub release.

A version on nuget.org cannot be deleted or replaced. A bad release is unlisted on nuget.org and followed by the next label. A label with a number, such as `preview.1`, keeps later labels in order. The push skips a package whose version is already on nuget.org, so a failed run can be run again.

## Before a release

- Packing locally with the label shows what the workflow will push:

  ```sh
  eng/pack-and-consume.sh -p:VersionSuffix=preview.1
  ```

  The packages are in `artifacts/pack-and-consume/feed`. Another project can use that folder as a package source to try them before the release.

- A project that references `VerificationGlue.Tests` also needs the `test-tools` feed for the MTP 3 previews. [Getting started with VerificationGlue.Tests](guide/getting-started-tests.md) shows the `NuGet.config`.

## Notes for the next release

A pull request with a breaking change adds an entry here. The next release copies the entries into its GitHub release notes.

### Breaking changes

- `Verify` and `Check` are removed in every form, with tier 3. A call of either fails to build. Each becomes a fluent check from `using VerificationGlue.Fluent;`, which shows the actual value and the expected value with no generated code. [How a failure gets its values](guide/failure-values.md) explains what a failure shows.
- `Verify(cond)` becomes the fluent check for the condition. `Verify(order.Total == 30)` becomes `order.Total.Should().Be(30)`, and `Verify(name.StartsWith("order"))` becomes `name.Should().StartWith("order")`. [What replaced the tier 2 shapes](guide/messages.md#what-replaced-the-tier-2-shapes) gives the check for each shape.
- A condition with no fluent call becomes `Should().BeTrue()` on the condition. `Verify(order.Lines.All(line => line.Quantity > 0))` becomes `order.Lines.All(line => line.Quantity > 0).Should().BeTrue()`.
- `Verify(cond, "message")` and `Verify(cond, $"message")` pass the message as the `because` argument. `Verify(order.Total == 30, "a refund restores the total")` becomes `order.Total.Should().Be(30, "a refund restores the total")`.
- `Verify(() => cond)` and `Check(() => cond)` become the fluent check for `cond`, as `Verify(cond)` does.
- `Check(cond)` becomes the fluent check inside a `VerifyScope`. `VerificationGlue.Tests` opens one for each attempt of a test. In another framework, `using var scope = VerifyScope.Begin();` opens one. `Check(order.Total == 30)` becomes `order.Total.Should().Be(30)`.
- `VerifyResult` is removed with its `Because` and `WithMessage`. `Verify(order.Total == 40).Because("the discount applies")` becomes `order.Total.Should().Be(40, "the discount applies")`, and `.WithMessage("...")` becomes the same `because` argument.
- `[Verify]`, `[VerifyRewrite]` and `[VerifiedCopy]` are removed, and the generator writes no `__Verified` copy. Remove `[Verify]` from each method. A type no longer needs `partial` for its checks. `[VerifyTest]` runs the test method itself.
- The MSBuild properties `VerificationGlueRewrite` and `VerificationGlueTierSeverity` are no longer read. Remove them from the project.
- The diagnostics VG0001, VG0002, VG0003, VG0004, VG0005, VG0006, VG0008 and VG0013 are removed, with the code fixes of VG0004 and VG0005. Remove their `.editorconfig` entries and pragmas. VG0004's tolerance check becomes `value.Should().BeApproximately(expected, precision)`. VG0007 now reports only `CheckEquivalent`.
- The new warning [VG0016](diagnostics/VG0016.md) reports a `VerifyEquivalent` or `CheckEquivalent` call whose type arguments contain a type parameter. Such a call compares with `Equals`. A project that treats warnings as errors fails to build on it. VG0011 no longer reports these calls, so move a VG0011 pragma or `.editorconfig` entry for one to VG0016.
- A failed `VerifyEquivalent` or `CheckEquivalent` names the file as `[CallerFilePath]` gives it, such as `at Equivalence.cs:12`, instead of the path from the project directory. A call whose types have no generated comparer ends with `compared with Equals, because the VerificationGlue generator registered no comparer for these types` instead of `the VerificationGlue generator did not run`. Update a test that matches either text.
- With VG0010 suppressed, an option whose lambda is not a member chain, such as `Ignore(x => x.Name.Trim())`, throws `ArgumentException` when the call runs. Before, the build left the option out.
