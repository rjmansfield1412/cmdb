import { useEffect } from 'react'
import { useLocation, useNavigate } from 'react-router'

/** Shows the in-app address so tests can check where navigation went, and moves through the history when `renderApp`'s `go` asks. */
export function LocationProbe() {
  const location = useLocation()
  const navigate = useNavigate()
  useEffect(() => {
    const move = (event: Event) => void navigate((event as CustomEvent<number>).detail)
    window.addEventListener('test:go', move)
    return () => window.removeEventListener('test:go', move)
  }, [navigate])
  return <output data-testid="location">{location.pathname + location.search}</output>
}
