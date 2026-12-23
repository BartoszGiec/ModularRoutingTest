import { Badge, Button, Group, Stack, Table, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router'
import { listProducts } from './api'
import type { Product } from './api'

function ProductsListPage() {
  const navigate = useNavigate()
  const [products, setProducts] = useState<Product[]>([])
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    listProducts()
      .then(setProducts)
      .catch((err: unknown) => {
        setError(err instanceof Error ? err.message : String(err))
      })
  }, [])

  return (
    <Stack gap="md">
      <Group justify="space-between">
        <Title order={2}>Produkty</Title>
        <Button onClick={() => navigate('/products/new')}>Nowy produkt</Button>
      </Group>
      {error !== null && <Badge color="red">Błąd: {error}</Badge>}
      {error === null && products.length === 0 && <Text c="dimmed">Ładowanie…</Text>}
      <Table withTableBorder highlightOnHover>
        <Table.Thead>
          <Table.Tr>
            <Table.Th>Nazwa</Table.Th>
            <Table.Th>Cena</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {products.map((product) => (
            <Table.Tr
              key={product.id}
              onClick={() => navigate(`/products/${product.id}`)}
              style={{ cursor: 'pointer' }}
            >
              <Table.Td>{product.name}</Table.Td>
              <Table.Td>{product.price.toFixed(2)} zł</Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Stack>
  )
}

export default ProductsListPage