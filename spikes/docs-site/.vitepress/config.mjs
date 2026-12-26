import { defineConfig } from 'vitepress';
const base = '/VerificationGlue/';
const site = 'https://ipjohnson.github.io' + base;
const description = 'C# checks, generated mocks, test data and a test runner, built for Native AOT.';
const group = (text, items) => ({ text, collapsed: false, items: items.map(([text, slug]) => ({ text, link: '/docs/guide/' + slug })) });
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
      { text: 'Comparison', link: '/docs/comparison' },
      { text: 'Design proposal', link: '/proposal' }
    ],
    socialLinks: [{ icon: 'github', link: 'https://github.com/ipjohnson/VerificationGlue' }],
    search: { provider: 'local' },
    outline: { level: [2, 3], label: 'On this page' },
    sidebar: [
      { text: 'Start here', items: [{ text: 'Choose your path', link: '/start' }] },
      group('Verify', [['Getting started', 'getting-started-verify'], ['Soft checks', 'check'], ['Read failure messages', 'messages'], ['How a failure gets its values', 'failure-values']]),
      group('Mocks', [['Getting started', 'getting-started-mocks'], ['Choose a setup style', 'choose-a-setup-style'], ['Arguments & matchers', 'arguments-and-matchers'], ['Async members', 'mock-async-members'], ['Recursive mocks', 'recursive-mocks'], ['Generic helpers', 'mock-a-type-from-a-generic-helper']]),
      group('Tests', [['Getting started', 'getting-started-tests'], ['Parameters', 'test-parameters'], ['Lifecycle', 'test-lifecycle'], ['Containers & scopes', 'containers-and-scopes'], ['Run with Native AOT', 'run-tests-under-native-aot']]),
      group('Migration', [['From xunit', 'migrate-from-xunit'], ['From NUnit', 'migrate-from-nunit'], ['From MSTest', 'migrate-from-mstest'], ['From TUnit', 'migrate-from-tunit'], ['From xunit assertions', 'migrate-from-xunit-assert'], ['From NSubstitute', 'migrate-from-nsubstitute'], ['From WebApplicationFactory', 'migrate-from-webapplicationfactory'],['NSubstitute differences', 'nsubstitute-differences'], ['FluentAssertions differences', 'fluentassertions-differences']]),
      { text: 'Reference', items: [{ text: 'Diagnostic catalog', link: '/diagnostics' }, { text: 'Framework comparison', link: '/docs/comparison' }, { text: 'Generated code', link: '/docs/guide/generated/interceptors' }, { text: 'Extending Verify', link: '/docs/guide/extending' }] },
      { text: 'Design review', collapsed: true, items: [{ text: 'Site proposal', link: '/proposal' }, { text: 'README proposal', link: '/readme-proposal' }] }
    ],
    footer: { message: 'VerificationGlue · Preview packages · Built from the repository’s examples.' }
  }
});
