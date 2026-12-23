import { FluentProvider, webDarkTheme, webLightTheme } from '@fluentui/react-components'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { useSignOutOnUnauthorized } from './session'
import { usePrefersDark } from './usePrefersDark'

// Inline, not a class: Fluent copies this element's classes to every portal, and a full-height portal (such as the list
// under a picker) would cover the whole page.
const fullHeight = { minHeight: '100vh' }

function SessionWatcher() {
  useSignOutOnUnauthorized()
  return null
}

export function Providers({ queryClient, children }: { queryClient: QueryClient; children: ReactNode }) {
  const dark = usePrefersDark()
  return (
    <QueryClientProvider client={queryClient}>
      <FluentProvider theme={dark ? webDarkTheme : webLightTheme} style={fullHeight} data-theme={dark ? 'dark' : 'light'}>
        <SessionWatcher />
        {children}
      </FluentProvider>
    </QueryClientProvider>
  )
}
