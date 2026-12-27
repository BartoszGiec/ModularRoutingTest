// Data access for the Sales pages — the same handleResponse pattern as the host's
// built-in modules (frontend/src/modules/customers/api.ts). The module runs inside the
// host's origin, so relative /api paths reach the host API directly (the Vite dev
// server proxies them to :5080; the production host serves both from one origin).
export type SalesItem = {
  id: number
  name: string
  price: number
}

export type SalesItemInput = {
  name: string
  price: number
}

async function handleResponse<T>(response: Promise<Response>): Promise<T> {
  const resolvedResponse = await response
  if (!resolvedResponse.ok) {
    throw new Error(`HTTP ${resolvedResponse.status}`)
  }
  return resolvedResponse.json() as Promise<T>
}

export function listSalesItems(): Promise<SalesItem[]> {
  return handleResponse(fetch('/api/sales/items'))
}

export function getSalesItem(id: number): Promise<SalesItem> {
  return handleResponse(fetch(`/api/sales/items/${id}`))
}

export function createSalesItem(input: SalesItemInput): Promise<SalesItem> {
  return handleResponse(
    fetch('/api/sales/items', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(input),
    }),
  )
}