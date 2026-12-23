import { IconFlask } from '@tabler/icons-react'
import { Navigate } from 'react-router'
import type { FrontendModule } from '../../core/module'
import DemoItemPage from './DemoItemPage'
import DemoPage from './DemoPage'

export const DemoModule: FrontendModule = {
  id: 'demo',
  routes: [
    {
      path: '/demo',
      children: [
        { index: true, element: <DemoPage /> },
        { path: ':itemId', element: <DemoItemPage /> },
      ],
    },
    { path: '/demo-old', element: <Navigate to="/demo" replace /> },
  ],
  menu: [{ label: 'Demo', path: '/demo', order: 100, icon: IconFlask, group: 'System' }],
}