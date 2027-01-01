import type { H3Event } from 'h3'
import { createError, defineEventHandler, getRequestHeader, getRequestHost } from 'h3'

const SAFE_METHODS = ['GET', 'HEAD', 'OPTIONS']

/**
 * Stops other sites from submitting forms here, which SameSite cookies do not: signing someone in needs no cookie.
 * Requests with neither header do not come from a current browser, so they carry no victim's session.
 */
function isCrossSite(event: H3Event) {
  const site = getRequestHeader(event, 'sec-fetch-site')
  if (site) {
    return site !== 'same-origin' && site !== 'none'
  }
  // Browsers omit Sec-Fetch-Site on plain HTTP, except on localhost.
  const origin = getRequestHeader(event, 'origin')
  return origin !== undefined && (!URL.canParse(origin) || new URL(origin).host !== getRequestHost(event))
}

export default defineEventHandler((event) => {
  if (!SAFE_METHODS.includes(event.method) && isCrossSite(event)) {
    throw createError({ statusCode: 403, statusMessage: 'Cross-site request refused' })
  }
})
