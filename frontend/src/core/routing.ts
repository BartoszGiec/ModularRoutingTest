import type { RouteObject } from 'react-router'
import { coreRoutePaths } from './coreRoutes'
import type { FrontendModule } from './module'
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

// Walks routes and returns the first path claimed by two different owners (paths are
// compared through normalizePath), or null when there is no conflict.
function findFirstConflict(
  routes: RouteObject[],
  basePath: string,
  moduleId: string,
  owners: Map<string, string>,
): string | null {
  for (const route of routes) {
    const isIndex = 'index' in route && route.index === true
    const routePath = 'path' in route && typeof route.path === 'string' ? route.path : undefined
    const fullPath = routePath !== undefined ? joinPath(basePath, routePath) : basePath
    const isOccupying = routePath !== undefined || isIndex

    if (isOccupying && fullPath !== '') {
      const key = normalizePath(fullPath)
      const owner = owners.get(key)
      if (owner !== undefined && owner !== moduleId) {
        return fullPath
      }
      owners.set(key, moduleId)
    }

    if ('children' in route && route.children !== undefined) {
      const nested = findFirstConflict(route.children, fullPath, moduleId, owners)
      if (nested !== null) {
        return nested
      }
    }
  }
  return null
}

// Marks every occupied path of already registered modules (no conflict checking):
// occupancy alone is what a candidate module must be validated against.
function markOccupied(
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
      owners.set(normalizePath(fullPath), moduleId)
    }

    if ('children' in route && route.children !== undefined) {
      markOccupied(route.children, fullPath, moduleId, owners)
    }
  }
}

function seedCoreOwners(owners: Map<string, string>): void {
  // Core paths take part in conflict detection under the synthetic owner 'core'.
  // The Core catch-all '*' is deliberately not registered (spec decision 19).
  for (const path of Object.values(coreRoutePaths)) {
    owners.set(normalizePath(path), 'core')
  }
}

// Validation seam for runtime-loaded modules (task 06): checks a candidate module's
// routes against Core paths and all currently registered modules (regardless of their
// enabled status — enabling one later must not introduce a conflict). Returns the
// first conflicting path, or null when the candidate fits.
export function findRouteConflict(module: FrontendModule): string | null {
  const owners = new Map<string, string>()
  seedCoreOwners(owners)
  for (const registered of getModules()) {
    if (registered.id === module.id) {
      continue
    }
    markOccupied(registered.routes, '', registered.id, owners)
  }
  return findFirstConflict(module.routes, '', module.id, owners)
}

export function getMergedModuleRoutes(statuses: ModuleStatuses | null = null): RouteObject[] {
  const modules = getModules().filter((module) => isModuleEnabled(statuses, module.id))
  const owners = new Map<string, string>()
  seedCoreOwners(owners)
  for (const module of modules) {
    const conflict = findFirstConflict(module.routes, '', module.id, owners)
    if (conflict !== null) {
      const owner = owners.get(normalizePath(conflict))
      throw new Error(
        `Route conflict: path "${conflict}" claimed by modules "${owner}" and "${module.id}"`,
      )
    }
  }
  return modules.flatMap((module) => module.routes)
}