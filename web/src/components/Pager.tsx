import { Button, makeStyles, Text, tokens } from '@fluentui/react-components'
import { ChevronLeftRegular, ChevronRightRegular } from '@fluentui/react-icons'

const useStyles = makeStyles({ root: { display: 'flex', alignItems: 'center', gap: tokens.spacingHorizontalS, marginTop: tokens.spacingVerticalS } })

/** Previous and next page buttons with "Page 2 of 5 (230 items)". Hidden when everything fits on one page. */
export function Pager({ page, pageSize, totalCount, onChange, label = 'items' }: {
  page: number
  pageSize: number
  totalCount: number
  onChange: (page: number) => void
  label?: string
}) {
  const styles = useStyles()
  const pages = Math.max(1, Math.ceil(totalCount / pageSize))
  if (pages <= 1 && page <= 1) return null
  return (
    <nav aria-label="Pages" className={styles.root}>
      <Button icon={<ChevronLeftRegular />} disabled={page <= 1} onClick={() => onChange(page - 1)}>
        Previous
      </Button>
      <Text aria-live="polite">
        Page {page} of {pages} ({totalCount} {label})
      </Text>
      <Button icon={<ChevronRightRegular />} iconPosition="after" disabled={page >= pages} onClick={() => onChange(page + 1)}>
        Next
      </Button>
    </nav>
  )
}
