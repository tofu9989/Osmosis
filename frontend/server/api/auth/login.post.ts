import type { LoginResponse } from '#shared/types/api'
import { createError, defineEventHandler, readBody, setResponseStatus } from 'h3'
import { apiHeaders, startSession } from '../../utils/session'

export default defineEventHandler(async (event) => {
  const response = await fetch(`${useRuntimeConfig(event).apiBase}/api/auth/login`, {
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

  // The token stays in an HttpOnly cookie; page scripts only ever see the user.
  const { accessToken, expiresAt, user } = (await response.json()) as LoginResponse
  startSession(event, accessToken, expiresAt)
  return user
})
