import type { RouteObject } from 'react-router'

export type MenuItem = {
  label: string
  path: string
  order: number
}

export type FrontendModule = {
  id: string
  routes: RouteObject[]
  menu: MenuItem[]
}