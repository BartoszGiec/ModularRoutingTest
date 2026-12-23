import type { ComponentType, CSSProperties } from 'react'
import type { RouteObject } from 'react-router'

export type MenuItem = {
  label: string
  path: string
  order: number
  icon?: ComponentType<{ size?: number | string; style?: CSSProperties }>
  group?: string
}

export type FrontendModule = {
  id: string
  routes: RouteObject[]
  menu: MenuItem[]
}