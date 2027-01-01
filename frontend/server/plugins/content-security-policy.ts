import { randomBytes } from 'node:crypto'

/** Lets a page run only its own scripts. Development is left out because Vite and the devtools inject theirs. */
export default defineNitroPlugin((nitroApp) => {
  if (import.meta.dev) {
    return
  }

  nitroApp.hooks.hook('render:html', (html, { event }) => {
    const nonce = randomBytes(16).toString('base64')
    const allow = (chunks: string[]) => chunks.map(chunk => chunk.replace(/<script(?=[\s>])/g, `<script nonce="${nonce}"`))

    // The rendered page itself (html.body) is skipped, so a script injected there stays blocked.
    html.head = allow(html.head)
    html.bodyPrepend = allow(html.bodyPrepend)
    html.bodyAppend = allow(html.bodyAppend)

    setResponseHeader(event, 'content-security-policy', [
      'default-src \'self\'',
      `script-src 'self' 'nonce-${nonce}'`,
      'style-src \'self\' \'unsafe-inline\'',
      'img-src \'self\' data:',
      'object-src \'none\'',
      'base-uri \'none\'',
      'form-action \'self\'',
      'frame-ancestors \'none\'',
    ].join('; '))
  })
})
