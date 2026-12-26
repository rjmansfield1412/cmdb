import { act, render, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { expect } from 'vitest'
import { AppRoutes } from '../app/AppRoutes'
import { Providers } from '../app/Providers'
import { createQueryClient } from '../app/queryClient'
import { LocationProbe } from './LocationProbe'

/** Renders the whole app at an address (or a history of addresses, ending at the current one), with a fresh cache and no retries. */
export function renderApp(path: string | string[] = '/') {
  const entries = Array.isArray(path) ? path : [path]
  const queryClient = createQueryClient({ queries: { retry: false, gcTime: Infinity }, mutations: { retry: false } })
  const user = userEvent.setup()
  const result = render(
    <MemoryRouter initialEntries={entries} initialIndex={entries.length - 1}>
      <Providers queryClient={queryClient}>
        <AppRoutes />
        <LocationProbe />
      </Providers>
    </MemoryRouter>,
  )
  return { ...result, user, queryClient }
}

/** The current in-app address (path and query). */
export const currentLocation = () => document.querySelector('[data-testid="location"]')?.textContent ?? ''

/** Presses the browser's Back (-1) or Forward (1) button. */
export const go = (delta: number) => act(() => window.dispatchEvent(new CustomEvent('test:go', { detail: delta })))

/** Waits until a dialog is open and Fluent has hidden the page behind it from screen readers, which it does a moment later. */
export const hiddenBehindDialog = () =>
  waitFor(() => expect(document.querySelector('body > [aria-hidden="true"]:not([data-tabster-dummy])')).not.toBeNull())

/** Waits until no dialog is left, and the page behind it is visible to screen readers again. */
export const dialogGone = () =>
  waitFor(() => expect(document.querySelector('.fui-DialogSurface, body > [aria-hidden="true"]:not([data-tabster-dummy])')).toBeNull())
