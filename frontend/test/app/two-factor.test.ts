import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, expect, it, vi } from 'vitest'
import TwoFactorCard from '~/components/TwoFactorCard.vue'
import { httpError, makeUser, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

beforeEach(() => {
  request.mockReset()
  resetStores()
  const auth = useAuthStore()
  auth.user = makeUser()
  auth.ready = true
})

it('turns two-factor on after a code is confirmed and shows the recovery codes once', async () => {
  request
    .mockResolvedValueOnce({ secret: 'ABC', uri: 'otpauth://totp/Osmosis:jane?secret=ABC' })
    .mockResolvedValueOnce({ codes: ['AAAA-BBBB'] })
  const card = await mountSuspended(TwoFactorCard)

  await card.get('#two-factor-password').setValue('secret')
  await card.get('form').trigger('submit')
  await flushPromises()
  expect(card.get('img').attributes('src')).toMatch(/^data:image\/svg\+xml,/)
  expect(useAuthStore().user?.twoFactorEnabled).toBe(false)

  await card.get('#two-factor-code').setValue('123456')
  await card.get('form').trigger('submit')
  await flushPromises()

  expect(request).toHaveBeenLastCalledWith('/api/auth/two-factor/enable', { method: 'POST', body: { code: '123456' } })
  expect(card.text()).toContain('AAAA-BBBB')
  await card.get('button').trigger('click')
  expect(card.text()).not.toContain('AAAA-BBBB')
  expect(useAuthStore().user?.twoFactorEnabled).toBe(true)
})

it('asks for a code to turn two-factor off and stays on when it is wrong', async () => {
  const auth = useAuthStore()
  auth.user = makeUser({ twoFactorEnabled: true })
  request
    .mockRejectedValueOnce(httpError(400, { title: 'Validation failed', errors: { Code: ['Bad code'] } }))
    .mockResolvedValueOnce(undefined)
  const card = await mountSuspended(TwoFactorCard)

  await card.get('#two-factor-password').setValue('secret')
  await card.get('#two-factor-code').setValue('123456')
  await card.get('form').trigger('submit')
  await flushPromises()
  expect(card.text()).toContain('Bad code')
  expect(auth.user?.twoFactorEnabled).toBe(true)

  await card.get('#two-factor-code').setValue('AAAA-BBBB')
  await card.get('form').trigger('submit')
  await flushPromises()
  expect(request).toHaveBeenLastCalledWith('/api/auth/two-factor/disable', { method: 'POST', body: { password: 'secret', code: 'AAAA-BBBB' } })
  expect(auth.user?.twoFactorEnabled).toBe(false)
  expect(card.find('#two-factor-code').exists()).toBe(false)
})
