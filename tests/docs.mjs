// Run offline with node tests/docs.mjs. Add --live after publishing GitHub Pages.
import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
const normalize = text => text.replace(/\r\n/g, '\n').trimEnd();
const read = path => normalize(readFileSync(join(root, path), 'utf8'));
const product = JSON.parse(read('docs/monitor-surround.json'));
const { application, release, documentation, source, website } = product;
const page = read('docs/index.html');
const index = read('docs/llms.txt');
const schema = JSON.parse(page.match(/<script type="application\/ld\+json">([\s\S]+?)<\/script>/)[1]);
const appLocales = JSON.parse(read('localization/L.cs').match(/Codes = (\[.*?\]);/)[1]);
const locales = [...appLocales].sort();
const ui = read('MainForm.cs');
const files = readdirSync(root).filter(name => name.endsWith('.md'));

function includes(text, value, file) {
    assert.ok(text.includes(value), file + ' is missing ' + value);
}

assert.deepEqual([...application.locales].sort(), locales);
assert.deepEqual(Object.keys(documentation).sort(), locales);
assert.equal(release.version, read('MonitorSurround.csproj').match(/<Version>(.*?)<\/Version>/)[1]);
assert.equal(release.tag, 'v' + release.version);
assert.equal(schema.name, product.name);
assert.equal(schema.softwareVersion, release.version);
assert.equal(schema.url, website);
assert.deepEqual([...schema.inLanguage].sort(), locales);
assert.deepEqual(schema.downloadUrl, release.assets.map(item => item.url));
assert.deepEqual(release.assets.map(item => item.kind).sort(), ['installer', 'portable']);
assert.equal(release.url, product.repository + '/releases/tag/' + release.tag);
assert.equal(product.index, website + 'llms.txt');
for (const name of ['monitor-surround.json', 'llms.txt']) {
    includes(page, 'href="' + name + '"', 'HTML discovery links');
}
for (const link of [website + 'monitor-surround.json', release.url, release.latest, release.checksumFile, product.agentGuide]) {
    includes(index, link, 'llms.txt');
}
for (const asset of release.assets) {
    assert.match(asset.sha256, /^[0-9a-f]{64}$/);
    assert.ok(Number.isSafeInteger(asset.bytes) && asset.bytes > 0);
    assert.equal(asset.url, product.repository + '/releases/download/' + release.tag + '/' + asset.name);
    includes(page, 'href="' + asset.url + '"', 'HTML downloads');
}

for (const file of files) {
    const content = read(file);
    assert.ok(!content.includes('\uFFFD'), file + ' has a decoding error');
    assert.equal((content.match(/^```/gm) || []).length % 2, 0, file + ' has an open code block');
    for (const [, link] of content.matchAll(/(?:\]\(|<img src=")([^\s")]+)/g)) {
        if (/^https:\/\//.test(link) || link.startsWith('#')) continue;
        const path = resolve(root, link.split('#')[0]);
        const filename = basename(path);
        assert.ok(readdirSync(dirname(path)).includes(filename), file + ' has a missing or mis-cased link ' + link);
    }
}

const raw = product.repository.replace('https://github.com/', 'https://raw.githubusercontent.com/') + '/main/';
const published = new Map([
    [product.agentGuide, 'AGENTS.md'], [website, 'docs/index.html'],
    ...['languages.js', 'llms.txt', 'monitor-surround.json'].map(name => [website + name, 'docs/' + name])
]);
for (const key of Object.keys(documentation.en.controls)) {
    const labels = appLocales.map(lang => JSON.stringify(documentation[lang].controls[key]));
    includes(ui, 'L.T(' + labels.join(', ') + ')', 'MainForm.cs');
}
for (const [code, locale] of Object.entries(documentation)) {
    assert.deepEqual(Object.keys(locale.controls), Object.keys(documentation.en.controls));
    const suffix = code === 'en' ? '' : '.' + code;
    const guide = 'README' + suffix + '.md';
    const history = 'CHANGELOG' + suffix + '.md';
    assert.equal(locale.guide, raw + guide);
    assert.equal(locale.changelog, raw + history);
    assert.equal(locale.website, website + '?lang=' + code);
    published.set(locale.guide, guide);
    published.set(locale.changelog, history);
    includes(index, locale.guide, 'llms.txt');
    includes(index, locale.changelog, 'llms.txt');
    includes(page, 'hreflang="' + code + '" href="' + locale.guide + '"', 'HTML alternate links');
    const manual = read(guide);
    const changes = read(history);
    for (const other of Object.values(documentation)) {
        if (other === locale) continue;
        includes(manual, '(' + other.guide.slice(raw.length) + ')', guide);
        includes(changes, '(' + other.changelog.slice(raw.length) + ')', history);
    }
    for (const item of [history, 'AGENTS.md', 'docs/monitor-surround.json', product.index,
        locale.website, release.url, release.checksumFile, ...release.assets.map(item => item.url),
        '--language', 'layout.json', 'language.txt', source.tests, source.publish]) {
        includes(manual, item, guide);
    }
    includes(changes, guide, history);
    includes(changes, '## ' + release.version, history);
    includes(changes, '## 1.0.0', history);
}
console.log('PASS Markdown links, ' + locales.length + ' locales, llms.txt, release metadata and JSON-LD');

if (process.argv.includes('--live')) {
    async function fetchText(url) {
        const response = await fetch(url, { signal: AbortSignal.timeout(20000) });
        assert.ok(response.ok, url + ' HTTP ' + response.status);
        return normalize(await response.text());
    }
    const latest = JSON.parse(await fetchText(release.latest));
    assert.equal(latest.tag_name, release.tag);
    assert.equal(latest.html_url, release.url);
    const sums = await fetchText(release.checksumFile);
    for (const item of release.assets) {
        const remote = latest.assets.find(asset => asset.name === item.name);
        assert.equal(remote?.browser_download_url, item.url);
        assert.equal(remote.size, item.bytes);
        assert.equal(remote.digest, 'sha256:' + item.sha256);
        includes(sums, item.sha256 + '  ' + item.name, 'SHA256SUMS.txt');
    }
    const entries = [...published];
    for (let i = 0; i < entries.length; i += 4) {
        await Promise.all(entries.slice(i, i + 4).map(async ([url, file]) => {
            assert.ok(await fetchText(url) === read(file), 'Deployed text differs at ' + url);
        }));
    }
    console.log('PASS live release hashes and ' + published.size + ' published documents and site files');
}
