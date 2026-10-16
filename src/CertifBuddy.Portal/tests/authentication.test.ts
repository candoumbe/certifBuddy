import assert from 'node:assert/strict'
import { test } from 'node:test'
import {
  getAuthenticationConfig,
  isAuthenticationConfig,
} from '../src/features/auth/authentication.ts'

const config = {
  publishableKey: 'pk_test_Y2xlcmsuZXhhbXBsZS5jb20',
  jwtTemplate: 'certif-buddy-api',
}

test('authentication config accepts a Clerk publishable key and API JWT template', () => {
  assert.equal(isAuthenticationConfig(config), true)
})

test('authentication config rejects invalid keys, templates and incomplete responses', () => {
  for (const value of [
    null, [], {}, { ...config, publishableKey: '' },
    { ...config, publishableKey: 'sk_test_do-not-expose' },
    { ...config, publishableKey: 'pk_test_short' },
    { ...config, jwtTemplate: '' },
    { ...config, jwtTemplate: 'template with spaces' },
  ]) {
    assert.equal(isAuthenticationConfig(value), false)
  }
})

test('authentication config is fetched without caching and reports missing Clerk setup', async () => {
  let requestedPath = ''
  let requestCache = ''
  const send: typeof fetch = async (input, init) => {
    requestedPath = String(input)
    requestCache = init?.cache ?? ''
    return new Response(JSON.stringify(config), { status: 200 })
  }
  assert.deepEqual(await getAuthenticationConfig(send), config)
  assert.equal(requestedPath, '/api/auth/config')
  assert.equal(requestCache, 'no-store')

  await assert.rejects(
    getAuthenticationConfig(async () => new Response(null, { status: 503 })),
    /Clerk is not configured/,
  )
})
