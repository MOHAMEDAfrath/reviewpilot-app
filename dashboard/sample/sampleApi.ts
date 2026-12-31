import type { Plugin } from 'vite'
import type { ReviewDetail, ReviewPage, ReviewSummary } from '../src/api/types.ts'
import { sampleReviews } from './reviews.ts'

function toSummary(r: ReviewDetail): ReviewSummary {
  return {
    id: r.id, owner: r.owner, repo: r.repo, pullRequestNumber: r.pullRequestNumber,
    headSha: r.headSha, model: r.model, createdAt: r.createdAt,
    findingCount: r.findings.length, commentCount: r.comments.length,
    inputTokens: r.inputTokens, outputTokens: r.outputTokens, durationMs: r.durationMs,
    fixes: r.fixes,
  }
}

/** What the real API would answer for this URL, or null for a 404. */
export function answer(url: string): ReviewPage | ReviewDetail | null {
  const { pathname, searchParams } = new URL(url, 'http://localhost')
  if (pathname === '/api/reviews') {
    const page = Number(searchParams.get('page') ?? 1)
    const pageSize = Number(searchParams.get('pageSize') ?? 20)
    const start = (page - 1) * pageSize
    return {
      items: sampleReviews.slice(start, start + pageSize).map(toSummary),
      page, pageSize, totalCount: sampleReviews.length,
      totalWithFindings: sampleReviews.filter(r => r.findings.length > 0).length,
      totalFindings: sampleReviews.reduce((sum, r) => sum + r.findings.length, 0),
    }
  }
  const id = /^\/api\/reviews\/(\d+)$/.exec(pathname)?.[1]
  return sampleReviews.find(r => r.id === Number(id)) ?? null
}

/** Makes the dev server answer /api itself. Used only by `npm run dev:sample`. */
export function sampleApi(): Plugin {
  return {
    name: 'sample-api',
    apply: 'serve', // never in a build
    configureServer(server) {
      let signedIn = false // a pretend sign-in, so both versions of the page can be tried
      server.middlewares.use((request, response, next) => {
        if (!request.url?.startsWith('/api/')) return next()
        if (request.url === '/api/auth/login') {
          signedIn = true
          response.writeHead(302, { Location: '/reviews' })
          return response.end()
        }
        if (request.url === '/api/auth/logout') {
          signedIn = false
          response.statusCode = 204
          return response.end()
        }
        if (request.url === '/api/me') {
          response.writeHead(signedIn ? 200 : 401, { 'Content-Type': 'application/json' })
          return response.end(JSON.stringify(signedIn ? { login: 'octo' } : null))
        }
        const body = answer(request.url)
        response.statusCode = body ? 200 : 404
        response.setHeader('Content-Type', 'application/json')
        response.end(JSON.stringify(body))
      })
    },
  }
}
