import { IconPackage } from '@tabler/icons-react'
import type { FrontendModule } from '../../core/module'
import ProductFormPage from './ProductFormPage'
import ProductsDetailPage from './ProductsDetailPage'
import ProductsListPage from './ProductsListPage'

export const ProductsModule: FrontendModule = {
  id: 'products',
  routes: [
    {
      path: '/products',
      children: [
        { index: true, element: <ProductsListPage /> },
        { path: 'new', element: <ProductFormPage /> },
        { path: ':productId', element: <ProductsDetailPage /> },
      ],
    },
  ],
  menu: [{ label: 'Produkty', path: '/products', order: 20, icon: IconPackage, group: 'CRM' }],
}