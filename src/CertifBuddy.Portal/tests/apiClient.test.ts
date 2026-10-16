import assert from 'node:assert/strict'
import { test } from 'node:test'
import { ApiAccessError, createAuthenticatedFetch } from '../src/features/auth/apiClient.ts'

test('authenticated API calls use an access token without caching or redirects', async () => {
  const request = createAuthenticatedFetch(
    async function getToken() { return 'synthetic-access-token' },
    function unexpectedDenial() { assert.fail('Unexpected access denial') },
    async function send(path, init) {
      assert.equal(path, '/api/me/profile')
      const headers = new Headers(init?.headers)
      assert.equal(headers.get('Authorization'), 'Bearer synthetic-access-token')
      assert.equal(headers.get('Accept-Language'), 'fr')
      assert.equal(init?.cache, 'no-store')
      assert.equal(init?.redirect, 'error')
      assert.equal(init?.credentials, 'omit')
      return new Response('{}', { status: 200 })
    },
  )
  assert.equal((await request('/api/me/profile', {
    headers: { 'Accept-Language': 'fr', Authorization: 'untrusted-value' },
  })).status, 200)
})

for (const status of [401, 403]) {
  test(`API access denial ${status} notifies the portal and is not a success`, async () => {
    const denied: number[] = []
    const request = createAuthenticatedFetch(
      async function getToken() { return 'synthetic-access-token' },
      function recordDenial(value) { denied.push(value) },
      async function send() { return new Response(null, { status }) },
    )
    await assert.rejects(request('/api/me/decks'), function checkError(error: unknown) {
      return error instanceof ApiAccessError && error.status === status
    })
    assert.deepEqual(denied, [status])
  })
}

for (const path of ['https://untrusted.invalid/api/me', '//untrusted.invalid/api/me', '/api\\untrusted', '/catalog']) {
  test(`access tokens are not sent outside the API: ${path}`, async () => {
    let acquired = false
    const request = createAuthenticatedFetch(
      async function getToken() { acquired = true; return 'synthetic-access-token' },
      function denied() { assert.fail('Unexpected denial') },
      async function send() { assert.fail('Unexpected network call') },
    )
    await assert.rejects(request(path), /same-origin API/)
    assert.equal(acquired, false)
  })
}

test('token acquisition failure does not send a request', async () => {
  const request = createAuthenticatedFetch(
    async function getToken() { throw new Error('Interaction required') },
    function denied() { assert.fail('Unexpected denial') },
    async function send() { assert.fail('Unexpected network call') },
  )
  await assert.rejects(request('/api/me/profile'), /Interaction required/)
})
