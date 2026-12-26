import { useEffect, useState } from 'react'

type SalesItem = { id: number; name: string; price: number }

type LoadState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; items: SalesItem[] }

// Plain DOM only: the module must not bundle Mantine or any other shared host UI
// library — the bridge surface (react + react/jsx-runtime) is the whole contract.
export default function SalesPage() {
  const [state, setState] = useState<LoadState>({ status: 'loading' })

  useEffect(() => {
    let cancelled = false

    fetch('/api/sales/items')
      .then(async (response) => {
        if (!response.ok) {
          throw new Error(`HTTP ${response.status}`)
        }
        return (await response.json()) as SalesItem[]
      })
      .then((items) => {
        if (!cancelled) {
          setState({ status: 'ready', items })
        }
      })
      .catch((error: unknown) => {
        if (!cancelled) {
          setState({
            status: 'error',
            message: error instanceof Error ? error.message : String(error),
          })
        }
      })

    return () => {
      cancelled = true
    }
  }, [])

  if (state.status === 'loading') {
    return <p>Ładowanie…</p>
  }

  if (state.status === 'error') {
    // HTTP 403 here means the backend still blocks the module (enabled without
    // installation, until task 07); the route itself is only registered when enabled.
    return <p style={{ color: 'crimson' }}>Nie udało się pobrać sprzedaży: {state.message}</p>
  }

  return (
    <div>
      <h2>Sprzedaż</h2>
      {state.items.length === 0 ? (
        <p>Brak pozycji sprzedaży.</p>
      ) : (
        <table>
          <thead>
            <tr>
              <th>Id</th>
              <th>Nazwa</th>
              <th>Cena</th>
            </tr>
          </thead>
          <tbody>
            {state.items.map((item) => (
              <tr key={item.id}>
                <td>{item.id}</td>
                <td>{item.name}</td>
                <td>{item.price.toFixed(2)} zł</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}