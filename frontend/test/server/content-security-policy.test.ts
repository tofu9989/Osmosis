import { afterAll, expect, it, vi } from 'vitest'

interface Html { head: string[], bodyPrepend: string[], body: string[], bodyAppend: string[] }

const setResponseHeader = vi.fn()
vi.stubGlobal('defineNitroPlugin', (plugin: unknown) => plugin)
vi.stubGlobal('setResponseHeader', setResponseHeader)
afterAll(() => vi.unstubAllGlobals())

it('allows the scripts Nuxt adds but not one injected into the page', async () => {
  let render!: (html: Html, context: { event: object }) => void
  const plugin = (await import('../../server/plugins/content-security-policy')).default as unknown as (app: object) => void
  plugin({ hooks: { hook: (_: string, handler: typeof render) => render = handler } })
  const page = (): Html => ({
    head: ['<script>a</script><script type="module" src="/a.js"></script>'],
    bodyPrepend: [],
    body: ['<script>injected</script>'],
    bodyAppend: ['<script>b</script>'],
  })
  const [first, second] = [page(), page()]

  render(first, { event: {} })
  render(second, { event: {} })

  const [policy, nextPolicy] = setResponseHeader.mock.calls.map(call => call[2] as string)
  const nonce = policy!.match(/'nonce-([^']+)'/)![1]
  expect(first.head[0]).toBe(`<script nonce="${nonce}">a</script><script nonce="${nonce}" type="module" src="/a.js"></script>`)
  expect(first.bodyAppend[0]).toBe(`<script nonce="${nonce}">b</script>`)
  expect(first.body[0]).toBe('<script>injected</script>')
  expect(nextPolicy).not.toBe(policy)
})
