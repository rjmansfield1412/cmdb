import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import { AppRoutes } from './app/AppRoutes'
import { Providers } from './app/Providers'
import { createQueryClient } from './app/queryClient'
import { ApiError } from './api/client'
import './index.css'

const queryClient = createQueryClient({
  queries: {
    staleTime: 30_000,
    // A 4xx answer won't change on retry; only retry network trouble and server errors, once.
    retry: (failures, error) => failures < 1 && !(error instanceof ApiError && error.status < 500),
  },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <BrowserRouter>
      <Providers queryClient={queryClient}>
        <AppRoutes />
      </Providers>
    </BrowserRouter>
  </StrictMode>,
)
