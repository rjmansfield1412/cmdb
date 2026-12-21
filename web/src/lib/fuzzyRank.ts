/** Edits allowed for a close spelling, the same limits as the search API: none under 4 letters, 1 up to 7, then 2. */
export function allowedEdits(length: number): number {
  if (length < 4) return 0
  if (length < 8) return 1
  return 2
}

/** Optimal string alignment distance: insertions, deletions, substitutions and swaps of neighbouring letters. */
export function editDistance(a: string, b: string): number {
  const rows = a.length + 1
  const cols = b.length + 1
  const d: number[][] = Array.from({ length: rows }, (_, i) => Array.from({ length: cols }, (_, j) => (i === 0 ? j : j === 0 ? i : 0)))
  for (let i = 1; i < rows; i++) {
    for (let j = 1; j < cols; j++) {
      const cost = a[i - 1] === b[j - 1] ? 0 : 1
      let best = Math.min(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + cost)
      if (i > 1 && j > 1 && a[i - 1] === b[j - 2] && a[i - 2] === b[j - 1]) best = Math.min(best, d[i - 2][j - 2] + 1)
      d[i][j] = best
    }
  }
  return d[a.length][b.length]
}

const byName = new Intl.Collator('en', { sensitivity: 'base', numeric: true })

/**
 * The items that match the typed text, best first: names that start with it, then names with a word that
 * starts with it, then names that contain it, then close spellings of a word or of its start. With no text,
 * every item by name.
 */
export function rankByName<T>(items: readonly T[], text: string, name: (item: T) => string): T[] {
  const typed = text.trim().toLocaleLowerCase()
  const sorted = [...items].sort((a, b) => byName.compare(name(a), name(b)))
  if (!typed) return sorted

  const limit = allowedEdits(typed.length)
  const tier = (item: T): number | undefined => {
    const value = name(item).toLocaleLowerCase()
    if (value.startsWith(typed)) return 0
    const words = value.split(/[\s\-_./]+/).filter(Boolean)
    if (words.some((w) => w.startsWith(typed))) return 1
    if (value.includes(typed)) return 2
    // A close spelling of a whole word, or of the start of one (the person may not have finished typing).
    // Starts a letter or two shorter or longer count too, so a missed or extra letter still matches.
    const close = (w: string) => {
      for (let length = typed.length - limit; length <= typed.length + limit; length++) {
        if (editDistance(typed, w.slice(0, length)) <= limit) return true
      }
      return editDistance(typed, w) <= limit
    }
    if (limit > 0 && [value, ...words].some(close)) return 3
    return undefined
  }

  return sorted
    .map((item) => ({ item, rank: tier(item) }))
    .filter((x): x is { item: T; rank: number } => x.rank !== undefined)
    .sort((a, b) => a.rank - b.rank)
    .map((x) => x.item)
}
