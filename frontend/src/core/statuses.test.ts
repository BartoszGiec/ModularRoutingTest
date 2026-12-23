import { describe, expect, it } from 'vitest'
import { isModuleEnabled } from './statuses'

describe('isModuleEnabled', () => {
  it('returns the mapped status for a known module', () => {
    const statuses = new Map([
      ['enabled-module', true],
      ['disabled-module', false],
    ])

    expect(isModuleEnabled(statuses, 'enabled-module')).toBe(true)
    expect(isModuleEnabled(statuses, 'disabled-module')).toBe(false)
  })

  it('treats an unknown module id as enabled (fail-open)', () => {
    const statuses = new Map([['known', true]])

    expect(isModuleEnabled(statuses, 'unknown')).toBe(true)
  })

  it('treats a null status map as fully enabled (fail-open)', () => {
    expect(isModuleEnabled(null, 'any-module')).toBe(true)
  })
})