# Flaky results in the GitHub Actions report

The spike behind [Flaky results in the MTP report extensions](../../docs/design/empty-and-flaky-tests.md#flaky-results-in-the-mtp-report-extensions). It runs `Reads_the_sandbox_rate` of `samples/TestsTimeLimits`, which has `[Retry(2)]` and fails its first attempt, with `Microsoft.Testing.Extensions.GitHubActionsReport` 2.5.3 and its history file.

`Reports.targets` adds the package to the sample through `CustomAfterMicrosoftCommonTargets`, so the sample does not change. `run.sh` builds the sample and runs the test four times with the same history file:

1. A direct run of the test app.
2. A second direct run.
3. `dotnet test` on .NET SDK 10.0.403.
4. A direct run with `VERIFICATIONGLUE_AGENT=1`, so the runner publishes no superseded attempt.

Run it from the repository root:

```sh
spikes/flaky-reports/run.sh
```

On 2026-12-07, on macOS arm64 at commit `0718862`, it printed:

```text
run 1, direct, agent 0: exit code 0
run 2, direct, agent 0: exit code 0
run 3, dotnet-test, agent 0: exit code 0
run 4, direct, agent 1: exit code 0
run 1 passed flaky
run 2 passed flaky
run 3 passed flaky
run 4 passed not flaky
```

It proved:

- The extension marks the test flaky in its history and lists it under "Flaky tests" in the step summary, from the runner's superseded attempt. That holds under `dotnet test` too, because the extension runs in the test app.
- The history file keeps one sample for each run.
- With no superseded attempt published, the extension records the test as passed and not flaky.
- Under `dotnet test` the SDK prints `failed Reads_the_sandbox_rate` and `Test run summary: Failed!` with `total: 2`, and the exit code is 0. That is ipjohnson/VerificationGlue#362.
- The extension drops a history file without a warning when a sample has an empty `runnerOs`. The first version of the script did not set `RUNNER_OS`, and each run started a new file.
