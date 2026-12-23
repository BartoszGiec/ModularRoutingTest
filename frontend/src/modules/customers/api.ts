export type Customer = {
  id: number
  name: string
  email: string
}

export type CustomerInput = {
  name: string
  email: string
}

async function handleResponse<T>(response: Promise<Response>): Promise<T> {
  const resolvedResponse = await response
  if (!resolvedResponse.ok) {
    throw new Error(`HTTP ${resolvedResponse.status}`)
  }
  return resolvedResponse.json() as Promise<T>
}

export function listCustomers(): Promise<Customer[]> {
  return handleResponse(fetch('/api/customers'))
}

export function getCustomer(id: number): Promise<Customer> {
  return handleResponse(fetch(`/api/customers/${id}`))
}

export function createCustomer(input: CustomerInput): Promise<Customer> {
  return handleResponse(
    fetch('/api/customers', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(input),
    }),
  )
}