import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// Minimal ambient declaration: this config reads a single env variable, and avoiding
// @types/node just for process.env keeps the host toolchain dependencies unchanged.
// MRT_API_PROXY lets verification stacks run their own backend instance (the user's
// :5080 stays untouched); the default is the documented dev API port.
declare const process: { env: Record<string, string | undefined> }
const apiTarget = process.env.MRT_API_PROXY ?? 'http://localhost:5080'

export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': apiTarget,
      // Runtime module assets are served by the backend from Plugins/<Id>/web/
      // (spec decision 18). Proxied files arrive raw — untransformed — which is why
      // module builds carry zero bare imports (global bridge, task 06 spike).
      // Coupling (task 07, L6): the backend prefix is configurable
      // (Modules:StaticRequestPath); changing it away from the default requires
      // updating this proxy key to match.
      '/modules-static': apiTarget,
    },
  },
})