import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { beforeEach, expect, it, vi } from 'vitest'
import TasksPage from '~/pages/tasks.vue'
import { httpError, makeUser, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

const task: Task = {
  id: 't1',
  title: 'Write report',
  description: null,
  status: 'todo',
  dueDate: '2020-01-01',
  isOverdue: true,
  assigneeId: 'u1',
  assigneeName: 'Jane',
  creatorName: 'Boss',
  canEdit: false,
}

beforeEach(() => {
  request.mockReset()
  resetStores()
  const auth = useAuthStore()
  auth.user = makeUser()
  auth.ready = true
})

it('lets an assignee change only the status, and restores it when the change fails', async () => {
  request.mockResolvedValue({ items: [task], total: 1, page: 1, pageSize: 20 })
  const page = await mountSuspended(TasksPage)
  expect(page.text()).toContain('Overdue')
  expect(page.findAll('li button')).toHaveLength(0)

  request.mockRejectedValueOnce(httpError(404, { title: 'Not Found' }))
  const status = page.get<HTMLSelectElement>('li select')
  await status.setValue('done')
  await flushPromises()

  expect(request).toHaveBeenLastCalledWith('/api/tasks/t1/status', { method: 'PUT', body: { status: 'done' } })
  expect(status.element.value).toBe('todo')
  expect(page.get('[role=alert]').text()).toBe('Not Found')
})
