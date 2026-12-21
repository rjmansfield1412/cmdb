import { describe, expect, it } from 'vitest'
import { sortVersions } from './versionSort'

describe('sortVersions', () => {
  it('sorts numbers inside versions as numbers', () => {
    expect(sortVersions(['7.10', '7.2', '10.0', '9.1'])).toEqual(['7.2', '7.10', '9.1', '10.0'])
  })

  it('keeps text parts in order and does not change the input', () => {
    const input = ['8.0-beta', '8.0', '7.4.0']
    expect(sortVersions(input)).toEqual(['7.4.0', '8.0', '8.0-beta'])
    expect(input).toEqual(['8.0-beta', '8.0', '7.4.0'])
  })
})
