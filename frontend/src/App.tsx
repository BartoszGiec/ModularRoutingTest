import { Alert } from '@mantine/core'
import { useEffect, useState } from 'react'
import { useRoutes } from 'react-router'
import type { RouteObject } from 'react-router'
import { coreRoutePaths } from './core/coreRoutes'
import { getMergedModuleRoutes } from './core/routing'
import { fetchModuleStatuses, ModuleStatusContext, type ModuleStatuses } from './core/statuses'
import AppLayout from './layout/AppLayout'
import DashboardPage from './pages/DashboardPage'
import ModulesAdminPage from './pages/ModulesAdminPage'
import NotFoundPage from './pages/NotFoundPage'

function App() {
  const [statuses, setStatuses] = useState<ModuleStatuses | null>(null)
  const [statusesError, setStatusesError] = useState(false)

  useEffect(() => {
    // Fail-closed: on error, statuses stay null — modules remain disabled and
    // the banner informs the user; Core routes stay available.
    fetchModuleStatuses()
      .then(setStatuses)
      .catch(() => {
        setStatuses(null)
        setStatusesError(true)
      })
  }, [])

  const routes: RouteObject[] = [
    {
      path: coreRoutePaths.root,
      element: <AppLayout />,
      children: [
        // The index route occupies coreRoutePaths.root ('/').
        { index: true, element: <DashboardPage /> },
        { path: coreRoutePaths.modules, element: <ModulesAdminPage /> },
        ...getMergedModuleRoutes(statuses),
        { path: '*', element: <NotFoundPage /> },
      ],
    },
  ]

  const content = useRoutes(routes)

  return (
    <ModuleStatusContext.Provider value={statuses}>
      {statusesError && (
        <Alert color="red" mb="md">
          Nie udało się pobrać statusów modułów — moduły są nieaktywne. Sprawdź, czy backend
          działa, i odśwież stronę.
        </Alert>
      )}
      {content}
    </ModuleStatusContext.Provider>
  )
}

export default App