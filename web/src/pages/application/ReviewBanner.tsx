import { Button, makeStyles, MessageBar, MessageBarActions, MessageBarBody, MessageBarTitle, tokens } from '@fluentui/react-components'
import { useMutation } from '@tanstack/react-query'
import { markReviewed } from '../../api/applications'
import type { Application } from '../../api/types'
import { ErrorMessage } from '../../components/DataState'
import { formatWhen } from '../../lib/dates'

const useStyles = makeStyles({
  root: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalS, marginBottom: tokens.spacingVerticalM },
  list: { margin: 0, paddingInlineStart: tokens.spacingHorizontalXL },
})

/** What changed under the application since it was last reviewed, and the button that says it has been looked at. */
export function ReviewBanner({ application, onSaved }: { application: Application; onSaved: (application: Application) => Promise<void> }) {
  const styles = useStyles()
  const review = useMutation({
    // Only the reasons on the screen: one that arrived since then still needs a look.
    mutationFn: () => markReviewed(application.id, application.reviewReasons.map((r) => r.id)),
    onSuccess: onSaved,
  })
  if (!application.needsReview) return null
  return (
    <section className={styles.root} aria-label="Needs review">
      <MessageBar intent="warning" layout="multiline">
        <MessageBarBody>
          <MessageBarTitle>Needs review</MessageBarTitle>
          <ul className={styles.list}>
            {application.reviewReasons.map((r) => (
              <li key={r.id}>
                {r.what} <time dateTime={r.at}>{formatWhen(r.at)}</time>, by {r.by}
              </li>
            ))}
          </ul>
        </MessageBarBody>
        <MessageBarActions>
          <Button disabledFocusable={review.isPending} onClick={() => review.mutate()}>
            Mark as reviewed
          </Button>
        </MessageBarActions>
      </MessageBar>
      {review.isError && <ErrorMessage error={review.error} title="Not saved" />}
    </section>
  )
}
