import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { ApiError, onUnauthorized } from '../api/client'
import * as session from '../api/session'
import type { User } from '../api/types'

const sessionKey = ['session'] as const

/** The signed-in user: undefined while checking, null when signed out. */
export function useSession() {
  const query = useQuery({
    queryKey: sessionKey,
    queryFn: async ({ signal }): Promise<User | null> => {
      try {
        return await session.getSession(signal)
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null
        throw error
      }
    },
    staleTime: Infinity,
  })
  return query
}

/** Treats any 401 from the API as signed out, so the app shows the sign-in page. */
export function useSignOutOnUnauthorized() {
  const queryClient = useQueryClient()
  useEffect(
    () =>
      onUnauthorized(() => {
        if (queryClient.getQueryData(sessionKey)) queryClient.setQueryData(sessionKey, null)
      }),
    [queryClient],
  )
}

export function useSignIn() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (username: string) => session.signIn(username),
    onSuccess: (user) => queryClient.setQueryData(sessionKey, user),
  })
}

export function useSignOut() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => session.signOut(),
    onSettled: () => {
      queryClient.clear()
      queryClient.setQueryData(sessionKey, null)
    },
  })
}
