/**
 * Only addresses inside the app, so a link can't send someone elsewhere. Browsers drop tabs and newlines and read
 * backslashes as slashes, so "/\t/evil.example" would become "//evil.example": refuse those characters outright,
 * then check the address resolves to this site.
 */
export function safeReturnTo(value: string | null, fallback = '/virtual-machines'): string {
  if (!value || !value.startsWith('/') || value.startsWith('//') || value.startsWith('/sign-in')) return fallback
  // eslint-disable-next-line no-control-regex -- control characters are exactly what this rejects
  if (/[\u0000-\u001f\u007f\\]/.test(value)) return fallback
  try {
    return new URL(value, window.location.origin).origin === window.location.origin ? value : fallback
  } catch {
    return fallback
  }
}
