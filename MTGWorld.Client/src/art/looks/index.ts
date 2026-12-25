import type { Beast } from '../beasts/tools.ts'
import type { Build } from '../characters.ts'
import { shiny } from './shiny.ts'

// The looks of whoever isn't a card's creature (those are in beasts/, a set to a file) nor one of the first people
// (characters.ts): robbers, followers, guardians. One to a line; a new one is a file beside this one, and its line here.

export interface LookArt {
  look: string
  /** Someone with two legs, told by what they wear (dress in characters.ts): seen from every side, and jumps and swims like the rest. */
  dressed?(): Build
  /** Or anything else, painted from three sides in four steps, as the creatures are (beasts/tools.ts). */
  beast?: Beast
}

const LOOKS = (): LookArt[] => [
]

/** Looks that are made of what is asked for, by the word before the slash: any creature's look has a shiny one, shiny/<look>. */
const MADE: Record<string, (rest: string) => LookArt | undefined> = {
  shiny: rest => shiny(rest),
}

let known: Map<string, LookArt | undefined> | null = null
export function lookArt(look: string): LookArt | undefined {
  known ??= new Map(LOOKS().map(l => [l.look, l]))
  const cut = look.indexOf('/')
  if (cut > 0 && !known.has(look)) known.set(look, MADE[look.slice(0, cut)]?.(look.slice(cut + 1)))
  return known.get(look)
}
