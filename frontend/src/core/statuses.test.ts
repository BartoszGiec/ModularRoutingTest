import { afterEach, describe, expect, it, vi } from 'vitest'
import { fetchModuleStatuses, fetchModules, isModuleEnabled } from './statuses'

describe('isModuleEnabled', () => {
  it('returns the mapped status for a known module', () => {
    const statuses = new Map([
      ['enabled-module', true],
      ['disabled-module', false],
    ])

    expect(isModuleEnabled(statuses, 'enabled-module')).toBe(true)
    expect(isModuleEnabled(statuses, 'disabled-module')).toBe(false)
  })

  it('treats an unknown module id as disabled (fail-closed)', () => {
    const statuses = new Map([['known', true]])

    expect(isModuleEnabled(statuses, 'unknown')).toBe(false)
  })

  it('treats a null status map as fully disabled (fail-closed)', () => {
    expect(isModuleEnabled(null, 'any-module')).toBe(false)
  })
})

describe('fetchModuleStatuses', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('maps the API payload into a status map', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => ({
        ok: true,
        json: async () => [
          { id: 'customers', isEnabled: true },
          { id: 'products', isEnabled: false },
        ],
      })),
    )

    const statuses = await fetchModuleStatuses()

    expect(statuses.get('customers')).toBe(true)
    expect(statuses.get('products')).toBe(false)
  })

  it('throws on a non-OK response (the path the App banner relies on)', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => ({ ok: false, status: 503 })))

    await expect(fetchModuleStatuses()).rejects.toThrow('HTTP 503')
  })
})

describe('fetchModules', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('maps the API payload including web entry points (decision 18)', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => ({
        ok: true,
        json: async () => [
          { id: 'customers', isEnabled: true, isDetected: true },
          {
            id: 'sales',
            isEnabled: false,
            webEntryPoint: '/modules-static/sales/index.js',
            isDetected: true,
          },
          { id: 'demo', isEnabled: true, webEntryPoint: null, isDetected: false },
        ],
      })),
    )

    const modules = await fetchModules()

    expect(modules).toEqual([
      { id: 'customers', isEnabled: true, webEntryPoint: null, isDetected: true },
      {
        id: 'sales',
        isEnabled: false,
        webEntryPoint: '/modules-static/sales/index.js',
        isDetected: true,
      },
      { id: 'demo', isEnabled: true, webEntryPoint: null, isDetected: false },
    ])
  })

  it('treats a payload without isDetected as not detected (fail-closed, task 08)', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => ({
        ok: true,
        json: async () => [{ id: 'customers', isEnabled: true }],
      })),
    )

    const modules = await fetchModules()

    expect(modules).toEqual([
      { id: 'customers', isEnabled: true, webEntryPoint: null, isDetected: false },
    ])
  })

  it('throws on a non-OK response', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => ({ ok: false, status: 503 })))

    await expect(fetchModules()).rejects.toThrow('HTTP 503')
  })
})