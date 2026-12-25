import { book } from './book.tsx'
import { bounties, pick } from './bounties.tsx'
import { decks } from './decks.tsx'
import { rematch } from './rematch.tsx'
import type { Screen } from './screen.ts'
import { shop } from './shop.tsx'
import { bench, swag } from './things.tsx'

// Every screen that opens over the world, one to a line: a new one is a file beside this one, and its line here.

const SCREENS: Screen[] = [
  book,
  decks,
  shop,
  swag,
  bench,
  bounties,
  pick,
  rematch,
]

export const screenOf = (name: string): Screen | undefined => SCREENS.find(s => s.name === name)
export const buttons = SCREENS.filter(s => s.button).sort((a, b) => a.button!.order - b.button!.order)
