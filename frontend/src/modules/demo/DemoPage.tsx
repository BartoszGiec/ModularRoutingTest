import { Stack, Text, Title } from '@mantine/core'

function DemoPage() {
  return (
    <Stack gap="sm">
      <Title order={2}>Moduł demo</Title>
      <Text c="dimmed">
        Minimalny moduł demonstracyjny. Podłączenie tras i menu z registry następuje w zadaniu 04 i 07.
      </Text>
    </Stack>
  )
}

export default DemoPage