import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';

const manifest = JSON.parse(await readFile(new URL('../src/data/release.json', import.meta.url), 'utf8'));
const github = new URL(manifest.githubRepository);
const gitcode = new URL(manifest.gitcodeRepository);
const request = async (url, token) => {
  const response = await fetch(url, {
    headers: {
      Accept: 'application/json',
      'User-Agent': 'X11PRO-Console-website',
      ...(token && { Authorization: 'Bearer ' + token })
    },
    redirect: 'error',
    signal: AbortSignal.timeout(20_000)
  });
  assert.equal(response.ok, true, url + ' returned HTTP ' + response.status);
  return response.json();
};
const [latest, mirrorReleases] = await Promise.all([
  request('https://api.github.com/repos' + github.pathname + '/releases/latest', process.env.X11PRO_WEBSITE_GITHUB_TOKEN),
  request('https://gitcode.com/api/v5/repos' + gitcode.pathname + '/releases?per_page=100')
]);

assert.equal(latest.tag_name, manifest.tag, 'The GitHub release has changed. Verify the packages and update the website manifest.');
assert.equal(Date.parse(latest.published_at), Date.parse(manifest.publishedAt), 'GitHub publication timestamp');
const mirrorPublished = mirrorReleases.filter(entry => !entry.prerelease).sort((a, b) => Date.parse(b.created_at) - Date.parse(a.created_at));
assert.equal(mirrorPublished[0]?.tag_name, manifest.tag, 'The latest published GitCode release differs from the website manifest');

for (const [platform, repo, record] of [['GitHub', github, latest], ['GitCode', gitcode, mirrorPublished[0]]]) {
  for (const expected of Object.values(manifest.assets)) {
    const asset = record.assets.find(item => item.name === expected.name);
    assert.ok(asset, platform + ' is missing ' + expected.name);
    assert.equal(asset.size, expected.size, platform + ' byte count for ' + expected.name);
    assert.equal(asset.digest, 'sha256:' + expected.sha256, platform + ' SHA-256 digest for ' + expected.name);
    assert.equal(asset.browser_download_url, new URL(repo.pathname + '/releases/download/' + manifest.tag + '/' + expected.name, repo).href);
  }
}
console.log('Verified 6 attachment records for ' + manifest.tag + ' using release metadata only.');
