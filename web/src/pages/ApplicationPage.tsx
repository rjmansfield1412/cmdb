import { Button, Field, Input, makeStyles, Text, Textarea, tokens } from '@fluentui/react-components'
import { ArrowLeftRegular, CopyRegular, DeleteRegular } from '@fluentui/react-icons'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useEffectEvent, useState } from 'react'
import { useLocation, useNavigate, useParams } from 'react-router'
import { deleteApplication, getApplicationHistory, renameApplication, updateApplicationDetails } from '../api/applications'
import { ApiError } from '../api/client'
import type { Application, CopiedApplication, LeftOut } from '../api/types'
import { applicationImpactQuery, applicationQuery, applicationsKey, refreshInventory, teamsKey, useTeams } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { ConfirmDelete } from '../components/ConfirmDelete'
import { DataState } from '../components/DataState'
import { DeletedItem } from '../components/DeletedItem'
import { EditableSection } from '../components/EditableSection'
import { HistorySection } from '../components/HistorySection'
import { AffectedList, ImpactWarning } from '../components/Impact'
import { PageHeader } from '../components/PageHeader'
import { Section } from '../components/Section'
import { TeamPicker } from '../components/TeamPicker'
import { afterDialogsClose } from '../lib/afterDialogsClose'
import { ownerIdOf, pickedOwner } from '../lib/owner'
import { orNull } from '../lib/words'
import { ComponentsSection } from './application/ComponentsSection'
import { CopyDialog, LeftOutNote } from './application/CopyDialog'
import { DependenciesSection } from './application/DependenciesSection'
import { ReviewBanner } from './application/ReviewBanner'

const useStyles = makeStyles({
  grid: { display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: tokens.spacingHorizontalM },
  stack: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM },
  muted: { color: tokens.colorNeutralForeground3 },
  pre: { whiteSpace: 'pre-wrap' },
})

/** Handed to the new application's page after a copy, in the browser's history entry. */
type CopiedState = { leftOut?: LeftOut } | null

function Details({ application, onSaved }: { application: Application; onSaved: (application: Application) => Promise<void> }) {
  const styles = useStyles()
  const teams = useTeams()
  const queryClient = useQueryClient()
  const save = async (request: Promise<Application>) => onSaved(await request)
  return (
    <div className={styles.grid}>
      <EditableSection
        title="Name"
        view={<Text>{application.name}</Text>}
        start={() => application.name}
        form={(name, setName) => (
          <Field label="Name" required>
            <Input value={name} onChange={(_, d) => setName(d.value)} />
          </Field>
        )}
        save={(name) => save(renameApplication(application.id, name.trim()))}
      />
      <Section title="Zone">
        <Text>{application.zone.name}</Text>
      </Section>
      <EditableSection
        title="Owner and description"
        view={
          <div className={styles.stack}>
            <Text>{application.owner?.name ?? <span className={styles.muted}>No owner</span>}</Text>
            {application.description && <Text className={styles.pre}>{application.description}</Text>}
          </div>
        }
        start={() => ({ owner: pickedOwner(application.owner), description: application.description ?? '' })}
        form={(value, setValue, checked) => (
          <>
            <TeamPicker value={value.owner} checked={checked} onChange={(owner) => setValue({ ...value, owner })} />
            <Field label="Description">
              <Textarea value={value.description} onChange={(_, d) => setValue({ ...value, description: d.value })} />
            </Field>
          </>
        )}
        valid={(value) => ownerIdOf(value.owner, teams.data) !== undefined}
        save={(value) =>
          save(updateApplicationDetails(application.id, ownerIdOf(value.owner, teams.data) ?? null, orNull(value.description))).catch((error: unknown) => {
            // The team may have been deleted since it was chosen.
            void queryClient.invalidateQueries({ queryKey: teamsKey })
            throw error
          })
        }
      />
    </div>
  )
}

export function ApplicationPage() {
  const { id = '' } = useParams()
  // One application's open forms and notes must not carry over to the next.
  return <OneApplication key={id} id={id} />
}

