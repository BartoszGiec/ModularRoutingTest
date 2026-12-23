import type { FrontendModule } from '../../core/module'
import DemoPage from './DemoPage'

export const DemoModule: FrontendModule = {
  id: 'demo',
  routes: [
    {
      path: '/demo',
      element: <DemoPage />,
    },
  ],
  menu: [{ label: 'Demo', path: '/demo', order: 100 }],
}