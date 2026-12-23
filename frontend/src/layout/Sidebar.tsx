import { AppShell, Group, Text } from '@mantine/core'
import { NavLink as RouterNavLink } from 'react-router'

const navigation = [{ to: '/', label: 'Dashboard', end: true }]

function Sidebar() {
  return (
    <AppShell.Navbar p="md">
      {navigation.map((item) => (
        <RouterNavLink
          key={item.to}
          to={item.to}
          end={item.end}
          style={{ display: 'block', textDecoration: 'none', color: 'inherit' }}
        >
          {({ isActive }) => (
            <Group
              gap="sm"
              p="xs"
              style={{
                borderRadius: 'var(--mantine-radius-sm)',
                backgroundColor: isActive ? 'var(--mantine-color-blue-filled)' : undefined,
              }}
            >
              <Text size="sm" fw={isActive ? 700 : 400} c={isActive ? 'white' : undefined}>
                {item.label}
              </Text>
            </Group>
          )}
        </RouterNavLink>
      ))}
    </AppShell.Navbar>
  )
}

export default Sidebar