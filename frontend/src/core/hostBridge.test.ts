import { describe, expect, it } from 'vitest'
import * as MantineCore from '@mantine/core'
import * as ReactRouter from 'react-router'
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

    // Sales panel parity task (.scratch/sales-panel): router + Mantine subsets.
    for (const name of ['useNavigate', 'useParams']) {
      expect(typeof bridge.router[name], `router.${name}`).toBe('function')
    }
    // Identity: the bridge must publish the host's real react-router instances — a wrapper
    // or re-created hook would break context identity inside the host's BrowserRouter.
    expect(bridge.router.useNavigate).toBe(ReactRouter.useNavigate)
    expect(bridge.router.useParams).toBe(ReactRouter.useParams)
    for (const name of [
      'Badge',
      'Button',
      'Group',
      'Paper',
      'Stack',
      'Table',
      'Text',
      'TextInput',
      'Title',
    ] as const) {
      expect(bridge.ui[name], `ui.${name}`).toBeDefined()
      expect(bridge.ui[name], `ui.${name}`).toBe(MantineCore[name])
    }
  })
})