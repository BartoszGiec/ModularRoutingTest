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

export async function fetchModuleStatuses(): Promise<ModuleStatuses> {
  const response = await fetch('/api/modules')
  if (!response.ok) {
    throw new Error(`HTTP ${response.status}`)
  }
  const data = (await response.json()) as { id: string; isEnabled: boolean }[]
  return new Map(data.map((module) => [module.id, module.isEnabled]))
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