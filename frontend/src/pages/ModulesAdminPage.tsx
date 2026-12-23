import { Badge, Paper, Stack, Switch, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'
import { fetchModuleStatuses, updateModuleStatus } from '../core/statuses'

type ModuleEntry = {
  id: string
  isEnabled: boolean
}

function ModulesAdminPage() {
  const [entries, setEntries] = useState<ModuleEntry[]>([])
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    fetchModuleStatuses()
      .then((statuses) => setEntries([...statuses].map(([id, isEnabled]) => ({ id, isEnabled }))))
      .catch((err: unknown) => {
        setError(err instanceof Error ? err.message : String(err))
      })
  }, [])

  async function handleToggle(moduleId: string, isEnabled: boolean) {
    setError(null)
    try {
      await updateModuleStatus(moduleId, isEnabled)
      setEntries((prev) =>
        prev.map((entry) => (entry.id === moduleId ? { ...entry, isEnabled } : entry)),
      )
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err))
    }
  }

  return (
    <Stack gap="md">
      <Title order={2}>Panel modułów</Title>
      <Text size="sm" c="dimmed">
        Zmiana statusu obowiązuje po odświeżeniu aplikacji.
      </Text>
      {error !== null && <Badge color="red">Błąd: {error}</Badge>}
      {error === null && entries.length === 0 && <Text c="dimmed">Ładowanie…</Text>}
      <Paper withBorder p="md">
        <Stack gap="sm">
          {entries.map((entry) => (
            <Switch
              key={entry.id}
              label={entry.id}
              checked={entry.isEnabled}
              onChange={(event) => handleToggle(entry.id, event.currentTarget.checked)}
            />
          ))}
        </Stack>
      </Paper>
    </Stack>
  )
}

export default ModulesAdminPage