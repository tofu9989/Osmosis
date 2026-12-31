import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import AuditPage from '~/pages/audit.vue'
import ProfilePage from '~/pages/profile.vue'
import { adminUser, httpError, makeUser, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

beforeEach(() => {
  request.mockReset()
  resetStores()
  useAuthStore().user = adminUser
  useAuthStore().ready = true
})

describe('profile page', () => {
  const changePassword = async (confirm: string) => {
    const page = await mountSuspended(ProfilePage)
    await page.get('#current-password').setValue('old-secret')
    await page.get('#new-password').setValue('new-secret')
    await page.get('#confirm-password').setValue(confirm)
    await page.get('#password-form').trigger('submit')
    await flushPromises()
    return page
  }

  it('saves the name and updates the signed-in user', async () => {
    request.mockResolvedValue(makeUser({ name: 'Renamed' }))
    const page = await mountSuspended(ProfilePage)

    await page.get('#profile-name').setValue('Renamed')
    await page.get('#profile-form').trigger('submit')
    await flushPromises()

    expect(request).toHaveBeenCalledWith('/api/auth/me', { method: 'PUT', body: { name: 'Renamed' } })
    expect(useAuthStore().user?.name).toBe('Renamed')
  })

  it('does not submit when the confirmation differs', async () => {
    const page = await changePassword('typo-secret')

    expect(request).not.toHaveBeenCalled()
    expect(page.text()).toContain('Passwords do not match.')
  })

  it('shows a wrong current password next to its field', async () => {
    request.mockRejectedValue(httpError(400, { errors: { CurrentPassword: ['Incorrect password.'] } }))

    const page = await changePassword('new-secret')

    expect(page.get('#password-form').text()).toContain('Incorrect password.')
    expect(page.text()).not.toContain('Password changed.')
  })
})

it('the audit page returns to page 1 and includes the whole end day when filtering', async () => {
  request.mockResolvedValue({ items: [], total: 60, page: 1, pageSize: 20 })
  const page = await mountSuspended(AuditPage)
  await page.findAll('nav button')[1]!.trigger('click')
  await flushPromises()
  expect(request).toHaveBeenLastCalledWith('/api/audit', { query: expect.objectContaining({ page: 2 }) })

  await page.get('#audit-to').setValue('2026-03-31')
  await page.get('#audit-to').trigger('change')
  await flushPromises()

  expect(request).toHaveBeenLastCalledWith('/api/audit', {
    query: expect.objectContaining({ page: 1, from: undefined, to: new Date(2026, 3, 1).toISOString() }),
  })
})
