import { book } from './book.tsx'
import { bounties, pick } from './bounties.tsx'
import { decks } from './decks.tsx'
import { map } from './map.tsx'
import type { Screen } from './screen.ts'
import { bench, rack, swag } from './things.tsx'
import { inn } from './inn.tsx'
import { shop, stall } from './shop.tsx'
import { dare, maps } from './wild.tsx'

// Every screen that opens over the world, one to a line: a new one is a file beside this one, and its line here.

const SCREENS: Screen[] = [
  book,
  decks,
  map,
  shop,
  swag,
  bench,
  maps,
  dare,
  rack,
  bounties,
  pick,
  stall,
  inn,
]

export const screenOf = (name: string): Screen | undefined => SCREENS.find(s => s.name === name)
export const buttons = SCREENS.filter(s => s.button).sort((a, b) => a.button!.order - b.button!.order)
