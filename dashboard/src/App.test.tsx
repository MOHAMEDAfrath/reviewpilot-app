import { act, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, test, vi } from 'vitest'
import type { ReviewDetail, ReviewPage } from './api/types'
import App from './App'

// There is no API in tests, so replace fetch with a fake that returns this page.
const page: ReviewPage = {
  items: [{
    id: 7, owner: 'test-owner', repo: 'test-repo', pullRequestNumber: 42,
    headSha: 'a1b2c3d', model: 'test-model', createdAt: '2026-12-26T14:05:00Z',
    findingCount: 3, commentCount: 3, inputTokens: 100, outputTokens: 50, durationMs: 1000,
  }],
  page: 1,
  pageSize: 20,
  totalCount: 1,
  totalWithFindings: 1,
  totalFindings: 3,
}

afterEach(() => {
  vi.unstubAllGlobals()
  vi.useRealTimers()
})

function renderAt(url: string) {
  render(<MemoryRouter initialEntries={[url]}><App /></MemoryRouter>)
}

test('shows the reviews returned by the API', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json(page)))

  renderAt('/reviews')

  expect(screen.getByRole('link', { name: 'ReviewPilot' })).toBeInTheDocument()
  expect(await screen.findByRole('link', { name: 'test-owner/test-repo #42' })).toBeInTheDocument()
})

test('shows a loading message until the API answers', () => {
  // A promise that never finishes: the API hasn't answered yet.
  vi.stubGlobal('fetch', vi.fn(() => new Promise(() => {})))

  renderAt('/reviews')

  expect(screen.getByText('Loading reviews…')).toBeInTheDocument()
  expect(screen.queryByText('No reviews yet')).not.toBeInTheDocument()
})

test('explains a slow start on the list page', () => {
  vi.useFakeTimers()
  vi.stubGlobal('fetch', vi.fn(() => new Promise(() => {})))
  renderAt('/reviews')

  act(() => { vi.advanceTimersByTime(5000) })

  expect(screen.getByText(/server is waking up/)).toBeInTheDocument()
})

test('says so when there are no reviews', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({ ...page, items: [], totalCount: 0 })))

  renderAt('/reviews')

  expect(await screen.findByText('No reviews yet')).toBeInTheDocument()
  expect(screen.queryByText('Loading reviews…')).not.toBeInTheDocument()
})

test.each([
  ['does not answer', async () => { throw new TypeError('Failed to fetch') }],
  ['returns a 500', async () => new Response('{}', { status: 500 })],
])('shows an error when the API %s', async (_, fakeFetch) => {
  vi.stubGlobal('fetch', vi.fn(fakeFetch))

  renderAt('/reviews')

  expect(await screen.findByText('Reviews could not be loaded')).toBeInTheDocument()
  expect(screen.queryByText('No reviews yet')).not.toBeInTheDocument()
  expect(screen.queryByText('Loading reviews…')).not.toBeInTheDocument()
})

test('tries again when the button is clicked', async () => {
  let listCalls = 0
  const fakeFetch = vi.fn(async (url: string) => {
    if (url === '/api/me') return new Response(null, { status: 401 })
    listCalls++
    if (listCalls === 1) throw new TypeError('Failed to fetch') // asleep the first time
    return Response.json(page)                                  // awake the second time
  })
  vi.stubGlobal('fetch', fakeFetch)
  renderAt('/reviews')

  fireEvent.click(await screen.findByRole('button', { name: 'Try again' }))

  // Straight after the click: loading again, and the old error is gone.
  expect(screen.getByText('Loading reviews…')).toBeInTheDocument()
  expect(screen.queryByText('Reviews could not be loaded')).not.toBeInTheDocument()
  expect(await screen.findByRole('link', { name: 'test-owner/test-repo #42' })).toBeInTheDocument()
  expect(listCalls).toBe(2)
})

test('shows who is signed in at the top of the page', async () => {
  vi.stubGlobal('fetch', vi.fn(async (url: string) =>
    Response.json(url === '/api/me' ? { login: 'octocat' } : page)))

  renderAt('/reviews')

  expect(await screen.findByText('octocat')).toBeInTheDocument()
})

test('says so when signing in failed', () => {
  vi.stubGlobal('fetch', vi.fn(() => new Promise(() => {})))

  renderAt('/?signin=failed')

  expect(screen.getByRole('alert')).toHaveTextContent('Sign-in did not work')
})

const detail: ReviewDetail = {
  id: 7, owner: 'test-owner', repo: 'test-repo', pullRequestNumber: 42,
  pullRequestUrl: 'https://github.com/test-owner/test-repo/pull/42',
  headSha: 'a1b2c3d', model: 'test-model', promptVersion: 'v1',
  createdAt: '2026-12-26T14:05:00Z', summary: 'Adds a test class.',
  inputTokens: 100, outputTokens: 50, durationMs: 1000, findings: [], comments: [],
}

