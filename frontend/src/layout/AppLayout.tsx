import { AppShell } from '@mantine/core'
import { Outlet } from 'react-router'
import Header from './Header'
import Sidebar from './Sidebar'

function AppLayout() {
  return (
    <AppShell navbar={{ width: 260, breakpoint: 'sm' }} header={{ height: 60 }} padding="md">
      <Header />
      <Sidebar />
      <AppShell.Main>
        <Outlet />
      </AppShell.Main>
    </AppShell>
  )
}

export default AppLayout