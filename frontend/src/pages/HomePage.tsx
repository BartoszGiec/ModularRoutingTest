import { Badge, Center, Stack, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'

type HealthResponse = {
  status: string
}

function HomePage() {
  const [health, setHealth] = useState<HealthResponse | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    fetch('/api/health')
      .then((response) => {
        if (!response.ok) {
          throw new Error(`HTTP ${response.status}`)
        }
        return response.json() as Promise<HealthResponse>
      })
      .then(setHealth)
      .catch((err: unknown) => {
        setError(err instanceof Error ? err.message : String(err))
      })
  }, [])

  return (
    <Center h="100vh">
      <Stack align="center" gap="md">
        <Title order={1}>ModularRoutingTest</Title>
        {error !== null && <Text c="red">Błąd health check: {error}</Text>}
        {error === null && health === null && <Text>Łączenie z API…</Text>}
        {health !== null && <Badge color="green">API: {health.status}</Badge>}
      </Stack>
    </Center>
  )
}

export default HomePage