import { Button, makeStyles, MessageBar, MessageBarActions, MessageBarBody, MessageBarTitle, Spinner, Text, tokens } from '@fluentui/react-components'
import type { UseQueryResult } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { errorMessage } from '../api/client'
import type { AffectedApplication, ApplicationReference, VmImpact } from '../api/types'
import { joinWords } from '../lib/words'
import { AppLink } from './AppLink'

const useStyles = makeStyles({
  root: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalXS },
  list: { margin: 0, paddingInlineStart: tokens.spacingHorizontalXL },
})

// Links are left out inside dialogs: leaving a page while a dialog is open would hide the next page from screen readers.
const Name = ({ application, links }: { application: ApplicationReference; links: boolean }) =>
  links ? <AppLink to={`/applications/${application.id}`}>{application.name}</AppLink> : <>{application.name}</>

/** Applications affected through others, with the shortest route to each: "Billing, through Customer Portal and DTA". */
export function AffectedList({ affected, links = false }: { affected: readonly AffectedApplication[]; links?: boolean }) {
  const styles = useStyles()
  return (
    <ul className={styles.list}>
      {affected.map((a) => (
        <li key={a.id}>
          <Name application={a} links={links} />
          {a.through.length === 0 ? ', directly' : `, through ${joinWords(a.through.map((t) => t.name))}`}
        </li>
      ))}
    </ul>
  )
}

/** The applications and components on a VM, then everything affected through them. */
export function VmImpactList({ impact, intro, links = false }: { impact: VmImpact; intro: string; links?: boolean }) {
  const styles = useStyles()
  return (
    <div className={styles.root}>
      <Text>{intro}</Text>
      <ul className={styles.list}>
        {impact.placed.map((a) => (
          <li key={a.id}>
            <Name application={a} links={links} />: {a.components.map((c) => (c.othersInEnvironment === 0 ? `${c.name} (its only VM in ${impact.environment})` : c.name)).join(', ')}
          </li>
        ))}
      </ul>
      {impact.indirect.length > 0 && (
        <>
          <Text>Affected through them:</Text>
          <AffectedList affected={impact.indirect} links={links} />
        </>
      )}
    </div>
  )
}

/**
 * The affected applications inside a warning. If they can't be loaded it says so, and the person can still go
 * ahead: the CMDB never blocks recording what really happened.
 */
export function ImpactWarning<T>({ query, children }: { query: UseQueryResult<T>; children: (impact: T) => ReactNode }) {
  // Also while reading it again: a list from earlier may miss what was added since.
  if (query.isFetching || query.isPending) return <Spinner size="tiny" label="Looking for affected applications…" role="status" />
  if (query.isError) {
    return (
      <MessageBar intent="warning" role="alert" layout="multiline">
        <MessageBarBody>
          <MessageBarTitle>The affected applications could not be loaded</MessageBarTitle>
          {errorMessage(query.error)} You can still go ahead.
        </MessageBarBody>
        <MessageBarActions>
          <Button onClick={() => void query.refetch()}>Try again</Button>
        </MessageBarActions>
      </MessageBar>
    )
  }
  return query.isSuccess ? <>{children(query.data)}</> : null
}
