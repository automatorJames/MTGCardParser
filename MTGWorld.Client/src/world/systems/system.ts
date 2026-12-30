import type { Area } from '../area.ts'
import type { Sim } from '../sim.ts'
import type { Actor, Encounter, Happening, Interest } from '../sim/types.ts'

/** A mark on the maps of the overworld: a spot, or with ring a circle so many tiles from its middle. label is written by it on the large map. */
export interface MapMark { x: number; y: number; color: string; ring?: number; label?: string }

/**
 * Something that goes on in the world of its own accord: fishing, followers, a night of robbers. Each game has its own, so
 * whatever it needs to know stands in the function that makes it. It does no drawing: that is for a show of the same name
 * (render/shows). Everything here is asked in the order of the list, and only what is there is called.
 */
export interface System {
  name: string
  /** Once, as the game begins or is gone on with, after load. */
  begin?(sim: Sim): void
  /** At every step the world takes, after the player has moved and struck, and before anyone else has. */
  step?(sim: Sim, dt: number): void
  /** As something happens (Happening), whoever did it. */
  happened?(sim: Sim, happening: Happening): void
  /** Someone has hold of the player, or is challenged. To answer true is to have seen to it: then there is no meeting, and no duel. */
  met?(sim: Sim, foe: Actor, how: Encounter['how']): boolean | void
  /** The player has won against someone. To answer true is to have seen to it: then that one isn't gone from the world, as they would be. */
  fell?(sim: Sim, foe: Actor): boolean | void
  /** A meeting is over, and how it went. One that was beaten is gone already. */
  parted?(sim: Sim, foe: Actor, how: Encounter['how'], won: boolean): void
  /** A duel was skipped, by whoever is working on the game. To answer true is to have seen to whoever it was with. */
  skipped?(sim: Sim, foe: Actor): boolean | void
  /** While a blow is being struck, for whatever isn't anyone: touched says whether it is at a spot just now. */
  struck?(sim: Sim, touched: (x: number, y: number) => boolean): void
  /** The player has come into an area, or back out into one. */
  entered?(sim: Sim, area: Area): void
  /** The right button: true if this had a use for it, and then nothing else is done. Places, people and blows come after, so look at sim.near, sim.target and sim.threatened first. In town, at is whoever or whatever the cursor is over. */
  act?(sim: Sim, toward?: number, at?: Interest | null): boolean
  /** What the right button would do, if act has a use for it now. */
  prompt?(sim: Sim): string | null
  /** Whether what is being said just now is part of a talk, which a click anywhere goes on with. */
  talking?(sim: Sim): boolean
  /** The player has clicked away what was said in such a talk, and wants to hear the next of it. */
  hear?(sim: Sim): void
  /** Whether there is something to listen to, and the music is turned right down. */
  hush?(sim: Sim): boolean
  /** The sun has come up on another day. */
  dawn?(sim: Sim, day: number): void
  /** What of it is to be seen on the maps. */
  marks?(sim: Sim): readonly MapMark[]
  /** What there is to remember of it in a saved game, as json, and how that is put back. */
  save?(sim: Sim): unknown
  load?(sim: Sim, saved: unknown): void
}