function OneApplication({ id }: { id: string }) {
  const styles = useStyles()
  const navigate = useNavigate()
  const location = useLocation()
  const queryClient = useQueryClient()
  const query = useQuery(applicationQuery(id))
  const impact = useQuery(applicationImpactQuery(id))
  usePageTitle(query.data?.name ?? 'Application')
  const [deleting, setDeleting] = useState(false)
  const [copying, setCopying] = useState(false)

  // Take the note about what a copy left out, then clear it from the history entry so coming back doesn't repeat it.
  const [leftOut, setLeftOut] = useState(() => (location.state as CopiedState)?.leftOut)
  const clearState = useEffectEvent(() => {
    if (location.state) navigate(location.pathname + location.search, { replace: true, state: null })
  })
  useEffect(() => clearState(), [])

  const saved = async (application: Application) => {
    const { queryKey } = applicationQuery(id)
    queryClient.setQueryData(queryKey, application)
    await refreshInventory(queryClient, queryKey)
  }

  const remove = useMutation({
    mutationFn: () => deleteApplication(id),
    onSuccess: () => {
      setDeleting(false)
      afterDialogsClose(() => {
        navigate('/applications', { replace: true })
        queryClient.removeQueries({ queryKey: applicationQuery(id).queryKey })
        void refreshInventory(queryClient)
      })
    },
  })

  const copied = ({ application, dependenciesLeftOut, urlsLeftOut }: CopiedApplication) => {
    setCopying(false)
    void refreshInventory(queryClient)
    const state: CopiedState = { leftOut: { dependenciesLeftOut, urlsLeftOut } }
    afterDialogsClose(() => navigate(`/applications/${application.id}`, { state }))
  }

  // The first page in this tab has the "default" key: there is nothing to go back to, so go to the list.
  const back = () => (location.key === 'default' ? navigate('/applications') : navigate(-1))

  if (query.error instanceof ApiError && query.error.isNotFound) {
    return (
      <section>
        <Button appearance="subtle" icon={<ArrowLeftRegular />} onClick={back}>
          Back
        </Button>
        <DeletedItem noun="application" itemType="Application" queryKey={[...applicationsKey, 'history', id]} load={(page, signal) => getApplicationHistory(id, page, signal)} />
      </section>
    )
  }

  return (
    <section>
      <Button appearance="subtle" icon={<ArrowLeftRegular />} onClick={back}>
        Back
      </Button>
      <DataState query={query} loadingLabel="Loading application…">
        {(application) => (
          <>
            <PageHeader title={application.name}>
              <Button icon={<CopyRegular />} onClick={() => setCopying(true)}>
                Copy to another zone
              </Button>
              <Button
                icon={<DeleteRegular />}
                onClick={() => {
                  remove.reset()
                  void impact.refetch()
                  setDeleting(true)
                }}
              >
                Delete application
              </Button>
            </PageHeader>
            {leftOut && <LeftOutNote leftOut={leftOut} zoneName={application.zone.name} onDismiss={() => setLeftOut(undefined)} />}
            <ReviewBanner application={application} onSaved={saved} />
            <div className={styles.stack}>
              <Details application={application} onSaved={saved} />
              <ComponentsSection application={application} onSaved={saved} />
              <div className={styles.grid}>
                <DependenciesSection application={application} onSaved={saved} />
                <Section title="If this fails">
                  <DataState
                    query={impact}
                    loadingLabel="Looking for affected applications…"
                    isEmpty={(i) => i.affected.length === 0}
                    empty="No other application is affected."
                  >
                    {(i) => <AffectedList affected={i.affected} links />}
                  </DataState>
                </Section>
              </div>
              <HistorySection queryKey={[...applicationsKey, 'history', id]} load={(page, signal) => getApplicationHistory(id, page, signal)} />
            </div>
            <CopyDialog application={copying ? application : undefined} onCopied={copied} onCancel={() => setCopying(false)} />
            <ConfirmDelete
              open={deleting}
              itemLabel={application.name}
              typeToConfirm={application.name}
              description={`This permanently deletes ${application.name} in ${application.zone.name}. Its VMs stay. The audit log keeps its name, who deleted it and when.`}
              deleting={remove.isPending}
              error={remove.error}
              onConfirm={() => remove.mutate()}
              onCancel={() => setDeleting(false)}
            >
              <ImpactWarning query={impact}>
                {(i) =>
                  i.affected.length > 0 && (
                    <div>
                      <Text>These applications are affected. Those that depend on it directly lose that dependency and will be marked as needing review:</Text>
                      <AffectedList affected={i.affected} />
                    </div>
                  )
                }
              </ImpactWarning>
            </ConfirmDelete>
          </>
        )}
      </DataState>
    </section>
  )
}
