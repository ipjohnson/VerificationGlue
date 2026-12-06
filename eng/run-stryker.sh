#!/usr/bin/env bash
# Runs Stryker.NET, pinned in dotnet-tools.json, on samples/TestsMutation with the Microsoft.Testing.Platform
# runner, as docs/guide/mutation-testing.md shows. Stryker mutates samples/MutationShop. The tests use data
# rows, fluent checks, [ServiceCollection<T>] and a DependencyModules module, and every mutant they reach is killed.
#
# Fails when Stryker fails, when it finds no test, when it kills no mutant, or when the score is below 100.
# A score below 100 means a test that should fail under a mutant passed. Writes the reports to artifacts/stryker.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"

out="$root/artifacts/stryker"
rm -rf "$out"

dotnet tool restore

status=0
(
  cd samples/TestsMutation
  # samples/TestsMutation/stryker-config.json selects the runner and the project, and stops on a test that
  # fails before any mutant runs. The flags below add the reports and the score of 100.
  dotnet stryker --threshold-high 100 --threshold-low 100 --break-at 100 \
    --reporter progress --reporter json --reporter markdown --output "$out"
) || status=$?

if [ $status -ne 0 ]; then
  echo "run-stryker: Stryker exited with $status." >&2
  exit 1
fi

report="$out/reports/mutation-report.json"
if [ ! -f "$report" ]; then
  echo "run-stryker: Stryker wrote no report at $report." >&2
  exit 1
fi

tests=$(jq '[.testFiles // {} | .[] | .tests[]] | length' "$report")
killed=$(jq '[.files[] | .mutants[] | select(.status == "Killed")] | length' "$report")
echo "run-stryker: $tests tests, $killed mutants killed."

if [ "$tests" -eq 0 ]; then
  echo "run-stryker: Stryker found no test in samples/TestsMutation." >&2
  exit 1
fi
if [ "$killed" -eq 0 ]; then
  echo "run-stryker: no test killed a mutant." >&2
  exit 1
fi
