import { Button, Card, Field, Input, makeStyles, MessageBar, MessageBarBody, Text, Title2, tokens } from '@fluentui/react-components'
import { useState, type FormEvent } from 'react'
import { Navigate, useNavigate, useSearchParams } from 'react-router'
import { ErrorMessage } from '../components/DataState'
import { useSession, useSignIn } from '../app/session'
import { usePageTitle } from '../app/usePageTitle'
import { safeReturnTo } from '../lib/returnTo'

const useStyles = makeStyles({
  page: { display: 'grid', placeItems: 'center', minHeight: '100vh', padding: tokens.spacingHorizontalL },
  card: { width: 'min(400px, 100%)', padding: tokens.spacingHorizontalXL },
  form: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalM },
})

export function SignInPage() {
  usePageTitle('Sign in')
  const styles = useStyles()
  const [params] = useSearchParams()
  const returnTo = safeReturnTo(params.get('returnTo'))
  const navigate = useNavigate()
  const session = useSession()
  const signIn = useSignIn()
  const [username, setUsername] = useState('')
  // The password stays in this component: it is never sent, stored or logged.
  const [password, setPassword] = useState('')
  const [missing, setMissing] = useState(false)

  if (session.data) return <Navigate to={returnTo} replace />

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (signIn.isPending) return
    const name = username.trim()
    if (!name) {
      setMissing(true)
      return
    }
    signIn.mutate(name, { onSuccess: () => navigate(returnTo, { replace: true }) })
  }

  return (
    <main className={styles.page}>
      <Card className={styles.card}>
        <form className={styles.form} onSubmit={submit} noValidate>
          <Title2 as="h1">Sign in to the CMDB</Title2>
          <Field label="Username" required validationMessage={missing ? 'Enter your username.' : undefined}>
            <Input
              value={username}
              autoComplete="username"
              autoFocus
              onChange={(_, d) => {
                setUsername(d.value)
                setMissing(false)
              }}
            />
          </Field>
          <Field label="Password">
            <Input type="password" value={password} autoComplete="current-password" onChange={(_, d) => setPassword(d.value)} />
          </Field>
          <MessageBar intent="info">
            <MessageBarBody>
              <Text size={200}>Passwords are not checked yet, and yours is never sent anywhere.</Text>
            </MessageBarBody>
          </MessageBar>
          {signIn.isError && <ErrorMessage error={signIn.error} title="Could not sign in" />}
          <Button type="submit" appearance="primary" disabledFocusable={signIn.isPending}>
            {signIn.isPending ? 'Signing in…' : 'Sign in'}
          </Button>
        </form>
      </Card>
    </main>
  )
}
