import { readdir, readFile, mkdir, writeFile, rm, cp } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const site = fileURLToPath(new URL('../', import.meta.url));
const repo = path.resolve(site, '../..');
const out = path.join(site, '.generated');
const github = 'https://github.com/ipjohnson/VerificationGlue/blob/main/';
await rm(out, { recursive: true, force: true });
await mkdir(out, { recursive: true });
await cp(path.join(site, 'pages'), out, { recursive: true });
for (const name of ['mark.svg', 'mark-dark.svg', 'icon-small.svg', 'icon-32.png', 'icon-256.png', 'social.png']) {
  await cp(path.join(repo, 'assets/logo', name), path.join(out, 'public/logo', name));
}
async function visit(dir) {
  for (const entry of await readdir(dir, { withFileTypes: true })) {
    const file = path.join(dir, entry.name);
    if (entry.isDirectory()) { await visit(file); continue; }
    const relative = path.relative(repo, file);
    const target = path.join(out, relative);
    await mkdir(path.dirname(target), { recursive: true });
    if (!file.endsWith('.md')) { await cp(file, target); continue; }
    let content = await readFile(file, 'utf8');
    content = content.replace(/^# (.*)$/gm, (_, title) => '# ' + title.replaceAll('<', '&lt;').replaceAll('>', '&gt;'));
    const rewrite = (url) => {
      if (/^(https?:|mailto:|#)/.test(url)) return url;
      const [pathname, anchor] = url.split('#');
      const resolved = pathname.startsWith('/') ? pathname.slice(1) : path.relative(repo, path.resolve(path.dirname(file), pathname));
      if (resolved.startsWith('docs/') && resolved.endsWith('.md')) return url;
      return github + resolved + (anchor ? '#' + anchor : '');
    };
    // Preserve fenced examples; change only prose links and snippet source links.
    content = content.split(/(^```[^\n]*\n[\s\S]*?^```\s*$)/m).map((part, i) => i % 2 ? part : part
      .replace(/(\]\()([^\s)]+)(\))/g, (_, a, url, b) => a + rewrite(url) + b)
      .replace(/(href=['"])([^'"]+)(['"])/g, (_, a, url, b) => a + rewrite(url) + b)).join('');
    await writeFile(target, content);
  }
}
await visit(path.join(repo, 'docs'));
async function region(file, name) {
  const source = await readFile(path.join(repo, file), 'utf8');
  const code = source.match(new RegExp(`^[ \\t]*#region ${name}[ \\t]*\\r?\\n([\\s\\S]*?)^[ \\t]*#endregion`, 'm'))?.[1];
  if (!code) throw new Error(`Missing region ${name} in ${file}`);
  const lines = code.replace(/\s+$/, '').split(/\r?\n/);
  const indent = Math.min(...lines.filter((line) => line.trim()).map((line) => line.match(/^ */)[0].length));
  return lines.map((line) => line.slice(indent)).join('\n').trim();
}
const snippets = {};
for (const [key, [file, name]] of Object.entries({
  Verify: ['samples/VerifyInXunit/OrderTests.cs', 'verify-in-xunit'],
  Mocks: ['samples/MocksGuide/SetupStyles.cs', 'mocks-style-typed'],
  Data: ['samples/TestsGeneratedData/OrderTests.cs', 'generate-where-is'],
  Tests: ['samples/TestsGettingStarted/CartTests.cs', 'first-verify-tests'],
  'ASP.NET Core': ['samples/TestsAspNetCore/OrderTests.cs', 'first-app-test'],
})) {
  snippets[key] = await region(file, name);
}
await writeFile(path.join(out, 'examples.json'), JSON.stringify(snippets, null, 2));

// The hero shows a check from samples/Messages and the message block that MessagePageSpecs compares with a fresh run of it.
const hero = { file: 'samples/Messages/FluentMessages.cs', region: 'message-fluent-value', page: 'docs/guide/fluent-checks.md', message: 'fluent-value', anchor: 'check-a-value' };
const keywords = new Set(['var', 'new', 'await', 'async', 'public', 'void', 'return', 'null', 'true', 'false', 'class', 'static', 'partial']);
function tokens(code) {
  return code.split('\n').map((line) => [...line.matchAll(/(\/\/.*)|(\$?@?"(?:[^"\\]|\\.)*")|(\b\d+(?:\.\d+)?[mMdDfF]?\b)|([A-Za-z_]\w*)(?=\s*[(<])|([A-Za-z_]\w*)|(\s+|.)/g)]
    .map(([text, comment, string, number, method, word]) => [
      comment ? 'comment' : string ? 'string' : number ? 'number' : method ? (keywords.has(method) ? 'keyword' : 'method') : word && keywords.has(word) ? 'keyword' : 'plain',
      text,
    ]).reduce((merged, token) => {
      const last = merged.at(-1);
      if (last && last[0] === token[0] && token[0] === 'plain') last[1] += token[1]; else merged.push(token);
      return merged;
    }, []));
}
const heroCode = await region(hero.file, hero.region);
const page = (await readFile(path.join(repo, hero.page), 'utf8')).replaceAll('\r\n', '\n');
const failure = page.match(new RegExp(`<!-- message: ${hero.message} -->\\n\`\`\`text\\n([\\s\\S]*?)\\n\`\`\`\\n<!-- endMessage -->`))?.[1];
if (!failure) throw new Error(`Missing message block ${hero.message} in ${hero.page}`);
if (!failure.includes(path.basename(hero.file))) throw new Error(`The message block ${hero.message} in ${hero.page} does not come from ${hero.file}`);
await writeFile(path.join(out, 'hero.json'), JSON.stringify({
  file: path.basename(hero.file),
  code: tokens(heroCode),
  failure: failure.split('\n').map((line) => (line.match(/^(\S+)\s+(.*)$/) ?? [, '', line]).slice(1)),
  guide: hero.page.replace(/\.md$/, '.html') + '#' + hero.anchor,
}, null, 2));

// The package list comes from the README's "Choose your starting point" table. A package in no group, or a group entry the table lacks, stops the build.
const groups = [
  { title: 'Checks and mocks', summary: 'Check values, mock dependencies and generate test data. The checks and mocks work in xunit, NUnit, MSTest and TUnit.', packages: ['VerificationGlue', 'VerificationGlue.Mocks', 'VerificationGlue.Data', '+VerificationGlue.Data.Locale.De'] },
  { title: 'Test runner', summary: 'Register tests at build time and run them on Microsoft.Testing.Platform. Its add-ons give each test an app, a container, a browser page or a benchmark.', packages: ['VerificationGlue.Tests', '+VerificationGlue.Tests.AspNetCore', '+VerificationGlue.Tests.DependencyInjection', '+VerificationGlue.Tests.Playwright', '+VerificationGlue.Tests.Benchmarks'] },
  { title: 'Tools', summary: 'Test a source generator, or move a test project to VerificationGlue.', packages: ['VerificationGlue.Generators.Testing', 'VerificationGlue.Migrate'] },
];
const readme = (await readFile(path.join(repo, 'README.md'), 'utf8')).replaceAll('\r\n', '\n');
const table = readme.split(/^## /m).find((section) => section.startsWith('Choose your starting point'));
if (!table) throw new Error('Missing "Choose your starting point" in README.md');
const rows = new Map([...table.matchAll(/^\| `([^`]+)` \| (.+?) \| \[([^\]]+)\]\(([^)]+)\) \|$/gm)].map(([, name, description, text, link]) => [name, { description, text, link }]));
const grouped = groups.flatMap((group) => group.packages.map((name) => name.replace(/^\+/, '')));
for (const name of rows.keys()) if (!grouped.includes(name)) throw new Error(`README.md lists ${name}, which no group on the homepage names`);
const packages = [];
for (const group of groups) {
  const items = [];
  for (const entry of group.packages) {
    const name = entry.replace(/^\+/, '');
    const row = rows.get(name);
    if (!row) throw new Error(`The homepage groups ${name}, which README.md does not list`);
    const [file, anchor] = row.link.split('#');
    if (!file.startsWith('docs/guide/') || !file.endsWith('.md')) throw new Error(`README.md links ${name} to ${row.link}, which is not a guide`);
    await readFile(path.join(repo, file));
    items.push({
      name,
      addOn: entry.startsWith('+'),
      description: row.description.split('`').map((text, i) => ({ text, code: i % 2 === 1 })).filter((part) => part.text),
      guide: { text: row.text, link: file.replace(/\.md$/, '.html') + (anchor ? '#' + anchor : ''), source: row.link },
    });
  }
  packages.push({ title: group.title, summary: group.summary, packages: items });
}
await writeFile(path.join(out, 'packages.json'), JSON.stringify(packages, null, 2));

