import { IconUsers } from '@tabler/icons-react'
import type { FrontendModule } from '../../core/module'
import CustomerFormPage from './CustomerFormPage'
import CustomersDetailPage from './CustomersDetailPage'
import CustomersListPage from './CustomersListPage'

export const CustomersModule: FrontendModule = {
  id: 'customers',
  routes: [
    {
      path: '/customers',
      children: [
        { index: true, element: <CustomersListPage /> },
        { path: 'new', element: <CustomerFormPage /> },
        { path: ':customerId', element: <CustomersDetailPage /> },
      ],
    },
  ],
  menu: [{ label: 'Klienci', path: '/customers', order: 10, icon: IconUsers, group: 'CRM' }],
}