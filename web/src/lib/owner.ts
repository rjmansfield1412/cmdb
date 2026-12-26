import type { Team, TeamReference } from '../api/types'
import type { Picked } from './picked'

/** The team with this name, ignoring case, as the API compares them. */
export function teamNamed(teams: readonly Team[] | undefined, name: string): Team | undefined {
  const wanted = name.trim().toUpperCase()
  return teams?.find((t) => t.name.toUpperCase() === wanted)
}

/** The owner a form holds: a team's id, null for no owner, or undefined when it isn't a team, or no longer is. */
export function ownerIdOf(owner: Picked, teams: readonly Team[] | undefined): string | null | undefined {
  if (!owner.text.trim()) return null
  if (owner.id && (!teams || teams.some((t) => t.id === owner.id))) return owner.id
  return teamNamed(teams, owner.text)?.id
}

/** An owner form's starting value for a saved owner. */
export const pickedOwner = (owner: TeamReference | null): Picked => (owner ? { text: owner.name, id: owner.id } : { text: '' })
