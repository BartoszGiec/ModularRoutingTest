import { beforeEach, describe, expect, it } from 'vitest'
import { getMergedMenuItems } from './menu'
import type { FrontendModule, MenuItem } from './module'
import { registerModule, resetRegistry } from './registry'

function createModule(id: string, menu: MenuItem[]): FrontendModule {
  return { id, routes: [], menu }
}

// Fail-closed: modules keep their menu only when explicitly enabled.
function enabled(...ids: string[]): Map<string, boolean> {
  return new Map(ids.map((id) => [id, true]))
}

describe('getMergedMenuItems', () => {
  beforeEach(() => {
    resetRegistry()
  })

  it('returns an empty array when no modules are registered', () => {
    expect(getMergedMenuItems()).toEqual([])
  })

  it('flattens and sorts menus across modules', () => {
    registerModule(createModule('a', [{ label: 'A', path: '/a', order: 10 }]))
    registerModule(createModule('b', [{ label: 'B', path: '/b', order: 5 }]))

    const items = getMergedMenuItems(enabled('a', 'b'))

    expect(items.map((item) => item.label)).toEqual(['B', 'A'])
  })

  it('sorts items by order within a group', () => {
    registerModule(
      createModule('a', [
        { label: 'Second', path: '/second', order: 20, group: 'CRM' },
        { label: 'First', path: '/first', order: 10, group: 'CRM' },
      ]),
    )

    const items = getMergedMenuItems(enabled('a'))

    expect(items.map((item) => item.label)).toEqual(['First', 'Second'])
  })

  it('places ungrouped items before grouped ones', () => {
    registerModule(
      createModule('a', [
        { label: 'Grouped', path: '/grouped', order: 1, group: 'CRM' },
        { label: 'Ungrouped', path: '/ungrouped', order: 2 },
      ]),
    )

    const items = getMergedMenuItems(enabled('a'))

    expect(items.map((item) => item.label)).toEqual(['Ungrouped', 'Grouped'])
  })

  it('sorts groups alphabetically', () => {
    registerModule(
      createModule('a', [
        { label: 'System', path: '/system', order: 1, group: 'System' },
        { label: 'Crm', path: '/crm', order: 1, group: 'CRM' },
      ]),
    )

    const items = getMergedMenuItems(enabled('a'))

    expect(items.map((item) => item.group)).toEqual(['CRM', 'System'])
  })

  it('preserves registration order for ties in group and order', () => {
    registerModule(createModule('first', [{ label: 'A', path: '/a', order: 10, group: 'G' }]))
    registerModule(createModule('second', [{ label: 'B', path: '/b', order: 10, group: 'G' }]))

    const items = getMergedMenuItems(enabled('first', 'second'))

    expect(items.map((item) => item.label)).toEqual(['A', 'B'])
  })

  it('excludes menu of modules disabled in statuses', () => {
    registerModule(createModule('a', [{ label: 'A', path: '/a', order: 10 }]))
    registerModule(createModule('b', [{ label: 'B', path: '/b', order: 20 }]))

    const items = getMergedMenuItems(new Map([['a', true], ['b', false]]))

    expect(items.map((item) => item.label)).toEqual(['A'])
  })

  it('excludes all modules when statuses are null (fail-closed)', () => {
    registerModule(createModule('a', [{ label: 'A', path: '/a', order: 10 }]))

    expect(getMergedMenuItems(null)).toHaveLength(0)
  })
})