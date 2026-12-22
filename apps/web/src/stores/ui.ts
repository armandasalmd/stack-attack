import { create } from 'zustand'
import { devtools } from 'zustand/middleware'

interface UiState {
  /** Name of the open drawer, or null when all are closed. */
  openDrawer: string | null
}

/**
 * Local UI state that several components share and the server never sees. The selected cards join it
 * with the generated card type (#21).
 */
export const useUiStore = create<UiState>()(
  devtools((): UiState => ({ openDrawer: null }), { name: 'ui', enabled: import.meta.env.DEV }),
)
