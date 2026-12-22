import { useEffect, useEffectEvent, useState } from 'react'

const searchPause = 300

/**
 * The text in a search box whose search lives in the address. Searches after a short pause in typing, and follows
 * the address when Back or Forward changes it.
 */
export function useSearchText(q: string, onSearch: (q: string) => void): [string, (text: string) => void] {
  const [text, setText] = useState(q)

  // Adjusted during render, as React advises.
  const [shownQ, setShownQ] = useState(q)
  if (shownQ !== q) {
    setShownQ(q)
    setText(q)
  }

  const searchFor = useEffectEvent(onSearch)
  useEffect(() => {
    if (text === q) return
    const timer = setTimeout(() => searchFor(text), searchPause)
    return () => clearTimeout(timer)
  }, [text, q])

  return [text, setText]
}
