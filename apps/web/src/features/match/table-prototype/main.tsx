import '@fontsource-variable/fredoka'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import '../hand-prototype/style.css'
import './style.css'
import { TablePrototype } from './TablePrototype'

const root = document.getElementById('root')
if (root) {
  createRoot(root).render(
    <StrictMode>
      <TablePrototype />
    </StrictMode>,
  )
}
