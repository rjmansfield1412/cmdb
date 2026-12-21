import { vi } from 'vitest'
import type { User } from '../api/types'

export type FakeRequest = { method: string; path: string; query: URLSearchParams; body: unknown; params: Record<string, string> }

type FakeValue = Response | string | number | boolean | null | undefined | readonly unknown[] | { readonly [key: string]: unknown }

/** What a route answers: a JSON value (200, or 201 for POST), a Response, undefined (204), or a function of the request returning one. */
export type FakeAnswer = FakeValue | ((request: FakeRequest) => FakeValue | Promise<FakeValue>)

export const signedInUser: User = { id: '00000000-0000-0000-0000-0000000000aa', username: 'rob', displayName: 'rob' }

/** A problem-details answer, as the API sends for errors. */
export const problem = (status: number, detail: string, title = 'Error') =>
  new Response(JSON.stringify({ status, title, detail }), { status, headers: { 'Content-Type': 'application/problem+json' } })

export const noContent = () => new Response(null, { status: 204 })

/**
 * Replaces fetch with a fake API. Routes are "METHOD /path", where a path segment like ":id" matches anything.
 * "GET /api/session" answers with a signed-in user unless given. Unknown routes answer 501 and are listed in `unmatched`.
 */
export function fakeApi(routes: Record<string, FakeAnswer> = {}) {
  const all: Record<string, FakeAnswer> = { 'GET /api/session': signedInUser, ...routes }
  const calls: FakeRequest[] = []
  const unmatched: string[] = []

  const compiled = Object.entries(all).map(([key, answer]) => {
    const [method, pattern] = key.split(' ')
    const names: string[] = []
    const regex = new RegExp(
      '^' + pattern.replace(/:[a-zA-Z]+/g, (m) => (names.push(m.slice(1)), '([^/]+)')).replace(/\//g, '\\/') + '$',
    )
    return { method, regex, names, answer }
  })

  const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const url = new URL(typeof input === 'string' ? input : input instanceof URL ? input.href : input.url, 'http://localhost')
    const method = (init?.method ?? 'GET').toUpperCase()
    const body: unknown = typeof init?.body === 'string' ? JSON.parse(init.body) : undefined
    for (const route of compiled) {
      const match = route.method === method ? route.regex.exec(url.pathname) : null
      if (!match) continue
      const params = Object.fromEntries(route.names.map((n, i) => [n, decodeURIComponent(match[i + 1])]))
      const request: FakeRequest = { method, path: url.pathname, query: url.searchParams, body, params }
      calls.push(request)
      const value = typeof route.answer === 'function' ? (route.answer as (r: FakeRequest) => unknown)(request) : route.answer
      const resolved = await value
      if (resolved instanceof Response) return resolved.clone()
      if (resolved === undefined) return noContent()
      return new Response(JSON.stringify(resolved), { status: method === 'POST' ? 201 : 200, headers: { 'Content-Type': 'application/json' } })
    }
    unmatched.push(`${method} ${url.pathname}${url.search}`)
    return problem(501, `No fake route for ${method} ${url.pathname}`)
  })

  return {
    calls,
    unmatched,
    fetchMock,
    /** The calls made to one route, such as "PUT /api/zones/:id". */
    callsTo(key: string) {
      const [method, pattern] = key.split(' ')
      const regex = new RegExp('^' + pattern.replace(/:[a-zA-Z]+/g, '[^/]+').replace(/\//g, '\\/') + '$')
      return calls.filter((c) => c.method === method && regex.test(c.path))
    },
  }
}
