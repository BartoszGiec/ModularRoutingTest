import type { RouteObject } from 'react-router'
import { getModules } from './registry'
import { isModuleEnabled, type ModuleStatuses } from './statuses'

// Routes are mounted at the app root: top-level module paths are absolute,
// child paths are relative. Pathless routes pass their prefix to children.
function joinPath(basePath: string, routePath: string): string {
  if (routePath.startsWith('/')) {
    return routePath
  }
  return basePath === '' ? `/${routePath}` : `${basePath}/${routePath}`
}

function normalizePath(path: string): string {
  return path
    .split('/')
    .map((segment) => (segment.startsWith(':') ? ':' : segment))
    .join('/')
}

function collectPaths(
  routes: RouteObject[],
  basePath: string,
  moduleId: string,
  owners: Map<string, string>,
): void {
  for (const route of routes) {
    const isIndex = 'index' in route && route.index === true
    const routePath = 'path' in route && typeof route.path === 'string' ? route.path : undefined
    const fullPath = routePath !== undefined ? joinPath(basePath, routePath) : basePath
    const isOccupying = routePath !== undefined || isIndex

    if (isOccupying && fullPath !== '') {
      const key = normalizePath(fullPath)
      const owner = owners.get(key)
      if (owner !== undefined && owner !== moduleId) {
        throw new Error(
          `Route conflict: path "${fullPath}" claimed by modules "${owner}" and "${moduleId}"`,
        )
      }
      owners.set(key, moduleId)
    }

    if ('children' in route && route.children !== undefined) {
      collectPaths(route.children, fullPath, moduleId, owners)
    }
  }
}

export function getMergedModuleRoutes(statuses: ModuleStatuses | null = null): RouteObject[] {
  const modules = getModules().filter((module) => isModuleEnabled(statuses, module.id))
  const owners = new Map<string, string>()
  for (const module of modules) {
    collectPaths(module.routes, '', module.id, owners)
  }
  return modules.flatMap((module) => module.routes)
}