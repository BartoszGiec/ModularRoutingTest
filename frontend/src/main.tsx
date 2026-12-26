import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { MantineProvider } from '@mantine/core'
import '@mantine/core/styles.css'
import { BrowserRouter } from 'react-router'
import App from './App.tsx'
import { installHostBridge } from './core/hostBridge'
import './modules'

// Decision 17 (task 06): publish the shared React runtime before anything can
// dynamically import a runtime module (global bridge).
installHostBridge()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <MantineProvider>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </MantineProvider>
  </StrictMode>,
)