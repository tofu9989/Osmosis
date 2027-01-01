import type { AddressInfo } from 'node:net'
import { createServer, request, type IncomingHttpHeaders, type Server } from 'node:http'
import { createApp, createRouter, toNodeListener } from 'h3'
import { afterAll, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'

const user = { id: '1', email: 'admin@test.local' }
let upstream: Server
let bff: Server
let baseUrl: string
let received: { url?: string, headers: IncomingHttpHeaders }
let reply: { status: number, body: unknown }

const listen = (server: Server) => new Promise<string>((resolve) => {
  server.listen(0, '127.0.0.1', () => resolve(`http://127.0.0.1:${(server.address() as AddressInfo).port}`))
})

beforeAll(async () => {
  upstream = createServer((req, res) => {
    received = { url: req.url, headers: req.headers }
    res.writeHead(reply.status, { 'content-type': 'application/json' }).end(JSON.stringify(reply.body))
  })
  const apiBase = await listen(upstream)
  vi.stubGlobal('useRuntimeConfig', () => ({ apiBase }))

  const router = createRouter()
    .post('/api/auth/login', (await import('../../server/api/auth/login.post')).default)
    .post('/api/auth/change-password', (await import('../../server/api/auth/change-password.post')).default)
    .post('/api/auth/logout', (await import('../../server/api/auth/logout.post')).default)
    .use('/api/**', (await import('../../server/api/[...path]')).default)
  const sameOrigin = (await import('../../server/middleware/same-origin')).default
  bff = createServer(toNodeListener(createApp().use(sameOrigin).use(router)))
  baseUrl = await listen(bff)
})

afterAll(() => {
  upstream.close()
  bff.close()
  vi.unstubAllGlobals()
})

beforeEach(() => {
  reply = { status: 200, body: {} }
})

const login = () => fetch(`${baseUrl}/api/auth/login`, {
  method: 'POST',
  headers: { 'content-type': 'application/json' },
  body: JSON.stringify({ email: user.email, password: 'secret' }),
})

describe('login', () => {
  it('keeps the token in an HttpOnly cookie and out of the response body', async () => {
    reply.body = { accessToken: 'jwt-value', expiresAt: '2099-01-01T00:00:00Z', user }

    const response = await login()

    expect(await response.json()).toEqual(user)
    const cookie = response.headers.get('set-cookie')
    expect(cookie).toContain('osmosis_token=jwt-value')
    expect(cookie).toContain('HttpOnly')
    expect(cookie).toContain('SameSite=Lax')
  })

  it('passes API errors through without creating a session', async () => {
    reply = { status: 401, body: { title: 'Invalid email or password.' } }

    const response = await login()

    expect(response.status).toBe(401)
    expect(await response.json()).toEqual(reply.body)
    expect(response.headers.get('set-cookie')).toBeNull()
  })
})

describe('requests from other sites', () => {
  // node:http, because fetch may set or drop these headers itself.
  const send = (headers: Record<string, string>, method = 'POST') => new Promise<number>((resolve, reject) => {
    request(`${baseUrl}/api/auth/login`, { method, headers: { 'content-type': 'application/json', ...headers } }, (res) => {
      res.resume()
      resolve(res.statusCode!)
    }).on('error', reject).end(method === 'POST' ? '{}' : undefined)
  })

  beforeEach(() => {
    reply.body = { accessToken: 'jwt-value', expiresAt: '2099-01-01T00:00:00Z', user }
  })

  it.each([
    { 'sec-fetch-site': 'cross-site' },
    { 'sec-fetch-site': 'same-site' },
    { origin: 'https://evil.example' },
    { origin: 'null' },
  ])('refuses %o', async (headers) => {
    expect(await send(headers)).toBe(403)
  })

  it('accepts the site itself, even behind a proxy that changes the host', async () => {
    expect(await send({ origin: baseUrl })).toBe(200)
    expect(await send({ 'sec-fetch-site': 'same-origin', 'origin': 'https://osmosis.example' })).toBe(200)
  })

  it('still lets other sites link here', async () => {
    expect(await send({ 'sec-fetch-site': 'cross-site' }, 'GET')).not.toBe(403)
  })

  it('refuses to sign in from a form post', async () => {
    const response = await fetch(`${baseUrl}/api/auth/login`, {
      method: 'POST',
      body: new URLSearchParams({ email: user.email, password: 'secret' }),
    })

    expect(response.status).toBe(415)
    expect(response.headers.get('set-cookie')).toBeNull()
  })
})

describe('change password', () => {
  const change = () => fetch(`${baseUrl}/api/auth/change-password`, {
    method: 'POST',
    headers: { 'cookie': 'osmosis_token=old', 'content-type': 'application/json' },
    body: '{}',
  })

  it('swaps the session token without exposing it', async () => {
    reply.body = { accessToken: 'new-jwt', expiresAt: '2099-01-01T00:00:00Z', user }

    const response = await change()

    expect(received.headers.authorization).toBe('Bearer old')
    expect(await response.json()).toEqual(user)
    expect(response.headers.get('set-cookie')).toContain('osmosis_token=new-jwt')
  })

  it('keeps the session when the current password is wrong', async () => {
    reply.status = 400

    const response = await change()

    expect(response.status).toBe(400)
    expect(response.headers.get('set-cookie')).toBeNull()
  })
})

describe('proxy', () => {
  it('turns the cookie into a bearer token and ignores client-supplied identity headers', async () => {
    await fetch(`${baseUrl}/api/users?page=2`, {
      headers: { 'cookie': 'osmosis_token=jwt-value', 'authorization': 'Bearer other', 'x-forwarded-for': '6.6.6.6' },
    })

    expect(received.url).toBe('/api/users?page=2')
    expect(received.headers.authorization).toBe('Bearer jwt-value')
    expect(received.headers.cookie).toBeFalsy()
    expect(received.headers['x-forwarded-for']).toBe('127.0.0.1')
  })

  it('clears the session when the API rejects the token', async () => {
    reply.status = 401

    const response = await fetch(`${baseUrl}/api/auth/me`, { headers: { cookie: 'osmosis_token=stale' } })

    expect(response.status).toBe(401)
    expect(response.headers.get('set-cookie')).toContain('osmosis_token=; Max-Age=0')
  })
})

it('logout clears the session', async () => {
  const response = await fetch(`${baseUrl}/api/auth/logout`, { method: 'POST' })

  expect(response.status).toBe(204)
  expect(response.headers.get('set-cookie')).toContain('osmosis_token=; Max-Age=0')
})
