import type { FrontendModule } from '../../../../frontend/src/core/module'
import SalesPage from './SalesPage'

// The Sales frontend module (decision 16): the first module loaded by the host at
// runtime. Built to Plugins/Sales/web/index.js (see vite.config.ts) and advertised
// through the plugin manifest's webEntryPoint — never imported by the host's central
// modules/index.ts. Contract types come from the host package itself (type-only import,
// erased at build time; the runtime React comes from the host bridge instead).
const SalesWebModule: FrontendModule = {
  id: 'sales',
  routes: [
    {
      path: '/sales',
      children: [{ index: true, element: <SalesPage /> }],
    },
  ],
  menu: [{ label: 'Sprzedaż', path: '/sales', order: 30, group: 'CRM' }],
}

export default SalesWebModule