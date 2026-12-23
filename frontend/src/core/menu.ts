import type { MenuItem } from './module'
import { getModules } from './registry'
import { isModuleEnabled, type ModuleStatuses } from './statuses'

// Merges the menus of all enabled registered modules.
// Sorting: ungrouped items first, then groups alphabetically;
// within a group, items are ordered by `order` ascending.
// Ties keep registration order (Array.prototype.sort is stable).
export function getMergedMenuItems(statuses: ModuleStatuses | null = null): MenuItem[] {
  const items = getModules()
    .filter((module) => isModuleEnabled(statuses, module.id))
    .flatMap((module) => module.menu)
  return items.sort((a, b) => {
    if (a.group === undefined && b.group !== undefined) {
      return -1
    }
    if (a.group !== undefined && b.group === undefined) {
      return 1
    }
    if (a.group !== undefined && b.group !== undefined && a.group !== b.group) {
      return a.group.localeCompare(b.group)
    }
    return a.order - b.order
  })
}