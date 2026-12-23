import type { FrontendModule } from './module'

const modules = new Map<string, FrontendModule>()

export function registerModule(module: FrontendModule): void {
  if (modules.has(module.id)) {
    throw new Error(`Module with id "${module.id}" is already registered`)
  }
  modules.set(module.id, module)
}

export function getModules(): FrontendModule[] {
  return [...modules.values()]
}

export function resetRegistry(): void {
  modules.clear()
}