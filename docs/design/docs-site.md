# The documentation site

Status: published at https://ipjohnson.github.io/VerificationGlue/. The source is in [`spikes/docs-site`](../../spikes/docs-site/README.md). This page records how the site is built and organized, and what is still open. It started as the site's design proposal and moved here in ipjohnson/VerificationGlue#571.

A visitor can choose a package, run an example, and find an explanation when something fails.

## The visual direction

The site uses warm paper backgrounds, deep green accents, clear typography, and code as the main visual. Amber marks failure output. The homepage is expressive and the documentation is quiet. Dark mode follows the same hierarchy.

The homepage moves from a concrete failure message to package choices, real code examples, and task-based links.

## The surfaces

| Surface | What the reader gets | Source |
| --- | --- | --- |
| Homepage | A reason to try the library and a choice of starting points | [`Home.vue`](../../spikes/docs-site/.vitepress/theme/Home.vue) |
| Start page | A path into each package | [`start.md`](../../spikes/docs-site/pages/start.md) |
| Guide | Setup, examples, section navigation, and copyable code | The pages under [`docs/guide`](../guide/getting-started-verify.md) |
| Reference | A searchable diagnostic catalog, the framework comparison, and the generated code | `scripts/prepare.mjs` builds the catalog from [`docs/diagnostics`](../diagnostics/VGT0007.md) |

The root README introduces the packages and links to the site. Its "Choose your starting point" table is the reference for what each package does. The package lists on the homepage and the start page follow that table.

## Organize by the reader's task

The sidebar in [`config.mjs`](../../spikes/docs-site/.vitepress/config.mjs) has these groups:

1. **Start here:** choose a package.
2. **Verify, Mocks, Data, Tests and App tests:** one group for each package or task. Each group starts with setup and moves to deeper topics.
3. **Migration:** move from xunit, NUnit, MSTest, TUnit, FluentAssertions, Shouldly, NSubstitute, DependencyModules.xUnit and WebApplicationFactory.
4. **Reference:** the diagnostic catalog, the framework comparison, the generated code, and extending VerificationGlue.Tests.

Every page under `docs/guide` has a sidebar link. `test/Docs.Specs/GuideSidebarSpecs.cs` fails when a guide has no link, or when a link names no guide. The groups are collapsed, and VitePress opens the group of the page being read.

Design reports and research stay out of the top nav and the sidebar. The build copies them with the rest of `docs/`, so search finds them.

## Keep the content trustworthy

`scripts/prepare.mjs` copies `docs/` into `.generated` at build time. It rewrites links to repository files outside `docs/` to GitHub, and builds the diagnostic catalog from the page titles.

Code on the site comes from named regions of the projects under `samples/`, which CI builds. The homepage example tabs are extracted from those regions. The homepage carries no hand-typed C#.

CI builds the site on each pull request, and the build fails on a dead internal link. The pages under `docs/` also go through the snippet, link and style checks of `eng/check-docs.sh`. The site's own pages under `pages/` go through the style check of `eng/check-docs.sh`. The claims on the site about speed, package availability and supported behavior need the same evidence as the guides.

## Publish on GitHub Pages

The site uses VitePress, which is built on Vite. Its base path is `/VerificationGlue/`, matching the repository's GitHub Pages path. Each guide builds to an HTML file, so direct links do not depend on a server fallback.

The workflow `.github/workflows/docs-pages.yml` builds the site and deploys it to GitHub Pages on each push to `main` that changes the docs, the site or the README.

See the [VitePress deployment guide](https://vitepress.dev/guide/deploy) for the hosting configuration and the [search reference](https://vitepress.dev/reference/default-theme-search) for the browser search index used here.

The site stays in `spikes/docs-site`. Moving it is a separate question.

## Launch list

Done:

- The root README replaced the README proposal. It introduces the packages and links to the site.
- CI builds the site on each pull request.
- GitHub Pages publishes the site from `main`.
- Every guide is in the sidebar, and a spec checks it.
- The design pages are out of the top nav and the sidebar.
- The homepage and the start page show the current `Should()` check and every package, with sample code and no preview feed.
- The style check covers the site's own pages in `spikes/docs-site/pages`.

Open:

- ipjohnson/VerificationGlue#573: check narrow screens, keyboard use, contrast and search in a browser.
- The repository's About section has no link to the site.

A version policy and release notes can follow once the release process is settled.
