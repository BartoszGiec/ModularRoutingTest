// Paths owned by the host (Core), not by any module. App.tsx renders the Core
// routes to match this list; core/routing.ts uses it for conflict validation.
// The catch-all '*' (NotFoundPage) is intentionally excluded from validation
// (spec decision 19): a module-level wildcard does not conflict with Core's 404.
export const coreRoutePaths = {
  root: '/',
  modules: '/modules',
} as const