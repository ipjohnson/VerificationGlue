#!/usr/bin/env bash
# Packs the eleven packages into a local feed and checks them as a user would see them:
#   1. a pack with no warning, a .snupkg with the PDB of each framework next to each .nupkg of the ten
#      packages with a lib folder, the package layout, one version for all eleven, the license, authors, copyright, icon, tags, release notes and a
#      repository element with the commit in each nuspec, a README with no snippet HTML, version placeholder or relative link,
#      exact dependencies from VerificationGlue.Tests, VerificationGlue.Tests.AspNetCore,
#      VerificationGlue.Tests.DependencyInjection, VerificationGlue.Tests.Playwright and VerificationGlue.Tests.Benchmarks,
#      a dependency of VerificationGlue.Tests.Playwright on Microsoft.Playwright, a dependency of
#      VerificationGlue.Tests.Benchmarks on BenchmarkDotNet, a dependency of VerificationGlue.Generators.Testing on
#      Microsoft.CodeAnalysis.CSharp only, no dependency of VerificationGlue.Data on another VerificationGlue
#      package, an exact dependency of VerificationGlue.Data.Locale.De on VerificationGlue.Data alone that brings
#      its generator and no generator in the pack itself, no dependency on a DependencyModules package, and a
#      VerificationGlue.Migrate with its analyzer and code-fix assemblies, no lib folder, no dependency and
#      developmentDependency set;
#   2. samples/PackageConsumer, a test project that references VerificationGlue.Tests and restores with
#      its own NuGet.config, which names nuget.org alone, plus the local feed, builds, runs and
#      publishes under Native AOT with warnings as errors without the global.json runner setting. dotnet test
#      fails with VGT1001 without the setting and runs the tests with it. One test checks the message of
#      the failures that a VerifyScope collects. Two row tests compare scrubbed text with
#      their verified files in the sample's Snapshots folder, also from the Native AOT binary, and no run
#      writes a received file. Its skip attributes skip two tests in each
#      build, and the TRX report shows the NativeAot reason. A [RowSource] with MemberType and an argument
#      gives two rows. Rows of two types close a generic method twice, and a closed class runs the test of
#      the generic class it derives from. The Native AOT binary runs every test, lists them, runs one test,
#      one of those rows, both closed forms and the test of the closed class by UID and writes TRX, and the
#      script records how long the runs take;
#   3. samples/VerifyAot, which references only VerificationGlue, publishes under Native AOT with
#      warnings as errors and runs. It checks that each message has its text, file and line, and that
#      each fluent check gives both values. The JIT build then runs the same checks.
#      samples/VerifyAotWithoutGenerator removes the VerificationGlue generator, publishes and runs the
#      same way, and checks that each failure still names its file and line, and that each fluent check
#      of the first set gives both values, on Native AOT and the JIT;
#   4. samples/MocksAot, which references VerificationGlue.Mocks and Microsoft.Extensions.Logging.Abstractions,
#      publishes under Native AOT with warnings as errors and runs. It checks each part of the NSubstitute-style
#      setup and the typed surface, a check of an ILogger<T> with Arg.AnyType, and class mocks with
#      their constructor arguments, base calls, calls from the base constructor, MockOptions.NoBase and
#      the typed setup of protected members, mocks of Func<int, string>, Action<string> and a declared delegate,
#      one mock of two and of three interfaces, and the span members of ISpanFormattable,
#      IUtf8SpanFormattable and IBufferWriter<T>.
#      The JIT build then runs the same checks;
#   5. samples/DataAot, which references only VerificationGlue.Data, publishes under Native AOT with
#      warnings as errors and runs. It makes values from the plans that the generator writes for the types of
#      Generate.A, Many, Populate and [assembly: GenerateType], and checks the constructor, required, init
#      and settable members, fields, a struct, nullability, a cycle, collections with a back reference,
#      enums with [Flags], interface members, GenerateAs, DoNotGenerate, the member descriptors with their
#      attributes, the same values from the same seed, that a type only a generic helper names has no
#      plan, and that a value made under de-DE reads the German pack of VerificationGlue.Data.Locale.De and one
#      made without a culture stays English. The JIT build then runs the same checks. samples/DataLibrariesAot, an app that references two
#      sibling libraries with plans of their own, publishes under Native AOT with warnings as errors and runs. It
#      checks that the plans of the libraries register before any of their code runs, each once, that the app's
#      own plan of a type wins, that the app writes its own plan of a type that both libraries plan, that a provider
#      of [assembly: GenerateProviders] reaches the app's plans, and that a list replaced for a culture is used under
#      it. The JIT build then runs the same checks;
#   6. samples/ModulesConsumer, which references VerificationGlue.Tests.DependencyInjection and
#      DependencyModules and declares its own modules, publishes under Native AOT with warnings as
#      errors and runs its tests from the published binary. The JIT build then runs them;
#   7. samples/AppTestsAot, a test project that references VerificationGlue.Tests.AspNetCore and the app
#      in samples/AppTestsAot/Shop, publishes under Native AOT with warnings as errors and runs its app
#      tests on TestServer and Kestrel from the published binary. The JIT build then runs them, and the
#      script records how long the runs take;
#   8. samples/GeneratorConsumer, a generator and a specs project that references
#      VerificationGlue.Generators.Testing and VerificationGlue.Tests, runs its caching and snapshot specs.
#      A changed verified file fails the snapshot spec and writes the received file.
#      VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 writes nothing while CI is set, and writes the output back
#      as the verified file once the CI variables are removed;
#   9. the ten packages with a lib folder have net10.0 and net8.0 assets, VerificationGlue.Tests.AspNetCore depends on the
#      TestHost of each framework, and the nine samples above build with warnings as errors and run on
#      net8.0 with C# 12. samples/AppTestsAot and samples/DataLibrariesAot also publish and run under Native AOT
#      on net8.0;
#  10. the PackageConsumer sample with a different VerificationGlue version fails with VGT0007;
#  11. samples/SourceLinkConsumer, which references only VerificationGlue, finds the PDB of the assembly it
#      loads in the .snupkg and maps each of its source files through Source Link to the file at the commit.
# Extra arguments are passed to dotnet pack, for example -p:VersionSuffix=ci.42 or --no-build.
# NATIVE_AOT=false skips each Native AOT publish and run, for a platform where the supported matrix in
# docs/design/hardening.md has no Native AOT. The JIT builds still run.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
# Git Bash on Windows gives /d/a/... paths, which dotnet and NuGet.config do not read.
if command -v cygpath > /dev/null; then root="$(cygpath -m "$root")"; fi
native_aot="${NATIVE_AOT:-true}"
python=python3
command -v python3 > /dev/null || python=python
configuration="${CONFIGURATION:-Release}"
work="$root/artifacts/pack-and-consume"
feed="$work/feed"
mismatch_version="99.0.0"

