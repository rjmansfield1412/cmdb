import { Navigate, Outlet, useLocation } from 'react-router'
import { DataState } from '../components/DataState'
import { useSession } from './session'

/** Shows the page only to a signed-in user; anyone else goes to the sign-in page and comes back afterwards. */
export function RequireSignIn() {
  const session = useSession()
  const location = useLocation()

  if (session.data === null) {
    const returnTo = location.pathname + location.search
    return <Navigate to={`/sign-in?returnTo=${encodeURIComponent(returnTo)}`} replace />
  }

  return (
    <DataState query={session} loadingLabel="Checking sign-in…">
      {() => <Outlet />}
    </DataState>
  )
}
