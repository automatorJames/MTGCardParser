import type { Overlay } from '../../overlay.ts'
import type { Area } from '../../world/area.ts'
import type { Happening, Sim } from '../../world/sim.ts'
import type { Diorama } from '../diorama.ts'
import type { Kit } from '../insides/inside.ts'

/** What is to be seen of something that goes on in the world (world/systems), which it reads and never changes. */
export interface Show {
  name: string
  /** The player has come into an area: what it has there in three dimensions goes into kit.group, by kit.add and kit.keep, and is taken away by itself when they leave. */
  load?(area: Area, kit: Kit): void
  /** Each time the world is drawn, before it is; clock is in seconds. */
  frame?(sim: Sim, kit: Kit, clock: number, dt: number): void
  /** Where it has lamps lit out in the world after dark: the nearest three of all there are light the ground. */
  lamps?(sim: Sim): { x: number; y: number }[]
  /** Something has happened: throw up bits of it, or a word (Overlay.burst, cry and ripple). */
  happened?(h: Happening, over: Overlay, sim: Sim): void
  /** Draws flat over the finished picture: view.project says where on the screen a spot in the world is. */
  overlay?(sim: Sim, over: Overlay, view: Diorama, dt: number): void
}
