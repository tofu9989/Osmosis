import { defineEventHandler, getResponseStatus } from 'h3'
import { endSession, requestSession } from '../../utils/session'

export default defineEventHandler(async (event) => {
  const body = await requestSession(event, '/api/auth/change-password')
  if (getResponseStatus(event) === 401) {
    endSession(event)
  }
  return body
})
