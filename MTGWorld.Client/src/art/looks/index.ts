import type { Beast } from '../beasts/tools.ts'
import { catLook } from './cats.ts'
import { shiny } from './shiny.ts'
import { markedLook } from './bounties.ts'
import { AMBUSHERS, COURIERS, GUARDS } from '../beasts/waylayers.ts'
import { KEEPERS } from './keepers.ts'
import { type Build, dress } from '../characters.ts'
import { GUARDIANS_KEEPS } from '../beasts/guardians-keeps.ts'
import { GUARDIANS_PASSES } from '../beasts/guardians-passes.ts'
import { LODGERS_ART } from '../beasts/lodgers.ts'
import { hex } from '../pixels.ts'
import { ROBBERS } from '../beasts/robbers.ts'
import { ROSETTE } from '../../world/learned.ts'
import { rosetteLook } from './rosette.ts'
import { cousin, father, fennel, mother } from './fennel.ts'
import { deeps } from './deeps.ts'
import { MARKET } from './market.ts'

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
  ...Object.entries({ ...GUARDS, ...AMBUSHERS, ...COURIERS }).map(([look, beast]) => ({ look, beast })),
  ...KEEPERS,
  ...Object.entries({ ...GUARDIANS_PASSES, ...GUARDIANS_KEEPS, ...LODGERS_ART }).map(([look, beast]) => ({ look, beast })),
  { look: 'crier', dressed: () => dress('#e8b98f', '#e9e4da', '#b8322e', '#e5c65a', '#3a3350', 'hat', { cape: hex('#7a1f28'), wide: 1, beard: true, cut: 'sash' }) },
  ...Object.entries(ROBBERS).map(([look, beast]) => ({ look, beast })),
  { look: 'fennel', dressed: fennel },
  { look: 'cousin', dressed: cousin },
  { look: 'mother', dressed: mother },
  { look: 'father', dressed: father },
  ...deeps,
  ...MARKET,
]

/** Looks that are made of what is asked for, by the word before the slash: any creature's look has a shiny one, shiny/<look>. */
const MADE: Record<string, (rest: string) => LookArt | undefined> = {
  shiny: rest => shiny(rest),
  cat: rest => catLook(rest),
}

let known: Map<string, LookArt | undefined> | null = null
export function lookArt(look: string): LookArt | undefined {
  known ??= new Map(LOOKS().map(l => [l.look, l]))
  const cut = look.indexOf('/')
  if (cut > 0 && !known.has(look)) known.set(look, MADE[look.slice(0, cut)]?.(look.slice(cut + 1)))
  if (!known.has(look) && look.endsWith(ROSETTE)) known.set(look, rosetteLook(look))
  // Whatever is hunted for a bounty is one of the others with a mark on it.
  if (!known.has(look) && look.includes('+')) { const l = markedLook(look); if (l) known.set(look, l) }
  return known.get(look)
}
