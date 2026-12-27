import { Badge, Group, Paper, Stack, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'
import { useParams } from 'react-router'
import { getSalesItem } from './api'
import type { SalesItem } from './api'

// Detail page at /sales/:itemId — mirrors CustomersDetailPage (host built-in module).
function SalesItemDetailPage() {
  const { itemId } = useParams()
  const [item, setItem] = useState<SalesItem | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (itemId === undefined) {
      return
    }
    getSalesItem(Number(itemId))
      .then(setItem)
      .catch((err: unknown) => {
        setError(err instanceof Error ? err.message : String(err))
      })
  }, [itemId])

  return (
    <Stack gap="md">
      <Title order={2}>Szczegóły sprzedaży</Title>
      {error !== null && <Badge color="red">Błąd: {error}</Badge>}
      {error === null && item === null && <Text c="dimmed">Ładowanie…</Text>}
      {item !== null && (
        <Paper withBorder p="md">
          <Stack gap="xs">
            <Group gap="sm">
              <Text fw={700}>ID:</Text>
              <Text>{item.id}</Text>
            </Group>
            <Group gap="sm">
              <Text fw={700}>Nazwa:</Text>
              <Text>{item.name}</Text>
            </Group>
            <Group gap="sm">
              <Text fw={700}>Cena:</Text>
              <Text>{item.price.toFixed(2)} zł</Text>
            </Group>
          </Stack>
        </Paper>
      )}
    </Stack>
  )
}

export default SalesItemDetailPage