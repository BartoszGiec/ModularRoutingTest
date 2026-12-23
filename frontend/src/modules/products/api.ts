export type Product = {
  id: number
  name: string
  price: number
}

export type ProductInput = {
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

export function listProducts(): Promise<Product[]> {
  return handleResponse(fetch('/api/products'))
}

export function getProduct(id: number): Promise<Product> {
  return handleResponse(fetch(`/api/products/${id}`))
}

export function createProduct(input: ProductInput): Promise<Product> {
  return handleResponse(
    fetch('/api/products', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(input),
    }),
  )
}