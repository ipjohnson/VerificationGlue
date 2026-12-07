#!/usr/bin/env bash
# Runs the comparison of docs/design/comparison.md under the JIT on this machine. Packs VerificationGlue,
# VerificationGlue.Mocks and VerificationGlue.Tests into artifacts/comparison/feed, writes the six suites of
# test/ColdBuild/Suites, checks the failing test and the break tests of each, and then times restore, cold build,
# build after an edit to one test, discovery, the run of the whole suite and the run of one test by ID for each
# suite. Writes artifacts/comparison/results.json and artifacts/comparison/comparison.md.
#
# Arguments go to the harness. --tests 1000 runs a smaller suite, and --repeat 1 runs each measure once.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
# Git Bash on Windows gives /d/a/... paths, which dotnet and NuGet.config do not read.
if command -v cygpath > /dev/null; then root="$(cygpath -m "$root")"; fi
cd "$root"

out="$root/artifacts/comparison"
feed="$out/feed"
rm -rf "$feed"
mkdir -p "$feed"

for project in VerificationGlue VerificationGlue.Mocks VerificationGlue.Tests; do
  dotnet pack "src/$project" -c Release -o "$feed" --nologo -v:q
done

dotnet build test/ColdBuild -c Release --nologo -v:q
dotnet run --project test/ColdBuild -c Release --no-build -- --compare --packages "$feed" --output "$out" "$@"
