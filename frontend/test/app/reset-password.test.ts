import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, expect, it, vi } from 'vitest'
import ResetPasswordPage from '~/pages/reset-password.vue'
import { httpError, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

beforeEach(() => {
  request.mockReset()
  resetStores()
  useAuthStore().ready = true
  window.location.hash = '#secret-token'
})

async function submit(next: string, confirm: string) {
  const page = await mountSuspended(ResetPasswordPage)
  window.location.hash = '#secret-token'
  await page.get('#new-password').setValue(next)
  await page.get('#confirm-password').setValue(confirm)
  await page.get('form').trigger('submit')
  await flushPromises()
  return page
}

it('sends the token from the link and offers to sign in', async () => {
  request.mockResolvedValueOnce(undefined).mockRejectedValueOnce(httpError(401))

  const page = await submit('N3wPassw0rd!', 'N3wPassw0rd!')

  expect(request).toHaveBeenNthCalledWith(1, '/api/auth/reset-password', {
    method: 'POST',
    body: { token: 'secret-token', newPassword: 'N3wPassw0rd!' },
  })
  expect(page.text()).toContain('You can sign in now')
})

it('does not submit passwords that differ', async () => {
  await submit('N3wPassw0rd!', 'different')

  expect(request).not.toHaveBeenCalled()
})
