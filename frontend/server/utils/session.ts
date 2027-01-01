import type { LoginResponse } from '#shared/types/api'
import type { H3Event } from 'h3'
import { createError, deleteCookie, getCookie, getRequestHeader, getRequestIP, readBody, setCookie, setResponseStatus } from 'h3'

const COOKIE = 'osmosis_token'
const cookieOptions = {
  httpOnly: true,
  sameSite: 'lax',
  secure: process.env.NODE_ENV === 'production',
  path: '/',
} as const

export function startSession(event: H3Event, token: string, expiresAt: string) {
  setCookie(event, COOKIE, token, { ...cookieOptions, expires: new Date(expiresAt) })
}

export function endSession(event: H3Event) {
  deleteCookie(event, COOKIE, cookieOptions)
}

/** Headers for the API. The browser's own cookie and forwarding headers are never trusted or passed on. */
export function apiHeaders(event: H3Event): Record<string, string> {
  const token = getCookie(event, COOKIE)
  return {
    'cookie': '',
    'authorization': token ? `Bearer ${token}` : '',
    'x-forwarded-for': getRequestIP(event) ?? '',
  }
}

/**
 * Posts the request body to an API endpoint that issues a token. The token stays in an HttpOnly cookie;
 * page scripts only ever see the user.
 */
export async function requestSession(event: H3Event, path: string) {
  // HTML forms cannot send JSON, so this also keeps other sites from posting here.
  const contentType = getRequestHeader(event, 'content-type')?.split(';')[0]?.trim().toLowerCase()
  if (contentType !== 'application/json') {
    throw createError({ statusCode: 415, statusMessage: 'Expected application/json' })
  }

  const response = await fetch(`${useRuntimeConfig(event).apiBase}${path}`, {
    method: 'POST',
    headers: { ...apiHeaders(event), 'content-type': 'application/json' },
    body: JSON.stringify((await readBody(event)) ?? {}),
  }).catch(() => {
    throw createError({ statusCode: 502, statusMessage: 'API unavailable' })
  })

  if (!response.ok) {
    setResponseStatus(event, response.status)
    return response.json().catch(() => ({}))
  }

  const { accessToken, expiresAt, user } = (await response.json()) as LoginResponse
  startSession(event, accessToken, expiresAt)
  return user
}
