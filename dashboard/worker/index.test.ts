// @vitest-environment node
import { afterEach, expect, test, vi } from 'vitest'
import worker from './index.ts'

const env = { API_URL: 'https://api.example' }

function fakeApi(response: Response) {
  const fake = vi.fn(async (_request: Request, _options?: RequestInit) => response)
  vi.stubGlobal('fetch', fake)
  return fake
}

afterEach(() => vi.unstubAllGlobals())

test('passes the path, query, method and cookie on to the API', async () => {
  const api = fakeApi(Response.json({ ok: true }))

  const response = await worker.fetch(new Request('https://dashboard.example/api/reviews?page=2', {
    method: 'POST', headers: { Cookie: 'session=abc' },
  }), env)

  const sent = api.mock.calls[0][0]
  expect(sent.url).toBe('https://api.example/api/reviews?page=2')
  expect(sent.method).toBe('POST')
  expect(sent.headers.get('Cookie')).toBe('session=abc')
  expect(await response.json()).toEqual({ ok: true })
})

test('hands redirects and cookies to the browser', async () => {
  const api = fakeApi(new Response(null, {
    status: 302, headers: { Location: 'https://github.com/login', 'Set-Cookie': 'a=b' },
  }))

  const response = await worker.fetch(new Request('https://dashboard.example/api/auth/login'), env)

  expect(api.mock.calls[0][1]).toEqual({ redirect: 'manual' })
  expect(response.status).toBe(302)
  expect(response.headers.get('Location')).toBe('https://github.com/login')
  expect(response.headers.get('Set-Cookie')).toBe('a=b')
})

test.each(['/webhooks/github', '/health', '/api/../webhooks/github', '/api/%2e%2e/webhooks/github'])(
  'never passes on %s', async path => {
    const api = fakeApi(new Response())

    const response = await worker.fetch(new Request(`https://dashboard.example${path}`), env)

    expect(response.status).toBe(404)
    expect(api).not.toHaveBeenCalled()
  })
