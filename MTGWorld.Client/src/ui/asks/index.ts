import type { Game } from '../../game.ts'
import { merged } from '../../merged.ts'
import { WILD } from './wild.ts'
import { lookUp, pickedUp } from '../bounties/api.ts'
import { proclaim, spoils } from '../guardian/Herald.tsx'
import { NIGHT } from './night.ts'
import { OWN_SHOP } from './ownshop.ts'
import { SMALL_ASKS } from './small.ts'
import { deep } from './deep.ts'
import { marketAsk } from './market.ts'
import { MARVEL_ASKS } from './marvels.ts'
import { cache } from './cache.ts'

// What the simulation may ask of the page or the game's server, past a duel, a card found and a screen: it says
// sim.wants.push({ kind: 'ask', ask: name, with }), and this is who answers. One to a line; a new one, or a file of them, is
// a file beside this one, and its line here.

export interface Answering {
  game: Game
  say(text: string): void
  /** Opens a screen (ui/screens). */
  open(screen: string, with_?: unknown): void
  /** Shows a card coming to the player (cards/Arrival.tsx). line: what happened, in a sentence, where the copy itself doesn't tell (cards/arriving.ts). chest: which chest it was in, if any. */
  found(card: string, coins: number, line?: string, chest?: string): void
  /** What was in a chest has got to the player: what is still to be seen of those before it makes way. */
  opened(chest: string): void
}
export type Ask = (with_: unknown, page: Answering) => void | Promise<void>

export const ASKS: Record<string, Ask> = merged<Ask>('asks',
  WILD,
  { 'bounty-found': pickedUp, 'bounty-board': lookUp },
  { proclaim, 'guardian-spoils': spoils },
  NIGHT,
  SMALL_ASKS,
  deep,
  OWN_SHOP,
  { soup: marketAsk },
  MARVEL_ASKS,
  { cache },
)
