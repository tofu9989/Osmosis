import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { RouteLocationNormalized } from 'vue-router'
import authMiddleware from '~/middleware/auth.global'
import LoginPage from '~/pages/login.vue'
import { adminUser, httpError, makeUser, resetStores } from './fixtures'

const { request, navigateTo } = vi.hoisted(() => ({ request: vi.fn(), navigateTo: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)
mockNuxtImport('navigateTo', () => navigateTo)

beforeEach(() => {
  request.mockReset()
  navigateTo.mockReset()
  resetStores()
})

describe('auth store', () => {
  it('treats 401 as signed out', async () => {
    request.mockRejectedValue(httpError(401))
    const auth = useAuthStore()

    await auth.load()

    expect(auth.user).toBeNull()
    expect(auth.ready).toBe(true)
  })

  it('surfaces an outage instead of pretending to be signed out', async () => {
    request.mockRejectedValue(httpError(502))
    const auth = useAuthStore()

    await expect(auth.load()).rejects.toMatchObject({ statusCode: 502 })
    expect(auth.ready).toBe(false)
  })
})

describe('auth middleware', () => {
  const visit = (path: string, user: User | null, meta = {}) => {
    const auth = useAuthStore()
    auth.user = user
    auth.ready = true
    const route = { path, fullPath: path, meta } as unknown as RouteLocationNormalized
    return authMiddleware(route, route)
  }

  it('sends guests to login and remembers where they were going', async () => {
    await visit('/users', null)
    expect(navigateTo).toHaveBeenCalledWith({ path: '/login', query: { redirect: '/users' } })
  })

  it('keeps users out of pages they lack permission for', async () => {
    await visit('/users', makeUser(), { permission: 'users.view' })
    expect(navigateTo).toHaveBeenCalledWith('/')
  })

  it('lets users into pages they have permission for', async () => {
    await visit('/users', adminUser, { permission: 'users.view' })
    expect(navigateTo).not.toHaveBeenCalled()
  })

  it('skips the login page when already signed in', async () => {
    await visit('/login', adminUser)
    expect(navigateTo).toHaveBeenCalledWith('/')
  })
})

describe('login page', () => {
  const submitLogin = async () => {
    const page = await mountSuspended(LoginPage)
    await page.get('#email').setValue('admin@test.local')
    await page.get('#password').setValue('secret')
    await page.get('form').trigger('submit')
    await flushPromises()
    return page
  }

  it('signs in and leaves the page', async () => {
    request.mockResolvedValue(adminUser)

    await submitLogin()

    expect(request).toHaveBeenCalledWith('/api/auth/login', {
      method: 'POST',
      body: { email: 'admin@test.local', password: 'secret' },
    })
    expect(useAuthStore().can('users.view')).toBe(true)
    expect(navigateTo).toHaveBeenCalledWith('/')
  })

  it('asks for a two-factor code and signs in again with it', async () => {
    request
      .mockRejectedValueOnce(httpError(401, { title: 'Enter the code.', twoFactorRequired: true }))
      .mockResolvedValueOnce(adminUser)

    const page = await submitLogin()
    expect(page.find('[role=alert]').exists()).toBe(false)
    await page.get('#code').setValue('123456')
    await page.get('form').trigger('submit')
    await flushPromises()

    expect(request).toHaveBeenLastCalledWith('/api/auth/login', {
      method: 'POST',
      body: { email: 'admin@test.local', password: 'secret', code: '123456' },
    })
    expect(navigateTo).toHaveBeenCalledWith('/')
  })

  it('shows the API error and stays', async () => {
    request.mockRejectedValue(httpError(401, { title: 'Invalid email or password.' }))

    const page = await submitLogin()

    expect(page.get('[role=alert]').text()).toBe('Invalid email or password.')
    expect(navigateTo).not.toHaveBeenCalled()
  })
})

it.each([
  ['/users?page=2', '/users?page=2'],
  ['//evil.example', '/'],
  ['/\\evil.example', '/'],
  ['https://evil.example', '/'],
  [undefined, '/'],
])('safeRedirect(%s) is %s', (target, expected) => {
  expect(safeRedirect(target)).toBe(expected)
})
