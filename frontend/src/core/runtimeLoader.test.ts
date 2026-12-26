import { beforeEach, describe, expect, it } from 'vitest'
import type { FrontendModule } from './module'
import { getModules, registerModule, resetRegistry } from './registry'
import { loadRuntimeModules, runtimeCandidates, type RuntimeModuleCandidate } from './runtimeLoader'

const ENTRY = '/modules-static/sales/index.js'

function candidate(id: string, webEntryPoint: string | null = ENTRY): RuntimeModuleCandidate {
  return { id, webEntryPoint }
}

// The importer maps URLs to the exact values tests hand it; tests wrap valid
// modules in { default: ... } the way an ES module namespace arrives.
function fakeImporter(entries: Record<string, unknown>) {
  const calls: string[] = []
  const importer = async (url: string): Promise<unknown> => {
    calls.push(url)
    if (!Object.hasOwn(entries, url)) {
      throw new Error(`404: ${url}`)
    }
    const entry = entries[url]
    if (entry instanceof Error) {
      throw entry
    }
    return entry
  }
  return { importer, calls }
}

function salesModule(overrides: Partial<FrontendModule> = {}): FrontendModule {
  return { id: 'sales', routes: [], menu: [], ...overrides }
}

describe('loadRuntimeModules', () => {
  beforeEach(() => {
    resetRegistry()
  })

  it('registers a valid module from its entry point', async () => {
    const { importer } = fakeImporter({ [ENTRY]: { default: salesModule() } })

    const result = await loadRuntimeModules([candidate('sales')], importer)

    expect(result.loaded).toEqual(['sales'])
    expect(result.skipped).toEqual([])
    expect(getModules().map((module) => module.id)).toEqual(['sales'])
  })

  it('skips a candidate without a web entry point (null or empty)', async () => {
    const { importer, calls } = fakeImporter({})

    const result = await loadRuntimeModules(
      [candidate('sales', null), candidate('empty', '')],
      importer,
    )

    expect(result.loaded).toEqual([])
    expect(result.skipped).toEqual([
      { id: 'sales', reason: 'no web entry point advertised' },
      { id: 'empty', reason: 'no web entry point advertised' },
    ])
    expect(calls).toEqual([])
  })

  it('skips an already registered module without importing (StrictMode-safe)', async () => {
    registerModule(salesModule({ id: 'sales' }))
    const { importer, calls } = fakeImporter({ [ENTRY]: { default: salesModule() } })

    const result = await loadRuntimeModules([candidate('sales')], importer)

    expect(result.skipped).toEqual([{ id: 'sales', reason: 'already registered' }])
    expect(calls).toEqual([])
  })

  it('reports import failures without throwing', async () => {
    const { importer } = fakeImporter({ [ENTRY]: new Error('network down') })

    const result = await loadRuntimeModules([candidate('sales')], importer)

    expect(result.loaded).toEqual([])
    expect(result.skipped).toEqual([{ id: 'sales', reason: 'import failed: network down' }])
  })

  it.each([
    ['non-object default', 'not an object'],
    ['missing default', {}],
    ['id mismatch', { default: salesModule({ id: 'other' }) }],
    ['routes not an array', { default: { id: 'sales', routes: 'no', menu: [] } }],
    ['menu not an array', { default: { id: 'sales', routes: [], menu: {} } }],
  ])('skips an invalid module shape (%s)', async (_label, value) => {
    const { importer } = fakeImporter({ [ENTRY]: value })

    const result = await loadRuntimeModules([candidate('sales')], importer)

    expect(result.loaded).toEqual([])
    expect(result.skipped).toEqual([
      { id: 'sales', reason: 'invalid module shape or id mismatch' },
    ])
  })

  it('skips a module whose routes break the conflict walk, without throwing', async () => {
    // Fail-soft contract: even a malformed route subtree (null entry passes the shallow
    // array check) becomes a skip — loadRuntimeModules must never reject.
    const good = '/modules-static/good/index.js'
    const { importer } = fakeImporter({
      [ENTRY]: { default: salesModule({ routes: [null] as unknown as FrontendModule['routes'] }) },
      [good]: { default: salesModule({ id: 'good' }) },
    })

    const result = await loadRuntimeModules([candidate('sales'), candidate('good', good)], importer)

    expect(result.loaded).toEqual(['good'])
    expect(result.skipped).toEqual([
      { id: 'sales', reason: expect.stringContaining('invalid route structure') },
    ])
    expect(getModules().map((module) => module.id)).toEqual(['good'])
  })

  it('skips a module conflicting with a Core path', async () => {
    const { importer } = fakeImporter({
      [ENTRY]: { default: salesModule({ routes: [{ path: '/modules', element: null }] }) },
    })

    const result = await loadRuntimeModules([candidate('sales')], importer)

    expect(result.skipped).toEqual([{ id: 'sales', reason: 'route conflict at "/modules"' }])
    expect(getModules()).toEqual([])
  })

  it('skips a module conflicting with a registered module', async () => {
    registerModule({ id: 'alpha', routes: [{ path: '/shared', element: null }], menu: [] })
    const { importer } = fakeImporter({
      [ENTRY]: { default: salesModule({ routes: [{ path: '/shared', element: null }] }) },
    })

    const result = await loadRuntimeModules([candidate('sales')], importer)

    expect(result.skipped).toEqual([{ id: 'sales', reason: 'route conflict at "/shared"' }])
  })

  it('loads the good candidate and skips the broken one, independently', async () => {
    const good = '/modules-static/good/index.js'
    const { importer } = fakeImporter({
      [good]: { default: salesModule({ id: 'good' }) },
      [ENTRY]: new Error('boom'),
    })

    const result = await loadRuntimeModules([candidate('sales'), candidate('good', good)], importer)

    expect(result.loaded).toEqual(['good'])
    expect(result.skipped).toEqual([{ id: 'sales', reason: 'import failed: boom' }])
    expect(getModules().map((module) => module.id)).toEqual(['good'])
  })

  it('detects a conflict between two runtime candidates sequentially', async () => {
    const second = '/modules-static/second/index.js'
    const { importer } = fakeImporter({
      [ENTRY]: { default: salesModule({ routes: [{ path: '/dup', element: null }] }) },
      [second]: { default: salesModule({ id: 'second', routes: [{ path: '/dup', element: null }] }) },
    })

    const result = await loadRuntimeModules([candidate('sales'), candidate('second', second)], importer)

    expect(result.loaded).toEqual(['sales'])
    expect(result.skipped).toEqual([{ id: 'second', reason: 'route conflict at "/dup"' }])
  })
})

describe('runtimeCandidates', () => {
  it('keeps only enabled modules with an advertised entry point (decisions 14/16)', () => {
    const candidates = runtimeCandidates([
      { id: 'sales', isEnabled: true, webEntryPoint: ENTRY, isDetected: true },
      { id: 'customers', isEnabled: true, webEntryPoint: null, isDetected: true },
      { id: 'products', isEnabled: false, webEntryPoint: '/modules-static/products/index.js', isDetected: true },
    ])

    expect(candidates).toEqual([{ id: 'sales', webEntryPoint: ENTRY }])
  })
})