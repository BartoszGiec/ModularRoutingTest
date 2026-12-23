import { useRoutes } from 'react-router'
import type { RouteObject } from 'react-router'
import { getMergedModuleRoutes } from './core/routing'
import AppLayout from './layout/AppLayout'
import DashboardPage from './pages/DashboardPage'
import NotFoundPage from './pages/NotFoundPage'

function App() {
  const routes: RouteObject[] = [
    {
      path: '/',
      element: <AppLayout />,
      children: [
        { index: true, element: <DashboardPage /> },
        ...getMergedModuleRoutes(),
        { path: '*', element: <NotFoundPage /> },
      ],
    },
  ]

  return useRoutes(routes)
}

export default App