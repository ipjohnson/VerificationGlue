#!/usr/bin/env bash
# Runs the comparison of docs/design/comparison.md under the JIT and under Native AOT on this machine. Packs
# VerificationGlue, VerificationGlue.Mocks, VerificationGlue.Data and VerificationGlue.Tests into artifacts/comparison/feed,
# writes the six suites of test/ColdBuild/Suites, checks the failing test and the break tests of each, and then times restore, cold
# build, build after an edit to one test, discovery, the run of the whole suite and the run of one test by ID for each
# suite in each mode, and records the size of its output. Under Native AOT it also times the publish of each suite
# whose framework supports it, and runs discovery and the runs from the published binary. A framework that cannot
# publish is listed with the reason in its suite folder's NoNativeAot.md. It keeps the output of the failing test of
# each suite in each mode. Writes artifacts/comparison/results.json and artifacts/comparison/comparison.md, the page of
# docs/comparison.md from this one run, with this machine in it.
#
# Arguments go to the harness. --tests 1000 runs a smaller suite, --repeat 1 runs each measure once, and --jit or
# --aot runs one mode.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
# Git Bash on Windows gives /d/a/... paths, which dotnet and NuGet.config do not read.
if command -v cygpath > /dev/null; then root="$(cygpath -m "$root")"; fi
cd "$root"

out="$root/artifacts/comparison"
feed="$out/feed"
rm -rf "$feed"
mkdir -p "$feed"

for project in VerificationGlue VerificationGlue.Mocks VerificationGlue.Data VerificationGlue.Tests; do
  dotnet pack "src/$project" -c Release -o "$feed" --nologo -v:q
done

dotnet build test/ColdBuild -c Release --nologo -v:q
dotnet run --project test/ColdBuild -c Release --no-build -- --compare --packages "$feed" --output "$out" "$@"
