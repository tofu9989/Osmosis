import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import UserFormDialog from '~/components/UserFormDialog.vue'
import UserImportDialog from '~/components/UserImportDialog.vue'
import UsersPage from '~/pages/users.vue'
import { adminUser, httpError, makeUser, resetStores } from './fixtures'

const { request, navigateTo } = vi.hoisted(() => ({ request: vi.fn(), navigateTo: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)
mockNuxtImport('navigateTo', () => navigateTo)

const pageOf = (items: User[], page = 1, total = items.length) => ({ items, total, page, pageSize: 10 })

beforeEach(() => {
  request.mockReset()
  navigateTo.mockReset()
  resetStores()
  useAuthStore().user = adminUser
})

describe('users store', () => {
  it('sends only the filters that are set', async () => {
    request.mockResolvedValue(pageOf([makeUser()]))
    const users = useUsersStore()
    users.search = ' jane '
    users.status = 'inactive'

    await users.fetchUsers()

    expect(request).toHaveBeenCalledWith('/api/users', {
      query: { page: 1, pageSize: 10, search: 'jane', roleId: undefined, departmentId: undefined, isActive: false },
    })
    expect(users.items).toHaveLength(1)
  })

  it('ignores a stale response that arrives late', async () => {
    let resolveSlow!: (value: unknown) => void
    request
      .mockReturnValueOnce(new Promise(resolve => resolveSlow = resolve))
      .mockResolvedValueOnce(pageOf([makeUser({ name: 'New' })]))
    const users = useUsersStore()

    const slow = users.fetchUsers()
    await users.fetchUsers()
    resolveSlow(pageOf([makeUser({ name: 'Old' })]))
    await slow

    expect(users.items[0]?.name).toBe('New')
    expect(users.loading).toBe(false)
  })

  it('steps back a page after deleting its last user', async () => {
    const users = useUsersStore()
    users.items = [makeUser()]
    users.page = 3
    request.mockResolvedValueOnce(undefined).mockResolvedValueOnce(pageOf([makeUser()], 2, 20))

    await users.deleteUser('u1')

    expect(request).toHaveBeenLastCalledWith('/api/users', { query: expect.objectContaining({ page: 2 }) })
    expect(users.page).toBe(2)
  })

  it('returns to login when the session has ended', async () => {
    request.mockRejectedValue(httpError(401))

    await useUsersStore().fetchUsers()

    expect(useAuthStore().user).toBeNull()
    expect(navigateTo).toHaveBeenCalledWith('/login')
  })
})

it('offers to manage department heads only to people who can decide approvals', async () => {
  request.mockImplementation(async (url: string) => url === '/api/users'
    ? pageOf([makeUser()])
    : url === '/api/departments' ? [{ id: 'd1', name: 'Sales', headId: 'u1', headName: 'Jane', memberCount: 0 }] : [])
  const auth = useAuthStore()
  auth.user = makeUser({ id: 'u2', role: { id: 'r1', name: 'HR', permissions: ['users.view', 'users.manage'] } })
  auth.ready = true
  const page = await mountSuspended(UsersPage, { route: '/users' })

  expect(page.text()).toContain('Jane')
  expect(page.find('[aria-label="Edit Jane"]').exists()).toBe(false)

  auth.user = adminUser
  await flushPromises()
  expect(page.find('[aria-label="Edit Jane"]').exists()).toBe(true)
  page.unmount()
})

describe('UserFormDialog', () => {
  it('updates without sending a password when it is left blank', async () => {
    request.mockResolvedValue(pageOf([]))
    const dialog = await mountSuspended(UserFormDialog, { props: { user: makeUser() } })

    await dialog.get('#user-name').setValue('Janet')
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(request).toHaveBeenCalledWith('/api/users/u1', {
      method: 'PUT',
      body: { name: 'Janet', email: 'jane@test.local', roleId: 'r-user', departmentId: null, isActive: true, password: undefined },
    })
    expect(dialog.emitted('close')).toHaveLength(1)
  })

  it('shows field errors and stays open when creation is rejected', async () => {
    request.mockRejectedValue(httpError(400, { title: 'Validation failed', errors: { Email: ['Bad email'] } }))
    const dialog = await mountSuspended(UserFormDialog, { props: { user: null } })

    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(dialog.text()).toContain('Bad email')
    expect(dialog.emitted('close')).toBeUndefined()
  })

  it('locks role and status when editing yourself', async () => {
    const dialog = await mountSuspended(UserFormDialog, { props: { user: adminUser } })

    expect(dialog.get('#user-role').attributes('disabled')).toBeDefined()
    expect(dialog.get('input[type=checkbox]').attributes('disabled')).toBeDefined()
  })

  it('offers the department you head only to its members unless you can decide approvals', async () => {
    const sales: Department = { id: 'd1', name: 'Sales', headId: 'u2', headName: 'Head', memberCount: 1 }
    useDepartmentsStore().items = [sales, { ...sales, id: 'd2', name: 'IT', headId: null, headName: null }]
    const auth = useAuthStore()
    auth.user = makeUser({ id: 'u2', role: { id: 'r1', name: 'HR', permissions: ['users.view', 'users.manage'] } })
    const optionsFor = async (user: User | null) => {
      const dialog = await mountSuspended(UserFormDialog, { props: { user } })
      return dialog.findAll('#user-department option').slice(1).map(option => option.text())
    }

    expect(await optionsFor(null)).toEqual(['IT'])
    expect(await optionsFor(makeUser({ department: { id: 'd1', name: 'Sales' } }))).toEqual(['Sales', 'IT'])
    auth.user = adminUser
    expect(await optionsFor(null)).toEqual(['Sales', 'IT'])
  })
})

describe('UserImportDialog', () => {
  it('uploads the chosen file and lists the rows that were rejected', async () => {
    request.mockRejectedValue(httpError(400, {
      title: 'Nothing was imported.',
      rows: [{ line: 3, message: 'Role does not exist.' }],
    }))
    const dialog = await mountSuspended(UserImportDialog)
    const file = new File(['email,name,role'], 'users.csv')
    const input = dialog.get('input[type=file]')
    Object.defineProperty(input.element, 'files', { value: [file] })

    await input.trigger('change')
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(request).toHaveBeenCalledWith('/api/users/import', {
      method: 'POST',
      body: file,
      headers: { 'content-type': 'text/csv' },
    })
    expect(dialog.text()).toContain('Line 3: Role does not exist.')
  })
})
