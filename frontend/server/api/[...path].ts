import { defineEventHandler, proxyRequest } from 'h3'
import { apiHeaders, endSession } from '../utils/session'

export default defineEventHandler(event =>
  proxyRequest(event, `${useRuntimeConfig(event).apiBase}${event.path}`, {
    headers: apiHeaders(event),
    onResponse: (_, response) => {
      if (response.status === 401) {
        endSession(event)
      }
    },
  }),
)
