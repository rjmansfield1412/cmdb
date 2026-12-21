import { useLocation } from 'react-router'

/** Shows the in-app address so tests can check where navigation went. */
export function LocationProbe() {
  const location = useLocation()
  return <output data-testid="location">{location.pathname + location.search}</output>
}
