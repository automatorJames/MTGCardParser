import { binder } from './binder.tsx'
import { decks } from './decks.tsx'
import { draft, draftTable } from './draft.tsx'
import { packRack, packs } from './packs.tsx'
import type { Screen } from './screen.ts'
import { shop } from './shop.tsx'

// Every screen that opens over the world, one to a line: a new one is a file beside this one, and its line here.

const SCREENS: Screen[] = [
  binder,
  decks,
  draft,
  draftTable,
  packs,
  packRack,
  shop,
]

export const screenOf = (name: string): Screen | undefined => SCREENS.find(s => s.name === name)
export const buttons = SCREENS.filter(s => s.button).sort((a, b) => a.button!.order - b.button!.order)
