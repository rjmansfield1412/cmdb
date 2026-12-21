import { FluentProvider, makeStyles, webDarkTheme, webLightTheme } from '@fluentui/react-components'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { useSignOutOnUnauthorized } from './session'
import { usePrefersDark } from './usePrefersDark'

const useStyles = makeStyles({ root: { minHeight: '100vh' } })

function SessionWatcher() {
  useSignOutOnUnauthorized()
  return null
}

export function Providers({ queryClient, children }: { queryClient: QueryClient; children: ReactNode }) {
  const dark = usePrefersDark()
  const styles = useStyles()
  return (
    <QueryClientProvider client={queryClient}>
      <FluentProvider theme={dark ? webDarkTheme : webLightTheme} className={styles.root} data-theme={dark ? 'dark' : 'light'}>
        <SessionWatcher />
        {children}
      </FluentProvider>
    </QueryClientProvider>
  )
}
