import type { H3Event } from 'h3'
import { deleteCookie, getCookie, getRequestIP, setCookie } from 'h3'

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
