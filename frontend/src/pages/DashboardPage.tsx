import { Badge, Group, Paper, Stack, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'

type HealthResponse = {
  status: string
}

function DashboardPage() {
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
    <Stack gap="md">
      <Title order={2}>Dashboard</Title>
      <Paper withBorder p="md">
        <Group gap="sm">
          <Text>Status API:</Text>
          {error !== null && <Badge color="red">błąd: {error}</Badge>}
          {error === null && health === null && <Badge color="gray">Łączenie…</Badge>}
          {health !== null && <Badge color="green">{health.status}</Badge>}
        </Group>
      </Paper>
    </Stack>
  )
}

export default DashboardPage