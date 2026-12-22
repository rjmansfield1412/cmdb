import { makeStyles, MessageBar, MessageBarBody, tokens } from '@fluentui/react-components'
import type { SearchCorrection } from '../api/types'

const useStyles = makeStyles({ root: { marginBottom: tokens.spacingVerticalM } })

/** Says when a search showed close spellings instead of what was typed. A near miss shows other items, so it must be plain to see. */
export function SearchCorrections({ corrections }: { corrections: SearchCorrection[] }) {
  const styles = useStyles()
  if (corrections.length === 0) return null
  return (
    <MessageBar intent="warning" className={styles.root} role="status" aria-label="Search corrections">
      <MessageBarBody>
        {corrections.map((c) => (
          <div key={c.term}>
            No exact match for “{c.term}”. Showing results for {c.matches.map((m) => m.toLocaleLowerCase()).join(', ')}.
          </div>
        ))}
      </MessageBarBody>
    </MessageBar>
  )
}
