import { defineConfig } from 'vitepress';
const base = '/VerificationGlue/';
const site = 'https://ipjohnson.github.io' + base;
const description = 'C# checks, generated mocks, test data and a test runner, built for Native AOT.';
// A slug names a page under docs/guide. A link that starts with '/' is used as it is.
// test/Docs.Specs/GuideSidebarSpecs.cs reads the slugs as text, so keep each entry as a ['text', 'slug'] pair.
// VitePress opens a collapsed group when it holds the page being read.
const group = (text, items) => ({ text, collapsed: true, items: items.map(([text, slug]) => ({ text, link: slug.startsWith('/') ? slug : '/docs/guide/' + slug })) });
export default defineConfig({
  title: 'VerificationGlue',
  description,
  base,
  srcDir: '.generated',
  cleanUrls: false,
  markdown: { languages: ['csharp', 'xml'], languageAlias: { csproj: 'xml' } },
  // VitePress does not add the base to head links, and link previews need absolute URLs.
  head: [
    ['meta', { name: 'theme-color', content: '#1D6B4F' }],
    ['link', { rel: 'icon', type: 'image/svg+xml', href: base + 'logo/icon-small.svg' }],
    ['link', { rel: 'icon', type: 'image/png', sizes: '32x32', href: base + 'logo/icon-32.png' }],
    ['link', { rel: 'apple-touch-icon', href: base + 'logo/icon-256.png' }],
    ['meta', { property: 'og:type', content: 'website' }],
    ['meta', { property: 'og:site_name', content: 'VerificationGlue' }],
    ['meta', { property: 'og:title', content: 'VerificationGlue' }],
    ['meta', { property: 'og:description', content: description }],
    ['meta', { property: 'og:url', content: site }],
    ['meta', { property: 'og:image', content: site + 'logo/social.png' }],
    ['meta', { property: 'og:image:width', content: '1200' }],
    ['meta', { property: 'og:image:height', content: '630' }],
    ['meta', { property: 'og:image:alt', content: 'The VerificationGlue logo' }],
    ['meta', { name: 'twitter:card', content: 'summary_large_image' }],
    ['meta', { name: 'twitter:image', content: site + 'logo/social.png' }]
  ],
  themeConfig: {
    logo: { light: '/logo/mark.svg', dark: '/logo/mark-dark.svg', alt: '' },
    siteTitle: 'VerificationGlue',
    nav: [
      { text: 'Guide', link: '/start' },
      { text: 'Diagnostics', link: '/diagnostics' },
      { text: 'Comparison', link: '/docs/comparison' }
    ],
    socialLinks: [{ icon: 'github', link: 'https://github.com/ipjohnson/VerificationGlue' }],
    search: { provider: 'local' },
    outline: { level: [2, 3], label: 'On this page' },
    sidebar: [
      { text: 'Start here', items: [{ text: 'Choose your path', link: '/start' }] },
      group('Verify', [
        ['Getting started', 'getting-started-verify'], ['Check values with Should()', 'fluent-checks'], ['Compare with VerifyEquivalent', 'verify-equivalent'],
        ['Soft checks', 'check'], ['Compare with a snapshot', 'compare-with-a-snapshot'], ['Read failure messages', 'messages'],
        ['How a failure gets its values', 'failure-values'], ['A failure in each framework', 'failed-verify-in-each-framework']
      ]),
      group('Mocks', [
        ['Getting started', 'getting-started-mocks'], ['Choose a setup style', 'choose-a-setup-style'], ['Arguments & matchers', 'arguments-and-matchers'],
        ['Async members', 'mock-async-members'], ['Mock a class', 'mock-a-class'], ['Mock a delegate', 'mock-a-delegate'], ['Recursive mocks', 'recursive-mocks'],
        ['Observe events', 'observe-events'], ['Order of calls', 'check-the-order-of-calls'], ['Generic helpers', 'mock-a-type-from-a-generic-helper']
      ]),
      group('Data', [['Generate test data', 'generate-test-data']]),
      group('Tests', [
        ['Getting started', 'getting-started-tests'], ['Parameters', 'test-parameters'], ['Lifecycle', 'test-lifecycle'], ['Data rows', 'data-rows'],
        ['Skip a test', 'skip-a-test'], ['Containers & scopes', 'containers-and-scopes'], ['Service collection', 'service-collection'],
        ['DependencyModules', 'dependency-modules'], ['Share a fixture', 'share-a-fixture-across-tests'], ['Control time', 'control-time-in-a-test'],
        ['Run under a culture', 'run-a-test-under-a-culture'], ['Run in its own process', 'run-a-test-in-its-own-process'],
        ['Scheduling groups & resources', 'scheduling-groups-and-resources'], ['Pass values to a run', 'pass-values-to-a-run'],
        ['Track flaky tests', 'track-flaky-tests'], ['CI with TRX & retries', 'ci-setup-with-trx-and-retries'], ['Run with Native AOT', 'run-tests-under-native-aot'],
        ['Allocation tests', 'allocation-tests'], ['Measure allocations', 'measure-allocations'], ['Benchmark tests', 'benchmark-tests'],
        ['Test a source generator', 'test-a-source-generator'], ['Mutation testing', 'mutation-testing']
      ]),
      group('App tests', [
        ['Getting started', 'getting-started-aspnetcore'], ['Configure the app', 'configure-the-app-for-a-test'], ['Share an app across a class', 'share-an-app-across-a-class'],
        ['Sign in a test user', 'sign-in-a-test-user'], ['Outbound calls', 'set-up-the-apps-outbound-calls'], ['Run on a real port', 'test-an-app-on-a-real-port'],
        ['Lease a database', 'lease-a-database-for-each-app-test'], ['Test in a browser', 'test-an-app-in-a-browser']
      ]),
      group('Migration', [
        ['From xunit', 'migrate-from-xunit'], ['From NUnit', 'migrate-from-nunit'], ['From MSTest', 'migrate-from-mstest'], ['From TUnit', 'migrate-from-tunit'],
        ['From xunit assertions', 'migrate-from-xunit-assert'], ['From FluentAssertions', 'migrate-from-fluentassertions'], ['From Shouldly', 'migrate-from-shouldly'],
        ['From NSubstitute', 'migrate-from-nsubstitute'], ['From DependencyModules.xUnit', 'migrate-from-dependencymodules-xunit'],
        ['From WebApplicationFactory', 'migrate-from-webapplicationfactory'], ['NSubstitute differences', 'nsubstitute-differences'],
        ['NSubstitute array arguments', 'nsubstitute-array-arguments'], ['FluentAssertions differences', 'fluentassertions-differences']
      ]),
      group('Reference', [
        ['Diagnostic catalog', '/diagnostics'], ['Framework comparison', '/docs/comparison'], ['Generated interceptors', 'generated/interceptors'],
        ['Generated mocks', 'generated/mocks'], ['Generated test registrations', 'generated/test-registrations'], ['Generated entry types', 'generated/web-app-entry'],
        ['Extending VerificationGlue.Tests', 'extending']
      ])
    ],
    footer: { message: 'VerificationGlue · Preview packages · Built from the repository’s examples.' }
  }
});
