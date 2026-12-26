<script setup>
import { ref } from 'vue';
import { withBase } from 'vitepress';
import examples from '../../.generated/examples.json';
import hero from '../../.generated/hero.json';
import packages from '../../.generated/packages.json';
const active = ref('Verify');
const copied = ref('Copy example');
const count = packages.reduce((total, group) => total + group.packages.length, 0);
const tokenClass = { keyword: 'code-purple', number: 'code-orange', method: 'code-green', string: 'code-string', comment: 'code-comment' };
async function copy() {
  try { await navigator.clipboard.writeText(examples[active.value]); copied.value = 'Copied'; }
  catch { copied.value = 'Select code to copy'; }
  setTimeout(() => copied.value = 'Copy example', 2200);
}
</script>
<template>
  <div class="docs-home">
    <section class="hero">
      <div class="hero-copy">
        <div class="eyebrow"><span class="status-dot"></span> C# TESTING, BUILT AT COMPILE TIME <span class="preview-label">Preview</span></div>
        <h1>Clear expectations.<br><span>Readable failures.</span></h1>
        <p class="hero-description">Checks, generated mocks, test data and a test runner for C#.<br class="desktop-break"> Start with the piece you need. Take it to Native AOT.</p>
        <div class="hero-actions"><a class="primary-link" :href="withBase('/start.html')">Find your starting point <span>↗</span></a><a class="text-link" href="https://github.com/ipjohnson/VerificationGlue/tree/main/samples">Explore the examples <span>→</span></a></div>
        <div class="frameworks"><span>Checks & mocks work with</span><strong>xunit</strong><strong>NUnit</strong><strong>MSTest</strong><strong>TUnit</strong></div>
      </div>
      <div class="code-window">
        <div class="window-header"><span><i></i> {{ hero.file }}</span><span>C#</span></div>
        <div class="hero-code"><div v-for="(line, i) in hero.code" :key="i"><span v-for="([kind, text], j) in line" :key="j" :class="tokenClass[kind]">{{ text }}</span></div></div>
        <div class="failure-label"><span>↳</span> WHEN THE CHECK FAILS</div>
        <div class="failure-output"><div v-for="[label, value] in hero.failure" :key="label"><span class="failure-key">{{ label }}</span>{{ value }}</div></div>
        <a class="code-source" :href="withBase('/' + hero.guide)">From a sample the docs specs run <span>↗</span></a>
      </div>
    </section>
    <section class="package-section">
      <div class="section-heading"><div class="eyebrow">{{ count }} PACKAGES IN {{ packages.length }} GROUPS</div><h2>Add the packages you need.</h2><p>Keep your test framework with the checks and mocks, or run your tests on VerificationGlue.Tests and its add-ons.</p></div>
      <div class="package-grid">
        <div v-for="(group, i) in packages" :key="group.title" class="package-group">
          <div class="card-top"><span>0{{ i + 1 }}</span><span>{{ group.packages.length }} PACKAGES</span></div>
          <h3>{{ group.title }}</h3>
          <p>{{ group.summary }}</p>
          <ul>
            <template v-for="(item, j) in group.packages" :key="item.name">
              <li v-if="item.addOn && !group.packages[j - 1].addOn" class="add-on-label">Add-ons</li>
              <li :class="{ 'add-on': item.addOn }"><a :href="withBase('/' + item.guide.link)"><code class="package-name"><template v-for="(part, k) in item.name.split('.')" :key="k"><template v-if="k">.<wbr></template>{{ part }}</template></code><span class="package-description"><template v-for="(part, k) in item.description" :key="k"><code v-if="part.code">{{ part.text }}</code><template v-else>{{ part.text }}</template></template></span><span class="card-link">{{ item.guide.text }} <span>→</span></span></a></li>
            </template>
          </ul>
        </div>
      </div>
    </section>
    <section class="example-section">
      <div class="example-intro"><div class="eyebrow">LESS GUESSWORK</div><h2>The code is<br>the explanation.</h2><p>Explore real examples from the repository. Every example here comes from the existing sample code.</p><a class="text-link" :href="withBase('/docs/guide/generated/interceptors.html')">Look inside the generated code →</a><div class="preview-note"><strong>Set up the Tests runner</strong><p>VerificationGlue.Tests builds against Microsoft.Testing.Platform 2.5.3 from nuget.org. <code>dotnet test</code> needs the runner setting in <code>global.json</code> that its <a :href="withBase('/docs/guide/getting-started-tests.html#install')">setup guide</a> shows.</p></div></div>
      <div class="sample-panel"><div class="sample-toolbar"><div class="sample-tabs" aria-label="Example package"><button v-for="name in Object.keys(examples)" :key="name" :aria-pressed="active === name" :class="{ selected: active === name }" @click="active = name">{{ name }}</button></div><button class="copy-button" @click="copy" aria-live="polite">{{ copied }}</button></div><pre tabindex="0"><code>{{ examples[active] }}</code></pre></div>
    </section>
    <section class="next-section"><div><div class="eyebrow">KEEP MOVING</div><h2>A useful answer,<br>one page away.</h2></div><div class="next-links"><a :href="withBase('/start.html#bring-your-existing-tests')"><span><strong>Coming from another library?</strong><small>Move assertions, mocks and tests you already have.</small></span><span>↗</span></a><a :href="withBase('/diagnostics.html')"><span><strong>A diagnostic in your build?</strong><small>Find the code, the cause, and the fix.</small></span><span>↗</span></a><a :href="withBase('/docs/guide/run-tests-under-native-aot.html')"><span><strong>Ready for Native AOT?</strong><small>Publish and run a native test application.</small></span><span>↗</span></a></div></section>
  </div>
</template>
