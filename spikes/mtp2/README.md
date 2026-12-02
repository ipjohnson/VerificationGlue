# MTP 2.5.3 build check

The evidence behind `docs/research/mtp-2-report.md`. It moves the product from the MTP 3 preview to Microsoft.Testing.Platform 2.5.3 from nuget.org and runs the CI test steps and a set of user-visible checks.

| File | What it is |
|---|---|
| `mtp2.patch` | The whole change: the five MTP pins in `Directory.Packages.props`, the extension pins in `samples/TestsCi` and `samples/PackageConsumer`, and the `test-tools` feed removed from both `NuGet.config` files. No source file changes. |
| `MtpProbe/` | A test project with one test per result kind: output, a failed `Verify`, an exception, a skip, a `[TimeLimit]` timeout, a `[Retry]` that passes on its second attempt, and a test that waits for cancellation. |
| `compare.sh` | Runs `--help`, `--info`, `--list-tests`, `--filter-uid`, TRX, `--retry-failed-tests`, a SIGINT cancel, VGT1001 and the exit codes on `samples/TestsGettingStarted`, `samples/TestsCi` and `samples/MtpProbe`. |
| `ci-steps.sh` | Runs each test step of `.github/workflows/ci.yml` and `release-candidate.yml`, without the budget checks. |

## Apply the patch

From the repository root, on commit 978a937 or on a later commit with the same pins:

```sh
git apply spikes/mtp2/mtp2.patch
dotnet build VerificationGlue.slnx -c Release
```

`git apply -R spikes/mtp2/mtp2.patch` takes it back out.

## Repeat the checks

Copy the probe into `samples/` so it gets `samples/Directory.Build.props`, and build it for the MTP version in `Directory.Packages.props`:

```sh
cp -R spikes/mtp2/MtpProbe samples/MtpProbe
dotnet build samples/MtpProbe -c Release -p:MtpVersion=2.5.3
spikes/mtp2/compare.sh /tmp/mtp2
spikes/mtp2/ci-steps.sh /tmp/mtp2-ci
```

Without the patch, build the probe with no `MtpVersion`, which gives the preview, and run `compare.sh` into another folder. A diff of the two folders shows what differs. Each folder has an `exit-codes.txt`. Remove `samples/MtpProbe` afterwards.

`ci-steps.sh` needs `jq`, and its Native AOT steps need `clang`.
