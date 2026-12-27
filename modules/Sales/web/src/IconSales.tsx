import type { CSSProperties } from 'react'

// Menu icon as an inline SVG component: MenuItem.icon is a plain
// ComponentType<{ size?: number | string; style?: CSSProperties }> (frontend/src/core/module.ts),
// so the module ships its own glyph. The built-in pages use @tabler/icons-react, but tabler
// is neither on the host bridge nor a module devDependency — the host bridge is how a module
// shares host libraries. currentColor keeps the glyph in sync with the sidebar (white when
// the item is active, inherited otherwise — see frontend/src/layout/Sidebar.tsx).
export function IconSales({
  size = 18,
  style,
}: {
  size?: number | string
  style?: CSSProperties
}) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={2}
      strokeLinecap="round"
      strokeLinejoin="round"
      style={style}
      aria-hidden="true"
    >
      <path d="M9 5H7a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2" />
      <rect x="9" y="3" width="6" height="4" rx="1" />
      <path d="M9 11h6" />
      <path d="M9 15h6" />
    </svg>
  )
}