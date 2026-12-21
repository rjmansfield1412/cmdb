import { describe, expect, it } from 'vitest'
import { safeReturnTo } from './returnTo'

describe('safeReturnTo', () => {
  it('keeps addresses inside the app', () => {
    expect(safeReturnTo('/zones?returnTo=%2Fx')).toBe('/zones?returnTo=%2Fx')
    expect(safeReturnTo('/virtual-machines/new')).toBe('/virtual-machines/new')
  })

  it.each(['//evil.example', 'https://evil.example', '/\t/evil.example', '/\n/evil.example', '/\\evil.example', '\\\\evil.example', 'javascript:alert(1)', '/sign-in', ''])(
    'refuses %j',
    (value) => {
      expect(safeReturnTo(value)).toBe('/virtual-machines')
      expect(safeReturnTo(value, '')).toBe('')
    },
  )

  it('uses the fallback when there is none', () => {
    expect(safeReturnTo(null)).toBe('/virtual-machines')
  })
})
