import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// Decision 17 spike winner (task 06): global bridge. The module is built as a native ES
// module with ZERO bare imports — shared host packages (react, react/jsx-runtime) are
// replaced at build time by reads from the global the host publishes before any dynamic
// import (frontend/src/core/hostBridge.ts). One shared React instance by construction;
// the artifact loads via import() from /modules-static/<id>/ with no import maps and no
// host bundler configuration changes.
const BRIDGE_REACT = 'react'
const BRIDGE_JSX_RUNTIME = 'react/jsx-runtime'
const VIRTUAL_PREFIX = '\0mrt-bridge:'

function hostBridgePlugin() {
  return {
    name: 'host-bridge',
    // Must run before Vite core resolves bare specifiers to node_modules, otherwise
    // 'react' never reaches this plugin's resolveId (spike finding: without enforce
    // 'pre' the whole React library gets bundled into the module artifact).
    enforce: 'pre' as const,
    resolveId(source: string) {
      if (source === BRIDGE_REACT || source === BRIDGE_JSX_RUNTIME) {
        return VIRTUAL_PREFIX + source
      }
      if (source === 'react-dom' || source === 'react-dom/client') {
        // The host owns the React tree; a module importing react-dom would fork it.
        throw new Error(
          `Module code must not import '${source}' — rendering belongs to the host.`,
        )
      }
      return null
    },
    load(id: string) {
      if (id === VIRTUAL_PREFIX + BRIDGE_JSX_RUNTIME) {
        return [
          'const h = globalThis.__MRT_HOST__.jsx;',
          'export const jsx = h.jsx;',
          'export const jsxs = h.jsxs;',
          'export const Fragment = h.Fragment;',
        ].join('\n')
      }
      if (id === VIRTUAL_PREFIX + BRIDGE_REACT) {
        return [
          'const h = globalThis.__MRT_HOST__.react;',
          'export const useState = h.useState;',
          'export const useEffect = h.useEffect;',
          'export const useRef = h.useRef;',
          'export const useMemo = h.useMemo;',
          'export const useCallback = h.useCallback;',
          'export const createElement = h.createElement;',
          'export const Fragment = h.Fragment;',
        ].join('\n')
      }
      return null
    },
  }
}

export default defineConfig({
  plugins: [react(), hostBridgePlugin()],
  build: {
    lib: { entry: 'src/index.tsx', formats: ['es'], fileName: 'index' },
    // Deployed layout (decision 7): the plugin directory carries web/ next to the assembly.
    // The manifest advertises "web/index.js" as the webEntryPoint.
    outDir: '../../../Plugins/Sales/web',
    emptyOutDir: true,
    // Prototype: readable artifact, no source maps (the static server does not need .map).
    minify: false,
    sourcemap: false,
  },
})