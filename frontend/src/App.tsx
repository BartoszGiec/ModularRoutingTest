import { useEffect, useState } from 'react'
import { useRoutes } from 'react-router'
import type { RouteObject } from 'react-router'
import { getMergedModuleRoutes } from './core/routing'
import { fetchModuleStatuses, ModuleStatusContext, type ModuleStatuses } from './core/statuses'
import AppLayout from './layout/AppLayout'
import DashboardPage from './pages/DashboardPage'
import ModulesAdminPage from './pages/ModulesAdminPage'
import NotFoundPage from './pages/NotFoundPage'

function App() {
  const [statuses, setStatuses] = useState<ModuleStatuses | null>(null)

  useEffect(() => {
    // Fail-open: on error, statuses stay null and every module stays enabled.
    fetchModuleStatuses()
      .then(setStatuses)
      .catch(() => setStatuses(null))
  }, [])

  const routes: RouteObject[] = [
    {
      path: '/',
      element: <AppLayout />,
      children: [
        { index: true, element: <DashboardPage /> },
        { path: '/modules', element: <ModulesAdminPage /> },
        ...getMergedModuleRoutes(statuses),
        { path: '*', element: <NotFoundPage /> },
      ],
    },
  ]

  const content = useRoutes(routes)

  return <ModuleStatusContext.Provider value={statuses}>{content}</ModuleStatusContext.Provider>
}

export default App