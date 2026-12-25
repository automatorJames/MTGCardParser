import { binder } from './binder.tsx'
import { decks } from './decks.tsx'
import { hatter } from './hatter.tsx'
import { mirror } from './mirror.tsx'
import { mulligan } from './mulligan.tsx'
import { scarecrow } from './scarecrow.tsx'
import type { Screen } from './screen.ts'
import { shop } from './shop.tsx'
import { well } from './well.tsx'

// Every screen that opens over the world, one to a line: a new one is a file beside this one, and its line here.

const SCREENS: Screen[] = [
  binder,
  decks,
  shop,
  hatter,
  mirror,
  mulligan,
  scarecrow,
  well,
]

export const screenOf = (name: string): Screen | undefined => SCREENS.find(s => s.name === name)
export const buttons = SCREENS.filter(s => s.button).sort((a, b) => a.button!.order - b.button!.order)
