import { Alert } from '@mantine/core'
import { useEffect, useState } from 'react'
import { useRoutes } from 'react-router'
import type { RouteObject } from 'react-router'
import { coreRoutePaths } from './core/coreRoutes'
import { getMergedModuleRoutes } from './core/routing'
import { loadRuntimeModules, runtimeCandidates } from './core/runtimeLoader'
import { fetchModules, ModuleStatusContext, type ModuleStatuses } from './core/statuses'
import AppLayout from './layout/AppLayout'
import DashboardPage from './pages/DashboardPage'
import ModulesAdminPage from './pages/ModulesAdminPage'
import NotFoundPage from './pages/NotFoundPage'

function App() {
  const [statuses, setStatuses] = useState<ModuleStatuses | null>(null)
  const [statusesError, setStatusesError] = useState(false)
  // Bumped once runtime modules settled (loaded or skipped) so routes and menu —
  // computed from the registry at render time — re-render after registration.
  const [, setRuntimeModulesSettled] = useState(false)

  useEffect(() => {
    let cancelled = false

    // Fail-closed: on error, statuses stay null — modules remain disabled and
    // the banner informs the user; Core routes stay available.
    fetchModules()
      .then(async (modules) => {
        if (cancelled) {
          return
        }
        setStatuses(new Map(modules.map((module) => [module.id, module.isEnabled])))
        setStatusesError(false)

        // Decision 16: runtime modules (Sales first) are imported here — never via
        // the central modules/index.ts. runtimeCandidates applies decisions 14/16:
        // enabled-only with an advertised entry point (fail-closed registration).
        try {
          const result = await loadRuntimeModules(runtimeCandidates(modules))
          for (const skip of result.skipped) {
            console.error(`Runtime module "${skip.id}" skipped: ${skip.reason}`)
          }
        } catch (error) {
          // loadRuntimeModules is fail-soft by contract; this guard keeps a loader bug
          // from wiping validated statuses or raising the fetch-failure banner.
          console.error('Runtime module loading failed:', error)
        }
        if (!cancelled) {
          setRuntimeModulesSettled(true)
        }
      })
      .catch(() => {
        if (cancelled) {
          return
        }
        setStatuses(null)
        setStatusesError(true)
      })

    return () => {
      cancelled = true
    }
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