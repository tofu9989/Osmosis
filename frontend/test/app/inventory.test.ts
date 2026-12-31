import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import ProductPage from '~/pages/inventory/[id].vue'
import { httpError, makeUser, resetStores } from './fixtures'

const { request } = vi.hoisted(() => ({ request: vi.fn() }))
mockNuxtImport('useRequestFetch', () => () => request)

const product: Product = { id: 'p1', sku: 'PEN-1', name: 'Pen', unit: 'pcs', quantity: 5, minimumQuantity: 1, isLow: false }
let quantity = 5
let page: Awaited<ReturnType<typeof mountSuspended>>

beforeEach(async () => {
  quantity = 5
  request.mockReset()
  request.mockImplementation(async (url: string) => url.endsWith('/movements')
    ? { items: [], total: 0, page: 1, pageSize: 20 }
    : { ...product, quantity })
  resetStores()
  const auth = useAuthStore()
  auth.user = makeUser({ role: { id: 'r1', name: 'Keeper', permissions: ['inventory.view', 'inventory.manage'] } })
  auth.ready = true
  page = await mountSuspended(ProductPage, { route: '/inventory/p1' })
})

afterEach(() => page.unmount())

async function issue(count: number) {
  await page.get('#move-direction').setValue('out')
  await page.get('#move-quantity').setValue(count)
  await page.get('form').trigger('submit')
  await flushPromises()
}

it('sends issued stock as a negative change and shows the new quantity', async () => {
  quantity = 3
  await issue(2)

  expect(request).toHaveBeenCalledWith('/api/products/p1/movements', { method: 'POST', body: { change: -2, note: '' } })
  expect(page.get('[data-testid=quantity]').text()).toBe('3 pcs')
  expect(page.get<HTMLInputElement>('#move-quantity').element.value).toBe('')
})

it('keeps the form and explains when there is not enough stock', async () => {
  request.mockRejectedValueOnce(httpError(409, { title: 'There is not enough stock.' }))
  await issue(9)

  expect(page.get('[role=alert]').text()).toBe('There is not enough stock.')
  expect(page.get<HTMLInputElement>('#move-quantity').element.value).toBe('9')
})
