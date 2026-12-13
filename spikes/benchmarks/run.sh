#!/usr/bin/env bash
# Runs the spike as docs/design/benchmarks.md records it: every test in Release, then the Debug tests in Debug.
# Each test writes its answers to results/<name>.<configuration>.txt. This script writes results/run.log.
set -uo pipefail
cd "$(dirname "$0")"
mkdir -p results
{
  date -u
  uptime
  sysctl -n machdep.cpu.brand_string hw.ncpu 2>/dev/null || nproc
  dotnet --version

  dotnet build -c Release 2>&1 | tail -3
  /usr/bin/time -p dotnet run -c Release --no-build -- --no-ansi --no-progress

  dotnet build -c Debug 2>&1 | tail -3
  /usr/bin/time -p dotnet run -c Debug --no-build -- --no-ansi --no-progress \
    --vg-filter 'name:Reads_DebuggableAttribute | name:Runs_with_validators'
  uptime
} 2>&1 | tee results/run.log
