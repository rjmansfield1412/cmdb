import { Link, type LinkProps } from '@fluentui/react-components'
import type { MouseEvent, ReactNode } from 'react'
import { useHref, useLinkClickHandler } from 'react-router'

/** A Fluent UI link that navigates inside the app, so it looks like every other link and keeps router behaviour. */
export function AppLink({ to, children, inline }: { to: string; children: ReactNode; inline?: LinkProps['inline'] }) {
  const href = useHref(to)
  const onClick = useLinkClickHandler<HTMLAnchorElement>(to)
  return (
    <Link href={href} inline={inline} onClick={(event: MouseEvent<HTMLAnchorElement>) => onClick(event)}>
      {children}
    </Link>
  )
}
