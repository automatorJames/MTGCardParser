import type { Sim } from '../sim.ts'
import type { Actor } from '../sim/types.ts'
import type { Soul } from './who.ts'

/** Something this one person has to say before anything else, as it concerns the player. */
export interface Matter {
  /** The same for the same matter, so that nobody says it twice over: 'thanks/<bounty>', 'heard/<bounty>', 'offer/<bounty>'. */
  key: string
  says: string
  /** Called when it has been said (when the player spoke to them, not when they called something out). May push a want, such as opening a sheet. */
  then?: (sim: Sim) => void
}
export type Asks = (sim: Sim, soul: Soul, who: Actor) => Matter | null
/** Asked in order; the first that has something is what is said, before hats, ties, news and the rest. */
export const MATTERS: Asks[] = []
/** What one of the townsfolk has to say to the player on a matter of theirs, if there is any. */
export const matterOf = (sim: Sim, soul: Soul, who: Actor): Matter | null => { for (const ask of MATTERS) { const m = ask(sim, soul, who); if (m) return m } return null }
