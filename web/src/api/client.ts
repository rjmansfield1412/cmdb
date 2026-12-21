/** An error answer from the API, read from its problem details. */
export class ApiError extends Error {
  readonly status: number
  readonly title: string
  /** Field errors from input the API could not read, keyed by field name. */
  readonly fieldErrors: Record<string, string[]>

  constructor(status: number, title: string, detail: string | undefined, fieldErrors: Record<string, string[]> = {}) {
    super(detail ?? (Object.values(fieldErrors).flat()[0] || title))
    this.name = 'ApiError'
    this.status = status
    this.title = title
    this.fieldErrors = fieldErrors
  }

  get isConflict(): boolean {
    return this.status === 409
  }

  get isNotFound(): boolean {
    return this.status === 404
  }
}

type ProblemDetails = { title?: string; detail?: string; errors?: Record<string, string[]> }

const unauthorizedListeners = new Set<() => void>()

/** Calls the listener whenever the API answers 401 (not signed in). Returns a function that stops listening. */
export function onUnauthorized(listener: () => void): () => void {
  unauthorizedListeners.add(listener)
  return () => {
    unauthorizedListeners.delete(listener)
  }
}

type QueryValue = string | number | boolean | null | undefined
export type Query = Record<string, QueryValue | readonly QueryValue[]>

/** Builds a query string, repeating a key for each value of a list and leaving out empty values. */
export function toQueryString(query: Query): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) {
    const values: readonly QueryValue[] = Array.isArray(value) ? value : [value as QueryValue]
    for (const v of values) {
      if (v !== undefined && v !== null && v !== '') params.append(key, String(v))
    }
  }
  const text = params.toString()
  return text ? `?${text}` : ''
}

async function readProblem(response: Response): Promise<ProblemDetails> {
  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return {}
  }
}

/** Sends a request to the API and returns its JSON answer, or throws an {@link ApiError}. */
export async function request<T>(method: string, url: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const response = await fetch(url, {
    method,
    signal,
    credentials: 'same-origin',
    headers: body === undefined ? { Accept: 'application/json' } : { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  if (!response.ok) {
    const problem = await readProblem(response)
    if (response.status === 401) unauthorizedListeners.forEach((listener) => listener())
    throw new ApiError(response.status, problem.title ?? response.statusText, problem.detail, problem.errors)
  }

  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

/** A message to show a person for any error. */
export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message
  if (error instanceof TypeError) return 'The CMDB server could not be reached. Check your connection and try again.'
  return 'Something went wrong. Try again.'
}
