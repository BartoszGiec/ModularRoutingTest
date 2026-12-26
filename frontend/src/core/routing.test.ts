import { beforeEach, describe, expect, it } from 'vitest'
import type { FrontendModule } from './module'
import { registerModule, resetRegistry } from './registry'
import { getMergedModuleRoutes } from './routing'

function createModule(id: string, routes: FrontendModule['routes']): FrontendModule {
  return { id, routes, menu: [] }
}

// Fail-closed: modules keep their routes only when explicitly enabled.
function enabled(...ids: string[]): Map<string, boolean> {
  return new Map(ids.map((id) => [id, true]))
}

describe('getMergedModuleRoutes', () => {
  beforeEach(() => {
    resetRegistry()
  })

  it('merges routes from all modules in registration order', () => {
    const alphaRoute = { path: '/alpha', element: null }
    const betaRoute = { path: '/beta', element: null }
    registerModule(createModule('alpha', [alphaRoute]))
    registerModule(createModule('beta', [betaRoute]))

    expect(getMergedModuleRoutes(enabled('alpha', 'beta'))).toEqual([alphaRoute, betaRoute])
  })

  it('throws on duplicate absolute path across modules', () => {
    registerModule(createModule('alpha', [{ path: '/shared', element: null }]))
    registerModule(createModule('beta', [{ path: '/shared', element: null }]))

    expect(() => getMergedModuleRoutes(enabled('alpha', 'beta'))).toThrowError(
      /Route conflict: path "\/shared"/,
    )
  })

  it('throws on structural conflict between dynamic segments', () => {
    registerModule(createModule('alpha', [{ path: '/items/:firstId', element: null }]))
    registerModule(createModule('beta', [{ path: '/items/:secondId', element: null }]))

    expect(() => getMergedModuleRoutes(enabled('alpha', 'beta'))).toThrowError(/Route conflict/)
  })

  it('allows static and dynamic paths on the same segment', () => {
    registerModule(createModule('alpha', [{ path: '/items/panel', element: null }]))
    registerModule(createModule('beta', [{ path: '/items/:itemId', element: null }]))

    expect(() => getMergedModuleRoutes(enabled('alpha', 'beta'))).not.toThrow()
  })

  it('detects conflicts between nested index routes and absolute paths', () => {
    registerModule(
      createModule('alpha', [
        { path: '/demo', children: [{ index: true, element: null }] },
      ]),
    )
    registerModule(createModule('beta', [{ path: '/demo', element: null }]))

    expect(() => getMergedModuleRoutes(enabled('alpha', 'beta'))).toThrowError(/Route conflict/)
  })

  it('passes redirect routes through unchanged', () => {
    const redirectRoute = { path: '/demo-old', element: null }
    registerModule(createModule('alpha', [redirectRoute]))

    expect(getMergedModuleRoutes(enabled('alpha'))[0]).toBe(redirectRoute)
  })

  it('excludes routes of modules disabled in statuses', () => {
    registerModule(createModule('alpha', [{ path: '/alpha', element: null }]))
    registerModule(createModule('beta', [{ path: '/beta', element: null }]))

    const routes = getMergedModuleRoutes(new Map([['alpha', true], ['beta', false]]))

    expect(routes).toEqual([{ path: '/alpha', element: null }])
  })

  it('excludes all modules when statuses are null (fail-closed)', () => {
    registerModule(createModule('alpha', [{ path: '/alpha', element: null }]))
    registerModule(createModule('beta', [{ path: '/beta', element: null }]))

    expect(getMergedModuleRoutes(null)).toEqual([])
  })

  it('excludes the whole subtree of a disabled module', () => {
    registerModule(
      createModule('alpha', [
        {
          path: '/alpha',
          children: [{ index: true, element: null }, { path: 'new', element: null }],
        },
      ]),
    )
    registerModule(createModule('beta', [{ path: '/beta', element: null }]))

    const routes = getMergedModuleRoutes(new Map([['alpha', false], ['beta', true]]))

    expect(routes).toEqual([{ path: '/beta', element: null }])
  })

  it('detects conflicts through pathless parent prefixes', () => {
    registerModule(
      createModule('alpha', [
        { element: null, children: [{ path: 'shared', element: null }] },
      ]),
    )
    registerModule(createModule('beta', [{ path: '/shared', element: null }]))

    expect(() => getMergedModuleRoutes(enabled('alpha', 'beta'))).toThrowError(/Route conflict/)
  })

  it('throws when a module claims the Core admin path', () => {
    registerModule(createModule('alpha', [{ path: '/modules', element: null }]))

    expect(() => getMergedModuleRoutes(enabled('alpha'))).toThrowError(
      /Route conflict: path "\/modules" claimed by modules "core" and "alpha"/,
    )
  })

  it('throws when a module claims the Core root path', () => {
    registerModule(createModule('alpha', [{ path: '/', element: null }]))

    expect(() => getMergedModuleRoutes(enabled('alpha'))).toThrowError(
      /Route conflict: path "\/"/,
    )
  })

  it('allows a module wildcard route (Core catch-all is excluded from validation)', () => {
    registerModule(createModule('alpha', [{ path: '*', element: null }]))

    expect(() => getMergedModuleRoutes(enabled('alpha'))).not.toThrow()
  })
})