rm -rf "$work"
mkdir -p "$feed"

fail() { echo "pack-and-consume: $*" >&2; exit 1; }

# Runs the command without the variables that make VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 have no effect.
without_ci() { env -u CI -u TF_BUILD -u GITHUB_ACTIONS -u TEAMCITY_VERSION -u JENKINS_URL -u BUILDKITE "$@"; }

echo "== Pack"
dotnet pack "$root/VerificationGlue.slnx" -c "$configuration" -o "$feed" "$@" 2>&1 | tee "$work/pack.log"
if grep -E ': warning ' "$work/pack.log"; then fail "the pack has a warning"; fi
commit="$(git -C "$root" rev-parse HEAD)"

# VerificationGlue.Migrate holds analyzers only, so it has no lib folder and no .snupkg.
lib_packages="VerificationGlue VerificationGlue.Mocks VerificationGlue.Data VerificationGlue.Data.Locale.De VerificationGlue.Tests VerificationGlue.Tests.AspNetCore VerificationGlue.Tests.DependencyInjection VerificationGlue.Tests.Playwright VerificationGlue.Tests.Benchmarks VerificationGlue.Generators.Testing"
packages="$lib_packages VerificationGlue.Migrate"
version=""
for package in $packages; do
  matches=("$feed/$package".[0-9]*.nupkg)
  [ ${#matches[@]} -eq 1 ] && [ -f "${matches[0]}" ] || fail "expected one $package package in $feed"
  package_version="$(basename "${matches[0]}" .nupkg)"
  package_version="${package_version#"$package".}"
  if [ -z "$version" ]; then version="$package_version"; fi
  [ "$package_version" = "$version" ] || fail "$package has version $package_version, expected $version"
done
for package in $lib_packages; do
  [ -f "$feed/$package.$version.snupkg" ] || fail "$package $version has no .snupkg"
done
echo "All eleven packages have version $version"

echo "== Package layout"
expect_entry() {
  # grep -q would stop reading early, and unzip's SIGPIPE then fails the pipe under pipefail.
  unzip -Z1 "$feed/$1.$version.nupkg" | grep -x "$2" > /dev/null || fail "$1 does not contain $2"
}
for framework in net10.0 net8.0; do
  expect_entry VerificationGlue "lib/$framework/VerificationGlue.dll"
  expect_entry VerificationGlue.Mocks "lib/$framework/VerificationGlue.Mocks.dll"
  expect_entry VerificationGlue.Data "lib/$framework/VerificationGlue.Data.dll"
  expect_entry VerificationGlue.Data "lib/$framework/VerificationGlue.Data.xml"
  expect_entry VerificationGlue.Data.Locale.De "lib/$framework/VerificationGlue.Data.Locale.De.dll"
  expect_entry VerificationGlue.Data.Locale.De "lib/$framework/VerificationGlue.Data.Locale.De.xml"
  expect_entry VerificationGlue.Tests "lib/$framework/VerificationGlue.Tests.dll"
  expect_entry VerificationGlue.Tests.DependencyInjection "lib/$framework/VerificationGlue.Tests.DependencyInjection.dll"
  expect_entry VerificationGlue.Tests.AspNetCore "lib/$framework/VerificationGlue.Tests.AspNetCore.dll"
  expect_entry VerificationGlue.Tests.Playwright "lib/$framework/VerificationGlue.Tests.Playwright.dll"
  expect_entry VerificationGlue.Tests.Playwright "lib/$framework/VerificationGlue.Tests.Playwright.xml"
  expect_entry VerificationGlue.Tests.Benchmarks "lib/$framework/VerificationGlue.Tests.Benchmarks.dll"
  expect_entry VerificationGlue.Tests.Benchmarks "lib/$framework/VerificationGlue.Tests.Benchmarks.xml"
  expect_entry VerificationGlue.Generators.Testing "lib/$framework/VerificationGlue.Generators.Testing.dll"
  expect_entry VerificationGlue.Generators.Testing "lib/$framework/VerificationGlue.Generators.Testing.xml"
  for package in $lib_packages; do
    unzip -Z1 "$feed/$package.$version.snupkg" | grep -x "lib/$framework/$package.pdb" > /dev/null \
      || fail "the .snupkg of $package does not contain lib/$framework/$package.pdb"
  done
done
expect_entry VerificationGlue "analyzers/dotnet/cs/VerificationGlue.Generator.dll"
expect_entry VerificationGlue "buildTransitive/VerificationGlue.props"
expect_entry VerificationGlue "buildTransitive/VerificationGlue.targets"
expect_entry VerificationGlue "llms.txt"
expect_entry VerificationGlue.Mocks "analyzers/dotnet/cs/VerificationGlue.Mocks.Generator.dll"
expect_entry VerificationGlue.Mocks "buildTransitive/VerificationGlue.Mocks.props"
expect_entry VerificationGlue.Mocks "buildTransitive/VerificationGlue.Mocks.targets"
expect_entry VerificationGlue.Mocks "README.md"
expect_entry VerificationGlue.Data "analyzers/dotnet/cs/VerificationGlue.Data.Generator.dll"
expect_entry VerificationGlue.Data "README.md"
expect_entry VerificationGlue.Data "llms.txt"
expect_entry VerificationGlue.Data "THIRD-PARTY-NOTICES.txt"
expect_entry VerificationGlue.Data.Locale.De "README.md"
expect_entry VerificationGlue.Data.Locale.De "llms.txt"
if unzip -Z1 "$feed/VerificationGlue.Data.Locale.De.$version.nupkg" | grep '^analyzers/' > /dev/null; then
  fail "VerificationGlue.Data.Locale.De contains a generator, which VerificationGlue.Data brings"
fi
expect_entry VerificationGlue.Tests "analyzers/dotnet/cs/VerificationGlue.Tests.Generator.dll"
expect_entry VerificationGlue.Tests "build/VerificationGlue.Tests.props"
expect_entry VerificationGlue.Tests "build/VerificationGlue.Tests.targets"
expect_entry VerificationGlue.Tests "README.md"
expect_entry VerificationGlue.Tests "llms.txt"
expect_entry VerificationGlue.Tests.AspNetCore "analyzers/dotnet/cs/VerificationGlue.Tests.AspNetCore.Generator.dll"
expect_entry VerificationGlue.Tests.AspNetCore "README.md"
expect_entry VerificationGlue.Tests.AspNetCore "llms.txt"
expect_entry VerificationGlue.Tests.DependencyInjection "analyzers/dotnet/cs/VerificationGlue.Tests.DependencyInjection.Generator.dll"
expect_entry VerificationGlue.Tests.DependencyInjection "README.md"
expect_entry VerificationGlue.Tests.DependencyInjection "llms.txt"
expect_entry VerificationGlue.Tests.Playwright "README.md"
expect_entry VerificationGlue.Tests.Playwright "llms.txt"
expect_entry VerificationGlue.Tests.Benchmarks "README.md"
expect_entry VerificationGlue.Tests.Benchmarks "llms.txt"
expect_entry VerificationGlue.Generators.Testing "build/VerificationGlue.Generators.Testing.props"
expect_entry VerificationGlue.Generators.Testing "README.md"
expect_entry VerificationGlue.Migrate "analyzers/dotnet/cs/VerificationGlue.Migrate.Analyzers.dll"
expect_entry VerificationGlue.Migrate "analyzers/dotnet/cs/VerificationGlue.Migrate.CodeFixes.dll"
expect_entry VerificationGlue.Migrate "README.md"
if unzip -Z1 "$feed/VerificationGlue.Migrate.$version.nupkg" | grep '^lib/' > /dev/null; then
  fail "VerificationGlue.Migrate has a lib folder"
fi
if unzip -Z1 "$feed/VerificationGlue.$version.nupkg" | grep 'CodeFixes' > /dev/null; then
  fail "VerificationGlue contains a code-fix assembly, which VerificationGlue.Migrate ships"
fi

for package in $packages; do
  expect_entry "$package" "icon.png"
  nuspec="$(unzip -p "$feed/$package.$version.nupkg" "$package.nuspec")"
  for element in '<license type="expression">MIT</license>' '<icon>icon.png</icon>' '<readme>README.md</readme>' \
                 '<authors>Ian Johnson</authors>' '<copyright>Copyright (c) 2026 Ian Johnson</copyright>' '<tags>' \
                 "<releaseNotes>The changes in this version are at https://github.com/ipjohnson/VerificationGlue/releases/tag/v$version.</releaseNotes>" \
                 '<repository type="git" url="https://github.com/ipjohnson/VerificationGlue"' "commit=\"$commit\""; do
    echo "$nuspec" | grep -F "$element" > /dev/null || fail "the nuspec of $package has no $element"
  done
  # nuget.org shows inline HTML as text and resolves relative links against nuget.org.
  readme="$(unzip -p "$feed/$package.$version.nupkg" README.md)"
  for pattern in "<a id='snippet-" '<sup>' '$(VerificationGlueVersion)'; do
    if echo "$readme" | grep -F "$pattern" > /dev/null; then fail "the README of $package contains $pattern"; fi
  done
  if echo "$readme" | grep -E '\]\((\.|/)' > /dev/null; then fail "the README of $package has a relative link"; fi
done

expect_dependency() {
  local nuspec
  nuspec="$(unzip -p "$feed/$1.$version.nupkg" "$1.nuspec")"
  echo "$nuspec" | grep "<dependency id=\"$2\" version=\"$3\"" > /dev/null \
    || fail "$1 does not depend on $2 $3"
}
expect_dependency VerificationGlue.Tests VerificationGlue "\[$version\]"
expect_dependency VerificationGlue.Tests VerificationGlue.Mocks "\[$version\]"
expect_dependency VerificationGlue.Tests VerificationGlue.Data "\[$version\]"
expect_dependency VerificationGlue.Tests.AspNetCore VerificationGlue.Tests "\[$version\]"
unzip -p "$feed/VerificationGlue.Tests.AspNetCore.$version.nupkg" VerificationGlue.Tests.AspNetCore.nuspec \
  | grep '<frameworkReference name="Microsoft.AspNetCore.App"' > /dev/null \
  || fail "VerificationGlue.Tests.AspNetCore has no framework reference to Microsoft.AspNetCore.App"
expect_dependency VerificationGlue.Tests.AspNetCore Microsoft.AspNetCore.TestHost '10\.0\.0'
expect_dependency VerificationGlue.Tests.AspNetCore Microsoft.AspNetCore.TestHost '8\.0\.0'
expect_dependency VerificationGlue.Tests.DependencyInjection VerificationGlue.Tests "\[$version\]"
expect_dependency VerificationGlue.Tests.DependencyInjection Microsoft.Extensions.DependencyInjection '[^"]*'
expect_dependency VerificationGlue.Tests.Playwright VerificationGlue.Tests.AspNetCore "\[$version\]"
expect_dependency VerificationGlue.Tests.Playwright Microsoft.Playwright '[^"]*" include="All'
expect_dependency VerificationGlue.Tests.Benchmarks VerificationGlue.Tests "\[$version\]"
expect_dependency VerificationGlue.Tests.Benchmarks BenchmarkDotNet '[^"]*" include="All'
expect_dependency VerificationGlue.Generators.Testing Microsoft.CodeAnalysis.CSharp '[^"]*'
if unzip -p "$feed/VerificationGlue.Generators.Testing.$version.nupkg" VerificationGlue.Generators.Testing.nuspec \
  | grep '<dependency id=' | grep -v '<dependency id="Microsoft.CodeAnalysis.CSharp"' > /dev/null; then
  fail "VerificationGlue.Generators.Testing depends on a package other than Microsoft.CodeAnalysis.CSharp"
fi
if unzip -p "$feed/VerificationGlue.Data.$version.nupkg" VerificationGlue.Data.nuspec | grep '<dependency id="VerificationGlue' > /dev/null; then
  fail "VerificationGlue.Data depends on another VerificationGlue package"
fi
unzip -p "$feed/VerificationGlue.Migrate.$version.nupkg" VerificationGlue.Migrate.nuspec \
  | grep -F '<developmentDependency>true</developmentDependency>' > /dev/null \
  || fail "the nuspec of VerificationGlue.Migrate does not set developmentDependency to true"
if unzip -p "$feed/VerificationGlue.Migrate.$version.nupkg" VerificationGlue.Migrate.nuspec | grep '<dependency id=' > /dev/null; then
  fail "VerificationGlue.Migrate has a dependency"
fi
expect_dependency VerificationGlue.Data.Locale.De VerificationGlue.Data "\[$version\]\" include=\"All"
if unzip -p "$feed/VerificationGlue.Data.Locale.De.$version.nupkg" VerificationGlue.Data.Locale.De.nuspec \
  | grep '<dependency id=' | grep -v '<dependency id="VerificationGlue.Data"' > /dev/null; then
  fail "VerificationGlue.Data.Locale.De depends on a package other than VerificationGlue.Data"
fi
for package in $packages; do
  if unzip -p "$feed/$package.$version.nupkg" "$package.nuspec" | grep '<dependency id="DependencyModules' > /dev/null; then
    fail "$package depends on a DependencyModules package"
  fi
done
echo "Layout and dependencies are correct"

# A run gets its own package folder and NuGet.config, so a package cached by an earlier run
# with the same version is never used, and the VerificationGlue packages come only from the feed.
# The NuGet.config is samples/PackageConsumer/NuGet.config, which names nuget.org alone as a user's does,
# with the local feed, its mapping and the package folder added.
write_sample() {
  local dir="$1"
  local name="${2:-PackageConsumer}"
  mkdir -p "$dir"
  cp -R "$root/samples/$name/." "$dir/"
  cp "$root/global.json" "$dir/"
  "$python" -I - "$root/samples/PackageConsumer/NuGet.config" "$dir/NuGet.config" "$feed" "$dir/packages" <<'PY'
import re, sys
source, target, feed, packages = sys.argv[1:]
text = open(source).read()
sources = re.findall(r'<add key="([^"]*)" value="https?://', text)
if sources != ["nuget.org"]:
    sys.exit(f"pack-and-consume: {source} names the sources {sources}, but a user restores from nuget.org alone")

def insert(anchor, extra, before=False):
    global text
    if text.count(anchor) != 1:
        sys.exit(f"pack-and-consume: expected one {anchor} in {source}")
    text = text.replace(anchor, extra + anchor if before else anchor + extra)

insert("<clear />", f'\n    <add key="local" value="{feed}" />')
insert("<packageSourceMapping>", '\n    <packageSource key="local">'
       '\n      <package pattern="VerificationGlue" />'
       '\n      <package pattern="VerificationGlue.*" />'
       '\n    </packageSource>')
insert("</configuration>", '  <config>'
       f'\n    <add key="globalPackagesFolder" value="{packages}" />'
       '\n  </config>\n', before=True)
open(target, "w").write(text)
PY
}

now_ms() { "$python" -I -c 'import time; print(int(time.time() * 1000))'; }

# Prints how many milliseconds the command takes from process start to exit, and fails when the command fails.
run_ms() {
  local start
  start="$(now_ms)"
  "$@" > /dev/null || return 1
  echo $(( $(now_ms) - start ))
}

# Prints the line to the log and adds it to the GitHub job summary.
summarize() {
  echo "$1"
  if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then echo "$1" >> "$GITHUB_STEP_SUMMARY"; fi
}

echo "== Consume as a test project without the global.json runner setting"
sample="$work/sample"
write_sample "$sample"
"$python" -I -c 'import json, sys; g = json.load(open(sys.argv[1])); g.pop("test", None); json.dump(g, open(sys.argv[2], "w"), indent=2)' \
  "$root/global.json" "$sample/global.json"
grep -q '"runner"' "$sample/global.json" && fail "the sample's global.json still selects a test runner"
mtp_version="$(sed -n 's/.*Include="Microsoft.Testing.Platform" Version="\([^"]*\)".*/\1/p' "$root/Directory.Packages.props")"
grep -q "Include=\"Microsoft.Testing.Extensions.TrxReport\" Version=\"$mtp_version\"" "$sample/PackageConsumer.csproj" \
  || fail "samples/PackageConsumer does not reference Microsoft.Testing.Extensions.TrxReport $mtp_version, the MTP version in Directory.Packages.props"

cd "$sample"
# The publish comes first, because it restores for the runtime identifier and a later restore without one keeps working.
if [ "$native_aot" = true ]; then
  dotnet publish PackageConsumer.csproj -c Release -warnaserror -p:VerificationGlueVersion="$version" -o "$sample/publish"
  [ -x "$sample/publish/PackageConsumer" ] || [ -f "$sample/publish/PackageConsumer.exe" ] \
    || fail "the Native AOT publish produced no executable"
fi
dotnet build PackageConsumer.csproj -c Release -warnaserror -p:VerificationGlueVersion="$version"
dotnet run --project PackageConsumer.csproj -c Release --no-build --property:VerificationGlueVersion="$version"

set +e
output="$(dotnet test PackageConsumer.csproj -c Release --no-build -p:VerificationGlueVersion="$version" 2>&1)"
status=$?
set -e
echo "$output"
[ $status -ne 0 ] || fail "dotnet test without the runner setting succeeded"
echo "$output" | grep -q "error VGT1001" || fail "dotnet test without the runner setting failed, but not with VGT1001"
echo "dotnet test without the runner setting failed with VGT1001"

if [ "$native_aot" = true ]; then
  echo "== Run the tests under Native AOT"
  "$sample/publish/PackageConsumer" || fail "the tests failed under Native AOT"
  "$sample/publish/PackageConsumer" --list-tests | grep -q "found 20 test(s)" || fail "the Native AOT binary did not list 20 tests"
  "$sample/publish/PackageConsumer" --filter-uid "PackageConsumer.AotTests.Runs_a_test()" | grep -q "total: 1" \
    || fail "--filter-uid did not select exactly one test under Native AOT"
  "$sample/publish/PackageConsumer" --filter-uid 'PackageConsumer.AotRowSourceTests.Reads_rows_from_another_type(System.Int32,System.String)#row(System.Int32:12,System.String:"jug")' \
    | grep -q "total: 1" || fail "--filter-uid did not select exactly one row of a [RowSource] with MemberType under Native AOT"
  "$sample/publish/PackageConsumer" \
    --filter-uid 'PackageConsumer.AotGenericTests.Closes_a_generic_method<System.Int32>(T,T)#row(System.Int32:2,System.Int32:3)' \
    --filter-uid 'PackageConsumer.AotGenericTests.Closes_a_generic_method<System.String>(T,T)#row(System.String:"cup",System.String:"jug")' \
    | grep -q "total: 2" || fail "--filter-uid did not select the two closed forms of a generic test method under Native AOT"
  "$sample/publish/PackageConsumer" --filter-uid "PackageConsumer.AotClosedGenericTests.Runs_a_test_of_a_generic_class()" | grep -q "total: 1" \
    || fail "--filter-uid did not select the test that a closed class inherits from a generic class under Native AOT"
  "$sample/publish/PackageConsumer" --report-trx --report-trx-filename aot.trx --results-directory "$sample/results" > /dev/null
  [ "$(grep -o 'outcome="Passed"' "$sample/results/aot.trx" | wc -l | tr -d ' ')" = "18" ] \
    || fail "the TRX report from the Native AOT binary does not show 18 passed tests"
  # [Skip] and [SkipWhen<NativeAot>] skip under Native AOT, and [SkipWhen<Not<NativeAot>>] runs.
  [ "$(grep -o 'outcome="NotExecuted"' "$sample/results/aot.trx" | wc -l | tr -d ' ')" = "2" ] \
    || fail "the TRX report from the Native AOT binary does not show 2 skipped tests"
  grep -q "Skipped under Native AOT." "$sample/results/aot.trx" \
    || fail "the TRX report from the Native AOT binary does not show the NativeAot skip reason"

  # Timed after the runs above, so the first launch of each binary is not part of the figure.
  "$sample/bin/Release/net10.0/PackageConsumer" > /dev/null || fail "the tests failed before the Native AOT publish"
  jit_ms="$(run_ms "$sample/bin/Release/net10.0/PackageConsumer")" || fail "the timed JIT run of PackageConsumer failed"
  aot_ms="$(run_ms "$sample/publish/PackageConsumer")" || fail "the timed Native AOT run of PackageConsumer failed"
  summarize "Native AOT test run of samples/PackageConsumer: ${aot_ms} ms for 20 tests, from process start to exit. The same tests on the JIT took ${jit_ms} ms."
fi

echo "== dotnet test with the runner setting"
cp "$root/global.json" "$sample/global.json"
dotnet test --project PackageConsumer.csproj -c Release --no-build -p:VerificationGlueVersion="$version"
received_files="$(find "$sample/Snapshots" -name '*.received.*')"
[ -z "$received_files" ] || fail "the passing snapshot tests of PackageConsumer wrote $received_files"
cd "$root"

echo "== Verify messages"
aot="$work/verify-aot"
write_sample "$aot" VerifyAot
if [ "$native_aot" = true ]; then
  dotnet publish "$aot/VerifyAot.csproj" -c Release -warnaserror \
    -p:VerificationGlueVersion="$version" -o "$aot/publish"
  [ -x "$aot/publish/VerifyAot" ] || [ -f "$aot/publish/VerifyAot.exe" ] \
    || fail "the Native AOT publish of VerifyAot produced no executable"
  "$aot/publish/VerifyAot" || fail "VerifyAot reported a wrong message under Native AOT"
fi
dotnet build "$aot/VerifyAot.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
"$aot/bin/Release/net10.0/VerifyAot" || fail "VerifyAot reported a wrong message on the JIT"

echo "== Verify messages without the generator"
off="$work/verify-aot-without-generator"
write_sample "$off" VerifyAotWithoutGenerator
if [ "$native_aot" = true ]; then
  dotnet publish "$off/VerifyAotWithoutGenerator.csproj" -c Release -warnaserror \
    -p:VerificationGlueVersion="$version" -o "$off/publish"
  [ -x "$off/publish/VerifyAotWithoutGenerator" ] || [ -f "$off/publish/VerifyAotWithoutGenerator.exe" ] \
    || fail "the Native AOT publish of VerifyAotWithoutGenerator produced no executable"
  "$off/publish/VerifyAotWithoutGenerator" || fail "VerifyAotWithoutGenerator reported a message without its file and line under Native AOT"
fi
dotnet build "$off/VerifyAotWithoutGenerator.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
"$off/bin/Release/net10.0/VerifyAotWithoutGenerator" || fail "VerifyAotWithoutGenerator reported a message without its file and line on the JIT"

echo "== Source Link"
# On CI the checkout is the commit, so the file in the root is the file the Source Link URL serves.
source_link="$work/source-link"
write_sample "$source_link" SourceLinkConsumer
dotnet build "$source_link/SourceLinkConsumer.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
"$source_link/bin/Release/net10.0/SourceLinkConsumer" "$feed/VerificationGlue.$version.snupkg" "$root" "$commit" \
  || fail "the debugger could not step into the source of VerificationGlue"

echo "== Mocks"
mocks="$work/mocks-aot"
write_sample "$mocks" MocksAot
if [ "$native_aot" = true ]; then
  dotnet publish "$mocks/MocksAot.csproj" -c Release -warnaserror \
    -p:VerificationGlueVersion="$version" -o "$mocks/publish"
  [ -x "$mocks/publish/MocksAot" ] || [ -f "$mocks/publish/MocksAot.exe" ] \
    || fail "the Native AOT publish of MocksAot produced no executable"
  "$mocks/publish/MocksAot" || fail "MocksAot found a mock feature that misbehaves under Native AOT"
fi
dotnet build "$mocks/MocksAot.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
"$mocks/bin/Release/net10.0/MocksAot" || fail "MocksAot found a mock feature that misbehaves on the JIT"

echo "== Generated data"
data="$work/data-aot"
write_sample "$data" DataAot
if [ "$native_aot" = true ]; then
  dotnet publish "$data/DataAot.csproj" -c Release -warnaserror \
    -p:VerificationGlueVersion="$version" -o "$data/publish"
  [ -x "$data/publish/DataAot" ] || [ -f "$data/publish/DataAot.exe" ] \
    || fail "the Native AOT publish of DataAot produced no executable"
  "$data/publish/DataAot" || fail "DataAot found a generated plan that misbehaves under Native AOT"
fi
dotnet build "$data/DataAot.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
"$data/bin/Release/net10.0/DataAot" || fail "DataAot found a generated plan that misbehaves on the JIT"

# Builds samples/DataLibrariesAot in $1 for $2, publishes its app under Native AOT and runs it, then runs the JIT build.
data_libraries() {
  local dir="$1" framework="$2"
  if [ "$native_aot" = true ]; then
    dotnet publish "$dir/App/DataLibrariesAot.csproj" -c Release -warnaserror \
      -p:VerificationGlueVersion="$version" -o "$dir/publish"
    [ -x "$dir/publish/DataLibrariesAot" ] || [ -f "$dir/publish/DataLibrariesAot.exe" ] \
      || fail "the Native AOT publish of DataLibrariesAot for $framework produced no executable"
    "$dir/publish/DataLibrariesAot" \
      || fail "DataLibrariesAot found a registration across assemblies that misbehaves under Native AOT on $framework"
  fi
  dotnet build "$dir/App/DataLibrariesAot.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
  "$dir/App/bin/Release/$framework/DataLibrariesAot" \
    || fail "DataLibrariesAot found a registration across assemblies that misbehaves on the JIT on $framework"
}

echo "== Generated data across libraries"
write_sample "$work/data-libraries-aot" DataLibrariesAot
data_libraries "$work/data-libraries-aot" net10.0

echo "== DependencyModules modules"
modules="$work/modules-consumer"
write_sample "$modules" ModulesConsumer
if [ "$native_aot" = true ]; then
  dotnet publish "$modules/ModulesConsumer.csproj" -c Release -warnaserror \
    -p:VerificationGlueVersion="$version" -o "$modules/publish"
  [ -x "$modules/publish/ModulesConsumer" ] || [ -f "$modules/publish/ModulesConsumer.exe" ] \
    || fail "the Native AOT publish of ModulesConsumer produced no executable"
  "$modules/publish/ModulesConsumer" || fail "the ModulesConsumer tests failed under Native AOT"
  "$modules/publish/ModulesConsumer" --list-tests | grep -q "found 7 test(s)" \
    || fail "the Native AOT binary of ModulesConsumer did not list 7 tests"
fi
dotnet build "$modules/ModulesConsumer.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
"$modules/bin/Release/net10.0/ModulesConsumer" || fail "the ModulesConsumer tests failed on the JIT"

# Builds the specs of samples/GeneratorConsumer in $1 for $2 and runs them. It then changes the verified
# snapshot, checks that the snapshot spec fails and writes the received file, and accepts the output again.
generator_specs() {
  local dir="$1" framework="$2"
  local specs="$dir/Specs"
  local verified="$specs/Snapshots/EnumNamesGeneratorSpecs.Generated_source_matches_the_snapshot.verified.txt"
  local received="$specs/Snapshots/EnumNamesGeneratorSpecs.Generated_source_matches_the_snapshot.received.txt"
  local binary="$specs/bin/Release/$framework/EnumNames.Specs"
  dotnet build "$specs/EnumNames.Specs.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
  grep -F "\"lib/$framework/VerificationGlue.Generators.Testing.dll\"" "$specs/obj/project.assets.json" > /dev/null \
    || fail "the generator specs on $framework do not use the $framework asset of VerificationGlue.Generators.Testing"
  "$binary" || fail "the generator specs failed on $framework"
  "$binary" --list-tests | grep -q "found 4 test(s)" || fail "the generator specs on $framework did not list 4 tests"
  [ ! -e "$received" ] || fail "the passing snapshot spec on $framework wrote $received"

  cp "$verified" "$dir/reviewed.txt"
  echo "// changed" >> "$verified"
  local output status
  set +e
  output="$("$binary" 2>&1)"
  status=$?
  set -e
  echo "$output"
  [ $status -ne 0 ] || fail "the snapshot spec on $framework passed with a changed verified file"
  echo "$output" | grep -F -- '- // changed' > /dev/null \
    || fail "the snapshot failure on $framework does not show the changed line"
  cmp -s "$received" "$dir/reviewed.txt" || fail "the received file on $framework is not the generator output"

  if CI=true VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 "$binary" > /dev/null; then
    fail "the snapshot spec on $framework passed while accepting with CI set"
  fi
  cmp -s "$verified" "$dir/reviewed.txt" && fail "accepting with CI set on $framework wrote the verified file"

  without_ci VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 "$binary" || fail "the generator specs failed on $framework while accepting snapshots"
  cmp -s "$verified" "$dir/reviewed.txt" || fail "accepting on $framework did not write the output as the verified file"
  [ ! -e "$received" ] || fail "accepting on $framework left $received"
  "$binary" || fail "the generator specs failed on $framework after accepting the snapshot"
}

echo "== Generator specs"
write_sample "$work/generator-consumer" GeneratorConsumer
generator_specs "$work/generator-consumer" net10.0

# Publishes samples/AppTestsAot in $1 under Native AOT and runs its tests, then builds it for $2 and runs them on the JIT.
app_tests() {
  local dir="$1" framework="$2"
  if [ "$native_aot" = true ]; then
    dotnet publish "$dir/Tests/AppTestsAot.csproj" -c Release -warnaserror \
      -p:VerificationGlueVersion="$version" -o "$dir/publish"
    [ -x "$dir/publish/AppTestsAot" ] || [ -f "$dir/publish/AppTestsAot.exe" ] \
      || fail "the Native AOT publish of AppTestsAot for $framework produced no executable"
    "$dir/publish/AppTestsAot" || fail "the app tests failed under Native AOT on $framework"
    "$dir/publish/AppTestsAot" --list-tests | grep -q "found 4 test(s)" \
      || fail "the Native AOT binary of AppTestsAot for $framework did not list 4 tests"
  fi
  dotnet build "$dir/Tests/AppTestsAot.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
  "$dir/Tests/bin/Release/$framework/AppTestsAot" || fail "the app tests failed on the JIT on $framework"
  if [ "$native_aot" = true ]; then
    # Timed after the runs above, so the first launch of each binary is not part of the figure.
    local jit_ms aot_ms
    jit_ms="$(run_ms "$dir/Tests/bin/Release/$framework/AppTestsAot")" \
      || fail "the timed JIT run of AppTestsAot on $framework failed"
    aot_ms="$(run_ms "$dir/publish/AppTestsAot")" || fail "the timed Native AOT run of AppTestsAot on $framework failed"
    summarize "Native AOT test run of samples/AppTestsAot on $framework: ${aot_ms} ms for 4 app tests on TestServer and Kestrel, from process start to exit. The same tests on the JIT took ${jit_ms} ms."
  fi
}

echo "== App tests"
write_sample "$work/app-tests-aot" AppTestsAot
app_tests "$work/app-tests-aot" net10.0

echo "== net8.0"
# Each sample gets its own copy, so the net8.0 restore does not replace the net10.0 one above.
# Without the repository's Directory.Build.props a net8.0 build compiles with C# 12, the default for .NET 8.
for name in PackageConsumer VerifyAot VerifyAotWithoutGenerator MocksAot DataAot ModulesConsumer; do
  net8="$work/net8/$name"
  write_sample "$net8" "$name"
  # Restore ignores a TargetFramework given on the command line, so the copy's project file names net8.0.
  sed -i.bak 's|<TargetFramework>net10.0</TargetFramework>|<TargetFramework>net8.0</TargetFramework>|' "$net8/$name.csproj"
  rm "$net8/$name.csproj.bak"
  grep -q '<TargetFramework>net8.0</TargetFramework>' "$net8/$name.csproj" || fail "the net8.0 copy of $name does not target net8.0"
  dotnet build "$net8/$name.csproj" -c Release -warnaserror -p:VerificationGlueVersion="$version"
  [ -f "$net8/bin/Release/net8.0/$name.dll" ] || fail "the net8.0 build of $name produced no $name.dll"
  "$net8/bin/Release/net8.0/$name" || fail "$name failed on .NET 8"
done
net8="$work/net8/AppTestsAot"
write_sample "$net8" AppTestsAot
for project in "$net8/Tests/AppTestsAot.csproj" "$net8/Shop/AotShop.csproj"; do
  sed -i.bak 's|<TargetFramework>net10.0</TargetFramework>|<TargetFramework>net8.0</TargetFramework>|' "$project"
  rm "$project.bak"
  grep -q '<TargetFramework>net8.0</TargetFramework>' "$project" || fail "the net8.0 copy of $project does not target net8.0"
done
app_tests "$net8" net8.0
net8="$work/net8/DataLibrariesAot"
write_sample "$net8" DataLibrariesAot
for project in "$net8/Common/Common.csproj" "$net8/Catalog/Catalog.csproj" "$net8/Billing/Billing.csproj" "$net8/App/DataLibrariesAot.csproj"; do
  sed -i.bak 's|<TargetFramework>net10.0</TargetFramework>|<TargetFramework>net8.0</TargetFramework>|' "$project"
  rm "$project.bak"
  grep -q '<TargetFramework>net8.0</TargetFramework>' "$project" || fail "the net8.0 copy of $project does not target net8.0"
done
data_libraries "$net8" net8.0
net8="$work/net8/GeneratorConsumer"
write_sample "$net8" GeneratorConsumer
sed -i.bak 's|<TargetFramework>net10.0</TargetFramework>|<TargetFramework>net8.0</TargetFramework>|' "$net8/Specs/EnumNames.Specs.csproj"
rm "$net8/Specs/EnumNames.Specs.csproj.bak"
grep -q '<TargetFramework>net8.0</TargetFramework>' "$net8/Specs/EnumNames.Specs.csproj" \
  || fail "the net8.0 copy of the GeneratorConsumer specs does not target net8.0"
generator_specs "$net8" net8.0

echo "== Mismatched VerificationGlue version"
# A separate artifacts path keeps this build from overwriting src/VerificationGlue/bin.
dotnet pack "$root/src/VerificationGlue/VerificationGlue.csproj" -c "$configuration" -o "$feed" \
  --artifacts-path "$work/mismatch-build" -p:Version="$mismatch_version"
mismatch="$work/mismatch"
write_sample "$mismatch"
cat > "$mismatch/Directory.Build.targets" <<TARGETS
<Project>
  <ItemGroup>
    <PackageReference Include="VerificationGlue" Version="$mismatch_version" />
  </ItemGroup>
</Project>
TARGETS
set +e
output="$(dotnet build "$mismatch/PackageConsumer.csproj" -c Release -p:VerificationGlueVersion="$version" 2>&1)"
status=$?
set -e
echo "$output"
[ $status -ne 0 ] || fail "the build with VerificationGlue $mismatch_version and VerificationGlue.Tests $version succeeded"
echo "$output" | grep -q "error VGT0007" || fail "the build failed, but not with VGT0007"
echo "The mismatched combination failed with VGT0007"

echo "pack-and-consume: passed"
