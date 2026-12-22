import { create } from 'zustand'
import { devtools } from 'zustand/middleware'

interface GameState {
  /** `RequestId`s of intents the server has not answered yet. */
  pendingRequestIds: string[]
}

/**
 * What the server last told us about the room and the match. No rule logic here: the server decides,
 * this store only holds its answers. The room state and match view join it with their generated
 * message types (#21).
 */
export const useGameStore = create<GameState>()(
  devtools((): GameState => ({ pendingRequestIds: [] }), {
    name: 'game',
    enabled: import.meta.env.DEV,
  }),
)
