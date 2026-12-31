import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { beforeEach, expect, it, vi } from 'vitest'
import DashboardPage from '~/pages/index.vue'
import { adminUser, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

beforeEach(() => {
  resetStores()
  useAuthStore().user = adminUser
  useAuthStore().ready = true
})

it('switches the interface to Thai and back', async () => {
  request.mockResolvedValue({
    totalUsers: 1, activeUsers: 1, adminUsers: 1, newUsersLast30Days: 1, recentUsers: [], daily: [],
  })
  const page = await mountSuspended(DashboardPage)
  const { setLocale } = useI18n()
  expect(page.text()).toContain('Welcome, Admin')

  setLocale('th')
  await nextTick()
  expect(page.text()).toContain('ยินดีต้อนรับ Admin')

  setLocale('en')
  await nextTick()
  expect(page.text()).toContain('Welcome, Admin')
})

it('keeps messages it cannot translate readable', () => {
  expect(translate('th', 'Some new API message')).toBe('Some new API message')
})
