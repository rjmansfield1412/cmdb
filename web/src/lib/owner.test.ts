import { describe, expect, it } from 'vitest'
import type { Team } from '../api/types'
import { ownerIdOf } from './owner'

const team: Team = { id: 'a', name: 'IT Ops', description: null }

describe('The owner a form holds', () => {
  it('is no owner when blank, a team by id or by name in any case, and otherwise unknown', () => {
    expect(ownerIdOf({ text: ' ' }, [team])).toBeNull()
    expect(ownerIdOf({ text: 'IT Ops', id: 'a' }, [team])).toBe('a')
    expect(ownerIdOf({ text: ' it ops' }, [team])).toBe('a')
    expect(ownerIdOf({ text: 'Data' }, [team])).toBeUndefined()
  })

  it('is unknown when the chosen team has been deleted, but trusted until the list has loaded', () => {
    expect(ownerIdOf({ text: 'Data', id: 'gone' }, [team])).toBeUndefined()
    expect(ownerIdOf({ text: 'Data', id: 'gone' }, undefined)).toBe('gone')
  })
})
