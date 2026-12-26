import type { FrontendModule } from './module'
import { getModules, registerModule } from './registry'
import { findRouteConflict } from './routing'
import type { ModuleInfo } from './statuses'

export type RuntimeModuleCandidate = {
  id: string
  webEntryPoint: string | null
}

export type RuntimeModuleSkip = {
  id: string
  reason: string
}

export type RuntimeModuleLoadResult = {
  loaded: string[]
  skipped: RuntimeModuleSkip[]
}

// Orchestration seam (decisions 14/16): only enabled modules with an advertised entry
// point become runtime candidates — a disabled module must never register routes.
export function runtimeCandidates(modules: ModuleInfo[]): RuntimeModuleCandidate[] {
  return modules
    .filter((module) => module.isEnabled && module.webEntryPoint !== null)
    .map((module) => ({ id: module.id, webEntryPoint: module.webEntryPoint }))
}

type ModuleImporter = (url: string) => Promise<unknown>

// The default importer performs the real dynamic import; tests inject a fake.
// @vite-ignore keeps Vite from statically analyzing the runtime-computed URL.
const defaultImporter: ModuleImporter = (url) =>
  import(/* @vite-ignore */ url) as Promise<unknown>

function isPlainObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function describe(error: unknown): string {
  return error instanceof Error ? error.message : String(error)
}

// Deliberately shallow contract validation: the module artifact comes from disk at
// runtime, so the host only guarantees what it itself depends on (id, arrays).
// Deeper shape (menu item fields, route subtrees) is the module author's contract.
function validateModuleShape(value: unknown, expectedId: string): FrontendModule | null {
  if (!isPlainObject(value) || value.id !== expectedId) {
    return null
  }
  if (!Array.isArray(value.routes) || !Array.isArray(value.menu)) {
    return null
  }
  return value as unknown as FrontendModule
}

// Loads runtime modules (decisions 16/17, task 06): dynamic import() of each enabled
// module's advertised web entry point, then shape/id validation, a route-conflict
// check against Core paths and registered modules, and registration in the shared
// registry. Fail-soft per module: one broken module never blocks the others — skips
// are reported in the result, never thrown.
export async function loadRuntimeModules(
  candidates: RuntimeModuleCandidate[],
  importer: ModuleImporter = defaultImporter,
): Promise<RuntimeModuleLoadResult> {
  const loaded: string[] = []
  const skipped: RuntimeModuleSkip[] = []

  for (const candidate of candidates) {
    if (candidate.webEntryPoint === null || candidate.webEntryPoint === '') {
      skipped.push({ id: candidate.id, reason: 'no web entry point advertised' })
      continue
    }

    if (getModules().some((module) => module.id === candidate.id)) {
      // StrictMode double-mount and repeated loads land here: already registered.
      skipped.push({ id: candidate.id, reason: 'already registered' })
      continue
    }

    let imported: unknown
    try {
      imported = await importer(candidate.webEntryPoint)
    } catch (error) {
      skipped.push({ id: candidate.id, reason: `import failed: ${describe(error)}` })
      continue
    }

    const namespace = isPlainObject(imported) ? imported : null
    const module = validateModuleShape(namespace?.['default'], candidate.id)
    if (module === null) {
      skipped.push({ id: candidate.id, reason: 'invalid module shape or id mismatch' })
      continue
    }

    // The conflict walk assumes object route entries; a malformed artifact (e.g. null
    // inside routes) can still throw. Fail-soft contract: that becomes a skip.
    let conflict: string | null = null
    try {
      conflict = findRouteConflict(module)
    } catch (error) {
      skipped.push({ id: candidate.id, reason: `invalid route structure: ${describe(error)}` })
      continue
    }
    if (conflict !== null) {
      skipped.push({ id: candidate.id, reason: `route conflict at "${conflict}"` })
      continue
    }

    try {
      registerModule(module)
    } catch {
      // Lost a race with a concurrent load of the same id (e.g. StrictMode effects).
      skipped.push({ id: candidate.id, reason: 'already registered' })
      continue
    }

    loaded.push(candidate.id)
  }

  return { loaded, skipped }
}