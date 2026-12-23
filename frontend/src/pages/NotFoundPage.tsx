import { Button, Center, Stack, Text, Title } from '@mantine/core'
import { useNavigate } from 'react-router'

function NotFoundPage() {
  const navigate = useNavigate()

  return (
    <Center h="100%">
      <Stack align="center" gap="md">
        <Title order={1}>404</Title>
        <Text c="dimmed">Nie znaleziono strony pod wskazanym adresem.</Text>
        <Button onClick={() => navigate('/')}>Wróć na Dashboard</Button>
      </Stack>
    </Center>
  )
}

export default NotFoundPage