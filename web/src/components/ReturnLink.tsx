import { MessageBar, MessageBarBody } from '@fluentui/react-components'
import { useSearchParams } from 'react-router'
import { safeReturnTo } from '../lib/returnTo'
import { AppLink } from './AppLink'

/** When another page sent the person here (for example the new-VM form), a link back to it. */
export function ReturnLink() {
  const [params] = useSearchParams()
  const returnTo = safeReturnTo(params.get('returnTo'), '')
  if (!returnTo) return null
  return (
    <MessageBar intent="info">
      <MessageBarBody>
        When you're done here,{' '}
        <AppLink inline to={returnTo}>
          go back to the new {returnTo.startsWith('/applications') ? 'application' : 'virtual machine'}
        </AppLink>
        . What you typed there is kept.
      </MessageBarBody>
    </MessageBar>
  )
}
