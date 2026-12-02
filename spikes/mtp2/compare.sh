#!/usr/bin/env bash
# Runs the user-visible checks of docs/research/mtp-2-report.md on the current Release build of
# samples/TestsGettingStarted, samples/TestsCi and samples/MtpProbe, and writes each command's output
# and exit code to the folder given as the first argument. Run it once per MTP version and diff the folders.
# samples/MtpProbe is a copy of spikes/mtp2/MtpProbe, built with -p:MtpVersion=<the MTP version>.
set -uo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="$(mkdir -p "$1" && cd "$1" && pwd)"
codes="$out/exit-codes.txt"
: > "$codes"

# Runs a command, writes its output to $out/<name>.txt and its exit code to the last line.
run() {
  local name="$1"
  shift
  "$@" > "$out/$name.txt" 2>&1
  echo "exit code: $?" >> "$out/$name.txt"
  tail -1 "$out/$name.txt" | sed "s/^/$name: /" >> "$codes"
}

gs="$root/samples/TestsGettingStarted/bin/Release/net10.0/TestsGettingStarted"
ci="$root/samples/TestsCi/bin/Release/net10.0/TestsCi"
probe="$root/samples/MtpProbe/bin/Release/net10.0/MtpProbe"

run gs-help "$gs" --help
run gs-info "$gs" --info
run gs-list "$gs" --list-tests
run gs-run "$gs"
run gs-filter-uid "$gs" --filter-uid "TestsGettingStarted.CartTests.Checkout_empties_the_cart(System.Threading.CancellationToken)"
run gs-filter-uid-none "$gs" --filter-uid "TestsGettingStarted.CartTests.Missing()"
run gs-minimum-expected "$gs" --minimum-expected-tests 3
run gs-unknown-option "$gs" --report-trx
run gs-server-help "$gs" --server --help

run ci-help "$ci" --help
run ci-list "$ci" --list-tests
run ci-trx "$ci" --report-trx --report-trx-filename ci.trx --results-directory "$out/ci-trx" --vg-filter "!trait:Category=Manual"
rm -f "$out/ci-retry.log"
run ci-retry env TESTSCI_LOG="$out/ci-retry.log" "$ci" --report-trx --results-directory "$out/ci-retry" --retry-failed-tests 2 --vg-filter "!trait:Category=Manual"
rm -f "$out/ci-noretry.log"
run ci-noretry env TESTSCI_LOG="$out/ci-noretry.log" "$ci" --report-trx --results-directory "$out/ci-noretry" --vg-filter "!trait:Category=Manual"
rm -f "$out/ci-dotnet-test.log"
(cd "$root" && run ci-dotnet-test env TESTSCI_LOG="$out/ci-dotnet-test.log" dotnet test --project samples/TestsCi -c Release --no-build \
  --report-trx --results-directory "$out/ci-dotnet-test" --retry-failed-tests 2 --vg-filter "!trait:Category=Manual")

run probe-list "$probe" --list-tests
run probe-trx "$probe" --report-trx --report-trx-filename probe.trx --results-directory "$out/probe-trx"
run probe-timeout "$probe" --filter-uid "MtpProbe.ProbeTests.Runs_past_its_time_limit(System.Threading.CancellationToken)" \
  --report-trx --report-trx-filename timeout.trx --results-directory "$out/probe-timeout"
run probe-retry-attribute "$probe" --filter-uid "MtpProbe.ProbeTests.Passes_on_the_second_attempt()" \
  --report-trx --report-trx-filename retry.trx --results-directory "$out/probe-retry-attribute"
run probe-retry-dotnet-test dotnet test --project "$root/samples/MtpProbe" -c Release --no-build \
  --filter-uid "MtpProbe.ProbeTests.Passes_on_the_second_attempt()"

# Cancels a run with SIGINT while a test waits, as Ctrl+C does. Without job control a background
# process ignores SIGINT.
set -m
MTPPROBE_HANG=1 "$probe" --filter-uid "MtpProbe.ProbeTests.Waits_for_cancellation(System.Threading.CancellationToken)" \
  --report-trx --report-trx-filename cancel.trx --results-directory "$out/probe-cancel" > "$out/probe-cancel.txt" 2>&1 &
pid=$!
sleep 3
kill -INT "$pid"
wait "$pid"
echo "exit code: $?" >> "$out/probe-cancel.txt"
set +m
tail -1 "$out/probe-cancel.txt" | sed "s/^/probe-cancel: /" >> "$codes"

# VGT1001: dotnet test from a folder whose global.json has no runner setting.
plain="$(mktemp -d)"
printf '{ "sdk": { "version": "10.0.403", "rollForward": "latestPatch" } }\n' > "$plain/global.json"
(cd "$plain" && run gs-vgt1001 dotnet test "$root/samples/TestsGettingStarted/TestsGettingStarted.csproj" -c Release --no-build)
rm -rf "$plain"
(cd "$root" && run gs-dotnet-test dotnet test --project samples/TestsGettingStarted -c Release --no-build)

cat "$codes"
