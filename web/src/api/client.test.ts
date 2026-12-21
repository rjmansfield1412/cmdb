import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, errorMessage, onUnauthorized, request, toQueryString } from './client'

const respond = (status: number, body?: unknown) =>
  vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(body === undefined ? null : JSON.stringify(body), { status }))

describe('API client', () => {
  afterEach(() => vi.restoreAllMocks())

  it('sends JSON and returns the parsed answer', async () => {
    const fetchMock = respond(200, { id: '1', name: 'US-East' })

    expect(await request('POST', '/api/zones', { name: 'US-East' })).toEqual({ id: '1', name: 'US-East' })
    const [, init] = fetchMock.mock.calls[0]
    expect(init).toMatchObject({ method: 'POST', credentials: 'same-origin', body: '{"name":"US-East"}' })
    expect(init?.headers).toMatchObject({ 'Content-Type': 'application/json' })
  })

  it('returns nothing for 204', async () => {
    respond(204)
    expect(await request('DELETE', '/api/zones/1')).toBeUndefined()
  })

  it('turns problem details into an ApiError with the detail as its message', async () => {
    respond(409, { title: 'Conflict', detail: "The name 'US-East' is already taken.", status: 409 })

    const error = await request('POST', '/api/zones', {}).catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({ status: 409, title: 'Conflict', message: "The name 'US-East' is already taken.", isConflict: true })
  })

  it('uses the first field error when the API could not read the input', async () => {
    respond(400, { title: 'One or more validation errors occurred.', errors: { environment: ['The value "Moon" is not valid.'] } })

    const error = (await request('POST', '/api/virtual-machines', {}).catch((e: unknown) => e)) as ApiError
    expect(error.message).toBe('The value "Moon" is not valid.')
    expect(error.fieldErrors).toEqual({ environment: ['The value "Moon" is not valid.'] })
  })

  it('tells listeners about a 401, and stops when asked', async () => {
    const listener = vi.fn()
    const stop = onUnauthorized(listener)
    respond(401, { title: 'Not signed in' })
    await request('GET', '/api/zones').catch(() => undefined)
    stop()
    await request('GET', '/api/zones').catch(() => undefined)

    expect(listener).toHaveBeenCalledTimes(1)
  })

  it('explains network failures and unknown errors in plain words', () => {
    expect(errorMessage(new TypeError('Failed to fetch'))).toMatch(/could not be reached/)
    expect(errorMessage('boom')).toBe('Something went wrong. Try again.')
  })

  it('builds query strings, repeating lists and leaving out empty values', () => {
    expect(toQueryString({ q: 'redis prod', versionsOf: ['a', 'b'], zone: undefined, page: 2, empty: '' })).toBe('?q=redis+prod&versionsOf=a&versionsOf=b&page=2')
    expect(toQueryString({})).toBe('')
  })
})
