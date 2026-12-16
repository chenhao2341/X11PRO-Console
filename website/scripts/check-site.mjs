import assert from 'node:assert/strict';
import { readdir, readFile, stat } from 'node:fs/promises';
import { dirname, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parse } from 'parse5';

const origin = 'https://chenhao2341.github.io';
const prefix = '/X11PRO-Console';
const root = fileURLToPath(new URL('../dist/', import.meta.url));
const release = JSON.parse(await readFile(new URL('../src/data/release.json', import.meta.url), 'utf8'));
const list = await readdir(root, { recursive: true });
const files = list.filter(name => name.endsWith('index.html'));
const titles = new Set();
const descriptions = new Set();
const urls = new Set();
const anchors = new Map();
const fragments = [];

function collect(node, result) {
  if (node.tagName) result.push(node);
  for (const child of node.childNodes ?? []) collect(child, result);
  return result;
}
const attr = (element, name) => element.attrs?.find(item => item.name === name)?.value;
const raw = element => element.childNodes.map(node => node.value ?? raw(node)).join('');

async function validateTarget(href, base) {
  const url = new URL(href, base);
  if (url.origin !== origin) return;
  assert.ok(url.pathname.startsWith(prefix + '/'), 'Missing Pages prefix in ' + href + ' on ' + base);
  const relative = decodeURIComponent(url.pathname.slice(prefix.length + 1));
  const target = resolve(root, relative || '.', url.pathname.endsWith('/') ? 'index.html' : '');
  assert.ok(target.startsWith(root) || target.startsWith(root + sep), 'Target escaped dist: ' + url.href);
  if (url.hash) fragments.push({ url, base });
  try {
    const entry = await stat(target);
    assert.ok(entry.isFile());
  } catch {
    throw new Error('Missing ' + url.href + ' on ' + base);
  }
}

assert.ok(files.length >= 20, 'Expected complete bilingual website');
for (const file of files) {
  const route = dirname(file).split(sep).filter(segment => segment !== '.').join('/');
  const zh = !(route === 'en' || route.startsWith('en/'));
  const suffix = zh ? route : route.slice(2).replace(/^\//, '');
  const from = part => origin + prefix + '/' + (part ? part + '/' : '');
  const pageUrl = from(route);
  const zhUrl = from(suffix);
  const enUrl = from(['en', suffix].filter(Boolean).join('/'));
  const doc = collect(parse(await readFile(join(root, file), 'utf8')), []);
  const select = (tag, name, value) => doc.find(el => el.tagName === tag && attr(el, name) === value);
  const tagName = name => doc.find(el => el.tagName === name);
  const heads = doc.filter(el => /^h[1-6]$/.test(el.tagName));
  assert.equal(heads.filter(el => el.tagName === 'h1').length, 1, pageUrl + ' H1 count');
  assert.ok(heads.every((el, i) => !i || Number(el.tagName[1]) <= Number(heads[i - 1].tagName[1]) + 1), pageUrl + ' heading levels');
  assert.equal(attr(tagName('html'), 'lang'), zh ? 'zh-Hans' : 'en');
  const title = raw(tagName('title')).trim();
  const description = attr(select('meta', 'name', 'description'), 'content').trim();
  assert.ok(title && !titles.has(title), pageUrl + ' unique title');
  assert.ok(description && !descriptions.has(description), pageUrl + ' unique description');
  titles.add(title);
  descriptions.add(description);

  assert.equal(attr(select('link', 'rel', 'canonical'), 'href'), pageUrl);
  for (const [language, alternate] of [['zh-Hans', zhUrl], ['en', enUrl], ['x-default', zhUrl]]) {
    assert.equal(attr(select('link', 'hreflang', language), 'href'), alternate, pageUrl + ' hreflang ' + language);
    await validateTarget(alternate, pageUrl);
  }
  assert.equal(attr(select('meta', 'property', 'og:url'), 'content'), pageUrl);
  await validateTarget(attr(select('meta', 'property', 'og:image'), 'content'), pageUrl);

  const structured = JSON.parse(raw(select('script', 'type', 'application/ld+json')))['@graph'];
  assert.equal(structured.find(entity => entity['@type'] === 'WebPage').url, pageUrl);
  assert.ok(structured.find(entity => entity['@type'] === 'WebSite'));
  assert.ok(structured.find(entity => entity['@type'] === 'Person'));
  if (suffix) assert.ok(structured.find(entity => entity['@type'] === 'BreadcrumbList'));
  const app = structured.find(entity => entity['@type'] === 'SoftwareApplication');
  if (app) {
    assert.equal(app.softwareVersion, release.tag.slice(1));
    assert.equal(app.offers.price, '0');
    assert.ok(!('aggregateRating' in app));
    await validateTarget(app.downloadUrl, pageUrl);
  }

  const ids = doc.map(el => attr(el, 'id')).filter(Boolean);
  assert.equal(new Set(ids).size, ids.length, pageUrl + ' unique IDs');
  anchors.set(pageUrl, new Set(ids));
  for (const element of doc) {
    const src = attr(element, 'src');
    const href = attr(element, 'href');
    if (element.tagName === 'img') {
      assert.ok(attr(element, 'alt') !== undefined, pageUrl + ' image alt');
      assert.ok(attr(element, 'width') && attr(element, 'height'), pageUrl + ' image dimensions');
    }
    if (src) await validateTarget(src, pageUrl);
    if (href) await validateTarget(href, pageUrl);
    const srcset = attr(element, 'srcset');
    if (srcset) for (const candidate of srcset.split(',')) await validateTarget(candidate.trim().split(/\s+/)[0], pageUrl);
  }
  if (suffix === 'download') {
    const hrefs = new Set(doc.filter(el => el.tagName === 'a').map(el => attr(el, 'href')));
    const mirrorsMatch = release.gitcodeTag === release.tag;
    if (!mirrorsMatch) {
      assert.ok(hrefs.has(release.gitcodeRepository + '/releases'));
      assert.ok(![...hrefs].some(url => url?.startsWith(release.gitcodeRepository + '/releases/download/' + release.tag + '/')));
    }
    for (const repo of mirrorsMatch ? [release.githubRepository, release.gitcodeRepository] : [release.githubRepository]) {
      for (const asset of Object.values(release.assets)) {
        assert.ok(hrefs.has(repo + '/releases/download/' + release.tag + '/' + asset.name));
      }
    }
  }
  urls.add(pageUrl);
}
for (const { url, base } of fragments) {
  const target = anchors.get(url.origin + url.pathname);
  assert.ok(target?.has(decodeURIComponent(url.hash.slice(1))), 'Missing fragment ' + url.href + ' from ' + base);
}
const sitemap = await readFile(join(root, 'sitemap.xml'), 'utf8');
const indexed = new Set([...sitemap.matchAll(/<loc>(.*?)<\/loc>/g)].map(match => match[1]));
assert.deepEqual(indexed, urls);
assert.match(sitemap, /xmlns:xhtml="http:\/\/www.w3.org\/1999\/xhtml"/);
assert.equal([...sitemap.matchAll(/hreflang="x-default"/g)].length, files.length);
assert.ok(!list.includes('robots.txt'), 'A project-path robots file cannot declare host policy');
console.log('Verified ' + files.length + ' static pages, reciprocal hreflang, canonicals, sitemap, structured data, local links and assets, and version-specific download channels.');
