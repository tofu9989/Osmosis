import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, expect, it, vi } from 'vitest'
import DepartmentFormDialog from '~/components/DepartmentFormDialog.vue'
import { adminUser, makeUser, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

const department: Department = { id: 'd1', name: 'Sales', headId: 'u1', headName: 'Jane', memberCount: 0 }

beforeEach(() => {
  request.mockReset().mockResolvedValue([])
  resetStores()
  useAuthStore().ready = true
})

it('keeps the head when renamed by someone who cannot decide approvals', async () => {
  useAuthStore().user = makeUser({ id: 'u2', role: { id: 'r1', name: 'HR', permissions: ['departments.manage'] } })
  const dialog = await mountSuspended(DepartmentFormDialog, { props: { department } })

  const head = dialog.get<HTMLInputElement>('#department-head')
  expect(head.element.value).toBe('Jane')
  expect(head.attributes('disabled')).toBeDefined()

  await dialog.get('#department-name').setValue('Sales TH')
  await dialog.get('form').trigger('submit')
  await flushPromises()
  expect(request).toHaveBeenCalledWith('/api/departments/d1', { method: 'PUT', body: { name: 'Sales TH', headId: 'u1' } })
})

it('lets people who can decide approvals choose the head', async () => {
  useAuthStore().user = adminUser
  const dialog = await mountSuspended(DepartmentFormDialog, { props: { department } })

  expect(dialog.find('select#department-head').exists()).toBe(true)
})
