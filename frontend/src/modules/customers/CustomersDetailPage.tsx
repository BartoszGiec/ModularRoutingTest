import { Badge, Group, Paper, Stack, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'
import { useParams } from 'react-router'
import { getCustomer } from './api'
import type { Customer } from './api'

function CustomersDetailPage() {
  const { customerId } = useParams()
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (customerId === undefined) {
      return
    }
    getCustomer(Number(customerId))
      .then(setCustomer)
      .catch((err: unknown) => {
        setError(err instanceof Error ? err.message : String(err))
      })
  }, [customerId])

  return (
    <Stack gap="md">
      <Title order={2}>Szczegóły klienta</Title>
      {error !== null && <Badge color="red">Błąd: {error}</Badge>}
      {error === null && customer === null && <Text c="dimmed">Ładowanie…</Text>}
      {customer !== null && (
        <Paper withBorder p="md">
          <Stack gap="xs">
            <Group gap="sm">
              <Text fw={700}>ID:</Text>
              <Text>{customer.id}</Text>
            </Group>
            <Group gap="sm">
              <Text fw={700}>Nazwa:</Text>
              <Text>{customer.name}</Text>
            </Group>
            <Group gap="sm">
              <Text fw={700}>Email:</Text>
              <Text>{customer.email}</Text>
            </Group>
          </Stack>
        </Paper>
      )}
    </Stack>
  )
}

export default CustomersDetailPage