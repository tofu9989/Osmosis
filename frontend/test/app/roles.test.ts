import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import RoleFormDialog from '~/components/RoleFormDialog.vue'
import UserFormDialog from '~/components/UserFormDialog.vue'
import RolesPage from '~/pages/roles.vue'
import { adminUser, allPermissions, httpError, makeUser, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

const makeRole = (overrides: Partial<Role> = {}): Role => ({
  id: 'r1', name: 'Support', permissions: ['users.view'], isSystem: false, userCount: 0, ...overrides,
})
const adminRole = makeRole({ id: 'r-admin', name: 'Admin', permissions: allPermissions, isSystem: true })
const limitedUser = makeUser({ role: { id: 'r2', name: 'Lead', permissions: ['users.view', 'users.manage', 'roles.manage'] } })

beforeEach(() => {
  request.mockReset()
  resetStores()
  useAuthStore().user = adminUser
  useAuthStore().ready = true
})

describe('RoleFormDialog', () => {
  it('adds and locks "view users" when "manage users" is chosen', async () => {
    request.mockResolvedValue([])
    const dialog = await mountSuspended(RoleFormDialog, { props: { role: null } })

    await dialog.get('#role-name').setValue('Lead')
    await dialog.get('input[value="users.manage"]').setValue(true)
    await flushPromises()
    expect(dialog.get('input[value="users.view"]').attributes('disabled')).toBeDefined()
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(request).toHaveBeenCalledWith('/api/roles', {
      method: 'POST',
      body: { name: 'Lead', permissions: ['users.manage', 'users.view'] },
    })
  })

  it('locks permissions the current user does not hold', async () => {
    useAuthStore().user = limitedUser
    const dialog = await mountSuspended(RoleFormDialog, { props: { role: null } })

    expect(dialog.get('input[value="audit.view"]').attributes('disabled')).toBeDefined()
    expect(dialog.get('input[value="roles.manage"]').attributes('disabled')).toBeUndefined()
  })
})

it('the roles page protects built-in roles and roles in use', async () => {
  request.mockResolvedValue([adminRole, makeRole({ userCount: 2 }), makeRole({ id: 'r3', name: 'Empty' })])

  const page = await mountSuspended(RolesPage)

  expect(page.find('[aria-label="Edit Admin"]').exists()).toBe(false)
  expect(page.get('[aria-label="Delete Support"]').attributes('disabled')).toBeDefined()
  expect(page.get('[aria-label="Delete Empty"]').attributes('disabled')).toBeUndefined()
})

it('the user form offers only roles the current user may assign', async () => {
  useAuthStore().user = limitedUser
  useRolesStore().items = [adminRole, makeRole()]

  const dialog = await mountSuspended(UserFormDialog, { props: { user: null } })

  expect(dialog.findAll('#user-role option').map(option => option.text())).toEqual(['Select a role', 'Support'])
})

it('editing your own role refreshes your permissions', async () => {
  useAuthStore().user = limitedUser
  const updated = makeUser({ role: { id: 'r2', name: 'Lead', permissions: ['roles.manage'] } })
  request.mockImplementation(async (url: string) => url === '/api/auth/me' ? updated : [])

  await useRolesStore().saveRole('r2', { name: 'Lead', permissions: ['roles.manage'] })

  expect(useAuthStore().can('users.view')).toBe(false)
})

it('a 403 refreshes permissions that were changed by someone else', async () => {
  request.mockImplementation(async (url: string) => {
    if (url === '/api/auth/me') {
      return makeUser()
    }
    throw httpError(403)
  })

  await useRolesStore().fetchRoles()

  expect(useAuthStore().can('roles.manage')).toBe(false)
  expect(useRolesStore().error).not.toBe('')
})
