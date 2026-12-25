import { KeptShelf, NightMarket } from '../market/NightMarket.tsx'
import type { Screen } from './screen.ts'

/** A stall of the night market, and the shelf at an inn where the pawnbroker leaves what is the player's. */
export const nightmarket: Screen = { name: 'nightmarket', component: NightMarket }
export const keptshelf: Screen = { name: 'keptshelf', component: KeptShelf }
