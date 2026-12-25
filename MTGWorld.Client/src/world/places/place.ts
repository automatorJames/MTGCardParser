import type { Site, SiteKind } from '../area.ts'
import type { Rolled } from '../mobs.ts'
import type { Sim } from '../sim.ts'

/** What a site of a kind is to the player: how one gets at it, and what happens when one does. How it looks is for render/buildings. */
export interface Place {
  kind: SiteKind
  /** Goes in, or does with it whatever one does: moves the player (go, goInside in sim/places.ts), wants something, or says something. */
  enter(sim: Sim, site: Site): void
  /** What the right button would do here, as one reads it. Without it, "Enter" and the name. A site may have a prompt of its own, which goes first. */
  prompt?(sim: Sim, site: Site): string
  /** How near its entrance one must be, in tiles, if not 1; and whether it can be got at from all round it, and not only from in front. */
  reach?: number
  around?: boolean
  /** How near its middle a click on the ground means the place itself, if not 1.3. */
  click?: number
  /** Who stands before it in a new world, if anyone: where, and how strong. hardness says how strong things are at a spot. as is what makes this guard unlike the usual one of its land. */
  guard?(sim: Sim, site: Site, hardness: (x: number, y: number) => number): { x: number; y: number; strength: number; as?: Partial<Rolled> } | null
  /** Whether there is no going in while its guard stands: whoever tries it meets the guard. */
  held?: boolean
  /** How high over it its name hangs, from how near it is read, and how large it is written; near 0 is only when pointed at. */
  tall?: number
  near?: number
  letters?: number
  /** Its mark on the map: how large on the small one and on the large one, and in what color, if not its land's; name is how large its name is written on the large one; and a castle and a gate have shapes of their own. */
  mark?: { small: number; large: number; fill?: string; square?: boolean; name?: number; under?: boolean; shape?: 'tower' | 'gate' }
}
