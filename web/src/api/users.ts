import { request } from './client'
import type { User } from './types'

export const listUsers = (signal?: AbortSignal) => request<User[]>('GET', '/api/users', undefined, signal)
