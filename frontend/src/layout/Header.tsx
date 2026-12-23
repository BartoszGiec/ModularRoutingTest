import { AppShell, Group, Text } from '@mantine/core'

function Header() {
  return (
    <AppShell.Header>
      <Group h="100%" px="md">
        <Text fw={700}>Modular CRM</Text>
      </Group>
    </AppShell.Header>
  )
}

export default Header