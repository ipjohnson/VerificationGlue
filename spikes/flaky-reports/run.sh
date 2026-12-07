#!/usr/bin/env bash
# Runs the [Retry(2)] test of samples/TestsTimeLimits, which fails its first attempt, with the GitHub Actions
# report extension 2.5.3 and its history file. Run from the repository root. The output goes to
# spikes/flaky-reports/out, which git ignores.
#
# The extension drops a history file that has a sample with no RUNNER_OS without a warning, so the script sets
# it as a GitHub runner does. VERIFICATIONGLUE_AGENT is set on each run, because the runner's output for a
# coding agent publishes no superseded attempt.
set -euo pipefail

root=$(pwd)
spike="$root/spikes/flaky-reports"
out="$spike/out"
rm -rf "$out"
mkdir -p "$out"

dotnet build samples/TestsTimeLimits -c Release -p:CustomAfterMicrosoftCommonTargets="$spike/Reports.targets" > "$out/build.log"

dll="$root/samples/TestsTimeLimits/bin/Release/net10.0/TestsTimeLimits.dll"
uid="TestsTimeLimits.RateTests.Reads_the_sandbox_rate()"

# run <number> <agent 0 or 1> <how: direct or dotnet-test>
run() {
  local number=$1 agent=$2 how=$3
  local log="$out/run-$number-$how-agent-$agent.log"
  set +e
  if [ "$how" = direct ]; then
    env GITHUB_ACTIONS=true GITHUB_RUN_ID="$number" GITHUB_RUN_ATTEMPT=1 GITHUB_SHA=spike GITHUB_REF_NAME=spike \
      RUNNER_OS=macOS GITHUB_STEP_SUMMARY="$out/summary-$number.md" VERIFICATIONGLUE_AGENT="$agent" \
      dotnet "$dll" --filter-uid "$uid" --report-gh --report-gh-history "$out/history.json" > "$log" 2>&1
  else
    env GITHUB_ACTIONS=true GITHUB_RUN_ID="$number" GITHUB_RUN_ATTEMPT=1 GITHUB_SHA=spike GITHUB_REF_NAME=spike \
      RUNNER_OS=macOS GITHUB_STEP_SUMMARY="$out/summary-$number.md" VERIFICATIONGLUE_AGENT="$agent" \
      dotnet test --project samples/TestsTimeLimits -c Release --no-build --filter-uid "$uid" \
      --report-gh --report-gh-history "$out/history.json" > "$log" 2>&1
  fi
  echo "run $number, $how, agent $agent: exit code $?" | tee -a "$out/exit-codes.txt"
  set -e
  cp "$out/history.json" "$out/history-after-run-$number.json"
}

run 1 0 direct
run 2 0 direct
run 3 0 dotnet-test
run 4 1 direct

python3 -I - "$out/history.json" <<'EOF' | tee "$out/history-samples.txt"
import json, sys
for sample in json.load(open(sys.argv[1]))["samples"]:
    print("run", sample["runId"], sample["outcome"], "flaky" if sample["isFlaky"] else "not flaky")
EOF
