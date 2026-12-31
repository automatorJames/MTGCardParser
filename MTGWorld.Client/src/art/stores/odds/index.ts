import { rng } from '../../../world/rng.ts'
import { made, type Part } from '../../towns/kit.ts'
import { makeOf } from '../slots.ts'
import { FLOORS, GAMES, MUSEUM, PETS } from './floor.ts'
import { TIDE_ODDS } from './blue.ts'
import { FLATS } from './flats.ts'
import { HEATH } from './heath.ts'
import { GREENERY } from './green.ts'
import type { Odd } from './kit.ts'
import { OWN } from './own.ts'
import { REDS } from './red.ts'
import { BOARDS, FOOD, WARES } from './shelves.ts'
import { WORKS } from './works.ts'
import { VENDING } from './vend.ts'

// How the scenes of the card shops look (world/shops/scenes.ts), by their keys. A new one is a line there and an entry in one of these.
// A land may put any of them into a room by itself as well, as the piece `odd <key>`; those that only one land has are in own.ts.

export const ODDS: Record<string, Odd> = { ...WARES, ...FOOD, ...BOARDS, ...PETS, ...FLOORS, ...MUSEUM, ...GAMES, ...OWN, ...TIDE_ODDS, ...FLATS, ...WORKS, ...REDS, ...VENDING, ...HEATH, ...GREENERY }

/** All of one of them, about its middle: what keeps still first, and then whatever moves. */
export function oddParts(key: string, region: number, seed: number): Part[] {
  const odd = ODDS[key], of = makeOf(region)
  if (!odd) throw new Error(`There are no looks for the scene ${key} (art/stores/odds).`)
  return [{ model: made(m => odd.still(m, of, rng(seed * 7 + key.length * 31 + 3), region)), at: [0, 0, 0], move: () => {} }, ...(odd.parts?.(of, rng(seed * 7 + key.length * 31 + 5), region) ?? [])]
}
