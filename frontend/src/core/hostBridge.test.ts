import { describe, expect, it } from 'vitest'
import { HOST_BRIDGE_GLOBAL, installHostBridge } from './hostBridge'

// Contract pin for decision 17: module artifacts read this global instead of bundling
// React, so its surface must cover the subset documented in hostBridge.ts.
describe('installHostBridge', () => {
  it('publishes the documented bridge surface on the global', () => {
    installHostBridge()

    const bridge = (globalThis as Record<string, unknown>)[HOST_BRIDGE_GLOBAL] as Record<
      string,
      Record<string, unknown>
    >

    for (const name of ['useState', 'useEffect', 'useRef', 'useMemo', 'useCallback', 'createElement']) {
      expect(typeof bridge.react[name], `react.${name}`).toBe('function')
    }
    expect(bridge.react.Fragment).toBeDefined()

    for (const name of ['jsx', 'jsxs']) {
      expect(typeof bridge.jsx[name], `jsx.${name}`).toBe('function')
    }
    expect(bridge.jsx.Fragment).toBeDefined()
  })
})