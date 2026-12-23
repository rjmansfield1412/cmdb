import { makeStyles, Subtitle2, tokens } from '@fluentui/react-components'
import { useId, type ReactNode } from 'react'

const useStyles = makeStyles({
  root: {
    border: `1px solid ${tokens.colorNeutralStroke2}`,
    borderRadius: tokens.borderRadiusMedium,
    padding: tokens.spacingHorizontalM,
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
    minWidth: 0,
  },
  heading: { display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: tokens.spacingHorizontalS },
  title: { margin: 0 },
})

/** One boxed part of a page, named by its heading, with an optional action such as an Edit or Add button. */
export function Section({ title, action, children }: { title: string; action?: ReactNode; children: ReactNode }) {
  const styles = useStyles()
  const headingId = useId()
  return (
    <section className={styles.root} aria-labelledby={headingId}>
      <div className={styles.heading}>
        <h2 className={styles.title}>
          <Subtitle2 id={headingId}>{title}</Subtitle2>
        </h2>
        {action}
      </div>
      {children}
    </section>
  )
}
