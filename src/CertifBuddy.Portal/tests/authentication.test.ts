import assert from 'node:assert/strict'
import { test } from 'node:test'
import { isAuthenticationConfig } from '../src/features/auth/authentication.ts'

const config = {
  tenantId: '11111111-1111-1111-1111-111111111111',
  clientId: '33333333-3333-3333-3333-333333333333',
  authority: 'https://login.microsoftonline.com/11111111-1111-1111-1111-111111111111',
  apiScope: 'api://22222222-2222-2222-2222-222222222222/access_as_user',
}

test('authentication config accepts the expected single-tenant authority and API scope', () => {
  assert.equal(isAuthenticationConfig(config), true)
})

test('authentication config rejects incomplete or redirected identity settings', () => {
  for (const value of [
    null, [], {}, { ...config, tenantId: 'common' }, { ...config, clientId: '' },
    { ...config, authority: 'https://untrusted.invalid/v2.0' },
    { ...config, authority: `${config.authority}/v2.0` },
    { ...config, apiScope: 'https://graph.microsoft.com/.default' },
    { ...config, apiScope: 'api://22222222-2222-2222-2222-222222222222/access_as_user another' },
  ]) {
    assert.equal(isAuthenticationConfig(value), false)
  }
})
