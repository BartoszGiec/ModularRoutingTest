import { Badge, Button, Group, Stack, Table, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router'
import { listSalesItems } from './api'
import type { SalesItem } from './api'

// The Sales pages mirror the host's built-in customers/products pages (same Mantine
// components via the bridge, same loading/error patterns) — Sales panel parity task
// (.scratch/sales-panel/spec.md). UI imports resolve to the host bridge, never to
// node_modules (see the bridge plugin in vite.config.ts).
function SalesPage() {
  const navigate = useNavigate()
  const [items, setItems] = useState<SalesItem[]>([])
  const [loaded, setLoaded] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let cancelled = false

    listSalesItems()
      .then((fetched) => {
        if (cancelled) {
          return
        }
        setItems(fetched)
        setLoaded(true)
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return
        }
        // HTTP 403 here means the backend blocks the module (its status changed since
        // the app loaded); the route itself is only registered when enabled.
        setError(err instanceof Error ? err.message : String(err))
      })

    return () => {
      cancelled = true
    }
  }, [])

  return (
    <Stack gap="md">
      <Group justify="space-between">
        <Title order={2}>Sprzedaż</Title>
        <Button onClick={() => navigate('/sales/new')}>Nowa sprzedaż</Button>
      </Group>
      {error !== null && <Badge color="red">Błąd: {error}</Badge>}
      {error === null && !loaded && <Text c="dimmed">Ładowanie…</Text>}
      {error === null && loaded && items.length === 0 && (
        <Text c="dimmed">Brak pozycji sprzedaży.</Text>
      )}
      {error === null &&
        loaded &&
        items.length > 0 && (
          <Table withTableBorder highlightOnHover>
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Id</Table.Th>
                <Table.Th>Nazwa</Table.Th>
                <Table.Th>Cena</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {items.map((item) => (
                <Table.Tr
                  key={item.id}
                  onClick={() => navigate(`/sales/${item.id}`)}
                  style={{ cursor: 'pointer' }}
                >
                  <Table.Td>{item.id}</Table.Td>
                  <Table.Td>{item.name}</Table.Td>
                  <Table.Td>{item.price.toFixed(2)} zł</Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        )}
    </Stack>
  )
}

export default SalesPage