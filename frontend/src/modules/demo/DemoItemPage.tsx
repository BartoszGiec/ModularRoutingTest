import { Stack, Text, Title } from '@mantine/core'
import { useParams } from 'react-router'

function DemoItemPage() {
  const { itemId } = useParams()

  return (
    <Stack gap="sm">
      <Title order={2}>Moduł demo — element</Title>
      <Text c="dimmed">
        Parametr trasy <b>itemId</b>: {itemId}
      </Text>
    </Stack>
  )
}

export default DemoItemPage