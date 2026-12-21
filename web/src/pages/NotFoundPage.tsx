import { Text, Title2 } from '@fluentui/react-components'
import { usePageTitle } from '../app/usePageTitle'
import { AppLink } from '../components/AppLink'

export function NotFoundPage() {
  usePageTitle('Not found')
  return (
    <section>
      <Title2 as="h1">Page not found</Title2>
      <Text block>
        There is no page at this address.{' '}
        <AppLink to="/virtual-machines">Go to virtual machines</AppLink>
      </Text>
    </section>
  )
}
