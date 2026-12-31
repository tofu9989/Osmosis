import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import ApprovalsPage from '~/pages/approvals.vue'
import { makeUser, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

const approval: Approval = {
  id: 'a1',
  type: 'expense',
  status: 'pending',
  requesterName: 'Jane',
  startDate: null,
  endDate: null,
  amount: 1250.5,
  reason: 'Taxi',
  createdAt: '2026-01-01T00:00:00Z',
  deciderName: null,
  decidedAt: null,
  decisionNote: null,
}

let canReview = false
let page: Awaited<ReturnType<typeof mountSuspended>>

// A page left mounted would share its list, and that list's filters, with the next test.
afterEach(() => page.unmount())

beforeEach(() => {
  request.mockReset()
  request.mockImplementation(async (url: string) => url.endsWith('/summary')
    ? { canReview, pending: 1 }
    : { items: [approval], total: 1, page: 1, pageSize: 20 })
  resetStores()
  const auth = useAuthStore()
  auth.user = makeUser()
  auth.ready = true
})

it('offers only cancelling on your own requests', async () => {
  canReview = false
  page = await mountSuspended(ApprovalsPage)

  expect(page.get('li').text()).toContain('1,250.50')
  expect(page.findAll('li button').map(button => button.text())).toEqual(['Cancel request'])
  expect(page.text()).not.toContain('Team requests')
})

it('lets a reviewer reject with a reason', async () => {
  canReview = true
  page = await mountSuspended(ApprovalsPage)
  await page.findAll('button').find(button => button.text() === 'Team requests (1)')!.trigger('click')
  await vi.waitFor(() => expect(request).toHaveBeenCalledWith('/api/approvals', { query: { box: 'team', page: 1, pageSize: 20 } }))
  await flushPromises()

  await page.findAll('li button').find(button => button.text() === 'Reject')!.trigger('click')
  await page.get('#decision-note').setValue('No receipt')
  await page.get('dialog form').trigger('submit')
  await flushPromises()

  expect(request).toHaveBeenCalledWith('/api/approvals/a1/decision', { method: 'POST', body: { approve: false, note: 'No receipt' } })
  expect(page.find('dialog').exists()).toBe(false)
})
