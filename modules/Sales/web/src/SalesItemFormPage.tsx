import { Button, Group, Paper, Stack, Text, TextInput, Title } from '@mantine/core'
import { useState } from 'react'
import type { FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { createSalesItem } from './api'

// Add-sale form at /sales/new — mirrors ProductFormPage (string price state, numeric
// input, same validation message shape). Client-side validation blocks most invalid
// submits before the POST; the backend validates too (400 "Name is required and price
// must be positive"), but the error badge shows only the HTTP status — handleResponse
// in api.ts does not read error bodies.
function SalesItemFormPage() {
  const navigate = useNavigate()
  const [name, setName] = useState('')
  const [price, setPrice] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    const parsedPrice = Number(price)
    if (
      name.trim() === '' ||
      price.trim() === '' ||
      Number.isNaN(parsedPrice) ||
      parsedPrice <= 0
    ) {
      setError('Nazwa jest wymagana, a cena musi być większa od zera')
      return
    }
    setSubmitting(true)
    try {
      const item = await createSalesItem({ name: name.trim(), price: parsedPrice })
      navigate(`/sales/${item.id}`)
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err))
      setSubmitting(false)
    }
  }

  return (
    <Stack gap="md">
      <Title order={2}>Nowa sprzedaż</Title>
      <Paper withBorder p="md">
        <form onSubmit={handleSubmit}>
          <Stack gap="sm">
            <TextInput
              label="Nazwa"
              required
              value={name}
              onChange={(event) => setName(event.currentTarget.value)}
            />
            <TextInput
              label="Cena"
              required
              type="number"
              min="0.01"
              step="0.01"
              value={price}
              onChange={(event) => setPrice(event.currentTarget.value)}
            />
            {error !== null && (
              <Text c="red" size="sm">
                {error}
              </Text>
            )}
            <Group>
              <Button type="submit" loading={submitting}>
                Zapisz
              </Button>
              <Button variant="default" onClick={() => navigate('/sales')}>
                Anuluj
              </Button>
            </Group>
          </Stack>
        </form>
      </Paper>
    </Stack>
  )
}

export default SalesItemFormPage