// The start page takes its package lists and its migration list from the same README sections. ", add-ons" after a group's title keeps only its add-ons.
const startPage = path.join(out, 'start.md');
const start = (await readFile(startPage, 'utf8'))
  .replace(/^<!-- packages: (.+?)(, add-ons)? -->$/gm, (_, title, addOns) => {
    const group = packages.find((candidate) => candidate.title === title);
    if (!group) throw new Error(`start.md asks for the group ${title}, which the homepage does not have`);
    const items = group.packages.filter((item) => !addOns || item.addOn);
    if (!items.length) throw new Error(`The group ${title} has no add-ons`);
    return items.map((item) =>
      `- \`${item.name}\`: ${item.description.map((part) => part.code ? '`' + part.text + '`' : part.text).join('')}. [${item.guide.text}](/${item.guide.source}).`).join('\n');
  })
  .replace(/^<!-- readme: (.+) -->$/gm, (_, heading) => {
    const list = readme.split(/^## /m).find((section) => section.startsWith(heading + '\n'))?.split('\n').filter((line) => line.startsWith('- '));
    if (!list?.length) throw new Error(`README.md has no list under "${heading}"`);
    return list.map((line) => line.replace(/\]\((docs\/[^)]+)\)/g, '](/$1)')).join('\n');
  });
await writeFile(startPage, start);
const diagnostics = [];
for (const name of (await readdir(path.join(repo, 'docs/diagnostics'))).sort()) {
  const title = (await readFile(path.join(repo, 'docs/diagnostics', name), 'utf8')).split('\n')[0].replace(/^# /, '');
  diagnostics.push(`| [${name.replace('.md', '')}](/docs/diagnostics/${name}) | ${title.replace(/^[^:]+: /, '').replaceAll('<', '&lt;').replaceAll('>', '&gt;')} |`);
}
await writeFile(path.join(out, 'diagnostics.md'), `# Find a diagnostic\n\nFind the code from your build output. Each page explains the cause, shows an example, and gives the fix.\n\nUse the search box to look up a code or describe the problem.\n\n| Code | Message |\n| --- | --- |\n${diagnostics.join('\n')}\n`);
console.log(`Prepared existing docs and ${diagnostics.length} diagnostic entries.`);
