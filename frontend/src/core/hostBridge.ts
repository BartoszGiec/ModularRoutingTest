import * as React from 'react'
import * as jsxRuntime from 'react/jsx-runtime'

// Decision 17 spike winner (task 06): global bridge. Runtime modules are built with
// zero bare imports — their shared React comes from this global instead of a bundler,
// which guarantees one React instance and lets the backend serve module artifacts
// raw (no import maps, no host bundler configuration changes).
// installHostBridge must run before the first dynamic module import; main.tsx calls
// it synchronously at startup.
//
// Runtime surface is a fixed subset emitted by module builds (see the bridge plugin in
// modules/Sales/web/vite.config.ts): react — useState, useEffect, useRef, useMemo,
// useCallback, createElement, Fragment; react/jsx-runtime — jsx, jsxs, Fragment.
// The types below intentionally stay the full namespaces so extending the bridge never
// requires a type change; module code must stick to the documented subset.
export const HOST_BRIDGE_GLOBAL = '__MRT_HOST__'

export type HostBridge = {
  react: typeof React
  jsx: typeof jsxRuntime
}

export function installHostBridge(): void {
  const bridge: HostBridge = { react: React, jsx: jsxRuntime }
  ;(globalThis as unknown as Record<string, unknown>)[HOST_BRIDGE_GLOBAL] = bridge
}