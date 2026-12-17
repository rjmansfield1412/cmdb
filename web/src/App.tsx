import { useEffect, useState } from 'react'
import { fetchHealth } from './api/health'

type ApiState = 'checking' | 'online' | 'offline'

function App() {
  const [apiState, setApiState] = useState<ApiState>('checking')

  useEffect(() => {
    const controller = new AbortController()
    fetchHealth(controller.signal)
      .then(() => setApiState('online'))
      .catch((error: unknown) => {
        if (!controller.signal.aborted) {
          console.error(error)
          setApiState('offline')
        }
      })
    return () => controller.abort()
  }, [])

  return (
    <main>
      <h1>CMDB</h1>
      <p>Configuration Management Database</p>
      <p role="status">API: {apiState}</p>
    </main>
  )
}

export default App
