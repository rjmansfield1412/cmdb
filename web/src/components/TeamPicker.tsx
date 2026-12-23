import { useMutation, useQueryClient } from '@tanstack/react-query'
import { ApiError, errorMessage } from '../api/client'
import { createTeam, listTeams } from '../api/teams'
import type { Team } from '../api/types'
import { teamsKey, useTeams } from '../app/queries'
import { rankByName } from '../lib/fuzzyRank'
import { ownerIdOf, teamNamed } from '../lib/owner'
import type { Picked } from '../lib/picked'
import { ComboBox, type ComboChoice } from './ComboBox'

const maxShown = 20

/**
 * Picks the team that owns something by typing: close matches first and, when no team has exactly that name, a last
 * choice that adds it to the catalogue and selects it. Read the choice with {@link ownerIdOf}.
 */
export function TeamPicker({ value, onChange, checked }: {
  value: Picked
  onChange: (value: Picked) => void
  /** Set once the person has tried to save, to point out a name that isn't a team. */
  checked: boolean
}) {
  const teams = useTeams()
  const queryClient = useQueryClient()
  // Adding puts the team in the list, and its name is already in the box, so that selects it (see ownerIdOf). The form
  // itself isn't touched: it may have changed, or closed, while the team was being added.
  const add = useMutation({
    mutationFn: async (name: string): Promise<{ team: Team; theirs: boolean }> => {
      try {
        const team = await createTeam({ name, description: null })
        queryClient.setQueryData<Team[]>(teamsKey, (list) => list && [...list, team])
        return { team, theirs: false }
      } catch (error) {
        if (!(error instanceof ApiError && error.isConflict)) throw error
        const list = await queryClient.fetchQuery({ queryKey: teamsKey, queryFn: ({ signal }) => listTeams(signal), staleTime: 0 })
        const team = teamNamed(list, name)
        if (!team) throw error
        return { team, theirs: true }
      }
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: teamsKey }),
  })

  const typed = value.text.trim()
  const ownerId = ownerIdOf(value, teams.data)
  const choices: ComboChoice[] = rankByName(teams.data ?? [], value.text, (t) => t.name)
    .slice(0, maxShown)
    .map((team) => ({ key: team.id, label: team.name, onChoose: () => onChange({ text: team.name, id: team.id }) }))
  // Offer to add a team only once the catalogue has loaded, or it could add one that already exists.
  if (ownerId === undefined && teams.isSuccess && !add.isPending) {
    choices.push({ key: 'new', label: `Add team “${typed}”`, special: true, onChoose: () => {
      onChange({ text: typed })
      add.mutate(typed)
    } })
  }

  // What happened to the last team added, while its name is still the one in the box.
  const added = add.data && add.data.team.id === ownerId ? add.data : undefined
  const failed = add.isError && add.variables === typed && ownerId === undefined

  return (
    <ComboBox
      label="Owner"
      listLabel="Teams"
      text={value.text}
      onTextChange={(text) => onChange({ text })}
      choices={choices}
      placeholder="Start typing a team name"
      hint={
        teams.isPending
          ? 'Loading teams…'
          : add.isPending
            ? 'Adding the team…'
            : added
              ? added.theirs
                ? 'Someone else has just added this team, so theirs is chosen.'
                : 'Added to the team list and chosen.'
              : 'Optional. The team responsible for it.'
      }
      loadError={teams.isError ? 'The team list could not be loaded.' : undefined}
      onRetry={() => void teams.refetch()}
      validationMessage={
        failed
          ? `The team was not added. ${errorMessage(add.error)}`
          : checked && ownerId === undefined && !add.isPending
            ? 'Choose a team from the list, or add this one.'
            : undefined
      }
    />
  )
}
