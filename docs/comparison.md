# Test framework comparison

<!-- docs-pages.yml writes this page from the stored results with dotnet run --project test/ColdBuild -c Release -- --page <folder> --write docs/comparison.md when it builds the site. Do not edit it by hand. -->

This page compares xunit v3, NUnit, MSTest, TUnit and VerificationGlue from a fresh clone to a test result. Each framework runs the same tests with 10 checks each, written as its own documentation recommends. A plain class library with the same methods and no test framework is the baseline. The workflow [`comparison.yml`](../.github/workflows/comparison.yml) runs the comparison each Monday and for each release. A release keeps its result on its GitHub release, and a weekly run keeps its result for 90 days. [The design](design/comparison.md) gives the rules of every measure.

No run is stored yet. The site shows the results once `comparison.yml` has run. To run the comparison on your own machine, run `eng/compare-frameworks.sh`. It writes this page with your machine in it to `artifacts/comparison/comparison.md`.

## Correct a suite

Each framework's suite is one folder of [`test/ColdBuild/Suites`](../test/ColdBuild/Suites/README.md). A framework's authors change how their suite is written with a pull request that changes only that folder. The pull request runs the checks of each suite and a comparison of 1,000 tests under the JIT, and its job summary shows this page. The design gives [the rules that a change keeps](design/comparison.md#how-another-frameworks-authors-change-their-suite). The next scheduled run uses the change.
