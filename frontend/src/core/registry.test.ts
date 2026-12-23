import { beforeEach, describe, expect, it } from 'vitest'
import type { FrontendModule } from './module'
import { getModules, registerModule, resetRegistry } from './registry'

const testModule: FrontendModule = {
  id: 'test-module',
  routes: [],
  menu: [{ label: 'Test', path: '/test', order: 10 }],
}

describe('module registry', () => {
  beforeEach(() => {
    resetRegistry()
  })

  it('registers a module and returns it from getModules', () => {
    registerModule(testModule)
    expect(getModules()).toEqual([testModule])
  })

  it('throws when a module with a duplicate id is registered', () => {
    registerModule(testModule)
    const duplicate: FrontendModule = { ...testModule, id: 'test-module' }
    expect(() => registerModule(duplicate)).toThrowError(/already registered/)
  })

  it('allows modules with distinct ids', () => {
    registerModule(testModule)
    registerModule({ ...testModule, id: 'other-module' })
    expect(getModules()).toHaveLength(2)
  })

  it('returns a snapshot that does not affect the registry when mutated', () => {
    registerModule(testModule)
    const modules = getModules()
    modules.pop()
    expect(getModules()).toHaveLength(1)
  })
})