import { AppShell, Group, Text } from '@mantine/core'
import { IconHome, IconSettings } from '@tabler/icons-react'
import { Fragment } from 'react'
import { NavLink as RouterNavLink } from 'react-router'
import { getMergedMenuItems } from '../core/menu'
import type { MenuItem } from '../core/module'
import { useModuleStatuses } from '../core/statuses'

const dashboardItem: MenuItem = { label: 'Dashboard', path: '/', order: 0, icon: IconHome }
const adminItem: MenuItem = { label: 'Panel modułów', path: '/modules', order: 10, icon: IconSettings }

type MenuSection = {
  group: string | undefined
  items: MenuItem[]
}

// getMergedMenuItems guarantees grouping: ungrouped items come first,
// then alphabetical groups, so every group occupies a contiguous run.
function buildSections(items: MenuItem[]): MenuSection[] {
  const sections: MenuSection[] = []
  for (const item of items) {
    const last = sections.at(-1)
    if (last !== undefined && last.group === item.group) {
      last.items.push(item)
    } else {
      sections.push({ group: item.group, items: [item] })
    }
  }
  return sections
}

function Sidebar() {
  const statuses = useModuleStatuses()
  const sections = buildSections([dashboardItem, adminItem, ...getMergedMenuItems(statuses)])

  return (
    <AppShell.Navbar p="md">
      {sections.map((section) => (
        <Fragment key={section.group ?? 'ungrouped'}>
          {section.group !== undefined && (
            <Text size="xs" fw={700} c="dimmed" tt="uppercase" mt="md" mb={4} ml="xs">
              {section.group}
            </Text>
          )}
          {section.items.map((item) => (
            <RouterNavLink
              key={item.path}
              to={item.path}
              end={item.path === '/'}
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
                  {item.icon !== undefined && (
                    <item.icon size={18} style={{ color: isActive ? 'white' : undefined }} />
                  )}
                  <Text size="sm" fw={isActive ? 700 : 400} c={isActive ? 'white' : undefined}>
                    {item.label}
                  </Text>
                </Group>
              )}
            </RouterNavLink>
          ))}
        </Fragment>
      ))}
    </AppShell.Navbar>
  )
}

export default Sidebar