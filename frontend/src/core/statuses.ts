import { createContext, useContext } from 'react'

export type ModuleStatuses = ReadonlyMap<string, boolean>

export const ModuleStatusContext = createContext<ModuleStatuses | null>(null)

export function useModuleStatuses(): ModuleStatuses | null {
  return useContext(ModuleStatusContext)
}

// Fail-closed: when statuses are unknown (not loaded yet or fetch failed),
// every module counts as disabled.
export function isModuleEnabled(statuses: ModuleStatuses | null, moduleId: string): boolean {
  return statuses?.get(moduleId) ?? false
}

// One entry of GET /api/modules (spec decision 18): the backend merges Modules-table
// rows with plugin discovery, so a discovered module without a row arrives as
// isEnabled=false (fail-closed) together with its frontend entry point, if any.
export type ModuleInfo = {
  id: string
  isEnabled: boolean
  webEntryPoint: string | null
}

export async function fetchModules(): Promise<ModuleInfo[]> {
  const response = await fetch('/api/modules')
  if (!response.ok) {
    throw new Error(`HTTP ${response.status}`)
  }
  const data = (await response.json()) as {
    id: string
    isEnabled: boolean
    webEntryPoint?: string | null
  }[]
  return data.map((module) => ({
    id: module.id,
    isEnabled: module.isEnabled,
    webEntryPoint: module.webEntryPoint ?? null,
  }))
}

export async function fetchModuleStatuses(): Promise<ModuleStatuses> {
  const modules = await fetchModules()
  return new Map(modules.map((module) => [module.id, module.isEnabled]))
}

export async function updateModuleStatus(moduleId: string, isEnabled: boolean): Promise<void> {
  const response = await fetch(`/api/modules/${moduleId}`, {
    method: 'PATCH',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ isEnabled }),
  })
  if (!response.ok) {
    throw new Error(`HTTP ${response.status}`)
  }
}