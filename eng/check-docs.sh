#!/usr/bin/env bash
# Checks the docs the way CI does:
#   1. snippets: MarkdownSnippets expands every snippet reference, and the result must match the committed files;
#   2. links: lychee finds no broken link or missing anchor, where a 429 or 5xx answer from another site passes;
#   3. style: Vale finds no break of the rules in docs/STYLE.md, in the docs and in the docs site's own pages.
# The diagnostic page check is a spec in test/Docs.Specs and runs with the other specs.
# Needs lychee and vale on PATH. Pass --offline to skip links to other sites.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"

lychee_args=()
for arg in "$@"; do
  case "$arg" in
    --offline) lychee_args+=(--offline) ;;
    *) echo "check-docs: unknown argument $arg" >&2; exit 2 ;;
  esac
done

markdown=()
while IFS= read -r file; do markdown+=("$file"); done \
  < <(git ls-files --cached --others --exclude-standard '*.md' ':!:spikes/**')

site_pages=()
while IFS= read -r file; do site_pages+=("$file"); done \
  < <(git ls-files --cached --others --exclude-standard 'spikes/docs-site/pages/*.md')

echo "== Snippets"
before="$(mktemp -d)"
trap 'rm -rf "$before"' EXIT
for file in "${markdown[@]}"; do
  mkdir -p "$before/$(dirname "$file")"
  cp "$file" "$before/$file"
done
dotnet tool restore
dotnet mdsnippets
changed=0
for file in "${markdown[@]}"; do
  diff -u --label "$file" --label "$file (expanded)" "$before/$file" "$file" || changed=1
done
if [ $changed -ne 0 ]; then
  echo "check-docs: dotnet mdsnippets changed the docs above. Commit the expanded files." >&2
  exit 1
fi

echo "== Links"
# A 429 or 5xx answer says the other site is busy or down, not that the link is wrong, so it passes after
# lychee's retries. Any other 4xx answer, such as 404, fails.
accept='100..=103,200..=299,429,500..=599'
# The package READMEs show images by their raw URL on main, because nuget.org does not resolve relative
# paths. Those URLs are checked against the files in this checkout, so a branch that adds an image passes.
# The package llms.txt fragments under src/*/llms link to guide pages by their URL on main, and those URLs
# are checked against the checkout too, so a branch that adds a page and its link passes.
# Offene Daten Köln took 13 seconds to answer on 2026-12-12 and times out on the GitHub runners, so it is not checked.
lychee --no-progress --root-dir "$root" --include-fragments --accept "$accept" \
  --exclude '^https://www\.offenedaten-koeln\.de/' \
  --remap "^https://raw\.githubusercontent\.com/ipjohnson/VerificationGlue/main/(.*)\$ file://$root/\$1" \
  --remap "^https://github\.com/ipjohnson/VerificationGlue/blob/main/(.*)\$ file://$root/\$1" \
  ${lychee_args[@]+"${lychee_args[@]}"} "${markdown[@]}"

echo "== Style"
vale "${markdown[@]}" "${site_pages[@]}"

echo "check-docs: passed"