test('opens a review from the list', async () => {
  // Answer by URL: the list and the detail page call different endpoints.
  const fakeFetch = vi.fn(async (url: string) =>
    Response.json(url.endsWith('/api/reviews/7') ? detail : page))
  vi.stubGlobal('fetch', fakeFetch)
  renderAt('/reviews')

  fireEvent.click(await screen.findByRole('link', { name: 'test-owner/test-repo #42' }))

  expect(await screen.findByText('Adds a test class.')).toBeInTheDocument()
  expect(screen.getByRole('heading', { name: 'test-owner/test-repo #42' })).toBeInTheDocument()
})

test('shows an error when the review does not exist', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => new Response(null, { status: 404 })))

  renderAt('/reviews/99')

  expect(await screen.findByText('Review could not be loaded')).toBeInTheDocument()
})

test('shows a loading message until the review arrives', () => {
  vi.stubGlobal('fetch', vi.fn(() => new Promise(() => {})))

  renderAt('/reviews/7')

  expect(screen.getByText('Loading review…')).toBeInTheDocument()
})

test('shows every comment of a review', async () => {
  const comments = [
    { path: 'src/A.cs', line: 5, ruleId: 'CA2200', severity: 'Medium', body: 'First problem.', suggestion: 'throw;' },
    { path: 'src/B.cs', line: 9, ruleId: 'RP0001', severity: 'High', body: 'Second problem.', suggestion: null },
  ]
  const findings = comments.map(c => ({ path: c.path, line: c.line, ruleId: c.ruleId, severity: c.severity, message: 'm' }))
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({ ...detail, findings, comments })))

  renderAt('/reviews/7')

  expect(await screen.findByText('First problem.')).toBeInTheDocument()
  expect(screen.getByText('Second problem.')).toBeInTheDocument()
  // The findings list is on the page, and the link leads to a comment that exists.
  const href = screen.getByRole('link', { name: 'Line 9 RP0001 High' }).getAttribute('href')!
  expect(document.getElementById(decodeURIComponent(href.slice(1)))).toHaveTextContent('Second problem.')
  expect(screen.queryByText('No problems found')).not.toBeInTheDocument()
})

test('says so when a review has no findings', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json(detail)))

  renderAt('/reviews/7')

  expect(await screen.findByText('No problems found')).toBeInTheDocument()
})

test('does not say "no problems" when findings have no comments', async () => {
  const findings = [{ path: 'src/A.cs', line: 5, ruleId: 'CA2200', severity: 'Medium', message: 'm' }]
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({ ...detail, findings })))

  renderAt('/reviews/7')

  expect(await screen.findByText('Problems were found, but no comments were written')).toBeInTheDocument()
  expect(screen.queryByText('No problems found')).not.toBeInTheDocument()
})

test('starts on the login page when nobody is signed in', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => new Response(null, { status: 401 })))

  renderAt('/')

  expect(await screen.findByRole('link', { name: 'See the demo' })).toBeInTheDocument()
  // One sign-in link, not a second one in the top bar.
  expect(screen.getAllByRole('link', { name: 'Sign in with GitHub' })).toHaveLength(1)
})

test('shows the login page at once, even when the API is asleep', () => {
  vi.stubGlobal('fetch', vi.fn(() => new Promise(() => {})))

  renderAt('/')

  expect(screen.getByRole('link', { name: 'Sign in with GitHub' })).toBeInTheDocument()
})

test('goes straight to the reviews when already signed in', async () => {
  vi.stubGlobal('fetch', vi.fn(async (url: string) =>
    Response.json(url === '/api/me' ? { login: 'octocat' } : page)))

  renderAt('/')

  expect(await screen.findByRole('link', { name: 'test-owner/test-repo #42' })).toBeInTheDocument()
  expect(screen.getByText('octocat')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'See the demo' })).not.toBeInTheDocument()
})

test('tells visitors that the reviews are a demo', async () => {
  vi.stubGlobal('fetch', vi.fn(async (url: string) =>
    url === '/api/me' ? new Response(null, { status: 401 }) : Response.json(page)))

  renderAt('/reviews')

  expect(await screen.findByText(/This is a demo/)).toBeInTheDocument()
})

test('does not call your own reviews a demo', async () => {
  vi.stubGlobal('fetch', vi.fn(async (url: string) =>
    Response.json(url === '/api/me' ? { login: 'octocat' } : page)))

  renderAt('/reviews')

  expect(await screen.findByText('octocat')).toBeInTheDocument()
  expect(screen.queryByText(/This is a demo/)).not.toBeInTheDocument()
})
