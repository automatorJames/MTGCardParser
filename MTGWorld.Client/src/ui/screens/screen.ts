import type { ComponentType } from 'react'
import type { Player } from '../../cards/world.ts'
import type { Game } from '../../game.ts'

export interface ScreenProps {
  /** Whatever the one who opened it had to say (the with of a Want, kind 'open'). */
  with?: unknown
  onClose(): void
  /** Opens another in its place. */
  open(screen: string, with_?: unknown): void
  /** Says something to the player over the world, which is what they read once the screen is closed. */
  say(text: string): void
  game: Game
}

/** A screen over the world, which waits while it is open. The simulation opens it with sim.wants.push({ kind: 'open', screen: name, with }), or the player by its button. */
export interface Screen {
  name: string
  /** Its button in the bar, if it has one: they stand in this order. */
  button?: { label: string; order: number }
  /** Whether there is any use for it now; if this isn't said, whenever the game has cards. */
  show?(player: Player | null): boolean
  /** Whether it is open as a game is gone on with, because the player was in the middle of what it shows. */
  atOnce?(player: Player | null): boolean
  /** A large one is best fetched only when it is opened: lazy(() => import(...)). waiting is what stands there meanwhile. */
  component: ComponentType<ScreenProps>
  waiting?: string
  /** Escape closes it, unless it says it has a use for that itself. */
  ownEscape?: boolean
}
