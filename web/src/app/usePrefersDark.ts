import { useEffect, useState } from 'react'

const darkQuery = '(prefers-color-scheme: dark)'

/** Follows the computer's light or dark setting, including changes while the app is open. */
export function usePrefersDark(): boolean {
  const [dark, setDark] = useState(() => window.matchMedia(darkQuery).matches)
  useEffect(() => {
    const media = window.matchMedia(darkQuery)
    const update = () => setDark(media.matches)
    media.addEventListener('change', update)
    return () => media.removeEventListener('change', update)
  }, [])
  return dark
}
