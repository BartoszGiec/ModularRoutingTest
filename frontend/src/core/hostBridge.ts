import * as React from 'react'
import * as jsxRuntime from 'react/jsx-runtime'
import { useParams, useNavigate } from 'react-router'
import {
  Badge,
  Button,
  Group,
  Paper,
  Stack,
  Table,
  Text,
  TextInput,
  Title,
} from '@mantine/core'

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
// The react and jsx types intentionally stay the full namespaces (module code must stick
// to the documented subset); router and ui are explicit subsets typed below, so extending
// them requires a deliberate type change.
//
// Extended for the Sales panel parity task (.scratch/sales-panel/spec.md): decision 17's
// surface was re-opened with user consent. The bridge now also carries:
//   - router — useParams, useNavigate (route detail pages need the host router's hooks;
//     the module runs inside the host's BrowserRouter, so hook identity must match),
//   - ui — a curated @mantine/core subset (the components the Sales pages mirror the
//     built-in customers/products pages with). Mantine stays bundled by the host only;
//     the module's vite plugin rewrites its imports to reads from this global.
// The subsets are intentionally small — extend them deliberately, not by re-exporting
// whole libraries (artifact size cap in scripts/api-integration.sh guards bundling).
export const HOST_BRIDGE_GLOBAL = '__MRT_HOST__'

export type HostBridge = {
  react: typeof React
  jsx: typeof jsxRuntime
  router: {
    useNavigate: typeof useNavigate
    useParams: typeof useParams
  }
  ui: {
    Badge: typeof Badge
    Button: typeof Button
    Group: typeof Group
    Paper: typeof Paper
    Stack: typeof Stack
    Table: typeof Table
    Text: typeof Text
    TextInput: typeof TextInput
    Title: typeof Title
  }
}

export function installHostBridge(): void {
  const bridge: HostBridge = {
    react: React,
    jsx: jsxRuntime,
    router: { useNavigate, useParams },
    ui: { Badge, Button, Group, Paper, Stack, Table, Text, TextInput, Title },
  }
  ;(globalThis as unknown as Record<string, unknown>)[HOST_BRIDGE_GLOBAL] = bridge
}