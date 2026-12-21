import { request } from './client'
import type { User } from './types'

/** Signs in with a username only. The password never leaves the browser. */
export const signIn = (username: string) => request<User>('POST', '/api/session', { username })

export const getSession = (signal?: AbortSignal) => request<User>('GET', '/api/session', undefined, signal)

export const signOut = () => request<void>('DELETE', '/api/session')
