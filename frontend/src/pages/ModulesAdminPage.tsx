import { Badge, Group, Paper, Stack, Switch, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'
import { fetchModules, updateModuleStatus, type ModuleInfo } from '../core/statuses'

// The panel needs everything except the web entry point — derive the shape from the
// contract instead of redefining it (review: architecture, task 08).
type ModuleEntry = Pick<ModuleInfo, 'id' | 'isEnabled' | 'isDetected'>

// updateModuleStatus rejects with "HTTP <status>"; a 403 on the toggle means the admin
// gate is closed (spec decision 45: non-Development host or Modules:AdminPanelEnabled=false)
// — worth saying in admin terms instead of a bare status code.
function describeToggleError(err: unknown): string {
  const message = err instanceof Error ? err.message : String(err)
  if (message === 'HTTP 403') {
    return 'Panel admina jest wyłączony — zmiana statusu wymaga środowiska deweloperskiego i flagi Modules:AdminPanelEnabled.'
  }
  return message
}

function StateBadge({ entry }: { entry: ModuleEntry }) {
  if (!entry.isDetected) {
    return <Badge color="orange">Nie wykryty</Badge>
  }
  return entry.isEnabled ? (
    <Badge color="green">Aktywny</Badge>
  ) : (
    <Badge color="gray">Zainstalowany, nieaktywny</Badge>
  )
}

function ModulesAdminPage() {
  const [entries, setEntries] = useState<ModuleEntry[]>([])
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    fetchModules()
      .then((modules) =>
        setEntries(
          modules.map((module) => ({
            id: module.id,
            isEnabled: module.isEnabled,
            isDetected: module.isDetected,
          })),
        ),
      )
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
      setError(describeToggleError(err))
    }
  }

  return (
    <Stack gap="md">
      <Title order={2}>Panel modułów</Title>
      <Text size="sm" c="dimmed">
        Zmiana statusu obowiązuje po odświeżeniu aplikacji. Instalacja nowego modułu (katalog
        Plugins + migracje) wymaga restartu hosta. Wyłączenie nie usuwa danych modułu.
      </Text>
      {error !== null && <Badge color="red">Błąd: {error}</Badge>}
      {error === null && entries.length === 0 && <Text c="dimmed">Ładowanie…</Text>}
      <Paper withBorder p="md">
        <Stack gap="sm">
          {entries.map((entry) => (
            <Group key={entry.id} justify="space-between" align="flex-start">
              <Stack gap={2} style={{ flex: 1 }}>
                <Switch
                  label={entry.id}
                  checked={entry.isEnabled}
                  // Controlled toggle: an orphan row is not registered in this host run, so
                  // flipping its stored status has no effect — the API would accept it (the
                  // row exists, PATCH answers 200), but nothing reads it until the module
                  // comes back. The panel blocks the toggle instead of pretending otherwise.
                  disabled={!entry.isDetected}
                  onChange={(event) => handleToggle(entry.id, event.currentTarget.checked)}
                />
                <Text size="xs" c="dimmed">
                  {entry.isDetected
                    ? 'Zainstalowany — migracje wykonane przy starcie hosta.'
                    : 'Nie zarejestrowany w tym uruchomieniu hosta — osierocony wiersz Modules w bazie (np. po usunięciu katalogu pluginu).'}
                </Text>
              </Stack>
              <StateBadge entry={entry} />
            </Group>
          ))}
        </Stack>
      </Paper>
    </Stack>
  )
}

export default ModulesAdminPage