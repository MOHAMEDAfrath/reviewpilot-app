type Env = { API_URL: string }

/**
 * Passes /api requests on to the API. The browser then sees one address for the dashboard and
 * the API, so it accepts the sign-in cookie.
 */
export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const { pathname, search } = new URL(request.url)

    // Only the dashboard's API: the webhook must stay out of reach from here.
    if (!pathname.startsWith('/api/')) return new Response('Not found', { status: 404 })

    const target = new URL(env.API_URL)
    target.pathname = pathname
    target.search = search

    // "manual": hand redirects to the browser (sign-in needs that) instead of following them here.
    return fetch(new Request(target, request), { redirect: 'manual' })
  },
}
