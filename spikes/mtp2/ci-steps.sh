#!/usr/bin/env bash
# Runs each step of .github/workflows/ci.yml and release-candidate.yml that runs tests, in this order,
# after `dotnet build VerificationGlue.slnx -c Release`. Writes each step's output to <folder>/<step>.log
# and its exit code to <folder>/exit-codes.txt, and goes on after a failure. The budget checks of the
# hardening job are left out.
set -uo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="$(mkdir -p "$1" && cd "$1" && pwd)"
codes="$out/exit-codes.txt"
: > "$codes"
cd "$root"

step() {
  local name="$1"
  shift
  echo "== $name"
  "$@" > "$out/$name.log" 2>&1
  local status=$?
  echo "$name: $status" | tee -a "$codes"
}

projects=$(grep -o 'Path="[^"]*\.csproj"' VerificationGlue.slnx | cut -d'"' -f2)
nunit=$(grep -l '"NUnit3TestAdapter"' $projects)

# release-candidate.yml, Run specs, and the command in docs/research/mtp-2-report.md.
step solution-tests dotnet test --solution VerificationGlue.slnx -c Release --no-build

conformance() {
  local status=0
  for suite in VerificationGlue.Specs VerificationGlue.Generator.Specs VerificationGlue.Mocks.Specs \
               VerificationGlue.Mocks.Generator.Specs NSubstituteComparison.Specs; do
    dotnet test --project "test/$suite" -c Release -p:SpecsRunner=xunit || status=1
  done
  return $status
}
step xunit-conformance conformance

step pack-and-consume eng/pack-and-consume.sh --no-build

hardening() {
  dotnet build test/Hardening.Specs -c Release &&
    dotnet build test/Hardening.Lifecycle.Specs -c Release &&
    dotnet build test/Hardening.Lifecycle.Fixture -c Release || return 1
  local status=0
  local h="$root/artifacts/hardening"
  dotnet test --project test/Hardening.Specs -c Release --no-build --vg-filter "!trait:Step=3&!trait:Step=5" \
    --report-trx --report-trx-filename results.trx --results-directory "$h/step2" || status=1
  dotnet test --project test/Hardening.Specs -c Release --no-build --vg-filter "trait:Step=3" \
    --report-trx --report-trx-filename results.trx --results-directory "$h/step3" || status=1
  dotnet test --project test/Hardening.Lifecycle.Specs -c Release --no-build \
    --report-trx --report-trx-filename results.trx --results-directory "$h/step4" || status=1
  dotnet test --project test/Hardening.Specs -c Release --no-build --vg-filter "trait:Step=5" \
    --report-trx --report-trx-filename results.trx --results-directory "$h/step5" || status=1
  return $status
}
step hardening hardening

step stryker eng/run-stryker.sh

# The build job of ci.yml builds with VerificationGlueReportTrx and runs the specs with --report-trx.
build_job() {
  VerificationGlueReportTrx=true dotnet build VerificationGlue.slnx -c Release || return 1
  mkdir -p artifacts/evidence
  printf '%s\n' $projects | grep -vxF "$nunit" | jq -R . \
    | jq -s '{solution: {path: "../../VerificationGlue.slnx", projects: .}}' > artifacts/evidence/specs.slnf
  local status=0
  VerificationGlueReportTrx=true dotnet test --solution artifacts/evidence/specs.slnf -c Release --no-build \
    --report-trx --results-directory artifacts/evidence/specs || status=1
  for project in $nunit; do
    dotnet test --project "$project" -c Release --no-build || status=1
  done
  return $status
}
step build-job build_job

# The net8 job of ci.yml.
net8_job() {
  export VerificationGlueTargetFramework=net8.0
  mkdir -p artifacts/net8
  local net8
  net8=$(printf '%s\n' $projects \
    | grep -E '^samples/|^test/(VerificationGlue\.Specs|VerificationGlue\.Mocks\.Specs|VerificationGlue\.Tests\.Specs|VerificationGlue\.Tests\.AspNetCore\.Specs)/')
  local net8_nunit
  net8_nunit=$(grep -l '"NUnit3TestAdapter"' $net8)
  printf '%s\n' $net8 | jq -R . | jq -s '{solution: {path: "../../VerificationGlue.slnx", projects: .}}' > artifacts/net8/build.slnf
  printf '%s\n' $net8 | grep -vxF "$net8_nunit" | jq -R . \
    | jq -s '{solution: {path: "../../VerificationGlue.slnx", projects: .}}' > artifacts/net8/specs.slnf
  dotnet build artifacts/net8/build.slnf -c Release || return 1
  local status=0
  dotnet test --solution artifacts/net8/specs.slnf -c Release --no-build || status=1
  for project in $net8_nunit; do
    dotnet test --project "$project" -c Release --no-build || status=1
  done
  return $status
}
step net8-job net8_job

cat "$codes"
