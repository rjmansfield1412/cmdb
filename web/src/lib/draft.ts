/** A form draft kept for this browser tab only, so it survives leaving the page and coming back. */
export function loadDraft<T extends object>(key: string, fallback: T): T {
  try {
    const saved: unknown = JSON.parse(sessionStorage.getItem(key) ?? 'null')
    return saved && typeof saved === 'object' ? { ...fallback, ...(saved as Partial<T>) } : fallback
  } catch {
    return fallback
  }
}

export function saveDraft(key: string, value: object): void {
  sessionStorage.setItem(key, JSON.stringify(value))
}

export function clearDraft(key: string): void {
  sessionStorage.removeItem(key)
}
