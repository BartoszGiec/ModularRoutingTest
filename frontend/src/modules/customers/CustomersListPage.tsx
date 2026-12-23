import { Badge, Button, Group, Stack, Table, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router'
import { listCustomers } from './api'
import type { Customer } from './api'

function CustomersListPage() {
  const navigate = useNavigate()
  const [customers, setCustomers] = useState<Customer[]>([])
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    listCustomers()
      .then(setCustomers)
      .catch((err: unknown) => {
        setError(err instanceof Error ? err.message : String(err))
      })
  }, [])

  return (
    <Stack gap="md">
      <Group justify="space-between">
        <Title order={2}>Klienci</Title>
        <Button onClick={() => navigate('/customers/new')}>Nowy klient</Button>
      </Group>
      {error !== null && <Badge color="red">Błąd: {error}</Badge>}
      {error === null && customers.length === 0 && <Text c="dimmed">Ładowanie…</Text>}
      <Table withTableBorder highlightOnHover>
        <Table.Thead>
          <Table.Tr>
            <Table.Th>Nazwa</Table.Th>
            <Table.Th>Email</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {customers.map((customer) => (
            <Table.Tr
              key={customer.id}
              onClick={() => navigate(`/customers/${customer.id}`)}
              style={{ cursor: 'pointer' }}
            >
              <Table.Td>{customer.name}</Table.Td>
              <Table.Td>{customer.email}</Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Stack>
  )
}

export default CustomersListPage