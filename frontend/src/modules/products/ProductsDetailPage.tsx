import { Badge, Group, Paper, Stack, Text, Title } from '@mantine/core'
import { useEffect, useState } from 'react'
import { useParams } from 'react-router'
import { getProduct } from './api'
import type { Product } from './api'

function ProductsDetailPage() {
  const { productId } = useParams()
  const [product, setProduct] = useState<Product | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (productId === undefined) {
      return
    }
    getProduct(Number(productId))
      .then(setProduct)
      .catch((err: unknown) => {
        setError(err instanceof Error ? err.message : String(err))
      })
  }, [productId])

  return (
    <Stack gap="md">
      <Title order={2}>Szczegóły produktu</Title>
      {error !== null && <Badge color="red">Błąd: {error}</Badge>}
      {error === null && product === null && <Text c="dimmed">Ładowanie…</Text>}
      {product !== null && (
        <Paper withBorder p="md">
          <Stack gap="xs">
            <Group gap="sm">
              <Text fw={700}>ID:</Text>
              <Text>{product.id}</Text>
            </Group>
            <Group gap="sm">
              <Text fw={700}>Nazwa:</Text>
              <Text>{product.name}</Text>
            </Group>
            <Group gap="sm">
              <Text fw={700}>Cena:</Text>
              <Text>{product.price.toFixed(2)} zł</Text>
            </Group>
          </Stack>
        </Paper>
      )}
    </Stack>
  )
}

export default ProductsDetailPage