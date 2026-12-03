import assert from 'node:assert/strict';
import { afterEach, test } from 'node:test';
import { getLatestInstaller } from './release.js';

const originalFetch = globalThis.fetch;
const version = '1.2.0.7';
const url = `https://certifbuddy.blob.core.windows.net/certifbuddy/releases/${version}/CertifBuddy-${version}-Setup.exe`;
const validMetadata = { version, url, sha256: 'a'.repeat(64) };

afterEach(() => {
  globalThis.fetch = originalFetch;
});

test('reads the current installer on every request', async () => {
  let calls = 0;
  globalThis.fetch = async (endpoint, options) => {
    calls += 1;
    assert.equal(endpoint, 'https://certifbuddy.blob.core.windows.net/certifbuddy/latest.json');
    assert.equal(options.cache, 'no-store');
    return { ok: true, json: async () => validMetadata };
  };
  assert.equal(await getLatestInstaller(), url);
  assert.equal(await getLatestInstaller(), url);
  assert.equal(calls, 2);
});

test('rejects unavailable or malformed release metadata', async () => {
  globalThis.fetch = async () => ({ ok: false });
  await assert.rejects(getLatestInstaller(), /unavailable/);
  globalThis.fetch = async () => { throw new Error('Network error'); };
  await assert.rejects(getLatestInstaller(), /Network error/);
  globalThis.fetch = async () => ({ ok: true, json: async () => { throw new SyntaxError('Invalid JSON'); } });
  await assert.rejects(getLatestInstaller(), /Invalid JSON/);
  for (const metadata of [
    { ...validMetadata, version: '../1.2.0.7' },
    { ...validMetadata, url: 'https://example.com/setup.exe' },
    { ...validMetadata, sha256: 'invalid' },
    null,
  ]) {
    globalThis.fetch = async () => ({ ok: true, json: async () => metadata });
    await assert.rejects(getLatestInstaller(), /invalid/);
  }
});
