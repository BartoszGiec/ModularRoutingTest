import type { FrontendModule } from '../../../../frontend/src/core/module'
import { IconSales } from './IconSales'
import SalesItemDetailPage from './SalesItemDetailPage'
import SalesItemFormPage from './SalesItemFormPage'
import SalesPage from './SalesPage'

// The Sales frontend module (decision 16): the first module loaded by the host at
// runtime. Built to Plugins/Sales/web/index.js (see vite.config.ts) and advertised
// through the plugin manifest's webEntryPoint — never imported by the host's central
// modules/index.ts. Contract types come from the host package itself (type-only import,
// erased at build time; the runtime React comes from the host bridge instead).
// Routes mirror the built-in modules: list, form at 'new', detail at ':itemId'.
const SalesWebModule: FrontendModule = {
  id: 'sales',
  routes: [
    {
      path: '/sales',
      children: [
        { index: true, element: <SalesPage /> },
        { path: 'new', element: <SalesItemFormPage /> },
        { path: ':itemId', element: <SalesItemDetailPage /> },
      ],
    },
  ],
  menu: [{ label: 'Sprzedaż', path: '/sales', order: 30, icon: IconSales, group: 'CRM' }],
}

export default SalesWebModule